using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Nav;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.World;
using UnityEngine;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Takipçinin aklı ve gerilimi (DESIGN.md bölüm 24), sahnesiz: 30 dakikalık yürüyüşte oyuncudan kopmaz, ağın dışına
    /// çıkmaz, görünmeden taşınır, hedefleri ayrıktır, aynı girdiyle aynı yolu yürür, süre bütçesine uyar; iz aralıkları alanın sınırları içindedir.
    /// </summary>
    public sealed class StalkerBrainTests
    {
        private const float Step = 0.05f;

        [Test]
        public void ThirtyMinutes_StaysNear_OnTheGraph_Apart_Deterministic_WithinBudget()
        {
            GrowthCatalog catalog = SceneModules.LoadFacilityCatalog(out _);
            var settings = ScriptableObject.CreateInstance<StalkerSettings>();
            foreach (int seed in new[] { 12345, 3, 99 })
            {
                var source = new SiteStructureSource(definition: WorldDefinition.Facility);
                source.UseGrowth(catalog);
                GrowthEngine engine = source.Growth(seed);
                new FacilityExplorer(engine).Open(300, true);
                var nav = new NavGraphBuilder(engine.Ledger);
                nav.Sync(int.MaxValue, true);
                foreach (string area in new[] { FacilityCatalog.Lojistik, FacilityCatalog.Gizli, FacilityCatalog.EskiTesis }) Walk(nav, settings, seed, area);
            }

            UnityEngine.Object.DestroyImmediate(settings);
        }

        private static void Walk(NavGraphBuilder nav, StalkerSettings settings, int seed, string area)
        {
            NavGraph graph = nav.Graph;
            Assert.That(settings.TryGetArea(area, out StalkerAreaData row));
            ulong playerCell = 0UL;
            StalkerPack pack = new StalkerPack(nav, settings, seed, c => c == playerCell), twin = new StalkerPack(nav, settings, seed, c => c == playerCell);
            var walker = new NavSearch(graph);
            var path = new List<int>();
            int at = 0, next = 0, step = 0, ticks = 0, follow = 0, moves = 0;
            Vector3 player = StalkerBrain.ToVector(graph.PositionOf(0)), forward = Vector3.right;
            var inState = new float[5];
            var last = new Vector3[StalkerPack.Most];
            var relocations = new int[StalkerPack.Most];
            var distances = new List<float>();
            float pause = 0f, near = 0f;
            double total = 0, longest = 0;
            var watch = new System.Diagnostics.Stopwatch();
            for (float time = 0f; time < 1800f; time += Step, ticks++)
            {
                // Oyuncu ağda en çok 60 m ötedeki bir düğüme 5 m/sn ile yürür, varınca yenisini seçer.
                pause -= Step;
                if (pause > 0f) { }
                else if (next >= path.Count)
                {
                    int goal = (int)(WorldHash.Mix64((ulong)(seed * 977 + step++)) % (ulong)graph.NodeCount);
                    walker.Begin(at, goal, 60.0);
                    while (walker.State == NavSearchState.Running) walker.Step(1000);
                    walker.GetPath(path);
                    next = 0;
                    pause = step % 3 * 15f; // Arada bir odada oyalanır.
                }
                else
                {
                    Vector3 target = StalkerBrain.ToVector(graph.PositionOf(path[next]));
                    if ((target - player).sqrMagnitude > 0.01f) forward = (target - player).normalized;
                    player = Vector3.MoveTowards(player, target, 5f * Step);
                    if (player == target) at = path[next++];
                }

                playerCell = graph.CellOf(at);
                var view = new StalkerView { Position = player + Vector3.up, Forward = forward, Cell = playerCell, IsEvent = time % 600f > 560f, Row = row };
                watch.Restart();
                pack.Tick(Step, view, row.Count);
                double ms = watch.Elapsed.TotalMilliseconds;
                total += ms;
                longest = Math.Max(longest, ms);
                twin.Tick(Step, view, row.Count);
                if (time > 30f) Assert.That(pack.Count, Is.EqualTo(row.Count), $"{area}: sayı");
                distances.Add(pack.NearestDistance);
                if (pack.NearestDistance < row.Retreat - 3f) near += Step;

                int following = 0;
                for (int i = 0; i < StalkerPack.Most; i++)
                {
                    StalkerBrain brain = pack[i];
                    Assert.That(twin[i].Position, Is.EqualTo(brain.Position), "aynı girdi, başka yol");
                    if (!brain.IsActive || !brain.IsPlaced) continue;

                    inState[(int)brain.State] += Step;
                    if (brain.State == StalkerState.Takip) following++;
                    for (int j = 0; j < i; j++)
                    {
                        if (pack[j].GoalNode < 0 || brain.GoalNode < 0) continue;
                        Assert.That(Vector3.Distance(StalkerBrain.ToVector(graph.PositionOf(pack[j].GoalNode)), StalkerBrain.ToVector(graph.PositionOf(brain.GoalNode))), Is.GreaterThanOrEqualTo(settings.GoalSpacing - 0.01f), "hedefler yakın");
                    }

                    if (brain.Relocations != relocations[i])
                    {
                        relocations[i] = brain.Relocations;
                        moves++;
                        Assert.That(Vector3.Distance(brain.Position, player), Is.GreaterThan(row.Retreat), "yakına taşındı");
                        Assert.That(brain.Cell, Is.Not.EqualTo(playerCell), "görünen yere taşındı");
                    }
                    else
                    {
                        Assert.That(Vector3.Distance(brain.Position, last[i]), Is.LessThanOrEqualTo(row.Speed.y * Step + 1e-3f), "sıçradı");
                        Vector3 a = StalkerBrain.ToVector(graph.PositionOf(brain.FromNode)), b = StalkerBrain.ToVector(graph.PositionOf(brain.ToNode));
                        Assert.That(Vector3.Distance(a, brain.Position) + Vector3.Distance(brain.Position, b), Is.EqualTo(Vector3.Distance(a, b)).Within(0.01f), "kenarın dışında");
                        Assert.That(brain.FromNode == brain.ToNode || AreJoined(graph, brain.FromNode, brain.ToNode), "kenar yok");
                    }

                    last[i] = brain.Position;
                }

                Assert.That(following, Is.LessThanOrEqualTo(1), "aynı anda iki takip");
                follow += following;
            }

            distances.Sort();
            float median = distances[distances.Count / 2];
            TestContext.WriteLine($"seed {seed} {area}: {graph.NodeCount} düğüm, {row.Count} takipçi; en yakının ağ mesafesi ortanca {median:F1} m, %90 {distances[distances.Count * 9 / 10]:F1} m; " +
                $"uzak {inState[0]:F0}, takip {inState[1]:F0}, önde {inState[2]:F0}, çekilme {inState[3]:F0}, olay {inState[4]:F0} sn; çok yakın {near:F1} sn, taşınma {moves}; ortalama {total / ticks:F4} ms, en uzun {longest:F3} ms");
            Assert.That(inState[1] > 0f && inState[2] > 0f && inState[3] > 0f, "bir durum hiç yaşanmadı");
            if (area != FacilityCatalog.Lojistik) Assert.That(median, Is.LessThan(35f), "oyuncudan koptu");
            Assert.That(total / ticks, Is.LessThanOrEqualTo(0.3), "ortalama süre");
        }

        private static bool AreJoined(NavGraph graph, int a, int b)
        {
            for (int e = graph.FirstEdge(a); e >= 0; e = graph.NextEdge(e)) if (graph.EdgeTarget(e) == b) return true;
            return false;
        }

        [Test]
        public void FloorPlan_NeedsLaneOf120()
        {
            var room = new FloorBox(0, 0, 8, 6);
            var doors = new[] { new FloorPoint(0.7, 3), new FloorPoint(7.3, 3) };
            var plan = new FloorPlan();
            Assert.That(plan.Connects(room, new FloorBox[0], doors, 0.6), "boş oda");
            Assert.That(plan.Connects(room, new[] { new FloorBox(3.5, 0, 4.5, 4.9) }, doors, 0.6), Is.False, "1.1 m'lik aralık");
            Assert.That(plan.Connects(room, new[] { new FloorBox(3.5, 0, 4.5, 4.2) }, doors, 0.6), "1.8 m'lik aralık");
            Assert.That(plan.Connects(room, new[] { new FloorBox(6.5, 2, 7.5, 4) }, doors, 0.6), Is.False, "kapının önü dolu");
        }

        [Test]
        public void Tension_KeepsAreaLimits_QuietStart_NeverTwiceTheSame()
        {
            var settings = ScriptableObject.CreateInstance<StalkerSettings>();
            foreach ((string area, int access, float least, float most, int kinds) in new[]
            {
                (FacilityCatalog.HalkaAcik, 0, 0f, 0f, 0), (FacilityCatalog.Personel, 1, 0f, 0f, 0), (FacilityCatalog.Lojistik, 2, 150f, 300f, 2),
                (FacilityCatalog.UstDuzey, 3, 100f, 200f, 4), (FacilityCatalog.Gizli, 4, 45f, 100f, 5), (FacilityCatalog.EskiTesis, 5, 30f, 70f, 5),
            })
            {
                var clock = new TraceClock();
                var tension = new StalkerTension(settings, clock, 7);
                float last = -1f, time = 0f, shortest = float.MaxValue, longest = 0f;
                int count = 0;
                var used = new HashSet<StalkerTraceKind>();
                for (; time < 7200f; time += 0.25f)
                {
                    clock.Skip(0.25f);
                    tension.Tick(0.25f, area, access, time % 500f > 480f);
                    Assert.That(tension.Value, Is.InRange(0f, 100f));
                    if (!tension.IsDue) continue;

                    Assert.That(settings.TryGetArea(area, out StalkerAreaData row) && time >= row.QuietSeconds - 1f, $"{area}: girişte iz");
                    StalkerTraceKind before = tension.Last;
                    Assert.That(tension.Pick(out StalkerTraceKind[] order), Is.GreaterThan(0));
                    Assert.That(order[0], Is.Not.EqualTo(before), "aynı tür art arda");
                    Assert.That(row.Allows(order[0]), $"{area}: {order[0]} yasak");
                    tension.OnTrace(order[0]);
                    used.Add(order[0]);
                    count++;
                    if (last >= 0f)
                    {
                        shortest = Mathf.Min(shortest, time - last);
                        longest = Mathf.Max(longest, time - last);
                    }

                    last = time;
                }

                TestContext.WriteLine($"{area}: 2 saatte {count} iz, ara {shortest:F0}-{longest:F0} sn, {used.Count} tür");
                Assert.That(used.Count, Is.EqualTo(kinds), area);
                if (kinds == 0) continue;
                Assert.That(shortest, Is.GreaterThanOrEqualTo(least - 0.3f), area);
                Assert.That(longest, Is.LessThanOrEqualTo(most + 0.3f), area);
            }

            UnityEngine.Object.DestroyImmediate(settings);
        }
    }
}
