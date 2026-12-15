using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class TestComplexTests
    {
        [Test]
        public void Layout_IsFixed()
        {
            foreach (StructureCell cell in TestComplex.Cells) TestContext.WriteLine(cell.ToString());
            Assert.That(TestComplex.Cells.Count, Is.EqualTo(6));
            Assert.That(TestComplex.Spawn.Rooms[0], Is.EqualTo(PlaceholderStructureSource.SpawnRoom));

            PrismRoom corridor = TestComplex.Corridor.Rooms[0];
            Assert.That((corridor.HalfWidth / 8.0, corridor.HalfDepth / 8.0, corridor.HeightMeters), Is.EqualTo((60.0, 4.0, 3.0)));
            Assert.That(corridor.CenterZMeters, Is.EqualTo(0.0).Within(1e-4), "koridor +X ekseninde");

            PrismRoom shaft = TestComplex.ShaftCell.Rooms[0];
            Assert.That(shaft.FloorYMeters, Is.EqualTo(-120.0));
            Assert.That(shaft.FloorYMeters + shaft.HeightMeters, Is.EqualTo(3.5));
            Assert.That(shaft.HalfWidth / 8.0, Is.EqualTo(256.0));
            Assert.That(shaft.HasFloor && !shaft.HasCeiling);
        }

        [Test]
        public void LinkedPortals_AreAligned()
        {
            int links = 0;
            foreach (StructureCell a in TestComplex.Cells)
            {
                foreach (CellPortal portal in a.Portals)
                {
                    Assert.That(portal.HasLink, "kompleksteki hiçbir portal boşluğa açılmaz");
                    Assert.That(TestComplex.TryGetCell(portal.LinkedCellId, out StructureCell b));
                    CellPortal other = Partner(a, b);
                    Assert.That(other.Kind, Is.EqualTo(portal.Kind));
                    Assert.That(other.OwnsDoor, Is.Not.EqualTo(portal.OwnsDoor));
                    Assert.That((other.DoorId, other.DefaultDoorState), Is.EqualTo((portal.DoorId, portal.DefaultDoorState)));
                    links++;

                    RoomFootprint fa = a.GetFootprint(0), fb = b.GetFootprint(0);
                    AssertSame(fa.OuterMiddle(portal.Edge), fb.OuterMiddle(other.Edge));
                    Assert.That(Vec3.Dot(fa.Normals[portal.Edge], fb.Normals[other.Edge]), Is.EqualTo(-1.0).Within(1e-9));

                    // Geçidin dış yüzdeki iki ucu da buluşur: genişlik aynı, yan yüzler arasında basamak yok.
                    double width = PrismRoom.OpeningWidth(portal.Kind);
                    fa.GetOpening(portal.Edge, width, out _, out _, out Vec3 leftA, out Vec3 rightA);
                    fb.GetOpening(other.Edge, width, out _, out _, out Vec3 leftB, out Vec3 rightB);
                    AssertSame(leftA, rightB);
                    AssertSame(rightA, leftB);

                    a.Rooms[0].GetOpeningHeights(portal.Edge, out double sillA, out double lintelA);
                    b.Rooms[0].GetOpeningHeights(other.Edge, out double sillB, out double lintelB);
                    Assert.That((sillA, lintelA), Is.EqualTo((sillB, lintelB)));
                }
            }

            Assert.That(links, Is.EqualTo(10), "5 bağlantı, iki taraftan");
        }

        private static CellPortal Partner(StructureCell a, StructureCell b)
        {
            foreach (CellPortal portal in b.Portals) if (portal.LinkedCellId == a.Id) return portal;
            throw new AssertionException("Karşı portal yok.");
        }

        private static void AssertSame(Vec3 a, Vec3 b)
        {
            Assert.That(a.X, Is.EqualTo(b.X).Within(1e-3));
            Assert.That(a.Z, Is.EqualTo(b.Z).Within(1e-3));
        }

        [Test]
        public void DoorDefaults_AreAsPlanned()
        {
            Assert.That(Partner(TestComplex.Corridor, TestComplex.Spawn).DefaultDoorState, Is.EqualTo(DoorState.Closed));
            Assert.That(Partner(TestComplex.ShaftCell, TestComplex.Corridor).DefaultDoorState, Is.EqualTo(DoorState.Closed));
            Assert.That(Partner(TestComplex.NorthRoom, TestComplex.Spawn).DefaultDoorState, Is.EqualTo(DoorState.Open));
            Assert.That(Partner(TestComplex.SouthRoom, TestComplex.Spawn).DefaultDoorState, Is.EqualTo(DoorState.Closed));
            Assert.That(Partner(TestComplex.NorthRoom, TestComplex.ObservationRoom).Kind, Is.EqualTo(EdgeState.Window));
        }

        [Test]
        public void Cells_DoNotOverlap()
        {
            // Hiçbir dış köşe ve dış kenar noktası başka bir hücrenin içinde değildir.
            foreach (StructureCell a in TestComplex.Cells)
            {
                RoomFootprint footprint = a.GetFootprint(0);
                for (int e = 0; e < footprint.Count; e++)
                {
                    for (int k = 0; k < 50; k++)
                    {
                        Vec3 p = footprint.Outer[e] + (footprint.Outer[footprint.Next(e)] - footprint.Outer[e]) * ((k + 0.5) / 50.0);
                        p = p - footprint.Normals[e] * 0.001;
                        foreach (StructureCell b in TestComplex.Cells)
                        {
                            if (a != b) Assert.That(b.ContainsOuter(new Vec3(p.X, 1.0, p.Z)), Is.False, $"{a.Id} ile {b.Id} iç içe");
                        }
                    }
                }
            }
        }

        [Test]
        public void NoTwoFaces_FightForTheSamePlane()
        {
            var soup = new TriangleSoup();
            foreach (StructureCell cell in TestComplex.Cells) soup.Triangles.AddRange(RoomMath.BuildCell(cell).Triangles);
            TestContext.WriteLine($"Kompleks: {soup.Triangles.Count} üçgen");
            Assert.That(soup.FindCoplanarOverlap(true), NUnit.Framework.Is.Null);
        }

        [Test]
        public void ExclusionZone_HasNoRandomRooms()
        {
            var fixedIds = new HashSet<ulong>();
            foreach (StructureCell cell in TestComplex.Cells) fixedIds.Add(cell.Id);

            int removed = 0;
            var cells = new List<StructureCell>();
            for (int seed = -20; seed < 20; seed++)
            {
                new PlaceholderStructureSource().Query(seed, TestComplex.ExclusionZone, cells);
                Assert.That(cells, Is.EqualTo(TestComplex.Cells));
                for (int z = -2; z <= 2; z++)
                {
                    for (int x = -1; x <= 3; x++)
                    {
                        for (int slot = 0; slot < PlaceholderStructureSource.GetRoomCount(seed, x, z); slot++)
                        {
                            PrismRoom room = PlaceholderStructureSource.GetRoom(seed, x, z, slot);
                            Assert.That(fixedIds.Contains(room.Id), Is.False);
                            if (TestComplex.Excludes(room)) removed++;
                        }
                    }
                }
            }

            TestContext.WriteLine($"40 seed'de silinen rastgele oda: {removed}");
            Assert.That(removed, Is.GreaterThan(0), "kural gerçekten denenmiş olmalı");
        }

        [Test]
        public void CellQuery_MatchesRoomQuery()
        {
            var source = new PlaceholderStructureSource();
            var cells = new List<StructureCell>();
            var rooms = new List<PrismRoom>();
            var bounds = new Aabb(new Vec3(-500, -300, -500), new Vec3(500, 100, 500));
            source.Query(12345, bounds, cells);
            source.Query(12345, bounds, rooms);
            Assert.That(cells.ConvertAll(c => c.Rooms[0]), Is.EqualTo(rooms));
            var again = new List<StructureCell>();
            source.Query(12345, bounds, again);
            Assert.That(again, Is.EqualTo(cells));
        }
    }
}
