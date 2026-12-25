using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Labs;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>M6b aşama A: lab blokları (derinlik puanı, kat planı, girişler, erişilebilirlik, determinizm).</summary>
    public class LabBlockTests
    {
        private static readonly WorldSettings Settings = WorldSettings.Default;

        [Test]
        public void DepthScore_BandsTierShiftAndDensity()
        {
            Assert.That(LabDepthScore.Score(0, 0), Is.EqualTo(0));
            Assert.That(LabDepthScore.Score(-100, 4), Is.EqualTo(200), "tier başına 25 m");
            Assert.That(LabDepthScore.Score(0, 30), Is.EqualTo(250), "kayma en çok 250 m");

            AssertWeights(150, 100, 0, 0);
            AssertWeights(225, 50, 50, 0);
            AssertWeights(300, 0, 100, 0);
            AssertWeights(500, 0, 100, 0);
            AssertWeights(575, 0, 50, 50);
            AssertWeights(650, 0, 0, 100);
            AssertWeights(2000, 0, 0, 100);

            Assert.That(LabDepthScore.DensityPercent(0), Is.EqualTo(60));
            Assert.That(LabDepthScore.DensityPercent(325), Is.EqualTo(72));
            Assert.That(LabDepthScore.DensityPercent(650), Is.EqualTo(85));
            Assert.That(LabDepthScore.DensityPercent(3000), Is.EqualTo(85));
        }

        [Test]
        public void RootShaft_ShowsAllFiveBands_AndShallowAndDeepDepartments()
        {
            Site root = SiteTestKit.RootSite;
            var bands = new HashSet<int>();
            for (int y = 0; y >= -(int)root.Shape.DepthMeters; y -= 5) bands.Add(Band(LabDepthScore.Score(y, 0)));
            Assert.That(bands, Is.EquivalentTo(new[] { 0, 1, 2, 3, 4 }), "kök şaft beş bandın hepsini geçer");

            var tiers = new HashSet<int>();
            foreach (LabBlock block in root.LabBlocks)
            {
                for (int f = 0; f < block.FloorCount; f++) tiers.Add(LabDepartmentCatalog.TierOf(block.DepartmentOf(f)));
                TestContext.Out.WriteLine($"{block}: üst kat y {block.TopFloorY / 16.0:F1} m, bölümler " +
                    string.Join(" ", Enumerable.Range(0, block.FloorCount).Select(f => block.DepartmentOf(f))));
            }

            LabPlanStats stats = root.LabStats;
            TestContext.Out.WriteLine($"istenen {stats.Wanted}, yerleşen {stats.Placed}, yuva {stats.SlotFailures}, yükseklik {stats.HeightFailures}, " +
                $"çarpışma {stats.CollisionFailures}, rampa {stats.RampFailures}");

            TestContext.Out.WriteLine($"kök sitede {root.LabBlocks.Count} blok, kademeler: {string.Join(", ", tiers.OrderBy(t => t))}");
            Assert.That(root.LabBlocks.Count, Is.GreaterThan(0));
            Assert.That(tiers, Has.Member(0).And.Member(2), "kök şaftta sığ ve derin bölüm");
        }

        [Test]
        public void Floors_AreDeterministic_AndIndependentOfOrder()
        {
            foreach (SiteCoord coord in SiteTestKit.Square(1))
            {
                Site a = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                Site b = SiteGenerator.Generate(SiteTestKit.Seed, Settings, coord);
                Assert.That(b.LabBlocks.Count, Is.EqualTo(a.LabBlocks.Count));
                for (int i = 0; i < a.LabBlocks.Count; i++)
                {
                    LabBlock blockA = a.LabBlocks[i], blockB = b.LabBlocks[i];
                    Assert.That(blockB.Key, Is.EqualTo(blockA.Key));
                    Assert.That(blockB.Bounds.ToString(), Is.EqualTo(blockA.Bounds.ToString()));

                    // A artan, B azalan sırayla üretir.
                    var floorsA = new string[blockA.FloorCount];
                    for (int f = 0; f < blockA.FloorCount; f++) floorsA[f] = Describe(blockA.GetFloor(f));
                    for (int f = blockB.FloorCount - 1; f >= 0; f--)
                    {
                        Assert.That(Describe(blockB.GetFloor(f)), Is.EqualTo(floorsA[f]), $"{coord} blok {i} kat {f}");
                    }
                }
            }
        }

        [Test]
        public void EveryLabPortal_IsLinkedAndAligned_CellsDoNotOverlap_AndEachFloorHasALoop()
        {
            var source = new SiteStructureSource();
            var kinds = new HashSet<LabSkeletonKind>();
            int floorsChecked = 0, cellsChecked = 0, deadEnds = 0, corridorCells = 0, suites = 0, rooms = 0;
            foreach (SiteCoord coord in SiteTestKit.Square(2))
            {
                Site site = source.GetSite(SiteTestKit.Seed, coord);
                foreach (LabBlock block in site.LabBlocks)
                {
                    kinds.Add(block.Skeleton);
                    foreach (int f in new[] { 0, Math.Min(1, block.FloorCount - 1), block.EntryFloor, block.FloorCount - 1 }.Distinct())
                    {
                        LabFloor floor = block.GetFloor(f);
                        floorsChecked++;
                        int nodes = 0, edges = 0;
                        foreach (StructureCell cell in floor.Cells)
                        {
                            cellsChecked++;
                            bool corridor = cell.Kind == CellKind.LabCorridor || cell.Kind == CellKind.Junction;
                            if (corridor) nodes++;
                            if (corridor) corridorCells++;
                            int openCount = 0, doorCount = 0;
                            for (int p = 0; p < cell.Portals.Count; p++)
                            {
                                CellPortal portal = cell.Portals[p];
                                Assert.That(portal.HasLink, $"{coord} {block} kat {f}: {cell} kenar {portal.Edge} bağlantısız");
                                CellPortal back = SiteTestKit.Partner(source, SiteTestKit.Seed, cell, p, out StructureCell other);
                                SiteTestKit.AssertAligned(cell, portal, other, back);
                                if (portal.Kind == EdgeState.Open) openCount++;
                                else if (portal.Kind == EdgeState.Door) doorCount++;
                                bool otherCorridor = other.Kind == CellKind.LabCorridor || other.Kind == CellKind.Junction;
                                if (corridor && otherCorridor && portal.Kind == EdgeState.Open) edges++;
                            }

                            if (cell.Kind == CellKind.Lab)
                            {
                                rooms++;
                                if (doorCount > 1) suites++;
                            }

                            if (corridor && openCount + doorCount <= 1) deadEnds++;
                        }

                        // Her bağlantı iki uçtan sayıldı. Bağlı grafta kenar ≥ düğüm ise döngü vardır.
                        edges /= 2;
                        Assert.That(edges, Is.GreaterThanOrEqualTo(nodes), $"{block} kat {f}: koridor grafında döngü yok");
                        AssertNoOverlap(floor.Cells, $"{coord} {block} kat {f}");
                    }

                    for (int k = 0; k < block.StairCount; k++)
                    {
                        StructureCell stair = block.GetStair(k);
                        Assert.That(stair.Portals.Count, Is.EqualTo(block.FloorCount), "merdiven her katta bir kapı");
                        for (int p = 0; p < stair.Portals.Count; p++)
                        {
                            CellPortal back = SiteTestKit.Partner(source, SiteTestKit.Seed, stair, p, out StructureCell other);
                            SiteTestKit.AssertAligned(stair, stair.Portals[p], other, back);
                        }
                    }
                }
            }

            TestContext.Out.WriteLine(
                $"{floorsChecked} kat, {cellsChecked} hücre; iskeletler: {string.Join(", ", kinds)}; çıkmaz koridor hücresi " +
                $"{deadEnds}/{corridorCells}; ikinci kapılı oda {suites}/{rooms} ({100.0 * suites / Math.Max(1, rooms):F1}%)");
            Assert.That(kinds, Is.EquivalentTo(new[] { LabSkeletonKind.SpineRibs, LabSkeletonKind.Ring, LabSkeletonKind.Grid }));
            Assert.That(floorsChecked, Is.GreaterThan(20));
        }

        [Test]
        public void Blocks_DoNotTouchOtherStructures_AndStayInsideTheirSite()
        {
            var source = new SiteStructureSource();
            foreach (int seed in SiteTestKit.Seeds)
            {
                foreach (SiteCoord coord in SiteTestKit.Square(2))
                {
                    Site site = source.GetSite(seed, coord);
                    double cx = SiteMath.CenterX(Settings, coord), cz = SiteMath.CenterZ(Settings, coord);
                    double half = Settings.SiteCellSizeMeters * 0.5;
                    for (int i = 0; i < site.LabBlocks.Count; i++)
                    {
                        LabBlock block = site.LabBlocks[i];
                        Aabb box = block.Bounds;
                        Assert.That(box.Min.X > cx - half && box.Max.X < cx + half && box.Min.Z > cz - half && box.Max.Z < cz + half,
                            $"{coord} {block}: site dışına taşıyor");
                        Assert.That(box.Min.Y, Is.GreaterThan(-Settings.MaxWorldDepthMeters - 1.0));

                        LabEntrance own = site.LabEntrances[i];
                        foreach (StructureCell cell in site.Cells)
                        {
                            if (cell.Id == own.Second.Id) continue; // bloğa kapıyla değer

                            if (cell.Kind == CellKind.Shaft && cell.Id == site.ShaftCell.Id)
                            {
                                Assert.That(DistanceToShaft(site, box), Is.GreaterThan(0.5), $"{coord} {block}: şafta değiyor");
                                continue;
                            }

                            if (!OverlapsY(cell.Bounds, box) || SeparationXZ(cell.Bounds, box) > 0.5) continue;

                            // Köşegen koridorun kutusu kendisinden büyüktür: gerçek çokgenlerle bakılır.
                            Vec3[] blockPolygon =
                            {
                                new Vec3(box.Min.X, 0, box.Min.Z), new Vec3(box.Max.X, 0, box.Min.Z),
                                new Vec3(box.Max.X, 0, box.Max.Z), new Vec3(box.Min.X, 0, box.Max.Z),
                            };
                            Assert.That(SiteTestKit.Separation(SiteTestKit.OuterPolygon(cell), blockPolygon), Is.GreaterThan(0.5),
                                $"{coord} {block}: {cell} ile çakışıyor");
                        }

                        for (int j = i + 1; j < site.LabBlocks.Count; j++)
                        {
                            Aabb other = site.LabBlocks[j].Bounds;
                            Assert.That(!OverlapsY(other, box) || SeparationXZ(other, box) > 0.5, $"{coord}: bloklar çakışıyor");
                        }
                    }
                }
            }
        }

        [Test]
        public void EveryLabCellOfTheRootSite_IsReachableFromSpawn()
        {
            var source = new SiteStructureSource();
            Site root = source.GetSite(SiteTestKit.Seed, SiteCoord.Root);
            var wanted = new HashSet<ulong>();
            foreach (LabBlock block in root.LabBlocks)
            {
                for (int f = 0; f < block.FloorCount; f++)
                {
                    foreach (StructureCell cell in block.GetFloor(f).Cells) wanted.Add(cell.Id);
                }

                for (int k = 0; k < block.StairCount; k++) wanted.Add(block.StairId(k));
            }

            double cx = SiteMath.CenterX(Settings, SiteCoord.Root), cz = SiteMath.CenterZ(Settings, SiteCoord.Root);
            double half = Settings.SiteCellSizeMeters * 0.5;
            var seen = new HashSet<ulong>();
            var queue = new Queue<StructureCell>();
            StructureCell spawn = TestComplex.Spawn;
            queue.Enqueue(spawn);
            seen.Add(spawn.Id);
            while (queue.Count > 0)
            {
                StructureCell cell = queue.Dequeue();
                for (int p = 0; p < cell.Portals.Count; p++)
                {
                    if (!cell.Portals[p].HasLink || seen.Contains(cell.Portals[p].LinkedCellId)) continue;
                    if (!source.TryGetLinkedCell(SiteTestKit.Seed, cell, p, out StructureCell next)) continue;

                    seen.Add(next.Id);
                    Aabb b = next.Bounds;
                    double mx = (b.Min.X + b.Max.X) * 0.5, mz = (b.Min.Z + b.Max.Z) * 0.5;
                    if (Math.Abs(mx - cx) < half && Math.Abs(mz - cz) < half) queue.Enqueue(next);
                }
            }

            int missing = wanted.Count(id => !seen.Contains(id));
            TestContext.Out.WriteLine($"kök sitenin {root.LabBlocks.Count} bloğunda {wanted.Count} hücre; spawn'dan ulaşılmayan {missing}");
            Assert.That(missing, Is.Zero);
        }

        [Test]
        public void CellIds_AreUnique()
        {
            var source = new SiteStructureSource();
            foreach (SiteCoord coord in SiteTestKit.Square(1))
            {
                Site site = source.GetSite(SiteTestKit.Seed, coord);
                var ids = new HashSet<ulong>(site.Cells.Select(c => c.Id));
                foreach (LabBlock block in site.LabBlocks)
                {
                    for (int f = 0; f < block.FloorCount; f++)
                    {
                        foreach (StructureCell cell in block.GetFloor(f).Cells) Assert.That(ids.Add(cell.Id), $"{cell}: kimlik tekrar");
                    }

                    for (int k = 0; k < block.StairCount; k++) Assert.That(ids.Add(block.StairId(k)));
                }
            }
        }

        [Test]
        public void Diagnostics_EntranceSkipRatio_FloorTime_AndAsciiPlan()
        {
            var perShape = new Dictionary<string, int[]>(); // istenen, yerleşen, giriş yüzünden atlanan
            int sites = 0, blocks = 0, rampCalls = 0;
            var siteWatch = new Stopwatch();
            var skeletons = new Dictionary<LabSkeletonKind, int>();
            foreach (int seed in SiteTestKit.Seeds)
            {
                foreach (SiteCoord coord in SiteTestKit.Square(6))
                {
                    siteWatch.Start();
                    Site site = SiteGenerator.Generate(seed, Settings, coord);
                    siteWatch.Stop();
                    sites++;
                    string key = $"{site.Shape.Size} {site.Shape.Form}";
                    if (!perShape.TryGetValue(key, out int[] counts)) perShape[key] = counts = new int[3];
                    counts[0] += site.LabStats.Wanted;
                    counts[1] += site.LabStats.Placed;
                    counts[2] += site.LabStats.SkippedForEntrance;
                    blocks += site.LabBlocks.Count;
                    rampCalls += site.LabStats.RampPlanCalls;
                    foreach (LabBlock block in site.LabBlocks)
                    {
                        skeletons.TryGetValue(block.Skeleton, out int n);
                        skeletons[block.Skeleton] = n + 1;
                    }
                }
            }

            var lines = new StringBuilder();
            lines.AppendLine($"{sites} site, {blocks} blok, site başına ort. {siteWatch.Elapsed.TotalMilliseconds / sites:F2} ms (.NET/Mono, kabuk dahil), TryPlan {rampCalls}");
            lines.AppendLine("iskelet: " + string.Join(", ", skeletons.Select(p => $"{p.Key} {p.Value}")));
            foreach (KeyValuePair<string, int[]> pair in perShape.OrderBy(p => p.Key))
            {
                int[] c = pair.Value;
                double ratio = 100.0 * c[2] / Math.Max(1, c[1] + c[2]);
                lines.AppendLine($"{pair.Key}: istenen {c[0]}, yerleşen {c[1]}, giriş tutmadığı için atlanan {c[2]} ({ratio:F1}%)");
            }

            // Kat üretim süresi ve ASCII planlar (sığ, orta, derin).
            Site root = SiteGenerator.Generate(SiteTestKit.Seed, Settings, SiteCoord.Root);
            int floorCount = 0;
            double worst = 0.0;
            var plans = new StringBuilder();
            var shown = new HashSet<int>();
            foreach (LabBlock block in root.LabBlocks)
            {
                for (int f = 0; f < block.FloorCount; f++)
                {
                    long start = Stopwatch.GetTimestamp();
                    LabFloor floor = LabFloorBuilder.Build(block, f);
                    double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                    worst = Math.Max(worst, ms);
                    floorCount++;
                    int tier = LabDepartmentCatalog.TierOf(floor.Department);
                    if (shown.Add(tier))
                    {
                        plans.AppendLine($"--- {block}, kat {f} (y {block.FloorY(f) / 16.0:F1} m), bölüm {floor.Department} ---");
                        plans.AppendLine(Ascii(block, floor));
                    }
                }
            }

            double total = 0.0;
            foreach (LabBlock block in root.LabBlocks)
            {
                for (int f = 0; f < block.FloorCount; f++)
                {
                    long start = Stopwatch.GetTimestamp();
                    LabFloorBuilder.Build(block, f);
                    total += (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                }
            }

            lines.AppendLine($"kök sitede {floorCount} kat: kat üretimi ort. {total / Math.Max(1, floorCount):F3} ms, en kötü (ilk tur) {worst:F3} ms");
            TestContext.Out.WriteLine(lines.ToString());
            TestContext.Out.WriteLine(plans.ToString());

            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PPP_SCREENSHOTS")))
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PPP-Screenshots");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "lab-kat-planlari.txt"), lines + Environment.NewLine + plans, Encoding.UTF8);
            }

            foreach (KeyValuePair<string, int[]> pair in perShape)
            {
                int[] c = pair.Value;
                Assert.That(100.0 * c[2] / Math.Max(1, c[1] + c[2]), Is.LessThanOrEqualTo(10.0), $"{pair.Key}: giriş yüzünden atlanan blok oranı");
            }
        }

        // Üstten 1 m ızgara: J kavşak, . koridor, r oda, S merdiven, boşluk duvar/dış.
        private static string Ascii(LabBlock block, LabFloor floor)
        {
            var text = new StringBuilder();
            double y = block.FloorY(floor.Floor) / 16.0 + 1.0;
            for (int z = block.DepthMeters - 1; z >= 0; z--)
            {
                for (int x = 0; x < block.WidthMeters; x++)
                {
                    var point = new Vec3(block.OriginX + x + 0.5, y, block.OriginZ + z + 0.5);
                    char c = ' ';
                    foreach (StructureCell cell in floor.Cells)
                    {
                        if (!cell.ContainsInner(point)) continue;
                        c = cell.Kind == CellKind.Junction ? 'J' : cell.Kind == CellKind.LabCorridor ? '.' : 'r';
                        break;
                    }

                    for (int k = 0; k < block.StairCount && c == ' '; k++)
                    {
                        if (block.GetStair(k).ContainsInner(point)) c = 'S';
                    }

                    text.Append(c);
                }

                text.AppendLine();
            }

            return text.ToString();
        }

        private static void AssertNoOverlap(IReadOnlyList<StructureCell> cells, string label)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                Vec3[] a = SiteTestKit.OuterPolygon(cells[i]);
                for (int j = i + 1; j < cells.Count; j++)
                {
                    if (!cells[i].Bounds.TouchesRegion(cells[j].Bounds)) continue;
                    Assert.That(SiteTestKit.Separation(a, SiteTestKit.OuterPolygon(cells[j])), Is.GreaterThan(-1e-6),
                        $"{label}: {cells[i]} ile {cells[j]} çakışıyor");
                }
            }
        }

        private static string Describe(LabFloor floor)
        {
            var text = new StringBuilder();
            text.Append(floor.Department).Append(';');
            foreach (StructureCell cell in floor.Cells)
            {
                text.Append(cell.Id.ToString("X")).Append(cell.Kind).Append(cell.Bounds).Append(cell.Portals.Count).Append(';');
            }

            return text.ToString();
        }

        private static void AssertWeights(int score, int shallow, int middle, int deep)
        {
            LabDepthScore.Weights(score, out int s, out int m, out int d);
            Assert.That((s, m, d), Is.EqualTo((shallow, middle, deep)), $"puan {score}");
        }

        private static int Band(int score) =>
            score <= LabDepthScore.ShallowEnd ? 0 : score < LabDepthScore.MiddleStart ? 1 :
            score <= LabDepthScore.MiddleEnd ? 2 : score < LabDepthScore.DeepStart ? 3 : 4;

        private static bool OverlapsY(Aabb a, Aabb b) => a.Min.Y < b.Max.Y && b.Min.Y < a.Max.Y;

        private static double SeparationXZ(Aabb a, Aabb b) => Math.Max(
            Math.Max(a.Min.X - b.Max.X, b.Min.X - a.Max.X), Math.Max(a.Min.Z - b.Max.Z, b.Min.Z - a.Max.Z));

        private static double DistanceToShaft(Site site, Aabb box)
        {
            double cx = site.Shaft.Room.CenterXMeters, cz = site.Shaft.Room.CenterZMeters;
            double dx = Math.Max(0.0, Math.Max(box.Min.X - cx, cx - box.Max.X));
            double dz = Math.Max(0.0, Math.Max(box.Min.Z - cz, cz - box.Max.Z));
            if (site.Shape.Form == ShaftForm.Polygon) return Math.Sqrt(dx * dx + dz * dz) - site.Shape.OuterRadius / 16.0;

            double hx = (site.Shape.HalfWidth + ShaftShape.WallUnits) / 16.0, hz = (site.Shape.HalfDepth + ShaftShape.WallUnits) / 16.0;
            return Math.Max(dx - hx, dz - hz);
        }
    }
}
