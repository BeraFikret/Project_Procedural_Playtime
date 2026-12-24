using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class ShaftTests
    {
        // M4b'nin tek kapılı, 120 m'lik kök şaftı (ShaftSpec'in varsayılanları): RampPlanner'ın tek kapılı özel
        // durumu. Bugünkü kök şaft daha derindir (WorldSettings.RootShaftDepthMeters); rampanın kuralları aynıdır.
        private static readonly Shaft M4bShaft = new Shaft(
            new ShaftSpec(TestComplex.RootShaftId, startEdge: TestComplex.RootShaftDoorEdge),
            TestComplex.RootShaftCenter.X, TestComplex.RootShaftCenter.Z, 0);

        private static IEnumerable<TestCaseData> Shafts()
        {
            yield return Case("M4b kök şaftı", M4bShaft);
            yield return Case("Saat yönü", new Shaft(new ShaftSpec(1, turnsCounterClockwise: false, startEdge: 3), 100.0, -50.0, 1, 2));
            yield return Case("300 m", new Shaft(new ShaftSpec(1, floorY: -4744, topY: 56), 0.0, 0.0));
            yield return Case("Dar, 60 m", new Shaft(new ShaftSpec(1, radius: 800, sides: 32, floorY: -904, topY: 56, levelRise: 160, rampWidth: 48, startEdge: 0), 7.3, 9.1, 0, 3));
            yield return Case("12 kenar", new Shaft(new ShaftSpec(1, radius: 480, sides: 12, floorY: -1000, topY: 40, levelRise: 200, startEdge: 11), 0.0, 0.0));
        }

        private static TestCaseData Case(string name, Shaft shaft) => new TestCaseData(shaft).SetName("{m}: " + name);

        [Test]
        public void DefaultShaft_Numbers()
        {
            Shaft shaft = M4bShaft;
            double edge = RoomMath.EdgeLength(shaft.Room, 0);
            double inner = InnerLength(shaft, 4.0);
            Assert.That(edge, Is.EqualTo(2.0 * 128.0 * Math.Sin(Math.PI / 64.0)).Within(0.001));
            Assert.That(shaft.Spec.SlopedEdgesFor(224), Is.EqualTo(4));

            int landings = 0;
            foreach (RampSegment s in shaft.Segments) if (s.IsLanding) landings++;
            double walk = (edge + inner) / 2.0 + 4.0 * Math.Sqrt(Math.Pow((edge + inner) / 2.0, 2) + 3.5 * 3.5);
            TestContext.WriteLine($"Kenar {edge:F3} m (rampanın iç kenarı {inner:F3} m), {shaft.Segments.Count} dilim, {landings} platform");
            TestContext.WriteLine($"Kat başına yürüyüş (rampa ortasından) {walk:F1} m, en dik eğim {Steepest(shaft, 1):F2} derece, son kat {Steepest(shaft, shaft.Segments.Count - 1):F2}");
            Assert.That(landings, Is.EqualTo(9));
            Assert.That(shaft.Segments.Count, Is.EqualTo(9 + 8 * 4 + 2));
        }

        [TestCaseSource(nameof(Shafts))]
        public void Slope_IsAtMostTwentyDegrees(Shaft shaft)
        {
            for (int i = 0; i < shaft.Segments.Count; i++)
            {
                foreach (ConvexFace face in shaft.Solids[i].Faces)
                {
                    if (face.Normal.Y <= 0.5) continue;
                    double angle = Math.Acos(Math.Min(1.0, face.Normal.Y)) * 180.0 / Math.PI;
                    if (shaft.Segments[i].IsLanding) Assert.That(angle, Is.EqualTo(0.0).Within(1e-6));
                    else Assert.That(angle, Is.InRange(1.0, 20.0), $"dilim {i}");
                }
            }
        }

        private static double Steepest(Shaft shaft, int index)
        {
            double steepest = 0.0;
            foreach (ConvexFace face in shaft.Solids[index].Faces)
            {
                if (face.Normal.Y > 0.5) steepest = Math.Max(steepest, Math.Acos(Math.Min(1.0, face.Normal.Y)) * 180.0 / Math.PI);
            }

            return steepest;
        }

        [TestCaseSource(nameof(Shafts))]
        public void Landings_AreFlat_AndOnTheirLevel(Shaft shaft)
        {
            int level = 0;
            for (int i = 0; i < shaft.Segments.Count; i++)
            {
                RampSegment s = shaft.Segments[i];
                if (i > 0) Assert.That(s.StartY, Is.EqualTo(shaft.Segments[i - 1].EndY), "rampa kesintisiz iner");
                if (!s.IsLanding) continue;

                double expected = (shaft.Spec.TopLandingY - level * shaft.Spec.LevelRise) / 16.0;
                Assert.That((s.StartY, s.EndY), Is.EqualTo((expected, expected)));
                Assert.That(shaft.LandingOf(level).Edge, Is.EqualTo(s.Edge));
                level++;
            }

            Assert.That(shaft.Segments[shaft.Segments.Count - 1].EndY, Is.EqualTo(shaft.Room.FloorYMeters), "rampa zeminde biter");
        }

        [TestCaseSource(nameof(Shafts))]
        public void Slabs_FollowTheWall_AndShareTheirEndsExactly(Shaft shaft)
        {
            var footprint = new RoomFootprint();
            footprint.Compute(shaft.Room);
            double width = shaft.Spec.RampWidth / 16.0;
            int count = shaft.Segments.Count;
            for (int i = 0; i < count; i++)
            {
                RampSegment s = shaft.Segments[i];
                int edge = s.Edge;
                int onWall = 0, onInside = 0;
                foreach (Vec3 p in Points(shaft.Solids[i]))
                {
                    double depth = -Vec3.Dot(new Vec3(p.X, 0, p.Z) - footprint.Inner[edge], footprint.Normals[edge]);
                    if (Math.Abs(depth) < 1e-4) onWall++;
                    else if (Math.Abs(depth - width) < 1e-4) onInside++;
                    else Assert.Fail($"dilim {i}: köşe duvardan {depth} m uzakta");
                }

                Assert.That((onWall, onInside), Is.EqualTo((4, 4)), "genişlik sabit, dış kenar duvarın iç yüzünde");
                if (i + 1 == count) continue;

                Assert.That(Shared(shaft.Solids[i], shaft.Solids[i + 1]), Is.EqualTo(4), $"dilim {i}-{i + 1}: kesit ortak değil");
                Assert.That(Shared(shaft.Solids[count + i], shaft.Solids[count + i + 1]), Is.EqualTo(4), "korkuluk kesintisiz");
            }
        }

        private static List<Vec3> Points(ConvexSolid solid)
        {
            var points = new List<Vec3>();
            foreach (ConvexFace face in solid.Faces)
            {
                for (int i = 0; i < face.Count; i++)
                {
                    Vec3 p = face.Corner(i);
                    if (!points.Exists(q => Near(p, q))) points.Add(p);
                }
            }

            return points;
        }

        private static int Shared(ConvexSolid a, ConvexSolid b)
        {
            List<Vec3> others = Points(b);
            return Points(a).FindAll(p => others.Exists(q => Near(p, q))).Count;
        }

        private static bool Near(Vec3 a, Vec3 b) =>
            Math.Abs(a.X - b.X) < 1e-4 && Math.Abs(a.Y - b.Y) < 1e-4 && Math.Abs(a.Z - b.Z) < 1e-4;

        [TestCaseSource(nameof(Shafts))]
        public void Rail_HasTheRequestedSize_OnTheOpenSide(Shaft shaft)
        {
            var footprint = new RoomFootprint();
            footprint.Compute(shaft.Room);
            double width = shaft.Spec.RampWidth / 16.0;
            int count = shaft.Segments.Count;
            for (int i = 0; i < count; i++)
            {
                RampSegment s = shaft.Segments[i];
                ConvexSolid rail = shaft.Solids[count + i];
                Assert.That(rail.IsWalkable, Is.False);
                var heights = new List<double>();
                foreach (Vec3 p in Points(rail))
                {
                    double depth = -Vec3.Dot(new Vec3(p.X, 0, p.Z) - footprint.Inner[s.Edge], footprint.Normals[s.Edge]);
                    Assert.That(Math.Abs(depth - width) < 1e-4 || Math.Abs(depth - (width - 0.15)) < 1e-4, $"{depth}");
                    heights.Add(p.Y);
                }

                heights.Sort();
                Assert.That(heights[0], Is.EqualTo(s.EndY).Within(1e-9));
                Assert.That(heights[7], Is.EqualTo(s.StartY + 1.1).Within(1e-9));
            }

            Assert.That(shaft.Solids.Count, Is.EqualTo(2 * count + 1), "en üst platformun başı da kapalı");
        }

        [TestCaseSource(nameof(Shafts))]
        public void Doors_AreOnLandings_WithTheSillOnThePlatform(Shaft shaft)
        {
            int doors = 0;
            for (int e = 0; e < shaft.Room.SideCount; e++)
            {
                if (shaft.Room.GetEdge(e) == EdgeState.Solid) continue;

                doors++;
                shaft.Room.GetOpeningHeights(e, out double sill, out double lintel);
                Assert.That(lintel - sill, Is.EqualTo(2.4).Within(1e-9));
                bool found = false;
                foreach (RampSegment s in shaft.Segments) found |= s.IsLanding && s.Edge == e && s.StartY == sill;
                Assert.That(found, $"kenar {e}: kapının önünde platform yok");

                var footprint = new RoomFootprint();
                footprint.Compute(shaft.Room);
                footprint.GetOpening(e, 1.8, out Vec3 left, out Vec3 right, out _, out _);
                Vec3 middle = (left + right) * 0.5, expected = (footprint.Inner[e] + footprint.Inner[footprint.Next(e)]) * 0.5;
                Assert.That(middle.X, Is.EqualTo(expected.X).Within(1e-4));
                Assert.That(middle.Z, Is.EqualTo(expected.Z).Within(1e-4));
            }

            if (shaft == M4bShaft) Assert.That(doors, Is.EqualTo(1), "bağlantısı olmayan platformların duvarı dolu");
        }

        [TestCaseSource(nameof(Shafts))]
        public void Solids_AreConvex_WithNormalsOut(Shaft shaft)
        {
            foreach (ConvexSolid solid in shaft.Solids)
            {
                List<Vec3> points = Points(solid);
                Assert.That(points.Count, Is.EqualTo(8));
                foreach (ConvexFace face in solid.Faces)
                {
                    Assert.That(Vec3.Dot(face.Normal, face.Normal), Is.EqualTo(1.0).Within(1e-9));
                    foreach (Vec3 p in points)
                    {
                        Assert.That(Vec3.Dot(face.Normal, p - face.Corner(0)), Is.LessThan(1e-6), "bütün köşeler yüzün arkasında");
                    }
                }
            }

            foreach (TriangleSoup.Triangle t in RoomMath.BuildCell(shaft.ToCell()).Triangles)
            {
                Assert.That(Vec3.Dot(t.Winding, t.Normal), Is.EqualTo(t.Area * 2.0).Within(1e-3 * t.Area + 1e-5));
            }
        }

        [TestCaseSource(nameof(Shafts))]
        public void Area_MatchesFormula_AndSurvivesClipping(Shaft shaft)
        {
            StructureCell cell = shaft.ToCell();
            double whole = RoomMath.BuildCell(cell).Area;
            double expected = RoomMath.WallArea(shaft.Room) + RoomMath.PlateArea(shaft.Room) + SolidsArea(shaft);
            Assert.That(whole, Is.EqualTo(expected).Within(1e-6 * expected));

            double pieces = 0.0;
            foreach (Chunk3Coord coord in RoomMath.ChunksAround(cell.Bounds))
            {
                pieces += RoomMath.BuildCell(cell, Chunk3Math.BoundsOf(WorldSettings.Default, coord)).Area;
            }

            Assert.That(pieces, Is.EqualTo(whole).Within(1e-6 * whole));
        }

        [TestCaseSource(nameof(Shafts))]
        public void RampAndRail_AreClosedSurfaces(Shaft shaft)
        {
            int count = shaft.Segments.Count;
            for (int kind = 0; kind < 2; kind++)
            {
                // Yönlü alanların toplamı kapalı yüzeyde sıfırdır.
                Vec3 sum = default;
                for (int i = 0; i < count; i++)
                {
                    foreach (ConvexFace f in shaft.Solids[kind * count + i].Faces) sum += f.Normal * FaceArea(f);
                }

                Assert.That(Math.Sqrt(Vec3.Dot(sum, sum)), Is.LessThan(1e-6));
            }
        }

        private static double FaceArea(ConvexFace f)
        {
            Vec3 cross = Vec3.Cross(f.Corner(1) - f.Corner(0), f.Corner(2) - f.Corner(0));
            if (f.Count == 4) cross += Vec3.Cross(f.Corner(2) - f.Corner(0), f.Corner(3) - f.Corner(0));
            return Math.Sqrt(Vec3.Dot(cross, cross)) / 2.0;
        }

        private static double InnerLength(Shaft shaft, double inset) =>
            RoomMath.EdgeLength(shaft.Room, 0) - 2.0 * inset * Math.Tan(Math.PI / shaft.Room.SideCount);

        private static double SolidsArea(Shaft shaft)
        {
            double width = shaft.Spec.RampWidth / 16.0, cos = Math.Cos(Math.PI / shaft.Room.SideCount), sum = 0.0;
            foreach (RampSegment s in shaft.Segments)
            {
                double drop = s.StartY - s.EndY;
                sum += StripArea(shaft, 0.0, width, 0.4, drop) + StripArea(shaft, width - 0.15, width, 1.1, drop);
            }

            // Uçlardaki kesit yüzleri ve uç korkuluğu.
            sum += 2.0 * width / cos * 0.4 + 2.0 * 0.15 / cos * 1.1;
            return sum + 2.0 * (width - 0.15) * 0.15 + 2.0 * 0.15 * 1.1 + 2.0 * (width - 0.15) / cos * 1.1;
        }

        // Yamuk şeridin üstü + altı + iki uzun yanı. Eğimli yüz iki üçgendir.
        private static double StripArea(Shaft shaft, double from, double to, double height, double drop)
        {
            double cos = Math.Cos(Math.PI / shaft.Room.SideCount);
            double a = InnerLength(shaft, from), b = InnerLength(shaft, to);
            double cap = (to - from) / cos / 2.0 * (Math.Sqrt(a * a * cos * cos + drop * drop) + Math.Sqrt(b * b * cos * cos + drop * drop));
            return 2.0 * cap + (a + b) * height;
        }

        [Test]
        public void InvalidParameters_Throw()
        {
            Assert.That(() => new ShaftSpec(1, sides: 65), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new ShaftSpec(1, rampWidth: 2000), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new ShaftSpec(1, topLandingY: 100), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => new Shaft(new ShaftSpec(1), 0, 0, 9), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => PrismRoom.CreateRound(1, 0, 0, 2048, 64, 0, 0, 64), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }
    }
}
