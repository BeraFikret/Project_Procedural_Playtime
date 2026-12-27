using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Kök sitenin sabit içeriği (spawn kompleksi) ve ona bağlanan kök şaft.</summary>
    public sealed class TestComplexTests
    {
        // Sabit beş hücre ve site üreticisinin kök şaftı (seed 12345).
        private static IReadOnlyList<StructureCell> Cells
        {
            get
            {
                var cells = new List<StructureCell>(TestComplex.FixedCells);
                cells.Insert(2, SiteTestKit.RootShaftCell);
                return cells;
            }
        }

        private static bool TryGetCell(ulong id, out StructureCell cell)
        {
            foreach (StructureCell c in Cells)
            {
                if (c.Id != id) continue;

                cell = c;
                return true;
            }

            cell = null;
            return false;
        }

        [Test]
        public void Layout_IsFixed()
        {
            foreach (StructureCell cell in Cells) TestContext.WriteLine(cell.ToString());
            Assert.That(TestComplex.FixedCells.Count, Is.EqualTo(5));
            Assert.That(TestComplex.Spawn.Rooms[0], Is.EqualTo(SiteStructureSource.SpawnRoom));

            PrismRoom corridor = TestComplex.Corridor.Rooms[0];
            Assert.That((corridor.HalfWidth / 8.0, corridor.HalfDepth / 8.0, corridor.HeightMeters), Is.EqualTo((60.0, 4.0, 3.0)));
            Assert.That(corridor.CenterZMeters, Is.EqualTo(0.0).Within(1e-4), "koridor +X ekseninde");

            // Kök şaft sabit 84 m'lik bölümlerdir: üstü açık, tabanı -RootShaftDepth, çapı 256 m. Spawn kapısı
            // en üst bölümde, batı trunk'ı ikincisindedir.
            IReadOnlyList<PrismRoom> sections = SiteTestKit.RootShaftCell.Rooms;
            PrismRoom top = sections[0], bottom = sections[sections.Count - 1];
            Assert.That(bottom.FloorYMeters, Is.EqualTo(-(double)WorldSettings.Default.RootShaftDepthMeters));
            Assert.That(top.FloorYMeters, Is.EqualTo(-0.5), "ilk sınır -0.5 m");
            Assert.That(sections.Count, Is.EqualTo(SiteTestKit.RootSite.Shaft.Spec.SectionCount));
            Assert.That(top.FloorYMeters + top.HeightMeters, Is.EqualTo(3.5));
            Assert.That(top.HalfWidth / 8.0, Is.EqualTo(256.0));
            Assert.That(bottom.HasFloor && !top.HasCeiling);
            Assert.That(top.CenterXMeters, Is.EqualTo(TestComplex.RootShaftCenter.X).Within(1e-9));
        }

        [Test]
        public void SpawnRoom_IsFixed_AndOnlyTheComplexIsAroundIt()
        {
            // Spawn yüksekliğinde (y -1..10) çevrede yalnızca sabit kompleks var; batı trunk'ı y <= -14'ten geçer.
            foreach (int seed in new[] { 0, 1, -1, 12345 })
            {
                var cells = new List<StructureCell>();
                new SiteStructureSource().Query(seed, new Aabb(new Vec3(-63, -1, -63), new Vec3(63, 10, 63)), cells);
                Assert.That(cells, Is.EquivalentTo(TestComplex.FixedCells), $"seed {seed}");
                Assert.That(cells[0], Is.SameAs(TestComplex.Spawn));
            }

            PrismRoom spawn = SiteStructureSource.SpawnRoom;
            int doors = 0;
            for (int e = 0; e < spawn.SideCount; e++) if (spawn.GetEdge(e) == EdgeState.Door) doors++;
            Assert.That(doors, Is.EqualTo(3));
            Assert.That(spawn.HeightMeters, Is.EqualTo(4.0));
            Assert.That(spawn.HalfWidth, Is.EqualTo(160));
            Assert.That(spawn.FloorY, Is.Zero);
        }

        [Test]
        public void SpawnRoom_AsciiPlan()
        {
            var footprint = new RoomFootprint();
            footprint.Compute(SiteStructureSource.SpawnRoom);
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
                Vec3 next = footprint.Inner[footprint.Next(e)] - footprint.Inner[e];
                double length = System.Math.Sqrt(Vec3.Dot(next, next));

                // Çizim ızgarası kaba olduğu için duvar 0.3 m yerine 0.9 m kalın gösterilir.
                if (depth < 0.0 || depth > 0.9 || along < -0.2 || along > length + 0.2) continue;
                bool door = SiteStructureSource.SpawnRoom.GetEdge(e) == EdgeState.Door && System.Math.Abs(along - length / 2) < 0.9;
                return door ? '+' : '#';
            }

            return ' ';
        }

        [Test]
        public void LinkedPortals_AreAligned()
        {
            int links = 0;
            foreach (StructureCell a in TestComplex.FixedCells)
            {
                foreach (CellPortal portal in a.Portals)
                {
                    Assert.That(portal.HasLink, "kompleksteki hiçbir portal boşluğa açılmaz");
                    Assert.That(TryGetCell(portal.LinkedCellId, out StructureCell b));
                    CellPortal other = Partner(a, b);
                    Assert.That(other.Kind, Is.EqualTo(portal.Kind));
                    Assert.That(other.OwnsDoor, Is.Not.EqualTo(portal.OwnsDoor));
                    Assert.That((other.DoorId, other.DefaultDoorState), Is.EqualTo((portal.DoorId, portal.DefaultDoorState)));
                    links++;

                    RoomFootprint fa = a.GetFootprint(portal.RoomIndex), fb = b.GetFootprint(other.RoomIndex);
                    AssertSame(fa.OuterMiddle(portal.Edge), fb.OuterMiddle(other.Edge));
                    Assert.That(Vec3.Dot(fa.Normals[portal.Edge], fb.Normals[other.Edge]), Is.EqualTo(-1.0).Within(1e-9));

                    // Geçidin dış yüzdeki iki ucu da buluşur: genişlik aynı, yan yüzler arasında basamak yok.
                    double width = PrismRoom.OpeningWidth(portal.Kind);
                    fa.GetOpening(portal.Edge, width, out _, out _, out Vec3 leftA, out Vec3 rightA);
                    fb.GetOpening(other.Edge, width, out _, out _, out Vec3 leftB, out Vec3 rightB);
                    AssertSame(leftA, rightB);
                    AssertSame(rightA, leftB);

                    a.Rooms[portal.RoomIndex].GetOpeningHeights(portal.Edge, out double sillA, out double lintelA);
                    b.Rooms[other.RoomIndex].GetOpeningHeights(other.Edge, out double sillB, out double lintelB);
                    Assert.That((sillA, lintelA), Is.EqualTo((sillB, lintelB)));
                }
            }

            Assert.That(links, Is.EqualTo(9), "5 bağlantı; şaft tarafındaki ucu bu döngüde sayılmaz");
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
            Assert.That(Partner(SiteTestKit.RootShaftCell, TestComplex.Corridor).DefaultDoorState, Is.EqualTo(DoorState.Closed));
            Assert.That(Partner(TestComplex.NorthRoom, TestComplex.Spawn).DefaultDoorState, Is.EqualTo(DoorState.Open));
            Assert.That(Partner(TestComplex.SouthRoom, TestComplex.Spawn).DefaultDoorState, Is.EqualTo(DoorState.Closed));
            Assert.That(Partner(TestComplex.NorthRoom, TestComplex.ObservationRoom).Kind, Is.EqualTo(EdgeState.Window));
        }

        [Test]
        public void Cells_DoNotOverlap()
        {
            // Hiçbir dış köşe ve dış kenar noktası başka bir hücrenin içinde değildir.
            foreach (StructureCell a in Cells)
            {
                RoomFootprint footprint = a.GetFootprint(0);
                for (int e = 0; e < footprint.Count; e++)
                {
                    for (int k = 0; k < 50; k++)
                    {
                        Vec3 p = footprint.Outer[e] + (footprint.Outer[footprint.Next(e)] - footprint.Outer[e]) * ((k + 0.5) / 50.0);
                        p = p - footprint.Normals[e] * 0.001;
                        foreach (StructureCell b in Cells)
                        {
                            if (a != b) Assert.That(b.ContainsOuter(new Vec3(p.X, 1.0, p.Z)), Is.False, $"{a.Id} ile {b.Id} iç içe");
                        }
                    }
                }
            }
        }

        // Bütün kompleksin üçgen çiftleri taranır: yavaş makinede 180 s'yi geçebilir.
        [Test, Timeout(300000)]
        public void NoTwoFaces_FightForTheSamePlane()
        {
            var soup = new TriangleSoup();
            foreach (StructureCell cell in Cells) soup.Triangles.AddRange(RoomMath.BuildCell(cell).Triangles);
            TestContext.WriteLine($"Kompleks: {soup.Triangles.Count} üçgen");
            Assert.That(soup.FindCoplanarOverlap(true), NUnit.Framework.Is.Null);
        }

        [Test]
        public void CellQuery_MatchesRoomQuery()
        {
            var source = new SiteStructureSource();
            var cells = new List<StructureCell>();
            var rooms = new List<PrismRoom>();
            var bounds = new Aabb(new Vec3(-500, -300, -500), new Vec3(500, 100, 500));
            source.Query(12345, bounds, cells);
            source.Query(12345, bounds, rooms);
            var flat = new List<PrismRoom>();
            foreach (StructureCell cell in cells)
            {
                foreach (PrismRoom room in cell.Rooms) if (room.Bounds.TouchesRegion(bounds)) flat.Add(room);
            }

            Assert.That(rooms, Is.EqualTo(flat));
            var again = new List<StructureCell>();
            source.Query(12345, bounds, again);
            Assert.That(again, Is.EqualTo(cells));
        }
    }
}
