using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public sealed class SiteSourceTests
    {
        private const int Range = 6;
        private static readonly WorldSettings Settings = WorldSettings.Default;

        private static IEnumerable<int> Seeds() => SiteTestKit.Seeds;

        // Kök çevresindeki [-r, r]² sitenin bütün kutusu.
        private static Aabb SquareBounds(int radius)
        {
            double half = (radius + 0.5) * Settings.SiteCellSizeMeters;
            Vec3 c = TestComplex.RootShaftCenter;
            return new Aabb(new Vec3(c.X - half, -Settings.MaxWorldDepthMeters - 10, c.Z - half), new Vec3(c.X + half, 100, c.Z + half));
        }

        [TestCaseSource(nameof(Seeds))]
        public void SpawnReachesEveryCell_AndTheRootReachesEveryShaftAndRoom(int seed)
        {
            // Arama 169 sitenin hepsini birden kullanır: 64'lük LRU onları durmadan yeniden üretirdi.
            var source = new SiteStructureSource(new WorldSettings(siteCacheCapacity: 256));
            var inside = new Dictionary<ulong, StructureCell>();
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                foreach (StructureCell cell in source.GetSite(seed, coord).Cells) inside.Add(cell.Id, cell);
            }

            // Kapı durumu fark etmez: bütün portallar geçit sayılır.
            HashSet<ulong> fromSpawn = Reach(source, seed, TestComplex.Spawn, inside, true);
            Assert.That(fromSpawn.Count, Is.EqualTo(inside.Count), "spawn'dan her hücreye yol var");

            Site root = source.GetSite(seed, SiteCoord.Root);
            HashSet<ulong> fromRoot = Reach(source, seed, root.ShaftCell, inside, true);
            Assert.That(fromRoot.Count, Is.EqualTo(inside.Count), "kökten her şaft ve odaya yol var");

            // Pencereden geçilmez: yürüyerek gözlem odası dışında her yere varılır.
            HashSet<ulong> walking = Reach(source, seed, TestComplex.Spawn, inside, false);
            Assert.That(walking.Count, Is.EqualTo(inside.Count - 1));
            Assert.That(walking.Contains(TestComplex.ObservationRoom.Id), Is.False);
            TestContext.WriteLine($"seed {seed}: {inside.Count} hücre, hepsine yol var");
        }

        private static HashSet<ulong> Reach(
            SiteStructureSource source, int seed, StructureCell start, Dictionary<ulong, StructureCell> inside, bool throughWindows)
        {
            var visited = new HashSet<ulong> { start.Id };
            var queue = new Queue<StructureCell>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                StructureCell cell = queue.Dequeue();
                for (int p = 0; p < cell.Portals.Count; p++)
                {
                    if (!throughWindows && cell.Portals[p].Kind == EdgeState.Window) continue;
                    if (!source.TryGetLinkedCell(seed, cell, p, out StructureCell next)) continue;
                    if (!inside.ContainsKey(next.Id) || !visited.Add(next.Id)) continue;

                    queue.Enqueue(next);
                }
            }

            return visited;
        }

        [Test]
        public void Query_IsDeterministic_WithAndWithoutCache()
        {
            Aabb bounds = SquareBounds(2);
            var cached = new SiteStructureSource();
            var first = new List<StructureCell>();
            var again = new List<StructureCell>();
            cached.Query(SiteTestKit.Seed, bounds, first);
            cached.Query(SiteTestKit.Seed, bounds, again);
            Assert.That(again, Is.EqualTo(first), "aynı kaynak aynı nesneleri aynı sırayla verir");

            var uncached = new List<StructureCell>();
            new SiteStructureSource(useCache: false).Query(SiteTestKit.Seed, bounds, uncached);
            AssertSameCells(first, uncached);

            var other = new List<StructureCell>();
            new SiteStructureSource().Query(SiteTestKit.Seed + 1, bounds, other);
            Assert.That(other.ConvertAll(c => c.Id), Is.Not.EqualTo(first.ConvertAll(c => c.Id)), "başka seed başka dünya");

            // Küçük önbellekle (sık atılan siteler) yine aynı sonuç.
            var tiny = new SiteStructureSource(new WorldSettings(siteCacheCapacity: 1));
            var fromTiny = new List<StructureCell>();
            tiny.Query(SiteTestKit.Seed, bounds, fromTiny);
            AssertSameCells(first, fromTiny);
            TestContext.WriteLine($"{first.Count} hücre; önbellek {cached.Cache.Hits} isabet, {cached.Cache.Misses} üretim");
        }

        private static void AssertSameCells(List<StructureCell> expected, List<StructureCell> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int i = 0; i < expected.Count; i++)
            {
                StructureCell a = expected[i], b = actual[i];
                Assert.That((b.Id, b.Kind), Is.EqualTo((a.Id, a.Kind)));
                Assert.That(b.Rooms, Is.EqualTo(a.Rooms));
                Assert.That(b.Bounds, Is.EqualTo(a.Bounds));
                Assert.That(b.Portals.Count, Is.EqualTo(a.Portals.Count));
                for (int p = 0; p < a.Portals.Count; p++)
                {
                    Assert.That((b.Portals[p].Slot, b.Portals[p].DoorId, b.Portals[p].LinkedCellId, b.Portals[p].DefaultDoorState),
                        Is.EqualTo((a.Portals[p].Slot, a.Portals[p].DoorId, a.Portals[p].LinkedCellId, a.Portals[p].DefaultDoorState)));
                }

                Assert.That(b.Solids.Count, Is.EqualTo(a.Solids.Count));
            }
        }

        [Test]
        public void ChunkQueries_FindExactlyTheCellsOfTheBigQuery()
        {
            var source = new SiteStructureSource();
            var all = new List<StructureCell>();
            Aabb bounds = SquareBounds(1);
            source.Query(SiteTestKit.Seed, bounds, all);
            var found = new HashSet<ulong>();
            var cells = new List<StructureCell>();
            Chunk3Coord min = Chunk3Math.FromWorld(Settings, bounds.Min.X, bounds.Min.Y, bounds.Min.Z);
            Chunk3Coord max = Chunk3Math.FromWorld(Settings, bounds.Max.X, bounds.Max.Y, bounds.Max.Z);
            for (int y = min.Y; y <= max.Y; y += 2)
            {
                for (int z = min.Z; z <= max.Z; z++)
                {
                    for (int x = min.X; x <= max.X; x++)
                    {
                        // İki chunk yüksekliğinde dilimler: hiçbir hücre arada kaybolmaz.
                        Aabb region = Chunk3Math.BoundsOf(Settings, new Chunk3Coord(x, y, z));
                        region = new Aabb(region.Min, new Vec3(region.Max.X, region.Max.Y + Settings.ChunkHeightMeters, region.Max.Z));
                        source.Query(SiteTestKit.Seed, region, cells);
                        foreach (StructureCell cell in cells)
                        {
                            Assert.That(cell.Bounds.TouchesRegion(region));
                            found.Add(cell.Id);
                        }
                    }
                }
            }

            var expected = new HashSet<ulong>();
            foreach (StructureCell cell in all) expected.Add(cell.Id);
            Assert.That(found.SetEquals(expected));
        }

        [Test]
        public void Query_AndLinkLookup_DoNotAllocate_WhenWarm()
        {
            var source = new SiteStructureSource();
            var cells = new List<StructureCell>(256);
            var regions = new List<Aabb>();
            for (int x = -6; x <= 6; x++) regions.Add(Chunk3Math.BoundsOf(Settings, new Chunk3Coord(x, -1, 0)));
            StructureCell shaft = source.GetSite(SiteTestKit.Seed, SiteCoord.Root).ShaftCell;
            void Work()
            {
                for (int i = 0; i < regions.Count; i++) source.Query(SiteTestKit.Seed, regions[i], cells);
                for (int p = 0; p < shaft.Portals.Count; p++) source.TryGetLinkedCell(SiteTestKit.Seed, shaft, p, out _);
            }

            TestDelegate action = Work;
            Work();
            Assert.That(action, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void LongestTrunk_ClipsIntoChunksWithoutLosingArea()
        {
            // Trunk parçalıdır (64 m'lik birleşimler): en uzun trunk'ın bütün parçaları birlikte kırpılır.
            var source = new SiteStructureSource();
            List<StructureCell> longestRun = null;
            double longestLength = 0.0;
            foreach (SiteCoord coord in SiteTestKit.Square(3))
            {
                Site site = source.GetSite(SiteTestKit.Seed, coord);
                foreach (SiteLink link in site.Links)
                {
                    if (!link.IsOwned) continue;

                    bool east = link.Direction == SiteDirection.East;
                    SiteTrunks.GetJoints(SiteTestKit.Seed, Settings, coord, east, out int first, out int last);
                    var run = new List<StructureCell>();
                    double length = 0.0;
                    for (int j = 0; j < SiteTrunks.SegmentCount(first, last); j++)
                    {
                        Assert.That(site.TryGetCell(SiteTrunks.SegmentId(SiteTestKit.Seed, coord, east, j), out StructureCell segment));
                        run.Add(segment);
                        length += 2 * segment.Rooms[0].HalfWidthMeters;
                    }

                    if (length <= longestLength) continue;

                    longestLength = length;
                    longestRun = run;
                }
            }

            double whole = 0.0, pieces = 0.0;
            var filledChunks = new HashSet<Chunk3Coord>();
            foreach (StructureCell segment in longestRun)
            {
                whole += RoomMath.BuildCell(segment).Area;
                foreach (Chunk3Coord coord in RoomMath.ChunksAround(segment.Bounds))
                {
                    TriangleSoup part = RoomMath.BuildCell(segment, Chunk3Math.BoundsOf(Settings, coord));
                    pieces += part.Area;
                    if (part.Triangles.Count > 0) filledChunks.Add(coord);
                }
            }

            int filled = filledChunks.Count;

            TestContext.WriteLine($"En uzun trunk {longestLength:F1} m, {longestRun.Count} parça: {filled} dolu chunk, alan {whole:F1} m²");
            Assert.That(pieces, Is.EqualTo(whole).Within(1e-6 * whole));
            Assert.That(filled, Is.InRange(6, 20), "uzun koridor chunk'lara bölünür, bir hücre kalır");
        }

        [Test]
        public void Measurement_SiteGeneration_RampPlanner_AndMemory()
        {
            int seed = SiteTestKit.Seed;
            SiteGenerator.Generate(seed, Settings, SiteCoord.Root); // Isınma (JIT).
            var watch = new System.Diagnostics.Stopwatch();
            var sites = new List<Site>();
            double total = 0.0, slowest = 0.0, deepTotal = 0.0;
            int deep = 0;
            string slowestName = "";
            GC.Collect();
            long before = GC.GetTotalMemory(true);
            foreach (SiteCoord coord in SiteTestKit.Square(Range))
            {
                watch.Restart();
                Site site = SiteGenerator.Generate(seed, Settings, coord);
                double ms = watch.Elapsed.TotalMilliseconds;
                sites.Add(site);
                total += ms;
                if (ms > slowest) (slowest, slowestName) = (ms, site.ToString());
                if (site.Shape.FloorY == -Settings.MaxWorldDepthMeters * 16) (deepTotal, deep) = (deepTotal + ms, deep + 1);
            }

            long bytes = GC.GetTotalMemory(true) - before;
            int segments = 0;
            foreach (Site site in sites) segments += site.Shaft.Segments.Count;

            // Haritanın dibine inen şaftlarda yalnızca rampa planı (beş kapı, üç çap).
            var plan = new List<RampSegment>();
            double planMs = 0.0;
            int plans = 0;
            int floor = -Settings.MaxWorldDepthMeters * 16;
            foreach (ShaftShape shape in new[]
                     {
                         ShaftShape.Polygon(1UL, ShaftSize.Medium, 512, 16, floor, 56, false),
                         ShaftShape.Polygon(1UL, ShaftSize.Giant, 1024, 32, floor, 56, false),
                         ShaftShape.Polygon(1UL, ShaftSize.Giant, 2048, 64, floor, 56, false),
                         ShaftShape.Rectangle(1UL, ShaftSize.Giant, 2048, 2048, floor, 56, false),
                     })
            {
                // Dikdörtgende köşegen yön yoktur: beşinci kapı yine doğuda, en dipte.
                var portals = new[]
                {
                    new RampPortal(shape.DoorEdge(0), -112), new RampPortal(shape.DoorEdge(2), -560),
                    new RampPortal(shape.DoorEdge(4), -1792), new RampPortal(shape.DoorEdge(6), -3360),
                    new RampPortal(shape.DoorEdge(shape.HasDirection(1) ? 1 : 0), shape.MinPortalY / 56 * 56),
                };
                ShaftSpec spec = shape.ToSpec(-112, shape.DoorEdge(0));
                Assert.That(RampPlanner.TryPlan(spec, portals, plan, out string error), error);
                watch.Restart();
                for (int i = 0; i < 100; i++) RampPlanner.TryPlan(spec, portals, plan, out _);
                planMs += watch.Elapsed.TotalMilliseconds / 100.0;
                plans++;
                TestContext.WriteLine($"RampPlanner {shape.Form} {shape.DescribeSize()} {Settings.MaxWorldDepthMeters} m, 5 kapı: {plan.Count} dilim, {watch.Elapsed.TotalMilliseconds / 100.0:F3} ms");
            }

            TestContext.WriteLine(
                $"Site üretimi ({sites.Count} site): ortalama {total / sites.Count:F2} ms, en yavaş {slowest:F2} ms ({slowestName}); " +
                $"{Settings.MaxWorldDepthMeters} m'lik {deep} site ortalama {(deep > 0 ? deepTotal / deep : 0.0):F2} ms");
            TestContext.WriteLine(
                $"Bellek: site başına ~{bytes / sites.Count / 1024.0:F0} KB (rampa dilimi ortalama {segments / sites.Count}); " +
                $"64'lük önbellek ~{bytes / sites.Count * 64 / (1024.0 * 1024.0):F1} MB");
            GC.KeepAlive(sites);
            Assert.That(sites.Count, Is.EqualTo(169));
        }

        [Test]
        public void EmptyChunks_HaveNoGeometry_AndAreMostOfTheWorld()
        {
            var source = new SiteStructureSource();
            var cells = new List<StructureCell>();
            var builder = new StructureGeometryBuilder();
            var geometry = new StructureGeometry();
            int total = 0, filled = 0;
            for (int y = -12; y <= 0; y++)
            {
                for (int z = -12; z <= 12; z++)
                {
                    for (int x = -12; x <= 12; x++)
                    {
                        Aabb region = Chunk3Math.BoundsOf(Settings, new Chunk3Coord(x, y, z));
                        source.Query(SiteTestKit.Seed, region, cells);
                        bool any = false;
                        foreach (StructureCell cell in cells)
                        {
                            builder.Build(cell, region, geometry);
                            any |= !geometry.IsEmpty;
                        }

                        total++;
                        if (cells.Count == 0) Assert.That(any, Is.False);
                        if (any) filled++;
                    }
                }
            }

            TestContext.WriteLine($"Chunk: {total} (y 0..-384 m, 1.6 km²), dolu {filled} (%{100.0 * filled / total:F1})");
            Assert.That(filled, Is.GreaterThan(0).And.LessThan(total / 2));
        }

        [Test]
        public void Diagnostics_TreeMap_AndStatistics()
        {
            var source = new SiteStructureSource();
            int seed = SiteTestKit.Seed;
            var map = new StringBuilder();
            map.Append("Ağaç haritası, seed ").Append(seed).Append(" ([-6,6]², kuzey üstte)\n");
            map.Append("Hücre: ok = ebeveyn yönü (@ kök), harf = şaft (G dev çokgen, R dev dikdörtgen, m orta çokgen, r orta dikdörtgen), sayı = tier\n");
            map.Append("Bağlar: - | ağaç, = : ek bağlantı\n\n");
            int sites = 0, chambers = 0, deep = 0, extra = 0, cells = 0;
            var lengths = new List<double>();
            var kinds = new int[4];
            double depth = 0.0;
            for (int z = Range; z >= -Range; z--)
            {
                var row = new StringBuilder();
                var below = new StringBuilder();
                for (int x = -Range; x <= Range; x++)
                {
                    var c = new SiteCoord(x, z);
                    Site site = source.GetSite(seed, c);
                    sites++;
                    cells += site.Cells.Count;
                    chambers += site.Chambers.Count;
                    foreach (ChamberChain chain in site.Chambers) if (chain.HasSecond) deep++;
                    foreach (StructureCell trunk in site.Trunks) lengths.Add(2 * trunk.Rooms[0].HalfWidthMeters);
                    int kind = (int)site.Shape.Size * 2 + (int)site.Shape.Form;
                    kinds[kind]++;
                    depth += site.Shape.DepthMeters;

                    char arrow = !site.HasParent ? '@' : "><^v"[ArrowIndex(site.ParentDirection)];
                    row.Append(arrow).Append("GRmr"[kind]).Append(site.Tier.ToString().PadLeft(2));
                    row.Append(x < Range ? LinkChar(site, SiteDirection.East, '-', '=') : ' ');
                    below.Append(LinkChar(site, SiteDirection.South, " | ", " : ")).Append("  ");
                    foreach (SiteLink link in site.Links) if (link.IsOwned && !link.IsTree) extra++;
                }

                map.Append(row).Append('\n');
                if (z > -Range) map.Append(below).Append('\n');
            }

            lengths.Sort();
            double sum = 0.0;
            foreach (double l in lengths) sum += l;
            map.Append('\n');
            map.Append($"Site {sites}, hücre {cells} (site başına {cells / (double)sites:F1})\n");
            map.Append($"Şaft: dev çokgen (G) {kinds[0]}, dev dikdörtgen (R) {kinds[1]}, orta çokgen (m) {kinds[2]}, orta dikdörtgen (r) {kinds[3]}; ortalama derinlik {depth / sites:F0} m\n");
            map.Append($"Oda kolu: site başına {chambers / (double)sites:F2}, iki odalı {deep} (%{100.0 * deep / Math.Max(1, chambers):F0})\n");
            map.Append($"Trunk: {lengths.Count} (ek bağlantı {extra}), iç uzunluk en kısa {lengths[0]:F1} m, " +
                       $"ortalama {sum / lengths.Count:F1} m, en uzun {lengths[lengths.Count - 1]:F1} m\n");
            TestContext.WriteLine(map.ToString());
            Assert.That(map.ToString(), Does.Contain("@G 0"));
        }

        private static int ArrowIndex(SiteDirection direction) =>
            direction == SiteDirection.East ? 0 : direction == SiteDirection.West ? 1 : direction == SiteDirection.North ? 2 : 3;

        private static string LinkChar(Site site, SiteDirection direction, string tree, string extra)
        {
            foreach (SiteLink link in site.Links)
            {
                if (link.Direction == direction) return link.IsTree ? tree : extra;
            }

            return new string(' ', tree.Length);
        }

        private static char LinkChar(Site site, SiteDirection direction, char tree, char extra) =>
            LinkChar(site, direction, tree.ToString(), extra.ToString())[0];
    }
}
