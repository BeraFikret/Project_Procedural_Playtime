using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class StructureGeometryTests
    {
        private const double AreaTolerance = 1e-3;

        private static IEnumerable<TestCaseData> AnalyticRooms()
        {
            yield return Case("Dikdörtgen", PrismRoom.CreateRectangle(1, 0, 0, 80, 48, 0, 0, 48));
            yield return Case("Yaw'lı dikdörtgen", PrismRoom.CreateRectangle(1, 100, -300, 80, 48, 37, -160, 48));
            yield return Case("24-gen", PrismRoom.CreateRound(1, 0, 0, 200, 24, 0, 0, 64));
            yield return Case("Yaw'lı 13-gen", PrismRoom.CreateRound(1, 7, 9, 200, 13, 211, 4, 640));
            yield return Case("Sekizgen", PrismRoom.CreateOctagon(1, 0, 0, 160, 120, 50, 15, 0, 64));
            yield return Case("Boru", PrismRoom.CreateRound(1, 0, 0, 100, 24, 5, 0, 480, false, false));
            yield return Case("Spawn odası", SiteStructureSource.SpawnRoom);
            yield return Case("Kapı ve pencere", PrismRoom.CreateRectangle(1, 0, 0, 80, 48, 37, 0, 48)
                .WithEdge(0, EdgeState.Door).WithEdge(1, EdgeState.Window));
            yield return Case("Zeminsiz, kapılı", PrismRoom.CreateRectangle(1, 0, 0, 80, 48, 37, 0, 48, false, false)
                .WithEdge(0, EdgeState.Door).WithEdge(1, EdgeState.Window));
        }

        private static TestCaseData Case(string name, PrismRoom room) => new TestCaseData(room).SetName("Alan: " + name);

        [TestCaseSource(nameof(AnalyticRooms))]
        public void Area_MatchesFormula(PrismRoom room)
        {
            Aabb region = RoomMath.WholeRegion(room);
            StructureGeometry geometry = RoomMath.Build(room, region);
            var walls = new TriangleSoup();
            walls.Add(geometry.Walls, region.Min);
            var plates = new TriangleSoup();
            plates.Add(geometry.Plates, region.Min);

            Assert.That(walls.Area, Is.EqualTo(RoomMath.WallArea(room)).Within(AreaTolerance * 5));
            Assert.That(plates.Area, Is.EqualTo(RoomMath.PlateArea(room)).Within(AreaTolerance * 5));
        }

        [Test]
        public void WindingAndNormals_Agree_AndAreUnitLength()
        {
            for (int i = 0; i < 200; i++)
            {
                foreach (TriangleSoup.Triangle t in RoomMath.BuildWhole(RoomMath.Random(i)).Triangles)
                {
                    Assert.That(Vec3.Dot(t.Normal, t.Normal), Is.EqualTo(1.0).Within(1e-5));
                    Assert.That(Vec3.Dot(t.Winding, t.Normal), Is.EqualTo(t.Area * 2.0).Within(1e-3 * t.Area + 1e-5), $"oda {i}");
                }
            }
        }

        [Test]
        public void InnerFacesLookIn_OuterFacesLookOut()
        {
            for (int i = 0; i < 200; i++)
            {
                PrismRoom room = RoomMath.Random(i);
                var footprint = new RoomFootprint();
                footprint.Compute(room);
                Aabb region = RoomMath.WholeRegion(room);
                var walls = new TriangleSoup();
                walls.Add(RoomMath.Build(room, region).Walls, region.Min);
                for (int e = 0; e < footprint.Count; e++)
                {
                    int inner = 0, outer = 0;
                    foreach (TriangleSoup.Triangle t in walls.Triangles)
                    {
                        Vec3 n = footprint.Normals[e];
                        if (OnLine(t, footprint.Inner[e], n))
                        {
                            Assert.That(Vec3.Dot(t.Normal, n), Is.EqualTo(-1.0).Within(1e-5), "iç yüz odanın içine bakmalı");
                            inner++;
                        }
                        else if (OnLine(t, footprint.Outer[e], n))
                        {
                            Assert.That(Vec3.Dot(t.Normal, n), Is.EqualTo(1.0).Within(1e-5), "dış yüz dışarı bakmalı");
                            outer++;
                        }
                    }

                    bool open = room.GetEdge(e) == EdgeState.Open;
                    Assert.That(inner > 0, Is.EqualTo(!open), $"oda {i} kenar {e}");
                    if (!open) Assert.That(outer, Is.GreaterThan(0));
                }
            }
        }

        // Üçgen, bu noktadan geçen ve normali n olan dik düzlemin üzerinde mi?
        private static bool OnLine(in TriangleSoup.Triangle t, Vec3 point, Vec3 n) =>
            Math.Abs(t.Normal.Y) < 0.5 && Math.Abs(Vec3.Dot(t.A - point, n)) < 1e-3 &&
            Math.Abs(Vec3.Dot(t.B - point, n)) < 1e-3 && Math.Abs(Vec3.Dot(t.C - point, n)) < 1e-3;

        [Test]
        public void NoTwoFacesOverlapOnTheSamePlane()
        {
            for (int i = 0; i < 60; i++)
            {
                Assert.That(RoomMath.BuildWhole(RoomMath.Random(i)).FindCoplanarOverlap(), NUnit.Framework.Is.Null, $"oda {i}");
            }
        }

        [Test]
        public void ClosedRoom_IsWatertight_EveryEdgeHasItsOpposite()
        {
            for (int i = 0; i < 100; i++)
            {
                PrismRoom source = RoomMath.Random(i);
                PrismRoom room = source;
                for (int e = 0; e < room.SideCount; e++) room = room.WithEdge(e, EdgeState.Solid);
                if (!room.HasFloor || !room.HasCeiling) continue;

                var edges = new Dictionary<(long, long, long, long, long, long), int>();
                foreach (TriangleSoup.Triangle t in RoomMath.BuildWhole(room).Triangles)
                {
                    Count(edges, t.A, t.B);
                    Count(edges, t.B, t.C);
                    Count(edges, t.C, t.A);
                }

                foreach (KeyValuePair<(long, long, long, long, long, long), int> edge in edges)
                {
                    (long a, long b, long c, long d, long e, long f) = edge.Key;
                    Assert.That(edge.Value, Is.EqualTo(1), $"oda {i}: kenar iki kez kullanılmış");
                    Assert.That(edges.ContainsKey((d, e, f, a, b, c)), $"oda {i}: kenarın eşi yok, delik var");
                }
            }
        }

        private static void Count(Dictionary<(long, long, long, long, long, long), int> edges, Vec3 a, Vec3 b)
        {
            (long, long, long, long, long, long) key = (Key(a.X), Key(a.Y), Key(a.Z), Key(b.X), Key(b.Y), Key(b.Z));
            edges.TryGetValue(key, out int count);
            edges[key] = count + 1;
        }

        private static long Key(double value) => (long)Math.Round(value * 1000.0);

        [Test]
        public void AnyRoom_IsAClosedSolid_WithTheExpectedVolume()
        {
            for (int i = 0; i < 300; i++)
            {
                PrismRoom room = RoomMath.Random(i);
                TriangleSoup soup = RoomMath.BuildWhole(room);
                Vec3 hole = soup.AreaVector;
                Assert.That(Math.Sqrt(Vec3.Dot(hole, hole)), Is.LessThan(5e-3), $"oda {i}: yüzey kapalı değil");

                double expected = RoomMath.SolidVolume(room);
                Assert.That(soup.VolumeAround(RoomMath.WholeRegion(room).Min), Is.EqualTo(expected).Within(1e-4 * expected + 1e-2), $"oda {i}");
            }
        }

        [Test]
        public void Clipping_ConservesArea_StaysInside_AndNeverDuplicates()
        {
            double worst = 0.0;
            for (int i = 0; i < 150; i++)
            {
                PrismRoom room = RoomMath.Random(i);
                var pieces = new TriangleSoup();
                foreach (Chunk3Coord coord in RoomMath.ChunksAround(room))
                {
                    Aabb region = Chunk3Math.BoundsOf(WorldSettings.Default, coord);
                    StructureGeometry geometry = RoomMath.Build(room, region);
                    AssertInside(geometry.Walls);
                    AssertInside(geometry.Plates);
                    pieces.Add(geometry.Walls, region.Min);
                    pieces.Add(geometry.Plates, region.Min);
                }

                double whole = RoomMath.BuildWhole(room).Area;
                worst = Math.Max(worst, Math.Abs(pieces.Area - whole));
                Assert.That(pieces.Area, Is.EqualTo(whole).Within(AreaTolerance), $"oda {i}: {room}");
                if (i < 30) Assert.That(pieces.FindCoplanarOverlap(), NUnit.Framework.Is.Null, $"oda {i}: çift yüz");
            }

            TestContext.WriteLine($"En büyük alan farkı: {worst:E2} m2");
        }

        private static void AssertInside(MeshBuffer buffer)
        {
            for (int i = 0; i < buffer.VertexCount; i++)
            {
                MeshVertex v = buffer.Vertices[i];
                if (v.X < 0f || v.X > 64f || v.Y < 0f || v.Y > 32f || v.Z < 0f || v.Z > 64f)
                {
                    Assert.Fail($"Köşe chunk'ın dışında: {v.X} {v.Y} {v.Z}");
                }
            }
        }

        [TestCase(0)]
        [TestCase(90)]
        [TestCase(180)]
        [TestCase(270)]
        public void FaceOnChunkPlane_BelongsOnlyToThePositiveSide(int yaw)
        {
            // Oda (8, 8) merkezli kare: iç duvarlar x = 0 ve z = 0, zemin y = 0, tavan y = 32 düzleminde.
            PrismRoom room = PrismRoom.CreateRectangle(1, 128, 128, 128, 128, yaw, 0, 512);
            int floorOwners = 0, ceilingOwners = 0, westOwners = 0, southOwners = 0;
            foreach (Chunk3Coord coord in RoomMath.ChunksAround(room))
            {
                Aabb region = Chunk3Math.BoundsOf(WorldSettings.Default, coord);
                var soup = new TriangleSoup();
                StructureGeometry geometry = RoomMath.Build(room, region);
                soup.Add(geometry.Walls, region.Min);
                soup.Add(geometry.Plates, region.Min);
                Owner(soup, t => t.Y, 0.0, coord.Y == 0, ref floorOwners);
                Owner(soup, t => t.Y, 32.0, coord.Y == 1, ref ceilingOwners);
                Owner(soup, t => t.X, 0.0, coord.X == 0, ref westOwners);
                Owner(soup, t => t.Z, 0.0, coord.Z == 0, ref southOwners);
            }

            Assert.That(floorOwners, Is.EqualTo(1));
            Assert.That(ceilingOwners, Is.EqualTo(1));
            Assert.That(westOwners, Is.EqualTo(1));
            Assert.That(southOwners, Is.EqualTo(1));
        }

        private static void Owner(TriangleSoup soup, Func<Vec3, double> axis, double plane, bool allowed, ref int owners)
        {
            foreach (TriangleSoup.Triangle t in soup.Triangles)
            {
                if (axis(t.A) != plane || axis(t.B) != plane || axis(t.C) != plane) continue;
                Assert.That(allowed, $"{plane} düzlemindeki yüz yanlış chunk'ta");
                owners++;
                return;
            }
        }

        [Test]
        public void PlateUpIndexCount_SeparatesUpAndDownFaces()
        {
            for (int i = 0; i < 50; i++)
            {
                PrismRoom room = RoomMath.Random(i);
                StructureGeometry geometry = RoomMath.Build(room, RoomMath.WholeRegion(room));
                for (int k = 0; k < geometry.Plates.IndexCount; k++)
                {
                    float y = geometry.Plates.Vertices[geometry.Plates.Indices[k]].NormalY;
                    Assert.That(y, Is.EqualTo(k < geometry.PlateUpIndexCount ? 1f : -1f));
                }
            }
        }

        [Test]
        public void Build_DoesNotAllocate_WhenWarm()
        {
            var source = new SiteStructureSource();
            var rooms = new List<PrismRoom>(16);
            var builder = new StructureGeometryBuilder();
            var geometry = new StructureGeometry();
            void BuildAll()
            {
                for (int y = -7; y <= 1; y++)
                {
                    for (int x = -4; x <= 4; x++)
                    {
                        Aabb region = Chunk3Math.BoundsOf(WorldSettings.Default, new Chunk3Coord(x, y, 2));
                        source.Query(5, region, rooms);
                        builder.Build(rooms, region, geometry);
                    }
                }
            }

            TestDelegate action = BuildAll;
            BuildAll();
            Assert.That(action, Is.Not.AllocatingGCMemory());
        }
    }
}
