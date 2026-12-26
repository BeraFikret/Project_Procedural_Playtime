using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Sites.Layers;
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
            int trunks = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                Site site = source.GetSite(seed, coord);
                foreach (StructureCell trunk in site.Trunks)
                {
                    trunks++;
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

                    // İki uç şafta bağlı; M8'in yan kapıları (ek açıklık, kuzey/güney duvarı) çözülmemiştir.
                    int ends = 0;
                    for (int p = 0; p < trunk.Portals.Count; p++)
                    {
                        CellPortal portal = trunk.Portals[p];
                        if (portal.IsExtraOpening())
                        {
                            Assert.That(portal.HasLink, Is.False, "yan kapı bağlı");
                            Assert.That(portal.Kind, Is.EqualTo(EdgeState.Door));
                            // Büyüme soketinin 4 ana yöne baktığı GrowthTests'te sınanır (30 cm'lik duvarın kendi soketi ızgarada değildir).
                            Assert.That(portal.IsLockedDoor(), Is.False, "yan kapı denenmeden kilitli");
                            continue;
                        }

                        ends++;
                        CellPortal partner = SiteTestKit.Partner(source, seed, trunk, p, out StructureCell shaft);
                        Assert.That(shaft.Kind, Is.EqualTo(CellKind.Shaft));
                        Assert.That(shaft, Is.SameAs(portal.Edge == 3 ? site.ShaftCell : otherSite.ShaftCell), "batı ucu sahibin şaftı");
                        SiteTestKit.AssertAligned(trunk, portal, shaft, partner);
                    }

                    Assert.That(ends, Is.EqualTo(2), "iki uç");
                    double length = 2.0 * room.HalfWidthMeters;
                    shortest = Math.Min(shortest, length);
                    longest = Math.Max(longest, length);
                }
            }

            TestContext.WriteLine($"seed {seed}: {trunks} trunk, iç uzunluk {shortest:F1}-{longest:F1} m");
            Assert.That(trunks, Is.GreaterThan((2 * Range + 1) * (2 * Range + 1)));
            Assert.That(shortest, Is.GreaterThan(380.0));
            // En küçük şaft 32 m (orta Ø32): iki şaftın arası en çok site boyu - 2 × 16 m.
            Assert.That(longest, Is.LessThan(WorldSettings.Default.SiteCellSizeMeters - 32.0));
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
                Assert.That(minX, Is.GreaterThanOrEqualTo(SpawnLayer.SpawnBoxCenterX - SpawnLayer.SpawnBoxHalfAlong));
                Assert.That(maxX, Is.LessThanOrEqualTo(SpawnLayer.SpawnBoxCenterX + SpawnLayer.SpawnBoxHalfAlong));
                Assert.That(Math.Max(Math.Abs(b.Min.Z), Math.Abs(b.Max.Z)) * 16, Is.LessThanOrEqualTo(SpawnLayer.SpawnBoxHalfAcross));
                Assert.That(b.Min.Y * 16, Is.GreaterThanOrEqualTo(SpawnLayer.SpawnBoxBottom));
                Assert.That(b.Max.Y * 16, Is.LessThanOrEqualTo(SpawnLayer.SpawnBoxTop));
            }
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

                        // M8: bağlantısız iskelet kapısı çözülmemiştir (kapı, kilitsiz); arkası açılınca büyür.
                        if (!portal.HasLink)
                        {
                            Assert.That(portal.Kind, Is.EqualTo(EdgeState.Door), $"{a}: portal {portal.Slot} boşluğa açılıyor");
                            Assert.That(portal.IsLockedDoor(), Is.False, $"{a}: portal {portal.Slot} denenmeden kilitli");
                            continue;
                        }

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

                        // Yalnızca trunk komşu siteye (doğu ya da kuzey) taşar.
                        double maxX = cx + half + (cell.Kind == CellKind.Trunk && cell.Rooms[0].YawDegrees == 0 ? 2 * half : 0.0);
                        double maxZ = cz + half + (cell.Kind == CellKind.Trunk && cell.Rooms[0].YawDegrees == 90 ? 2 * half : 0.0);
                        Assert.That(cell.Bounds.Min.X, Is.GreaterThanOrEqualTo(cx - half));
                        Assert.That(cell.Bounds.Min.Z, Is.GreaterThanOrEqualTo(cz - half));
                        Assert.That(cell.Bounds.Max.X, Is.LessThanOrEqualTo(maxX));
                        Assert.That(cell.Bounds.Max.Z, Is.LessThanOrEqualTo(maxZ));
                    }
                }
            }

            TestContext.WriteLine($"En derin yapı kutusu: {deepest:F1} m");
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
