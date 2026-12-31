using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEngine;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Koridor ve merdiven kitinin kabulü (DESIGN.md bölüm 20): 10 seed × 500 açılışın bütün parçaları sahnenin modül
    /// kütüphanesi ve gerçek kit modellerinin sınırlarıyla denetlenir.
    /// </summary>
    public sealed class KitAcceptanceTests
    {
        private const string KitPath = "Assets/_Project/Models/Kit/Koridor_Kiti.asset";
        private const int Openings = 500;
        private const double Slack = 0.05;
        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };

        private KitSet kit;
        private Aabb[] bounds;

        [OneTimeSetUp]
        public void LoadKit()
        {
            kit = AssetDatabase.LoadAssetAtPath<KitSet>(KitPath);
            Assert.That(kit, Is.Not.Null, $"{KitPath} yok; Kit Kur menüsü çalıştırılmalı");
            bounds = Array.ConvertAll((KitPart[])Enum.GetValues(typeof(KitPart)), p =>
            {
                Bounds b = kit.BoundsOf(p);
                return new Aabb(new Vec3(b.min.x, b.min.y, b.min.z), new Vec3(b.max.x, b.max.y, b.max.z));
            });
        }

        [Test]
        public void KitSet_IsValid() => Assert.That(kit.Validate(), Is.Empty);

        [Test]
        public void TenSeeds_500Openings_NothingBlocksOpenings_OrLeavesTheCell_AndRailsMatch()
        {
            GrowthCatalog catalog = SceneModules.LoadFacilityCatalog(out _);
            var problems = new List<string>();
            var perPart = new int[bounds.Length];
            int cells = 0, rails = 0, bareCorridors = 0, corridors = 0;
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Grow(seed, catalog, Openings);
                var planner = new KitPlanner(new KitHistory(seed, engine.Ledger, kit.BuildTable()));
                foreach (StructureCell cell in CellsOf(engine.Ledger).Prepend(ProjectProceduralPlaytime.Core.Sites.Layers.FacilityEntranceLayer.Hall))
                {
                    KitPlan plan = planner.Plan(cell);
                    cells++;
                    if (planner.History.ContextOf(cell).Coverage == KitCoverage.Corridor)
                    {
                        corridors++;
                        if (plan.Colliders.Count == 0) bareCorridors++;
                    }

                    Aabb inner = InnerOf(cell).Expanded(Slack);
                    List<Aabb> fronts = OpeningFronts(cell);
                    foreach (KitPlacement p in plan.Placements)
                    {
                        perPart[(int)p.Part]++;
                        Aabb box = p.BoundsOf(bounds[(int)p.Part]);
                        if (p.Part == KitPart.Lamba_Floresan_Bozuk && p.Mount != KitMount.Upright || p.Part == KitPart.Lamba_Tavan_Bozuk && p.Mount != KitMount.Ceiling)
                        {
                            problems.Add($"seed {seed} {cell}: kırık lambanın modeli duruşuna uymuyor {p}");
                        }

                        if (!Contains(inner, box)) problems.Add($"seed {seed} {cell}: hücre dışında {p} {box}");
                        if (Blocks(p.Part) && fronts.Any(f => WorldLedger.Intersect(f, box, 1e-3))) problems.Add($"seed {seed} {cell}: açıklık önünde {p}");
                    }

                    foreach (Aabb box in plan.Colliders)
                    {
                        if (box.Min.Y - inner.Min.Y < 0.5 && fronts.Any(f => WorldLedger.Intersect(f, box, 1e-3))) problems.Add($"seed {seed} {cell}: açıklık önünde kolon kutusu");
                    }

                    if (cell.Kind == CellKind.Stairwell) rails += CheckRails(seed, cell, plan, problems);
                }
            }

            TestContext.WriteLine($"{cells} hücre, {rails} korkuluk katısı; koridor hücresi {corridors}, çerçevesiz {bareCorridors}");
            for (int i = 0; i < perPart.Length; i++) TestContext.WriteLine($"  {(KitPart)i}: {perPart[i]}");
            Assert.That(problems, Is.Empty, $"{problems.Count} sorun:\n" + string.Join("\n", problems.Take(20)));
            Assert.That(rails, Is.GreaterThan(0));
            Assert.That(perPart[(int)KitPart.Lamba_Tavan_Bozuk], Is.GreaterThan(0), "kırık tavan lambası");
            Assert.That(perPart[(int)KitPart.Lamba_Floresan_Bozuk], Is.GreaterThan(0), "kırık duvar lambası");
        }

        [Test]
        public void SameSeedAndOrder_GiveTheSamePlans_AfterWriteReadAndMoreOpenings()
        {
            GrowthCatalog catalog = SceneModules.LoadFacilityCatalog(out _);
            foreach (int seed in new[] { 12345, 2024, -7 })
            {
                var engine = new SiteStructureSource(definition: WorldDefinition.Facility);
                engine.UseGrowth(catalog);
                GrowthEngine growth = engine.Growth(seed);
                var explorer = new FacilityExplorer(growth);
                explorer.Open(Openings, false);
                List<string> before = Describe(seed, growth.Ledger, int.MaxValue);
                Assert.That(Describe(seed, Grow(seed, catalog, Openings).Ledger, int.MaxValue), Is.EqualTo(before), "aynı seed ve sıra");

                var text = new StringWriter();
                growth.Ledger.Write(text);
                WorldLedger read = WorldLedger.Read(new StringReader(text.ToString()), catalog, growth.Ledger.Facility.Catalog);
                Assert.That(Describe(seed, read, int.MaxValue), Is.EqualTo(before), "Write/Read sonrası");

                int pieces = growth.Ledger.Pieces.Count;
                explorer.Open(200, false);
                Assert.That(growth.Ledger.Pieces.Count, Is.GreaterThan(pieces));
                Assert.That(Describe(seed, growth.Ledger, pieces), Is.EqualTo(before), "200 kapı daha açılınca");
            }
        }

        [Test]
        public void AverageWear_FollowsTheAreaOrder()
        {
            GrowthCatalog catalog = SceneModules.LoadFacilityCatalog(out _);
            var sum = new Dictionary<string, (long Wear, int Count, int Corridors, int Trays, int Pipes)>();
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Grow(seed, catalog, Openings);
                var history = new KitHistory(seed, engine.Ledger, kit.BuildTable());
                foreach (GrowthPiece piece in engine.Ledger.Pieces)
                {
                    KitPieceState state = history.Get(piece.Index);
                    sum.TryGetValue(state.AreaId, out var row);
                    bool corridor = piece.Shape is ModuleGrowthShape && history.ContextOf(piece.Cells[0]).Coverage == KitCoverage.Corridor;
                    sum[state.AreaId] = (row.Wear + state.Wear, row.Count + 1, row.Corridors + (corridor ? 1 : 0), row.Trays + (state.HasTray ? 1 : 0),
                        row.Pipes + (state.HasPipe ? 1 : 0));
                }
            }

            foreach (var row in sum)
            {
                TestContext.WriteLine($"{row.Key}: ortalama yıpranma {row.Value.Wear / (double)row.Value.Count:F1} ({row.Value.Count} parça); " +
                    $"{row.Value.Corridors} koridorda tava %{100.0 * row.Value.Trays / Math.Max(1, row.Value.Corridors):F0}, boru %{100.0 * row.Value.Pipes / Math.Max(1, row.Value.Corridors):F0}");
            }

            string[] order = { FacilityCatalog.HalkaAcik, FacilityCatalog.Personel, FacilityCatalog.Lojistik, FacilityCatalog.Gizli, FacilityCatalog.EskiTesis };
            double[] wear = Array.ConvertAll(order, a => sum[a].Wear / (double)sum[a].Count);
            for (int i = 1; i < wear.Length; i++) Assert.That(wear[i], Is.GreaterThan(wear[i - 1]), $"{order[i]} > {order[i - 1]}");
        }

        [Test]
        public void PlanTime_AveragesUnderPoint3Ms()
        {
            GrowthEngine engine = Grow(12345, SceneModules.LoadFacilityCatalog(out _), Openings);
            List<StructureCell> cells = CellsOf(engine.Ledger).ToList();
            var warm = new KitPlanner(new KitHistory(1, engine.Ledger, kit.BuildTable()));
            foreach (StructureCell cell in cells) warm.Plan(cell);

            var planner = new KitPlanner(new KitHistory(12345, engine.Ledger, kit.BuildTable()));
            double worst = 0, total = 0;
            foreach (StructureCell cell in cells)
            {
                long start = Stopwatch.GetTimestamp();
                planner.Plan(cell);
                double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                total += ms;
                worst = Math.Max(worst, ms);
            }

            TestContext.WriteLine($"{cells.Count} hücre: ortalama {total / cells.Count:F4} ms, en uzun {worst:F3} ms (parça kararları dahil)");
            Assert.That(total / cells.Count, Is.LessThanOrEqualTo(0.3));
        }

        private int CheckRails(int seed, StructureCell cell, KitPlan plan, List<string> problems)
        {
            int count = 0;
            foreach (ConvexSolid solid in cell.Solids)
            {
                if (!solid.IsRail) continue;

                count++;
                Aabb b = solid.Bounds;
                bool alongX = b.Max.X - b.Min.X >= b.Max.Z - b.Min.Z;
                double a0 = alongX ? b.Min.X : b.Min.Z, a1 = alongX ? b.Max.X : b.Max.Z;
                double across = alongX ? (b.Min.Z + b.Max.Z) / 2 : (b.Min.X + b.Max.X) / 2;
                double length = 0;
                foreach (KitPlacement p in plan.Placements)
                {
                    if (p.Part != KitPart.Korkuluk_Duz) continue;

                    double u = alongX ? p.Position.X : p.Position.Z, v = alongX ? p.Position.Z : p.Position.X;
                    bool parallel = alongX == (p.Turns % 2 == 0);
                    if (!parallel || Math.Abs(v - across) > 1e-3 || u < a0 || u > a1 || p.Position.Y < b.Min.Y - 1e-3 || p.Position.Y > b.Max.Y - 1.1 + 1e-3) continue;
                    length += p.ScaleX;
                }

                if (Math.Abs(length - (a1 - a0)) >= 0.01) problems.Add($"seed {seed} {cell}: korkuluk {b} {a1 - a0:F3} m, kit {length:F3} m");
            }

            return count;
        }

        private static bool Blocks(KitPart part) =>
            part <= KitPart.Kolon_Baslik || part == KitPart.Izgara || part >= KitPart.Kablo_Sarkan_A && part <= KitPart.Kablo_Sarkan_C;

        // Duvar açıklıklarının önü: açıklığın kendisi × odanın içine 1 m.
        private static List<Aabb> OpeningFronts(StructureCell cell)
        {
            var result = new List<Aabb>();
            foreach (CellPortal portal in cell.Portals)
            {
                PrismRoom room = cell.Rooms[portal.RoomIndex];
                if (portal.Kind == EdgeState.Open && !portal.IsExtraOpening()) continue;
                if (portal.IsExtraOpening() && room.ExtraOpenings[portal.Socket.OpeningIndex].IsHorizontal) continue;

                DoorPlacement.Get(cell, portal, out Vec3 origin, out Vec3 forward, out _, out double width, out double height);
                var side = new Vec3(forward.Z, 0, -forward.X);
                Vec3 inside = origin - forward * room.WallMeters;
                Vec3 a = inside - side * (width / 2), b = inside + side * (width / 2) - forward + new Vec3(0, height, 0);
                result.Add(Aabb.Union(new Aabb(a, a), new Aabb(b, b)));
            }

            return result;
        }

        private static Aabb InnerOf(StructureCell cell)
        {
            Aabb result = default;
            for (int i = 0; i < cell.Rooms.Count; i++)
            {
                PrismRoom room = cell.Rooms[i];
                foreach (Vec3 c in cell.GetFootprint(i).Inner.Take(room.SideCount))
                {
                    var box = new Aabb(new Vec3(c.X, room.FloorYMeters, c.Z), new Vec3(c.X, room.FloorYMeters + room.HeightMeters, c.Z));
                    result = result.Equals(default(Aabb)) ? box : Aabb.Union(result, box);
                }
            }

            return result;
        }

        private static bool Contains(in Aabb a, in Aabb b) =>
            b.Min.X >= a.Min.X && b.Max.X <= a.Max.X && b.Min.Y >= a.Min.Y && b.Max.Y <= a.Max.Y && b.Min.Z >= a.Min.Z && b.Max.Z <= a.Max.Z;

        private List<string> Describe(int seed, WorldLedger ledger, int maxPieces)
        {
            var planner = new KitPlanner(new KitHistory(seed, ledger, kit.BuildTable()));
            var lines = new List<string>();
            foreach (StructureCell cell in CellsOf(ledger, maxPieces))
            {
                KitPlan plan = planner.Plan(cell);
                lines.Add($"{cell.Id:X}: " + string.Join(" | ", plan.Placements) + $" # {plan.Colliders.Count} " +
                    string.Join(",", plan.Lamps.Select(l => l.IsBroken ? "b" : "s")));
            }

            return lines;
        }

        // Taşıyıcı ayak kitsizdir ve pahalı kurulur: atlanır.
        private static IEnumerable<StructureCell> CellsOf(WorldLedger ledger, int maxPieces = int.MaxValue) => ledger.Pieces.Take(maxPieces)
            .Where(p => !(p.Shape is FacilitySupportShape)).SelectMany(p => p.Cells);

        private static GrowthEngine Grow(int seed, GrowthCatalog catalog, int openings)
        {
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            source.UseGrowth(catalog);
            GrowthEngine engine = source.Growth(seed);
            new FacilityExplorer(engine).Open(openings, false);
            return engine;
        }
    }
}
