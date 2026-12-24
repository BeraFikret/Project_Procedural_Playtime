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
            return new Aabb(new Vec3(c.X - half, -400, c.Z - half), new Vec3(c.X + half, 100, c.Z + half));
        }

        [TestCaseSource(nameof(Seeds))]
        public void SpawnReachesEveryCell_AndTheRootReachesEveryShaftAndRoom(int seed)
        {
            var source = new SiteStructureSource();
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
            var source = new SiteStructureSource();
            StructureCell longest = null;
            foreach (SiteCoord coord in SiteTestKit.Square(3))
            {
                foreach (StructureCell trunk in source.GetSite(SiteTestKit.Seed, coord).Trunks)
                {
                    if (longest == null || trunk.Rooms[0].HalfWidthMeters > longest.Rooms[0].HalfWidthMeters) longest = trunk;
                }
            }

            double whole = RoomMath.BuildCell(longest).Area;
            double pieces = 0.0;
            int filled = 0;
            foreach (Chunk3Coord coord in RoomMath.ChunksAround(longest.Bounds))
            {
                TriangleSoup part = RoomMath.BuildCell(longest, Chunk3Math.BoundsOf(Settings, coord));
                pieces += part.Area;
                if (part.Triangles.Count > 0) filled++;
            }

            TestContext.WriteLine($"En uzun trunk {2 * longest.Rooms[0].HalfWidthMeters:F1} m: {filled} dolu parça, alan {whole:F1} m²");
            Assert.That(pieces, Is.EqualTo(whole).Within(1e-6 * whole));
            Assert.That(filled, Is.InRange(6, 20), "uzun koridor chunk'lara bölünür, bir hücre kalır");
        }

        [Test]
        public void Diagnostics_TreeMap_AndStatistics()
        {
            var source = new SiteStructureSource();
            int seed = SiteTestKit.Seed;
            var map = new StringBuilder();
            map.Append("Ağaç haritası, seed ").Append(seed).Append(" ([-6,6]², kuzey üstte)\n");
            map.Append("Hücre: ok = ebeveyn yönü (@ kök), harf = şaft çapı (a Ø64, b Ø128, c Ø256), sayı = tier\n");
            map.Append("Bağlar: - | ağaç, = : ek bağlantı\n\n");
            int sites = 0, chambers = 0, deep = 0, extra = 0, cells = 0;
            var lengths = new List<double>();
            var variants = new int[3];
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
                    variants[(int)site.Shape.Variant]++;
                    depth += site.Shape.DepthMeters;

                    char arrow = !site.HasParent ? '@' : "><^v"[ArrowIndex(site.ParentDirection)];
                    row.Append(arrow).Append("abc"[(int)site.Shape.Variant]).Append(site.Tier.ToString().PadLeft(2));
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
            map.Append($"Şaft: Ø64 {variants[0]}, Ø128 {variants[1]}, Ø256 {variants[2]}; ortalama derinlik {depth / sites:F0} m\n");
            map.Append($"Oda kolu: site başına {chambers / (double)sites:F2}, iki odalı {deep} (%{100.0 * deep / Math.Max(1, chambers):F0})\n");
            map.Append($"Trunk: {lengths.Count} (ek bağlantı {extra}), iç uzunluk en kısa {lengths[0]:F1} m, " +
                       $"ortalama {sum / lengths.Count:F1} m, en uzun {lengths[lengths.Count - 1]:F1} m\n");
            TestContext.WriteLine(map.ToString());
            Assert.That(map.ToString(), Does.Contain("@c 0"));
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
