using System;
using System.Reflection;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Odanın tamsayı kuralları (M4a'nın geçici kaynağının testlerinden taşındı).</summary>
    public sealed class PrismRoomRulesTests
    {
        [Test]
        public void Decisions_AreStoredOnlyAsIntegers()
        {
            foreach (FieldInfo field in typeof(PrismRoom).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                Assert.That(field.FieldType, Is.Not.EqualTo(typeof(double)).And.Not.EqualTo(typeof(float)), field.Name);
            }
        }

        [Test]
        public void EdgeDecisions_DoNotDependOnHowYawIsComputed()
        {
            // Aynı oda her yaw'da aynı kenar kararlarını verir.
            for (int yaw = 0; yaw < 360; yaw++)
            {
                PrismRoom room = PrismRoom.CreateRound(1, 0, 0, 172, 24, yaw, 0, 64).WithEdge(3, EdgeState.Door);
                PrismRoom shorter = PrismRoom.CreateRound(1, 0, 0, 160, 24, yaw, 0, 64).WithEdge(3, EdgeState.Door);
                PrismRoom chamfer = PrismRoom.CreateOctagon(1, 0, 0, 100, 100, 32, yaw, 0, 64).WithEdge(1, EdgeState.Door);
                Assert.That(room.GetEdge(3), Is.EqualTo(EdgeState.Solid), "2.806 m ama tamsayıda 44 birim: güvenli tarafta");
                Assert.That(shorter.GetEdge(3), Is.EqualTo(EdgeState.Solid));
                Assert.That(chamfer.GetEdge(1), Is.EqualTo(EdgeState.Door));
            }

            // Köşeler başka bir yoldan (1'er derece döndürerek) hesaplanınca da tamsayı kenar boyu güvenli tarafta kalır.
            for (int i = 0; i < 500; i++)
            {
                PrismRoom room = RoomMath.Random(i);
                if (room.Shape != RoomShape.Round) continue;

                double x = room.HalfWidth / 16.0, z = 0.0;
                double step = Math.PI / 180.0;
                for (int k = 0; k < room.YawDegrees; k++) (x, z) = (x * Math.Cos(step) - z * Math.Sin(step), x * Math.Sin(step) + z * Math.Cos(step));
                double turn = 2.0 * Math.PI / room.SideCount;
                double dx = x * Math.Cos(turn) - z * Math.Sin(turn) - x, dz = x * Math.Sin(turn) + z * Math.Cos(turn) - z;
                double length = Math.Sqrt(dx * dx + dz * dz);
                Assert.That(room.GetEdgeLength(0) / 16.0, Is.LessThanOrEqualTo(length + 1e-9).And.GreaterThan(length - 0.07));
            }
        }

        [Test]
        public void IntegerEdgeLength_NeverExceedsTheRealLength()
        {
            for (int i = 0; i < 2000; i++)
            {
                PrismRoom room = RoomMath.Random(i);
                for (int e = 0; e < room.SideCount; e++)
                {
                    double real = RoomMath.EdgeLength(room, e) * 16.0;
                    Assert.That(room.GetEdgeLength(e), Is.LessThanOrEqualTo(real + 1e-6).And.GreaterThan(real - 1.1));
                }
            }
        }

        [TestCase(EdgeState.Door, 45)]
        [TestCase(EdgeState.Window, 48)]
        public void ShortEdge_BecomesSolid(EdgeState state, int minLength)
        {
            int half = (minLength + 1) / 2;
            Assert.That(PrismRoom.CreateRectangle(1, 0, 0, half, 100, 0, 0, 48).WithEdge(0, state).GetEdge(0), Is.EqualTo(state));
            Assert.That(PrismRoom.CreateRectangle(1, 0, 0, half - 1, 100, 0, 0, 48).WithEdge(0, state).GetEdge(0), Is.EqualTo(EdgeState.Solid));
        }

        [Test]
        public void ExactHalfWidth_KeepsTheIntegerRoom_AndMovesOnlyTheTwoEnds()
        {
            PrismRoom room = PrismRoom.CreateRectangle(9, 0, 0, 32, 32, 90, -112, 48)
                .WithEdge(1, EdgeState.Door).WithEdge(3, EdgeState.Door);
            PrismRoom exact = room.WithExactHalfWidth(247.123456);
            Assert.That(exact.HalfWidthMeters, Is.EqualTo(247.123456).Within(1.0 / 65536.0));
            Assert.That((exact.HalfDepth, exact.YawDegrees, exact.FloorY, exact.Height), Is.EqualTo((32, 90, -112, 48)));
            Assert.That(exact.GetEdge(1), Is.EqualTo(EdgeState.Door));
            Assert.That(exact, Is.Not.EqualTo(room));
            Assert.That(exact.WithExactHalfWidth(247.123456), Is.EqualTo(exact));
            Assert.That(() => PrismRoom.CreateOctagon(1, 0, 0, 100, 100, 32, 0, 0, 64).WithExactHalfWidth(10.0), Throws.InvalidOperationException);

            double area = RoomMath.BuildWhole(exact).Area;
            double length = 2.0 * exact.HalfWidthMeters, width = 4.0, height = 3.0, wall = PrismRoom.WallThicknessMeters;
            TestContext.WriteLine($"Kesin uzunluklu koridor {length:F4} m, yüzey alanı {area:F2} m²");
            Assert.That(area, Is.GreaterThan(2.0 * length * height + 2.0 * length * width));
            // Hücrenin kutusu kesin dış çokgendir; odanınki (yarıçapla) onu içine alır.
            Aabb cell = new StructureCell(9, CellKind.Trunk, exact).Bounds;
            Assert.That(cell.Max.Z - cell.Min.Z, Is.EqualTo(length + 2.0 * wall).Within(1.0 / 65536.0), "ince ızgara 1/65536 m");
            Assert.That(cell.Max.X - cell.Min.X, Is.EqualTo(width + 2.0 * wall).Within(1.0 / 65536.0));
            Assert.That(exact.Bounds.Min.Z, Is.LessThanOrEqualTo(cell.Min.Z));
            Assert.That(exact.Bounds.Max.Z, Is.GreaterThanOrEqualTo(cell.Max.Z));
        }
    }
}
