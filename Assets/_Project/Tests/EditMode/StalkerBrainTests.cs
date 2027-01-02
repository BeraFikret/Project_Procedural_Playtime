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
    /// Takipçinin aklı ve gerilimi (DESIGN.md bölüm 24), sahnesiz: 30 dakikalık yürüyüşte ağın dışına çıkmaz, ışınlanması
    /// uzaktadır, aynı girdiyle aynı yolu yürür, süre bütçesine uyar; iz aralıkları alanın sınırları içindedir.
    /// </summary>
    public sealed class StalkerBrainTests
    {
        private const float Step = 0.05f;

        [Test]
        public void ThirtyMinutes_WalksOnlyOnTheGraph_Deterministic_WithinBudget()
        {
            GrowthCatalog catalog = SceneModules.LoadFacilityCatalog(out _);
            foreach (int seed in new[] { 12345, 3, 99 })
            {
                var source = new SiteStructureSource(definition: WorldDefinition.Facility);
                source.UseGrowth(catalog);
                GrowthEngine engine = source.Growth(seed);
                new FacilityExplorer(engine).Open(300, true);
                var nav = new NavGraphBuilder(engine.Ledger);
                nav.Sync(int.MaxValue, true);
                NavGraph graph = nav.Graph;
                StalkerBrain brain = new StalkerBrain(nav, seed, _ => false), twin = new StalkerBrain(nav, seed, _ => false);

                var walker = new NavSearch(graph);
                var path = new List<int>();
                int at = 0, next = 0, step = 0, relocations = 0;
                Vector3 player = StalkerBrain.ToVector(graph.PositionOf(0)), forward = Vector3.right, last = Vector3.zero;
                var inState = new float[5];
                float pause = 0f, eventNear = 0f, placed = 0f, followOk = 0f, near = 0f;
                double total = 0.0, longest = 0.0;
                int ticks = 0;
                var watch = new System.Diagnostics.Stopwatch();
                for (float time = 0f; time < 1800f; time += Step, ticks++)
                {
                    // Oyuncu ağda en çok 60 m ötedeki bir düğüme 3 m/sn ile yürür, varınca yenisini seçer.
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
                        player = Vector3.MoveTowards(player, target, 3f * Step);
                        if (player == target) at = path[next++];
                    }

                    var view = new StalkerView { Position = player + Vector3.up, Forward = forward, Cell = graph.CellOf(at), IsEvent = time % 600f > 560f };
                    watch.Restart();
                    brain.Tick(Step, view);
                    double ms = watch.Elapsed.TotalMilliseconds;
                    total += ms;
                    longest = Math.Max(longest, ms);
                    twin.Tick(Step, view);
                    Assert.That(twin.Position, Is.EqualTo(brain.Position), "aynı girdi, başka yol");
                    if (!brain.IsPlaced) continue;

                    placed += Step;
                    inState[(int)brain.State] += Step;
                    if (brain.State == StalkerState.Takip && brain.NetDistance >= 12f && brain.NetDistance <= 40f) followOk += Step;
                    if (brain.State == StalkerState.Olay && brain.NetDistance >= 12f && brain.NetDistance <= 18.5f) eventNear += Step;
                    if (brain.NetDistance < 8f) near += Step;
                    if (brain.Relocations != relocations)
                    {
                        relocations = brain.Relocations;
                        Assert.That(Vector3.Distance(brain.Position, player), Is.GreaterThan(38f), "yakına taşındı");
                    }
                    else
                    {
                        Assert.That(Vector3.Distance(brain.Position, last), Is.LessThanOrEqualTo(StalkerBrain.FastSpeed * Step + 1e-3f), "sıçradı");
                        Vector3 a = StalkerBrain.ToVector(graph.PositionOf(brain.FromNode)), b = StalkerBrain.ToVector(graph.PositionOf(brain.ToNode));
                        Assert.That(Vector3.Distance(a, brain.Position) + Vector3.Distance(brain.Position, b), Is.EqualTo(Vector3.Distance(a, b)).Within(0.01f), "kenarın dışında");
                        Assert.That(brain.FromNode == brain.ToNode || AreJoined(graph, brain.FromNode, brain.ToNode), "kenar yok");
                    }

                    last = brain.Position;
                }

                TestContext.WriteLine($"seed {seed}: {graph.NodeCount} düğüm, yerleşik {placed:F0} sn; uzak {inState[0]:F0}, takip {inState[1]:F0} ({followOk:F0} sn 12-40 m'de), önde {inState[2]:F0}, çekilme {inState[3]:F0}, olay {inState[4]:F0} ({eventNear:F0} sn 12-18 m'de); " +
                    $"8 m'den yakın {near:F1} sn, taşınma {relocations}; ortalama {total / ticks:F4} ms, en uzun {longest:F3} ms");
                Assert.That(placed, Is.GreaterThan(1200f), "çoğu zaman yerleşemedi");
                Assert.That(inState[1] > 0f && inState[2] > 0f && inState[3] > 0f, "bir durum hiç yaşanmadı");
                Assert.That(followOk, Is.GreaterThan(0.5f * inState[1]), "takipte 12-40 m'de kalmıyor");
                Assert.That(eventNear, Is.GreaterThan(0.3f * inState[4]), "elektrik olayına yaklaşmıyor");
                Assert.That(total / ticks, Is.LessThanOrEqualTo(0.2), "ortalama süre");
            }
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
                (FacilityCatalog.HalkaAcik, 0, 0f, 0f, 0), (FacilityCatalog.Personel, 1, 0f, 0f, 0), (FacilityCatalog.Lojistik, 2, 180f, 360f, 2),
                (FacilityCatalog.UstDuzey, 3, 120f, 240f, 4), (FacilityCatalog.Gizli, 4, 70f, 160f, 5), (FacilityCatalog.EskiTesis, 5, 45f, 110f, 5),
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

                    Assert.That(time, Is.GreaterThanOrEqualTo(59f), $"{area}: ilk 60 saniyede iz");
                    StalkerTraceKind before = tension.Last;
                    Assert.That(tension.Pick(out StalkerTraceKind[] order), Is.GreaterThan(0));
                    Assert.That(order[0], Is.Not.EqualTo(before), "aynı tür art arda");
                    Assert.That(settings.TryGetArea(area, out StalkerAreaData row) && row.Allows(order[0]), $"{area}: {order[0]} yasak");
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
