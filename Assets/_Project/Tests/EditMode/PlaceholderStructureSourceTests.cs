using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class PlaceholderStructureSourceTests
    {
        private const int Seed = 12345;
        private const int CellRange = 20;

        private static List<PrismRoom> Query(int seed, Aabb bounds)
        {
            var rooms = new List<PrismRoom>();
            new PlaceholderStructureSource().Query(seed, bounds, rooms);
            return rooms;
        }

        private static Aabb Box(double x0, double y0, double z0, double x1, double y1, double z1) =>
            new Aabb(new Vec3(x0, y0, z0), new Vec3(x1, y1, z1));

        private static IEnumerable<(int X, int Z, PrismRoom Room)> AllRooms(int seed)
        {
            for (int z = -CellRange; z <= CellRange; z++)
            {
                for (int x = -CellRange; x <= CellRange; x++)
                {
                    int count = PlaceholderStructureSource.GetRoomCount(seed, x, z);
                    for (int slot = 0; slot < count; slot++) yield return (x, z, PlaceholderStructureSource.GetRoom(seed, x, z, slot));
                }
            }
        }

        [Test]
        public void Query_IsDeterministic_IncludingOrder()
        {
            Aabb bounds = Box(-500, -300, -500, 500, 100, 500);
            List<PrismRoom> first = Query(Seed, bounds);
            Assert.That(first.Count, Is.GreaterThan(20));
            Assert.That(Query(Seed, bounds), Is.EqualTo(first));
            Assert.That(Query(Seed + 1, bounds), Is.Not.EqualTo(first));
        }

        [Test]
        public void SmallQueries_FindExactlyTheSameRooms()
        {
            List<PrismRoom> all = Query(Seed, Box(-512, -300, -512, 512, 100, 512));
            var found = new HashSet<PrismRoom>();
            for (int z = -8; z < 8; z++)
            {
                for (int x = -8; x < 8; x++)
                {
                    for (int y = -8; y <= 2; y++)
                    {
                        Aabb region = Chunk3Math.BoundsOf(WorldSettings.Default, new Chunk3Coord(x, y, z));
                        foreach (PrismRoom room in Query(Seed, region))
                        {
                            Assert.That(room.Bounds.TouchesRegion(region));
                            found.Add(room);
                        }
                    }
                }
            }

            Assert.That(found.SetEquals(all));
        }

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

            // Köşeler başka bir yoldan (1'er derece döndürerek) hesaplanınca da kararlar geçerli kalır.
            foreach ((int _, int _, PrismRoom room) in AllRooms(Seed))
            {
                double x = room.HalfWidth / 16.0, z = 0.0;
                double step = Math.PI / 180.0;
                for (int i = 0; i < room.YawDegrees; i++) (x, z) = (x * Math.Cos(step) - z * Math.Sin(step), x * Math.Sin(step) + z * Math.Cos(step));
                if (room.Shape == RoomShape.Round)
                {
                    double turn = 2.0 * Math.PI / room.SideCount;
                    double dx = x * Math.Cos(turn) - z * Math.Sin(turn) - x, dz = x * Math.Sin(turn) + z * Math.Cos(turn) - z;
                    double length = Math.Sqrt(dx * dx + dz * dz);
                    Assert.That(room.GetEdgeLength(0) / 16.0, Is.LessThanOrEqualTo(length + 1e-9).And.GreaterThan(length - 0.07));
                }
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

        [Test]
        public void Rooms_AreValid()
        {
            var footprint = new RoomFootprint();
            var kinds = new Dictionary<string, int>();
            var states = new int[4];
            foreach ((int cx, int cz, PrismRoom room) in AllRooms(Seed))
            {
                Assert.That(room.Height % 4, Is.Zero);
                Assert.That(room.HeightMeters, Is.InRange(2.5, 40.0));
                Assert.That(room.FloorY % 4, Is.Zero);
                Assert.That(room.FloorYMeters, Is.InRange(-200.0, 3.5));
                if (room.Shape == RoomShape.Round) Assert.That(room.SideCount, Is.InRange(12, 32));
                string kind = room.Shape + (room.HasFloor ? "" : " zeminsiz") + (room.HasCeiling ? "" : " tavansız");
                kinds.TryGetValue(kind, out int seen);
                kinds[kind] = seen + 1;

                footprint.Compute(room);
                for (int i = 0; i < footprint.Count; i++)
                {
                    Vec3 a = footprint.Inner[i], b = footprint.Inner[footprint.Next(i)], c = footprint.Inner[footprint.Next(footprint.Next(i))];
                    Assert.That((b.X - a.X) * (c.Z - b.Z) - (b.Z - a.Z) * (c.X - b.X), Is.GreaterThan(0.0), "dışbükey ve CCW olmalı");

                    Vec3 o = footprint.Outer[i];
                    Assert.That(o.X, Is.InRange(cx * 128 - 63.0, cx * 128 + 63.0), "makro hücrenin içinde, 1 m payla");
                    Assert.That(o.Z, Is.InRange(cz * 128 - 63.0, cz * 128 + 63.0));
                    Assert.That(o.X >= room.Bounds.Min.X && o.X <= room.Bounds.Max.X && o.Z >= room.Bounds.Min.Z && o.Z <= room.Bounds.Max.Z);
                }

                Assert.That(room.Bounds.Max.X - room.Bounds.Min.X, Is.LessThanOrEqualTo(PlaceholderStructureSource.MaxStructureExtentMeters));
                for (int e = 0; e < room.SideCount; e++)
                {
                    EdgeState state = room.GetEdge(e);
                    states[(int)state]++;
                    if (state != EdgeState.Door && state != EdgeState.Window) continue;

                    footprint.GetOpening(e, state == EdgeState.Door ? 1.8 : 2.0, out Vec3 left, out Vec3 right, out _, out _);
                    Assert.That(Distance(footprint.Inner[e], left), Is.GreaterThanOrEqualTo(0.5 - 1e-4));
                    Assert.That(Distance(right, footprint.Inner[footprint.Next(e)]), Is.GreaterThanOrEqualTo(0.5 - 1e-4));
                    Assert.That(room.HeightMeters, Is.GreaterThan(state == EdgeState.Door ? 2.4 : 2.3));
                }
            }

            foreach (KeyValuePair<string, int> pair in kinds) TestContext.WriteLine($"{pair.Key}: {pair.Value}");
            TestContext.WriteLine($"Kenarlar: dolu {states[0]}, kapı {states[1]}, pencere {states[2]}, açık {states[3]}");
            Assert.That(kinds.Count, Is.EqualTo(6), "bütün türler görülmeli");
            Assert.That(states, Has.All.GreaterThan(0));
            Assert.That(states[0], Is.GreaterThan(states[1] + states[2] + states[3]), "çoğu kenar dolu olmalı");
        }

        [TestCase(EdgeState.Door, 45)]
        [TestCase(EdgeState.Window, 48)]
        public void ShortEdge_BecomesSolid(EdgeState state, int minLength)
        {
            int half = (minLength + 1) / 2;
            Assert.That(PrismRoom.CreateRectangle(1, 0, 0, half, 100, 0, 0, 48).WithEdge(0, state).GetEdge(0), Is.EqualTo(state));
            Assert.That(PrismRoom.CreateRectangle(1, 0, 0, half - 1, 100, 0, 0, 48).WithEdge(0, state).GetEdge(0), Is.EqualTo(EdgeState.Solid));
        }

        [TestCase(Seed)]
        [TestCase(-7)]
        public void Rooms_NeverOverlap_AndKeepTwoMeters(int seed)
        {
            var polygons = new Dictionary<(int, int), List<Vec3[]>>();
            var footprint = new RoomFootprint();
            foreach ((int cx, int cz, PrismRoom room) in AllRooms(seed))
            {
                footprint.Compute(room);
                var corners = new Vec3[footprint.Count];
                Array.Copy(footprint.Outer, corners, corners.Length);
                if (!polygons.TryGetValue((cx, cz), out List<Vec3[]> list)) polygons[(cx, cz)] = list = new List<Vec3[]>();
                list.Add(corners);
            }

            double nearest = double.MaxValue;
            foreach (KeyValuePair<(int X, int Z), List<Vec3[]>> cell in polygons)
            {
                for (int i = 0; i < cell.Value.Count; i++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (!polygons.TryGetValue((cell.Key.X + dx, cell.Key.Z + dz), out List<Vec3[]> others)) continue;
                            for (int j = 0; j < others.Count; j++)
                            {
                                if (dx == 0 && dz == 0 && j == i) continue;
                                nearest = Math.Min(nearest, Separation(cell.Value[i], others[j]));
                            }
                        }
                    }
                }
            }

            TestContext.WriteLine($"En yakın iki oda: {nearest:F2} m");
            Assert.That(nearest, Is.GreaterThanOrEqualTo(2.0));
        }

        // Ayıran eksenlerdeki en büyük boşluk: gerçek uzaklığın alt sınırı, çakışmada negatif.
        private static double Separation(Vec3[] a, Vec3[] b)
        {
            double best = double.NegativeInfinity;
            for (int i = 0; i < 16; i++)
            {
                double angle = Math.PI * i / 16.0;
                var axis = new Vec3(Math.Cos(angle), 0.0, Math.Sin(angle));
                Project(a, axis, out double minA, out double maxA);
                Project(b, axis, out double minB, out double maxB);
                best = Math.Max(best, Math.Max(minA - maxB, minB - maxA));
            }

            return best;
        }

        private static void Project(Vec3[] points, Vec3 axis, out double min, out double max)
        {
            min = double.MaxValue;
            max = double.MinValue;
            foreach (Vec3 point in points)
            {
                double d = Vec3.Dot(point, axis);
                min = Math.Min(min, d);
                max = Math.Max(max, d);
            }
        }

        private static double Distance(Vec3 a, Vec3 b) => Math.Sqrt(Vec3.Dot(b - a, b - a));

        [Test]
        public void SpawnRoom_IsFixed_AndOnlyTheComplexIsNearby()
        {
            foreach (int seed in new[] { 0, 1, -1, Seed })
            {
                // M4b: spawn artık yalnız değil; çevresinde yalnızca test kompleksi var.
                List<PrismRoom> rooms = Query(seed, Box(-63, -500, -63, 63, 500, 63));
                Assert.That(rooms[0], Is.EqualTo(PlaceholderStructureSource.SpawnRoom));
                Assert.That(rooms, Is.SubsetOf(System.Linq.Enumerable.Select(TestComplex.Cells, c => c.Rooms[0])));
                Assert.That(rooms.Count, Is.EqualTo(5), "spawn, koridor, iki yan oda ve gözlem odası");
            }

            PrismRoom spawn = PlaceholderStructureSource.SpawnRoom;
            int doors = 0;
            for (int e = 0; e < spawn.SideCount; e++) if (spawn.GetEdge(e) == EdgeState.Door) doors++;
            Assert.That(doors, Is.EqualTo(3));
            Assert.That(spawn.HeightMeters, Is.EqualTo(4.0));
            Assert.That(spawn.HalfWidth, Is.EqualTo(160));
            Assert.That(spawn.FloorY, Is.Zero);
        }

        [Test]
        public void EmptyChunks_HaveNoGeometry_AndAreMostOfTheWorld()
        {
            var source = new PlaceholderStructureSource();
            var rooms = new List<PrismRoom>();
            var builder = new StructureGeometryBuilder();
            var geometry = new StructureGeometry();
            int total = 0, filled = 0, builtButEmpty = 0;
            for (int y = -7; y <= 1; y++)
            {
                for (int z = -CellRange; z <= CellRange; z++)
                {
                    for (int x = -CellRange; x <= CellRange; x++)
                    {
                        Aabb region = Chunk3Math.BoundsOf(WorldSettings.Default, new Chunk3Coord(x, y, z));
                        source.Query(Seed, region, rooms);
                        builder.Build(rooms, region, geometry);
                        total++;
                        if (rooms.Count == 0) Assert.That(geometry.IsEmpty);
                        if (!geometry.IsEmpty) filled++;
                        else if (rooms.Count > 0) builtButEmpty++;
                    }
                }
            }

            TestContext.WriteLine($"Chunk: {total}, dolu {filled} (%{100.0 * filled / total:F1}), boş {total - filled}, kutusu değip yüzü olmayan {builtButEmpty}");
            Assert.That(filled, Is.GreaterThan(0).And.LessThan(total / 2));
        }

        [Test]
        public void SpawnRoom_AsciiPlan()
        {
            var footprint = new RoomFootprint();
            footprint.Compute(PlaceholderStructureSource.SpawnRoom);
            var map = new StringBuilder("# duvar, + kapı, . zemin (y = 1 m)\n");
            for (double z = 11.0; z >= -11.0; z -= 1.0)
            {
                for (double x = -11.0; x <= 11.0; x += 0.5) map.Append(Symbol(footprint, x, z));
                map.Append('\n');
            }

            TestContext.WriteLine(map.ToString());
            Assert.That(map.ToString(), Does.Contain("+"));
        }

        private static char Symbol(RoomFootprint footprint, double x, double z)
        {
            if (footprint.ContainsInner(x, z)) return '.';
            for (int e = 0; e < footprint.Count; e++)
            {
                Vec3 p = new Vec3(x, 0.0, z) - footprint.Inner[e];
                double depth = Vec3.Dot(p, footprint.Normals[e]), along = Vec3.Dot(p, footprint.Along(e));
                double length = Distance(footprint.Inner[e], footprint.Inner[footprint.Next(e)]);

                // Çizim ızgarası kaba olduğu için duvar 0.3 m yerine 0.9 m kalın gösterilir.
                if (depth < 0.0 || depth > 0.9 || along < -0.2 || along > length + 0.2) continue;
                bool door = PlaceholderStructureSource.SpawnRoom.GetEdge(e) == EdgeState.Door && Math.Abs(along - length / 2) < 0.9;
                return door ? '+' : '#';
            }

            return ' ';
        }
    }
}
