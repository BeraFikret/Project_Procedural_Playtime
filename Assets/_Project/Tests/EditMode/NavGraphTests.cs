using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Nav;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Sites.Layers;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Takipçinin yol ağı (DESIGN.md bölüm 24), 10 seed × 500 açılış: yürüyerek bağlı çözülmüş kapılar arasında yol var;
    /// yol çözülmemiş kapıdan, duvardan ve yıkıntıdan geçmez; ağ parça parça büyüyünce baştan kurulanla aynıdır; kayıt
    /// değişmez; bölünen arama tek seferlikle aynı sonucu verir.
    /// </summary>
    public sealed class NavGraphTests
    {
        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };

        [Test]
        public void TenSeeds_500Openings_GraphMatchesWorld()
        {
            GrowthCatalog catalog = SceneModules.LoadFacilityCatalog(out _);
            int doorsTotal = 0, collapses = 0, supports = 0, stairs = 0;
            double longest = 0.0;
            foreach (int seed in Seeds)
            {
                GrowthEngine plain = Engine(seed, catalog), engine = Engine(seed, catalog);
                new FacilityExplorer(plain).Open(500, seed % 2 == 0);

                // Ağ her 25 kapıda bir büyür; sonda baştan kurulanla karşılaştırılır.
                var nav = new NavGraphBuilder(engine.Ledger);
                var explorer = new FacilityExplorer(engine);
                var watch = new System.Diagnostics.Stopwatch();
                for (int i = 0; i < 20; i++)
                {
                    explorer.Open(25, seed % 2 == 0);
                    int version = engine.Ledger.Version;
                    while (!nav.IsCurrent)
                    {
                        watch.Restart();
                        nav.Sync(1, true);
                        longest = Math.Max(longest, watch.Elapsed.TotalMilliseconds);
                    }

                    Assert.That(engine.Ledger.Version, Is.EqualTo(version), "ağ kayda yazdı");
                }

                Assert.That(Text(engine.Ledger), Is.EqualTo(Text(plain.Ledger)), $"seed {seed}: ağ üretimi değiştirdi");
                var again = new NavGraphBuilder(engine.Ledger);
                again.Sync(int.MaxValue, true);
                AssertSame(nav.Graph, again.Graph);

                Check(seed, engine.Ledger, nav, ref doorsTotal, ref collapses);
                foreach (GrowthPiece piece in engine.Ledger.Pieces)
                {
                    if (piece.Shape is FacilitySupportShape) supports++;
                    if (piece.Shape is StairwellGrowthShape) stairs++;
                }
            }

            TestContext.WriteLine($"{doorsTotal} kapı, {collapses} yıkıntı, {stairs} merdiven, {supports} ayak; bir satırın ağa eklenmesi en uzun {longest:F2} ms");
            Assert.That(collapses, Is.GreaterThan(0), "yıkıntı hiç denenmedi");
            Assert.That(supports, Is.GreaterThan(0), "ayak hiç denenmedi");
        }

        private static void Check(int seed, WorldLedger ledger, NavGraphBuilder nav, ref int doorsTotal, ref int collapses)
        {
            NavGraph graph = nav.Graph;
            var boxes = new Dictionary<ulong, Aabb>();
            var pile = new Dictionary<ulong, (double X, double Z)>();
            boxes[FacilityEntranceLayer.HallId] = FacilityEntranceLayer.Hall.Bounds;
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                for (int c = 0; c < piece.CellIds.Length; c++) boxes[piece.CellIds[c]] = piece.Boxes[Math.Min(c, piece.Boxes.Length - 1)];
                if (FacilityCollapse.TryFind(ledger.Facility, piece, out ulong cell, out double x, out double z)) pile[cell] = (x, z);
            }

            collapses += pile.Count;

            // Bağımsız bağ hesabı: hücre (yıkıntılı koridorda iki yaka) bir düğüm, çözülmüş kapı bir bağ.
            var parent = new Dictionary<(ulong, int), (ulong, int)>();
            (ulong, int) Root((ulong, int) k)
            {
                if (!parent.TryGetValue(k, out (ulong, int) up)) parent[k] = up = k;
                return up.Equals(k) ? k : parent[k] = Root(up);
            }

            int SideOf(ulong cell, in Vec3 door)
            {
                if (!pile.TryGetValue(cell, out (double X, double Z) p)) return 0;
                Aabb b = boxes[cell];
                return (b.Max.X - b.Min.X >= b.Max.Z - b.Min.Z ? door.X > p.X : door.Z > p.Z) ? 1 : 0;
            }

            // Modülün kutuları içeriden bağlıdır.
            foreach (GrowthPiece piece in ledger.Pieces)
            {
                for (int c = 1; c < piece.CellIds.Length; c++) parent[Root((piece.CellIds[c], 0))] = Root((piece.CellIds[0], 0));
            }

            var nodes = new List<(int Node, ulong Cell, Vec3 At)>();
            var doorIds = new HashSet<ulong>();
            for (int n = 0; n < graph.NodeCount; n++)
            {
                if (!nav.TryGetDoor(n, out NavDoor door)) continue;

                Assert.That(ledger.TryGetEntry(door.DoorId, out LedgerEntry entry) && entry.Outcome != GrowthOutcome.Locked, $"seed {seed}: çözülmemiş kapı ağda");
                Assert.That(doorIds.Add(door.DoorId), "kapı iki kez");
                Vec3 at = graph.PositionOf(n);
                ulong behind = ledger.CellBehind(entry, door.Cell);
                parent[Root((door.Cell, SideOf(door.Cell, at)))] = Root((behind, SideOf(behind, at)));
                nodes.Add((n, door.Cell, at));
            }

            int decided = 0;
            foreach (LedgerEntry entry in ledger.Entries) if (entry.Outcome != GrowthOutcome.Locked) decided++;
            Assert.That(nodes.Count, Is.EqualTo(decided), $"seed {seed}: çözülmüş her kapı ağda değil");
            doorsTotal += nodes.Count;

            // Kenarlar: aynı hücrede ve hücrenin içinde; hücre yalnızca kapı eşiğinden değişir; yıkıntı kesilir.
            for (int a = 0; a < graph.NodeCount; a++)
            {
                for (int e = graph.FirstEdge(a); e >= 0; e = graph.NextEdge(e))
                {
                    int b = graph.EdgeTarget(e);
                    Vec3 p = graph.PositionOf(a), q = graph.PositionOf(b), d = q - p;
                    Assert.That(graph.EdgeLength(e), Is.EqualTo(Math.Sqrt(Vec3.Dot(d, d))).Within(1e-9));
                    if (graph.KindOf(a) == NavNodeKind.Door || graph.KindOf(b) == NavNodeKind.Door) continue;
                    if (graph.KindOf(a) == NavNodeKind.Opening || graph.KindOf(b) == NavNodeKind.Opening) continue;
                    Assert.That(graph.CellOf(a), Is.EqualTo(graph.CellOf(b)), "hücre kapısız değişti");

                    Aabb box = boxes[graph.CellOf(a)];
                    Assert.That(Inside(box, p) && Inside(box, q), $"seed {seed}: kenar hücrenin dışında: {graph.CellOf(a):X} {graph.KindOf(a)} {p.X:F2},{p.Y:F2},{p.Z:F2} → {graph.KindOf(b)} {q.X:F2},{q.Y:F2},{q.Z:F2}, kutu {box}");
                    if (!pile.TryGetValue(graph.CellOf(a), out (double X, double Z) at)) continue;

                    bool alongX = box.Max.X - box.Min.X >= box.Max.Z - box.Min.Z;
                    double from = alongX ? Math.Min(p.X, q.X) - at.X : Math.Min(p.Z, q.Z) - at.Z, to = alongX ? Math.Max(p.X, q.X) - at.X : Math.Max(p.Z, q.Z) - at.Z;
                    double half = FacilityCollapse.Half / 16.0;
                    Assert.That(to <= -half || from >= half, $"seed {seed}: kenar yıkıntıdan geçiyor ({from:F1}..{to:F1})");
                }
            }

            // Aynı kümedeki kapılar arasında yol var, ayrı kümedekiler arasında yok.
            var field = new NavSearch(graph);
            for (int i = 0; i < nodes.Count; i += Math.Max(1, nodes.Count / 12))
            {
                field.Begin(nodes[i].Node, -1, double.MaxValue);
                while (field.State == NavSearchState.Running) field.Step(1000);
                (ulong, int) root = Root((nodes[i].Cell, SideOf(nodes[i].Cell, nodes[i].At)));
                foreach ((int node, ulong cell, Vec3 at) in nodes)
                {
                    bool connected = Root((cell, SideOf(cell, at))).Equals(root);
                    Assert.That(!double.IsInfinity(field.DistanceTo(node)), Is.EqualTo(connected), $"seed {seed}: kapı {nodes[i].Node} → {node}, yürüyerek bağlı {connected}");
                }

                // A* (kareye 7 düğüm) tek seferlik uzaklıkla aynı; yolun uzunluğu da.
                ulong h = WorldHash.Mix64((ulong)(seed * 31 + i));
                int goal = nodes[(int)(h % (ulong)nodes.Count)].Node;
                var star = new NavSearch(graph);
                star.Begin(nodes[i].Node, goal, double.MaxValue);
                while (star.State == NavSearchState.Running) Assert.That(star.Step(7), Is.LessThanOrEqualTo(7));
                if (double.IsInfinity(field.DistanceTo(goal)))
                {
                    Assert.That(star.State, Is.EqualTo(NavSearchState.Failed));
                    continue;
                }

                Assert.That(star.DistanceTo(goal), Is.EqualTo(field.DistanceTo(goal)).Within(1e-6));
                var path = new List<int>();
                star.GetPath(path);
                double length = 0.0;
                for (int k = 1; k < path.Count; k++)
                {
                    double step = double.PositiveInfinity;
                    for (int e = graph.FirstEdge(path[k - 1]); e >= 0; e = graph.NextEdge(e)) if (graph.EdgeTarget(e) == path[k]) step = Math.Min(step, graph.EdgeLength(e));
                    length += step;
                }

                Assert.That(length, Is.EqualTo(star.DistanceTo(goal)).Within(1e-6));
            }
        }

        private static bool Inside(in Aabb b, in Vec3 p) =>
            p.X > b.Min.X + 0.2 && p.X < b.Max.X - 0.2 && p.Z > b.Min.Z + 0.2 && p.Z < b.Max.Z - 0.2 && p.Y > b.Min.Y - 0.01 && p.Y < b.Max.Y;

        private static void AssertSame(NavGraph a, NavGraph b)
        {
            Assert.That(a.NodeCount, Is.EqualTo(b.NodeCount));
            Assert.That(a.EdgeCount, Is.EqualTo(b.EdgeCount));
            for (int i = 0; i < a.NodeCount; i++)
            {
                Vec3 d = a.PositionOf(i) - b.PositionOf(i);
                Assert.That(Vec3.Dot(d, d), Is.EqualTo(0.0), $"düğüm {i}");
            }
        }

        private static GrowthEngine Engine(int seed, GrowthCatalog catalog)
        {
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            source.UseGrowth(catalog);
            return source.Growth(seed);
        }

        private static string Text(WorldLedger ledger)
        {
            var writer = new StringWriter();
            ledger.Write(writer);
            return writer.ToString();
        }
    }
}
