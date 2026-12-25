using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class SiteGeneratorTests
    {
        private const int Range = 6;
        private static readonly WorldSettings Settings = WorldSettings.Default;

        private static IEnumerable<int> Seeds() => SiteTestKit.Seeds;

        [TestCaseSource(nameof(Seeds))]
        public void Trunks_JoinTwoShaftsAlongTheAxis_WithAlignedDoors(int seed)
        {
            var source = new SiteStructureSource();
            double shortest = double.MaxValue, longest = 0.0;
            int trunks = 0, segments = 0, halls = 0, middles = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                Site site = source.GetSite(seed, coord);
                var seen = new HashSet<ulong>();
                foreach (SiteLink link in site.Links)
                {
                    if (!link.IsOwned) continue;

                    trunks++;
                    bool eastLink = link.Direction == SiteDirection.East;
                    SiteTrunks.GetJoints(seed, Settings, coord, eastLink, out int firstJoint, out int lastJoint);
                    int count = SiteTrunks.SegmentCount(firstJoint, lastJoint);
                    Assert.That(count, Is.GreaterThanOrEqualTo(2), "640 m'lik sitede her trunk parçalı");
                    double total = 0.0;
                    for (int j = 0; j < count; j++)
                    {
                        Assert.That(site.TryGetCell(SiteTrunks.SegmentId(seed, coord, eastLink, j), out StructureCell segment), $"{coord} parça {j}");
                        Assert.That(seen.Add(segment.Id), "parça kimlikleri tek");
                        segments++;
                        if (j > 0 && j < count - 1) middles++;
                        total += AssertSegment(source, seed, coord, site, link, segment, j, count, ref halls);
                    }

                    Assert.That(site.Trunks.Count(t => seen.Contains(t.Id)), Is.EqualTo(seen.Count));
                    shortest = Math.Min(shortest, total);
                    longest = Math.Max(longest, total);
                }
            }

            TestContext.WriteLine($"seed {seed}: {trunks} trunk, {segments} parça, {halls} kavşak holü ({middles} ara parça), " +
                $"iç uzunluk {shortest:F1}-{longest:F1} m");
            Assert.That(trunks, Is.GreaterThan((2 * Range + 1) * (2 * Range + 1)));
            Assert.That(shortest, Is.GreaterThan(380.0));
            // En küçük şaft 32 m (orta Ø32): iki şaftın arası en çok site boyu - 2 × 16 m.
            Assert.That(longest, Is.LessThan(WorldSettings.Default.SiteCellSizeMeters - 32.0));
            Assert.That(halls, Is.InRange(middles * SiteTrunks.HallPercent / 200, middles * SiteTrunks.HallPercent * 2 / 100), "hol oranı");
        }

        // Bir trunk parçası: eksen, ölçü, yükseklik, uçları (şaft ya da komşu parça) ve yan kapıdaki hol. İç uzunluk döner
        // (parça birleşimlerindeki iki duvar dahil).
        private static double AssertSegment(
            SiteStructureSource source, int seed, SiteCoord coord, Site site, SiteLink link, StructureCell trunk, int j, int count,
            ref int halls)
        {
            {
                {
                    PrismRoom room = trunk.Rooms[0];
                    Assert.That(trunk.Kind, Is.EqualTo(CellKind.Trunk));
                    Assert.That(room.YawDegrees == 0 || room.YawDegrees == 90, "doğu ya da kuzey ekseninde");
                    bool east = room.YawDegrees == 0;
                    SiteCoord other = coord.Step(east ? SiteDirection.East : SiteDirection.North);
                    Site otherSite = source.GetSite(seed, other);

                    // Eksen iki şaftın merkezini birleştirir.
                    if (east) Assert.That(room.CenterZMeters, Is.EqualTo(SiteMath.CenterZ(Settings, coord)).Within(1e-4));
                    else Assert.That(room.CenterXMeters, Is.EqualTo(SiteMath.CenterX(Settings, coord)).Within(1e-4));
                    Assert.That((room.HalfDepth, room.Height), Is.EqualTo((32, 48)), "4 m x 3 m");

                    // Yükseklik: 3.5 m adımlı, iki şaftın kapı aralığında, sınıf kuralına uyar.
                    Assert.That(room.FloorY % 56, Is.Zero);
                    int k = -room.FloorY / 56;
                    Assert.That(k % 8, Is.EqualTo(SiteTrunks.ClassOf(coord, east)));
                    foreach (Site end in new[] { site, otherSite })
                    {
                        Assert.That(room.FloorY, Is.InRange(end.Shape.MinPortalY, end.Shape.MaxPortalY), "iki şaftın derinliği içinde");
                    }

                    Assert.That(room.FloorY, Is.EqualTo(link.Y));
                    Assert.That(trunk.Portals.Count, Is.InRange(2, 3));
                    for (int p = 0; p < trunk.Portals.Count; p++)
                    {
                        CellPortal portal = trunk.Portals[p];
                        CellPortal partner = SiteTestKit.Partner(source, seed, trunk, p, out StructureCell linked);
                        SiteTestKit.AssertAligned(trunk, portal, linked, partner);
                        if (portal.Edge == 3 || portal.Edge == 1)
                        {
                            bool end = portal.Edge == 3 ? j == 0 : j == count - 1;
                            Assert.That(portal.Kind, Is.EqualTo(end ? EdgeState.Door : EdgeState.Open));
                            if (end) Assert.That(linked, Is.SameAs(portal.Edge == 3 ? site.ShaftCell : otherSite.ShaftCell), "batı ucu sahibin şaftı");
                            else Assert.That(linked.Kind, Is.EqualTo(CellKind.Trunk));
                            continue;
                        }

                        // Yan kapı: yalnızca ara parçada, tek kapılı kavşak holüne.
                        halls++;
                        Assert.That(j > 0 && j < count - 1, "hol yalnızca ara parçada");
                        Assert.That(portal.Kind, Is.EqualTo(EdgeState.Door));
                        Assert.That(linked.Kind, Is.EqualTo(CellKind.TrunkHall));
                        Assert.That(linked.Portals.Count, Is.EqualTo(1));
                        Assert.That(site.TryGetCell(linked.Id, out _), "hol trunk'ın sahibinde");
                        Assert.That(linked.Rooms[0].FloorY, Is.EqualTo(room.FloorY));
                    }

                    // Ara parçalar tam 64 m (dış yüzden dış yüze); uçlar en az 16 m.
                    double outer = 2.0 * (room.HalfWidthMeters + PrismRoom.WallThicknessMeters);
                    if (j > 0 && j < count - 1) Assert.That(outer, Is.EqualTo(64.0).Within(1e-6));
                    else Assert.That(outer, Is.GreaterThanOrEqualTo(16.0));
                    return 2.0 * room.HalfWidthMeters + (j > 0 ? 2.0 * PrismRoom.WallThicknessMeters : 0.0);
                }
            }
        }

        [Test]
        public void RootTrunks_AreAtLeastSevenMetersBelowTheSpawnDoor_AndWestAtLeastFourteen()
        {
            int west = 0;
            for (int seed = -60; seed <= 60; seed++)
            {
                Site root = SiteGenerator.Generate(seed, Settings, SiteCoord.Root);
                Assert.That(root.Links.Count, Is.EqualTo(4), "kökün dört komşusu da çocuğudur");
                foreach (SiteLink link in root.Links)
                {
                    Assert.That(link.IsTree);
                    Assert.That(link.Y, Is.LessThanOrEqualTo(-7 * 16), $"seed {seed} {link.Direction}");
                    if (link.Direction != SiteDirection.West) continue;

                    west++;
                    Assert.That(link.Y, Is.LessThanOrEqualTo(-14 * 16), $"seed {seed}: batı trunk'ı spawn kompleksinin altından geçer");
                }

                // Kök şaft sabit bölümlerdir: spawn kapısı en üstte, batı trunk'ı daha aşağıdaki bir bölümde; ikisi de
                // 32. kenarda.
                Assert.That(root.Shaft.Rooms.Count, Is.EqualTo(root.Shaft.Spec.SectionCount));
                Assert.That(root.ShaftCell.IndexOfSlot(32), Is.GreaterThanOrEqualTo(0));
                int westY = root.Links[2].Y;
                Assert.That(root.Links[2].Direction, Is.EqualTo(SiteDirection.West));
                Assert.That(root.Shape.SectionOf(westY), Is.GreaterThanOrEqualTo(1));
                Assert.That(root.ShaftCell.IndexOfSlot(64 * root.Shape.SectionOf(westY) + 32), Is.GreaterThanOrEqualTo(0));
            }

            Assert.That(west, Is.EqualTo(121));
        }

        [Test]
        public void RootSite_KeepsTheSpawnComplex_InsideItsReservedBox()
        {
            Site root = SiteGenerator.Generate(SiteTestKit.Seed, Settings, SiteCoord.Root);
            for (int i = 0; i < TestComplex.FixedCells.Count; i++) Assert.That(root.Cells[i], Is.SameAs(TestComplex.FixedCells[i]));
            Assert.That(root.ShaftCell.Id, Is.EqualTo(TestComplex.RootShaftId));
            Assert.That(root.ShaftCell.Rooms[0].CenterXMeters, Is.EqualTo(TestComplex.RootShaftCenter.X).Within(1e-9));

            // Kolların çarpıştığı kutu sabit kompleksi gerçekten içerir.
            foreach (StructureCell cell in TestComplex.FixedCells)
            {
                Aabb b = cell.Bounds;
                double minX = (b.Min.X - TestComplex.RootShaftCenter.X) * 16, maxX = (b.Max.X - TestComplex.RootShaftCenter.X) * 16;
                Assert.That(minX, Is.GreaterThanOrEqualTo(SiteGenerator.SpawnBoxCenterX - SiteGenerator.SpawnBoxHalfAlong));
                Assert.That(maxX, Is.LessThanOrEqualTo(SiteGenerator.SpawnBoxCenterX + SiteGenerator.SpawnBoxHalfAlong));
                Assert.That(Math.Max(Math.Abs(b.Min.Z), Math.Abs(b.Max.Z)) * 16, Is.LessThanOrEqualTo(SiteGenerator.SpawnBoxHalfAcross));
                Assert.That(b.Min.Y * 16, Is.GreaterThanOrEqualTo(SiteGenerator.SpawnBoxBottom));
                Assert.That(b.Max.Y * 16, Is.LessThanOrEqualTo(SiteGenerator.SpawnBoxTop));
            }
        }

        [TestCaseSource(nameof(Seeds))]
        public void Chambers_DoNotCollide_StayInTheirSite_AndSitOnTheirPlatform(int seed)
        {
            var source = new SiteStructureSource();
            var near = new List<StructureCell>();
            int chains = 0, deep = 0, checkedPairs = 0;
            double closest = double.MaxValue;
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                Site site = source.GetSite(seed, coord);
                double cx = SiteMath.CenterX(Settings, coord), cz = SiteMath.CenterZ(Settings, coord);
                double half = Settings.SiteCellSizeMeters / 2.0;
                double bottom = -Settings.MaxWorldDepthMeters - 10.0;
                source.Query(seed, new Aabb(new Vec3(cx - half, bottom, cz - half), new Vec3(cx + half, 100, cz + half)), near);

                // Bir bölümde bir kenarda tek kapı: trunk, spawn ve kol kapılarının numaraları farklıdır.
                var slots = new HashSet<int>(site.Shaft.PortalSlots);
                Assert.That(slots.Count, Is.EqualTo(site.Shaft.PortalSlots.Count), $"{coord}: aynı bölümde aynı kenarda iki kapı");

                foreach (ChamberChain chain in site.Chambers)
                {
                    chains++;
                    Assert.That(chain.Depth, Is.InRange(1, 2));
                    if (chain.Depth == 2) deep++;

                    // Platform y = koridor ve oda zemini; rampada o kenarda tam o yükseklikte platform var.
                    int edge = site.Shaft.Spec.PathEdgeOfRoomEdge(site.Shape.DoorEdge(chain.Direction8));
                    Assert.That(chain.Corridor.FloorY, Is.EqualTo(chain.FloorY));
                    Assert.That(chain.Room.FloorY, Is.EqualTo(chain.FloorY));
                    if (chain.HasSecond) Assert.That((chain.SecondCorridor.FloorY, chain.SecondRoom.FloorY), Is.EqualTo((chain.FloorY, chain.FloorY)));
                    bool landing = false;
                    foreach (RampSegment s in site.Shaft.Segments) landing |= s.IsLanding && s.Edge == edge && s.StartY == chain.FloorY / 16.0;
                    Assert.That(landing, $"{coord}: kolun platformu yok");
                }

                foreach (StructureCell a in site.Cells)
                {
                    if (a.Kind != CellKind.Room && a.Kind != CellKind.Corridor && a.Kind != CellKind.TrunkHall) continue;
                    if (coord.IsRoot && IsFixed(a)) continue;

                    // Kavşak holü trunk'ın sahibindedir ama komşu sitenin yarısında olabilir.
                    foreach (Vec3 corner in a.Kind == CellKind.TrunkHall ? new Vec3[0] : SiteTestKit.OuterPolygon(a))
                    {
                        Assert.That(Math.Abs(corner.X - cx), Is.LessThanOrEqualTo(half - 1.9), $"{a}: site hücresinin içinde");
                        Assert.That(Math.Abs(corner.Z - cz), Is.LessThanOrEqualTo(half - 1.9));
                    }

                    foreach (StructureCell b in near)
                    {
                        if (b == a || SiteTestKit.AreLinked(a, b)) continue;
                        if (a.Bounds.Max.Y + 0.5 <= b.Bounds.Min.Y || b.Bounds.Max.Y + 0.5 <= a.Bounds.Min.Y) continue;

                        checkedPairs++;
                        double gap = SiteTestKit.Separation(SiteTestKit.OuterPolygon(a), SiteTestKit.OuterPolygon(b));
                        closest = Math.Min(closest, gap);
                        Assert.That(gap, Is.GreaterThanOrEqualTo(0.8), $"seed {seed} {coord}: {a} ile {b} çakışıyor");
                    }
                }
            }

            TestContext.WriteLine($"seed {seed}: {chains} kol ({deep} tanesi iki odalı), aynı yükseklikte {checkedPairs} çift, en yakın {closest:F2} m");
            Assert.That(chains, Is.GreaterThan((2 * Range + 1) * (2 * Range + 1)), "site başına ortalama birden çok kol");
            Assert.That(deep, Is.GreaterThan(0));
        }

        private static bool IsFixed(StructureCell cell)
        {
            foreach (StructureCell f in TestComplex.FixedCells) if (f == cell) return true;
            return false;
        }

        [TestCaseSource(nameof(Seeds))]
        public void EveryLink_IsAligned_AndSymmetric(int seed)
        {
            var source = new SiteStructureSource();
            int links = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(3))
            {
                foreach (StructureCell a in source.GetSite(seed, coord).Cells)
                {
                    for (int p = 0; p < a.Portals.Count; p++)
                    {
                        CellPortal portal = a.Portals[p];
                        if (IsFixed(a) && !portal.HasLink) continue;

                        Assert.That(portal.HasLink, $"{a}: portal {portal.Slot} boşluğa açılıyor");
                        CellPortal partner = SiteTestKit.Partner(source, seed, a, p, out StructureCell b);
                        SiteTestKit.AssertAligned(a, portal, b, partner);
                        links++;
                    }
                }
            }

            TestContext.WriteLine($"seed {seed}: {links} portal hizalı");
        }

        [Test]
        public void NoStructure_GoesBelowTheWorldDepth_OrOutOfItsSite()
        {
            var source = new SiteStructureSource();
            double deepest = 0.0;
            foreach (int seed in SiteTestKit.Seeds)
            {
                foreach (SiteCoord coord in SiteTestKit.Square(Range))
                {
                    Site site = source.GetSite(seed, coord);
                    double cx = SiteMath.CenterX(Settings, coord), cz = SiteMath.CenterZ(Settings, coord);
                    double half = Settings.SiteCellSizeMeters / 2.0;
                    foreach (StructureCell cell in site.Cells)
                    {
                        foreach (PrismRoom room in cell.Rooms) Assert.That(room.FloorYMeters, Is.GreaterThanOrEqualTo(-(double)Settings.MaxWorldDepthMeters));
                        Assert.That(cell.Bounds.Min.Y, Is.GreaterThanOrEqualTo(-Settings.MaxWorldDepthMeters - 0.5));
                        deepest = Math.Min(deepest, cell.Bounds.Min.Y);

                        // Yalnızca trunk ve kavşak holleri komşu siteye (doğu ya da kuzey) taşar.
                        bool trunkLike = cell.Kind == CellKind.Trunk || cell.Kind == CellKind.TrunkHall;
                        double maxX = cx + half + (trunkLike && cell.Rooms[0].YawDegrees == 0 ? 2 * half : 0.0);
                        double maxZ = cz + half + (trunkLike && cell.Rooms[0].YawDegrees == 90 ? 2 * half : 0.0);
                        Assert.That(cell.Bounds.Min.X, Is.GreaterThanOrEqualTo(cx - half));
                        Assert.That(cell.Bounds.Min.Z, Is.GreaterThanOrEqualTo(cz - half));
                        Assert.That(cell.Bounds.Max.X, Is.LessThanOrEqualTo(maxX));
                        Assert.That(cell.Bounds.Max.Z, Is.LessThanOrEqualTo(maxZ));
                    }
                }
            }

            TestContext.WriteLine($"En derin yapı kutusu: {deepest:F1} m");
        }

        [Test]
        public void ChamberRooms_AreValid_AndUseEveryShape()
        {
            var source = new SiteStructureSource();
            var footprint = new RoomFootprint();
            var kinds = new Dictionary<RoomShape, int>();
            var heights = new int[3];
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                foreach (ChamberChain chain in source.GetSite(SiteTestKit.Seed, coord).Chambers)
                {
                    foreach (PrismRoom room in chain.HasSecond ? new[] { chain.Room, chain.SecondRoom } : new[] { chain.Room })
                    {
                        Assert.That(room.HeightMeters, Is.InRange(2.5, 40.0));
                        Assert.That(room.FloorYMeters + room.HeightMeters, Is.LessThanOrEqualTo(3.5 - 0.2));
                        Assert.That(room.HasFloor && room.HasCeiling);
                        if (room.Shape == RoomShape.Round) Assert.That(new[] { 12, 18, 20, 24, 30 }, Does.Contain(room.SideCount));
                        kinds.TryGetValue(room.Shape, out int seen);
                        kinds[room.Shape] = seen + 1;
                        heights[room.HeightMeters <= 3.0 ? 0 : room.HeightMeters <= 6.0 ? 1 : 2]++;

                        footprint.Compute(room);
                        for (int i = 0; i < footprint.Count; i++)
                        {
                            Vec3 a = footprint.Inner[i], b = footprint.Inner[footprint.Next(i)], c = footprint.Inner[footprint.Next(footprint.Next(i))];
                            Assert.That((b.X - a.X) * (c.Z - b.Z) - (b.Z - a.Z) * (c.X - b.X), Is.GreaterThan(0.0), "dışbükey ve CCW");
                        }

                        for (int e = 0; e < room.SideCount; e++)
                        {
                            if (room.GetEdge(e) != EdgeState.Door) continue;

                            footprint.GetOpening(e, 1.8, out Vec3 left, out Vec3 right, out _, out _);
                            Assert.That(Length(left - footprint.Inner[e]), Is.GreaterThanOrEqualTo(0.5 - 1e-4));
                            Assert.That(Length(footprint.Inner[footprint.Next(e)] - right), Is.GreaterThanOrEqualTo(0.5 - 1e-4));
                        }
                    }
                }
            }

            foreach (KeyValuePair<RoomShape, int> pair in kinds) TestContext.WriteLine($"{pair.Key}: {pair.Value}");
            TestContext.WriteLine($"Yükseklik: alçak {heights[0]}, normal {heights[1]}, yüksek salon {heights[2]}");
            Assert.That(kinds.Count, Is.EqualTo(3), "üç biçim de görülmeli");
            Assert.That(heights, Has.All.GreaterThan(0));
        }

        private static double Length(Vec3 v) => Math.Sqrt(Vec3.Dot(v, v));

        [Test]
        public void Generation_IsAPureFunction()
        {
            foreach (SiteCoord coord in SiteTestKit.Square(2))
            {
                Site a = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                Site b = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                Assert.That(b.Cells.Count, Is.EqualTo(a.Cells.Count));
                for (int i = 0; i < a.Cells.Count; i++)
                {
                    Assert.That(b.Cells[i].Id, Is.EqualTo(a.Cells[i].Id));
                    Assert.That(b.Cells[i].Rooms, Is.EqualTo(a.Cells[i].Rooms));
                    Assert.That(b.Cells[i].Bounds, Is.EqualTo(a.Cells[i].Bounds));
                }

                Assert.That(b.Shaft.Segments, Is.EqualTo(a.Shaft.Segments));
            }
        }
    }
}
