using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Kilometrelik derinliğin testleri: Y indeksi (VerticalRuns, Site.AddTouching), sabit şaft bölümleri,
    /// derinlikle ölçeklenen oda kapıları ve arka planda üretilen sitelerin birebir aynılığı.
    /// </summary>
    public sealed class DeepWorldTests
    {
        private const int Range = 6;

        private static WorldSettings Settings => WorldSettings.Default;

        private static readonly int[] Seeds = SiteTestKit.Seeds;

        [Test]
        public void VerticalRuns_FindEveryTouchingInterval_OnRandomData()
        {
            for (int trial = 0; trial < 200; trial++)
            {
                ulong h = WorldHash.Mix64((ulong)trial * 77UL + 1UL);
                int count = (int)(h % 40);
                var bottoms = new double[count];
                var tops = new double[count];
                double y = 0.0;
                for (int i = 0; i < count; i++)
                {
                    ulong r = WorldHash.Mix64(h + (ulong)i);
                    // Çoğunlukla aşağı iner, bazen geri sıçrar (yeni parça başlar).
                    y = (r % 7 == 0) ? (r % 100) : y - (r % 13);
                    bottoms[i] = y - 1 - (r >> 8) % 20;
                    tops[i] = y;
                }

                var runs = new VerticalRuns(bottoms, tops);
                for (int q = 0; q < 30; q++)
                {
                    ulong r = WorldHash.Mix64(h ^ (1000UL + (ulong)q));
                    double low = -400.0 + r % 520;
                    double high = low + (r >> 16) % 40;
                    var found = new HashSet<int>();
                    for (int run = 0; run < runs.RunCount; run++)
                    {
                        runs.GetRange(run, low, high, out int start, out int end);
                        for (int i = start; i < end; i++) Assert.That(found.Add(i), $"deneme {trial}: {i} iki kez");
                    }

                    for (int i = 0; i < count; i++)
                    {
                        bool touches = bottoms[i] <= high && tops[i] >= low;
                        if (touches) Assert.That(found.Contains(i), $"deneme {trial}: [{low}, {high}] aralığı {i}'yi kaçırdı");
                    }
                }
            }
        }

        [Test]
        public void ShaftQueries_VisitOnlyTheNearbySlices_HoweverDeepTheShaftIs()
        {
            int maxRuns = 0, maxRooms = 0, maxExcess = 0, maxSolids = 0;
            foreach (int seed in Seeds)
            {
                foreach (SiteCoord coord in SiteTestKit.Square(Range))
                {
                    StructureCell cell = SiteGenerator.Generate(seed, Settings, coord).ShaftCell;
                    maxRuns = Math.Max(maxRuns, Math.Max(cell.SolidRuns.RunCount, cell.RoomRuns.RunCount));
                    for (double low = cell.Bounds.Min.Y; low < cell.Bounds.Max.Y; low += Settings.ChunkHeightMeters)
                    {
                        double high = low + Settings.ChunkHeightMeters;
                        int candidates = Count(cell.SolidRuns, low, high);
                        int exact = 0;
                        foreach (ConvexSolid solid in cell.Solids)
                        {
                            if (solid.Bounds.Min.Y <= high && solid.Bounds.Max.Y >= low) exact++;
                        }

                        Assert.That(candidates, Is.GreaterThanOrEqualTo(exact));
                        maxExcess = Math.Max(maxExcess, candidates - exact);
                        maxSolids = Math.Max(maxSolids, candidates);
                        maxRooms = Math.Max(maxRooms, Count(cell.RoomRuns, low, high));
                    }
                }
            }

            TestContext.WriteLine($"Bir chunk yüksekliği: en çok {maxSolids} katı, {maxRooms} bölüm, {maxExcess} fazladan aday; " +
                                  $"en çok {maxRuns} parça");
            // Maliyet şaft boyuna değil, dilimin kendisine bağlı: fazladan aday yok, parça sayısı sabit.
            Assert.That(maxRuns, Is.LessThanOrEqualTo(4));
            Assert.That(maxRooms, Is.LessThanOrEqualTo(3), "32 m'ye en çok iki 84 m'lik bölüm değer (+ sınır payı)");
            Assert.That(maxExcess, Is.LessThanOrEqualTo(maxRuns));
        }

        private static int Count(VerticalRuns runs, double low, double high)
        {
            int total = 0;
            for (int run = 0; run < runs.RunCount; run++)
            {
                runs.GetRange(run, low, high, out int start, out int end);
                total += end - start;
            }

            return total;
        }

        [Test]
        public void SiteAddTouching_IsTheBruteForceQuery_InCellsOrder()
        {
            var output = new List<StructureCell>();
            var scratch = new List<int>();
            foreach (int seed in Seeds)
            {
                foreach (SiteCoord coord in SiteTestKit.Square(2))
                {
                    Site site = SiteGenerator.Generate(seed, Settings, coord);
                    double cx = SiteMath.CenterX(Settings, coord), cz = SiteMath.CenterZ(Settings, coord);
                    for (int q = 0; q < 40; q++)
                    {
                        ulong r = WorldHash.Mix64(((ulong)(uint)seed << 32) ^ ((ulong)q << 8) ^ (ulong)site.Cells.Count);
                        double x = cx - 320 + r % 640, z = cz - 320 + (r >> 12) % 640;
                        double y = -(double)((r >> 24) % (ulong)(Settings.MaxWorldDepthMeters + 20));
                        double size = 8 + (r >> 40) % 120;
                        var box = new Aabb(new Vec3(x, y, z), new Vec3(x + size, y + size / 2, z + size));

                        output.Clear();
                        site.AddTouching(box, output, scratch);
                        var expected = new List<StructureCell>();
                        foreach (StructureCell cell in site.Cells)
                        {
                            if (cell.Bounds.TouchesRegion(box)) expected.Add(cell);
                        }

                        // M6b: lab katları Cells'te değil; blok, kat, sonra merdiven sırasıyla eklenir.
                        foreach (Core.Labs.LabBlock block in site.LabBlocks)
                        {
                            if (!block.Bounds.TouchesRegion(box)) continue;

                            for (int f = 0; f < block.FloorCount; f++)
                            {
                                foreach (StructureCell cell in block.GetFloor(f).Cells)
                                {
                                    if (cell.Bounds.TouchesRegion(box)) expected.Add(cell);
                                }
                            }

                            for (int k = 0; k < block.StairCount; k++)
                            {
                                if (block.GetStair(k).Bounds.TouchesRegion(box)) expected.Add(block.GetStair(k));
                            }
                        }

                        Assert.That(output, Is.EqualTo(expected), $"{site}: {box}");
                    }
                }
            }
        }

        [Test]
        public void ShaftSections_AreFixed_SoNeighboursAgreeOnEverySlot()
        {
            foreach (int seed in Seeds)
            {
                foreach (SiteCoord coord in SiteTestKit.Square(3))
                {
                    Site site = SiteGenerator.Generate(seed, Settings, coord);
                    ShaftSpec spec = site.Shaft.Spec;
                    Assert.That(spec.SectionHeight, Is.EqualTo(ShaftShape.SectionHeight));
                    Assert.That(site.Shaft.Rooms.Count, Is.EqualTo(spec.SectionCount), $"{site}");

                    // Bölümler üst üste, boşluksuz ve 84 m'lik sabit bantlara oturur.
                    for (int s = 0; s < spec.SectionCount; s++)
                    {
                        PrismRoom room = site.Shaft.Rooms[s];
                        Assert.That(room.FloorY, Is.EqualTo(spec.SectionBottom(s)), $"{site} bölüm {s}");
                        if (s > 0) Assert.That(spec.SectionBottom(s - 1), Is.EqualTo(spec.SectionTop(s)), $"{site} bölüm {s}");
                        if (s > 0 && s < spec.SectionCount - 1)
                        {
                            Assert.That((ShaftSpec.SectionOrigin - spec.SectionTop(s)) % ShaftShape.SectionHeight, Is.EqualTo(0));
                        }
                    }

                    // Trunk kapısının numarası yalnızca şaftın biçiminden hesaplanır: komşu, karşı şaftı üretmeden
                    // aynı numarayı bulur; karşı şaft gerçekten o numarayı taşır.
                    foreach (SiteLink link in site.Links)
                    {
                        SiteCoord other = coord.Step(link.Direction);
                        SiteDirection back = SiteMath.Opposite(link.Direction);
                        ShaftShape there = SiteShafts.ShapeOf(seed, Settings, other);
                        int slot = SiteGenerator.SlotOnShaft(seed, Settings, other, there.DoorEdge(2 * (int)back), link.Y);
                        Assert.That(slot / StructureUnits.MaxSides, Is.EqualTo(there.SectionOf(link.Y)));
                        Site neighbor = SiteGenerator.Generate(seed, Settings, other);
                        Assert.That(neighbor.ShaftCell.IndexOfSlot(slot), Is.GreaterThanOrEqualTo(0), $"{site} → {neighbor}: {slot}");
                    }
                }
            }
        }

        [Test]
        public void ChamberDoors_ScaleWithDepth_AboutOneEverySpacing()
        {
            double depth = 0.0, deepDepth = 0.0, shallowDepth = 0.0;
            int chambers = 0, deepChambers = 0, shallowChambers = 0, sites = 0;
            foreach (int seed in Seeds)
            {
                foreach (SiteCoord coord in SiteTestKit.Square(Range))
                {
                    Site site = SiteGenerator.Generate(seed, Settings, coord);
                    double meters = (site.Shape.MaxPortalY - site.Shape.MinPortalY) / 16.0;
                    depth += meters;
                    // Kol kapıları: oda kolları ve merdiven boşluğuna giden kollar (M6a).
                    int arms = site.Chambers.Count + site.Stairwells.Count;
                    chambers += arms;
                    sites++;
                    if (meters >= 2000) (deepDepth, deepChambers) = (deepDepth + meters, deepChambers + arms);
                    if (meters <= 800) (shallowDepth, shallowChambers) = (shallowDepth + meters, shallowChambers + arms);
                }
            }

            double spacing = depth / chambers;
            TestContext.WriteLine($"{sites} site: kol kapısı ortalama {spacing:F1} m'de bir (ayar {Settings.ChamberDoorSpacingMeters} m); " +
                                  $"derin şaftlarda {deepDepth / Math.Max(1, deepChambers):F1} m, sığlarda " +
                                  $"{shallowDepth / Math.Max(1, shallowChambers):F1} m");
            Assert.That(spacing, Is.InRange(Settings.ChamberDoorSpacingMeters * 0.8, Settings.ChamberDoorSpacingMeters * 1.25));
            Assert.That(deepChambers, Is.GreaterThan(0));
            Assert.That(deepDepth / deepChambers, Is.InRange(Settings.ChamberDoorSpacingMeters * 0.8, Settings.ChamberDoorSpacingMeters * 1.25),
                "derin şaftta da aynı sıklık");
        }

        [Test]
        public void Prefetch_GivesTheSameSites_AsSynchronousGeneration()
        {
            var source = new SiteStructureSource();
            foreach (SiteCoord coord in SiteTestKit.Square(2)) source.Prefetch(SiteTestKit.Seed, coord);
            Assert.That(source.PendingCount, Is.EqualTo(25));

            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (source.PendingCount > 0)
            {
                source.CompletePrefetches();
                Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(60), "arka plan üretimi bitmedi");
                System.Threading.Thread.Sleep(1);
            }

            Assert.That(source.PrefetchedCount, Is.EqualTo(25));
            Assert.That(source.CompletePrefetches(), Is.EqualTo(0));
            var direct = new SiteStructureSource(useCache: false);
            foreach (SiteCoord coord in SiteTestKit.Square(2))
            {
                Site a = source.GetSite(SiteTestKit.Seed, coord);
                Site b = direct.GetSite(SiteTestKit.Seed, coord);
                Assert.That(a.Cells.Count, Is.EqualTo(b.Cells.Count), $"{coord}");
                for (int i = 0; i < a.Cells.Count; i++)
                {
                    StructureCell x = a.Cells[i], y = b.Cells[i];
                    Assert.That((x.Id, x.Kind, x.Bounds), Is.EqualTo((y.Id, y.Kind, y.Bounds)));
                    Assert.That(x.Rooms, Is.EqualTo(y.Rooms));
                    Assert.That(x.Solids.Count, Is.EqualTo(y.Solids.Count));
                    for (int p = 0; p < x.Portals.Count; p++)
                    {
                        Assert.That((x.Portals[p].Slot, x.Portals[p].DoorId, x.Portals[p].LinkedCellId),
                            Is.EqualTo((y.Portals[p].Slot, y.Portals[p].DoorId, y.Portals[p].LinkedCellId)));
                    }
                }
            }

            Assert.That(source.GeneratedNowCount, Is.EqualTo(0), "önceden üretilen site yeniden üretilmez");

            // Bekleyen iş bitmemişse GetSite onu beklemez, kendisi üretir: sonuç yine aynı.
            var waiting = new SiteStructureSource();
            waiting.Prefetch(SiteTestKit.Seed, new SiteCoord(5, -3));
            Site waited = waiting.GetSite(SiteTestKit.Seed, new SiteCoord(5, -3));
            Assert.That(waiting.PendingCount, Is.EqualTo(0));
            Assert.That(waited.Cells.Count, Is.EqualTo(direct.GetSite(SiteTestKit.Seed, new SiteCoord(5, -3)).Cells.Count));
        }
    }
}
