using System;
using System.Collections.Generic;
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
    /// Yıkım ve oda takımlarının kabulü (DESIGN.md bölüm 23), 10 seed: kopuksuz moloz yok, yıkıntının iki yanı bağlı, odada
    /// kapı önü ve 1.2 m yol açık, delik yalnızca çizimde.
    /// </summary>
    public sealed class DestructionTests
    {
        private const double Eps = 1e-3, DoorClear = 1.5, RoomLane = 1.2;
        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };
        private KitSet kit;
        private Aabb[] bounds;
        private GrowthCatalog catalog;

        [OneTimeSetUp]
        public void Load()
        {
            kit = AssetDatabase.LoadAssetAtPath<KitSet>("Assets/_Project/Models/Kit/Koridor_Kiti.asset");
            bounds = Array.ConvertAll((KitPart[])Enum.GetValues(typeof(KitPart)), p =>
            {
                Bounds b = kit.BoundsOf(p);
                return new Aabb(new Vec3(b.min.x, b.min.y, b.min.z), new Vec3(b.max.x, b.max.y, b.max.z));
            });
            catalog = SceneModules.LoadFacilityCatalog(out _);
        }

        [Test]
        public void TenSeeds_RubbleHasBreach_HolesMatchCraters()
        {
            var problems = new List<string>();
            int rubble = 0, craters = 0, tipped = 0, movable = 0;
            foreach (int seed in Seeds)
            {
                WorldLedger ledger = Grow(seed, 500).Ledger;
                var planner = new KitPlanner(new KitHistory(seed, ledger, kit.BuildTable()));
                foreach (StructureCell cell in CellsOf(ledger))
                {
                    KitPlan plan = planner.Plan(cell);
                    string where = $"seed {seed} {cell}";
                    List<KitPlacement> breaches = plan.Placements.Where(p => p.Part == KitPart.Tavan_Krater_A || p.Part == KitPart.Tavan_Krater_B || p.Part == KitPart.Duvar_Krater).ToList();
                    List<KitPlacement> broken = plan.Placements.Where(p => p.Part == KitPart.Kolon_Govde_Kirik || p.Part == KitPart.Kiris_Orta_Kirik).ToList();
                    craters += breaches.Count;
                    movable += plan.Placements.Count(p => KitPlan.IsMovable(p.Part));
                    tipped += plan.Placements.Count(p => KitPlan.IsMovable(p.Part) && p.Mount != KitMount.Upright);
                    if (plan.Holes.Length != breaches.Count) problems.Add($"{where}: {plan.Holes.Length} delik, {breaches.Count} krater");
                    foreach (KitPlacement p in plan.Placements.Where(p => p.Part == KitPart.Moloz_Yigin))
                    {
                        rubble++;
                        if (!breaches.Concat(broken).Any(b => Flat(b.Position, p.Position) < 4.5)) problems.Add($"{where}: kopuksuz moloz {p}");
                    }

                    foreach (KitPlacement crater in breaches)
                    {
                        Aabb box = crater.BoundsOf(bounds[(int)crater.Part]).Expanded(-0.02);
                        foreach (KitPlacement p in plan.Placements)
                        {
                            bool isFixed = p.Part == KitPart.Kiris_Orta || p.Part == KitPart.Kiris_Uc || p.Part == KitPart.Kiris_Orta_Kirik || p.Part == KitPart.Lamba_Floresan || p.Part == KitPart.Kanal_Duz ||
                                p.Part == KitPart.Kanal_Agiz || p.Part == KitPart.Kablo_Tava || p.Part == KitPart.Boru_Duz || p.Part == KitPart.Izgara || p.Part == KitPart.Fan_Govde || p.Part == KitPart.Tutamak_Duz;
                            if (isFixed && WorldLedger.Intersect(box, p.BoundsOf(bounds[(int)p.Part]), Eps)) problems.Add($"{where}: {crater} ile {p} çakışıyor");
                        }

                        foreach (Aabb front in Fronts(cell)) if (WorldLedger.Intersect(box, front, Eps) && crater.Part == KitPart.Duvar_Krater) problems.Add($"{where}: açıklıkta {crater}");
                    }
                }
            }

            TestContext.WriteLine($"{rubble} moloz, {craters} kopuk, {movable} oynar eşya ({tipped} devrik)");
            Assert.That(problems, Is.Empty, $"{problems.Count} sorun:\n" + string.Join("\n", problems.Take(20)));
            Assert.That(rubble * tipped, Is.GreaterThan(0));
        }

        [Test]
        public void TenSeeds_CollapseIsSealed_BothSidesConnect_NoLock()
        {
            int all = 0;
            var problems = new List<string>();
            var rows = new SortedDictionary<string, int>();
            foreach (int seed in Seeds)
            {
                GrowthEngine engine = Grow(seed, 2000);
                WorldLedger ledger = engine.Ledger;
                FacilityState state = ledger.Facility;
                var planner = new KitPlanner(new KitHistory(seed, ledger, kit.BuildTable()));
                foreach (GrowthPiece piece in ledger.Pieces.ToArray())
                {
                    if (!FacilityCollapse.TryFind(state, piece, out ulong id, out _, out _)) continue;

                    all++;
                    StructureCell cell = piece.Cells.First(c => c.Id == id);
                    string where = $"seed {seed} {cell}", area = planner.History.ContextOf(cell).Piece.AreaId;
                    rows[area] = rows.TryGetValue(area, out int count) ? count + 1 : 1;
                    KitPlan plan = planner.Plan(cell);
                    KitPlacement pile = plan.Placements.FirstOrDefault(p => p.Part >= KitPart.Cokme_3x3 && p.Part <= KitPart.Cokme_5x4);
                    Aabb inner = InnerOf(cell);
                    bool alongX = inner.Max.X - inner.Min.X >= inner.Max.Z - inner.Min.Z;
                    if (!plan.Colliders.Any(b => Covers(b, inner, alongX))) problems.Add($"{where}: kesit kapalı değil");
                    double at = alongX ? pile.Position.X : pile.Position.Z, low = alongX ? inner.Min.X : inner.Min.Z, high = alongX ? inner.Max.X : inner.Max.Z;
                    if (at - 2.9 - low < 5.9 || high - at - 2.9 < 5.9 || high - low < 23.5 - Eps) problems.Add($"{where}: uca yakın ya da kısa koridor");

                    // İki kapı da açılır; arkaları aynı baypasa bağlıdır.
                    GrowthSocket[] doors = piece.Sockets.Where(s => s.Id != piece.Entry?.SocketId && state.TryGetDoor(s.Id, out FacilityDoor d) && d.Role == DoorRole.Bypass).ToArray();
                    if (doors.Length != 2)
                    {
                        problems.Add($"{where}: {doors.Length} baypas kapısı");
                        continue;
                    }

                    var behind = new List<int>();
                    foreach (GrowthSocket s in doors)
                    {
                        StructureCell own = ledger.Pieces[piece.Index].Cells.First(c => c.Id == s.CellId);
                        if (!ledger.TryGetEntry(s.Id, out LedgerEntry _)) engine.Open(own, Enumerable.Range(0, own.Portals.Count).First(i => own.Portals[i].DoorId == s.Id));
                        if (!ledger.TryGetEntry(s.Id, out LedgerEntry entry) || entry.Outcome == GrowthOutcome.Locked) problems.Add($"{where}: baypas kilitli");
                        else if (ledger.TryGetPiece(ledger.CellBehind(entry, own.Id), out GrowthPiece other)) behind.Add(other.Index);
                    }

                    if (behind.Count != 2 || behind[0] != behind[1]) problems.Add($"{where}: iki yan bağlı değil ({string.Join(",", behind)})");
                }
            }

            TestContext.WriteLine($"{all} yıkıntı: " + string.Join(", ", rows.Select(r => $"{r.Key} {r.Value}")));
            Assert.That(problems, Is.Empty, $"{problems.Count} sorun:\n" + string.Join("\n", problems.Take(20)));
            Assert.That(all, Is.GreaterThan(0));
        }

        [Test]
        public void TenSeeds_RoomSets_KeepDoorsAndLaneClear()
        {
            var problems = new List<string>();
            var rows = new SortedDictionary<string, (int Rooms, int Parts)>();
            foreach (int seed in Seeds)
            {
                WorldLedger ledger = Grow(seed, 1000).Ledger;
                var planner = new KitPlanner(new KitHistory(seed, ledger, kit.BuildTable()));
                var last = new Dictionary<ulong, KitRoomSet>();
                foreach (GrowthPiece piece in ledger.Pieces.Where(p => !(p.Shape is FacilitySupportShape)))
                {
                    KitPieceState state = planner.History.ContextOf(piece.Cells[0]).Piece;
                    KitRoomSet set = state.RoomSet;
                    if (set == KitRoomSet.None) continue;

                    string where = $"seed {seed} {state.AreaId} {set} {piece.Cells[0]}";
                    if (piece.ModulePlacement != null) problems.Add($"{where}: modülün içinde");
                    if (ledger.Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info))
                    {
                        if (last.TryGetValue(info.Sector, out KitRoomSet before) && before == set) problems.Add($"{where}: aynı takım art arda");
                        last[info.Sector] = set;
                    }

                    foreach (StructureCell cell in piece.Cells)
                    {
                        KitPlan plan = planner.Plan(cell);
                        List<(KitPlacement P, Aabb Box)> floor = plan.Placements.Where(IsStanding).Select(p => (p, p.BoundsOf(bounds[(int)p.Part]))).ToList();
                        rows.TryGetValue($"{state.AreaId} {set}", out var row);
                        rows[$"{state.AreaId} {set}"] = (row.Rooms + 1, row.Parts + floor.Count);
                        if (floor.Count == 0) continue;

                        Aabb inner = InnerOf(cell);
                        List<Aabb> fronts = Fronts(cell);
                        for (int i = 0; i < floor.Count; i++)
                        {
                            if (!Contains(inner.Expanded(0.015), floor[i].Box)) problems.Add($"{where}: duvarın içinde {floor[i].P} {floor[i].Box}");
                            KitPart part = floor[i].P.Part;
                            bool leans = part == KitPart.Ilac_Dolabi || part == KitPart.Lavabo || part == KitPart.Radyator || part == KitPart.Rontgen_Panosu || part == KitPart.Dosya_Dolabi || part == KitPart.Metal_Dolap;
                            Vec3 back = floor[i].P.ToWorld(0, 0.5, 0.1);
                            if (leans && Contains(inner, new Aabb(back, back))) problems.Add($"{where}: arkası duvarda değil {floor[i].P}");
                            foreach (Aabb front in fronts) if (WorldLedger.Intersect(front, floor[i].Box, Eps)) problems.Add($"{where}: kapı önünde {floor[i].P} {floor[i].Box}, kapı {front}");
                            for (int k = i + 1; k < floor.Count; k++)
                            {
                                if (WorldLedger.Intersect(floor[i].Box, floor[k].Box, 0.012)) problems.Add($"{where}: {floor[i].P} ile {floor[k].P} çakışıyor");
                            }
                        }

                        if (!DoorsConnect(inner, fronts, floor.Select(f => f.Box).ToList())) problems.Add($"{where}: kapılar arasında {RoomLane} m yol yok");
                        if ((set == KitRoomSet.Surgery || set == KitRoomSet.Torture) && plan.Lamps.Any(l => l.Kind == KitLampKind.Tube && l.IsGlowing)) problems.Add($"{where}: tavan lambası yanıyor");
                    }
                }
            }

            foreach (var row in rows) TestContext.WriteLine($"{row.Key}: {row.Value.Rooms} oda, ortalama {row.Value.Parts / (double)row.Value.Rooms:F1} eşya");
            Assert.That(problems, Is.Empty, $"{problems.Count} sorun:\n" + string.Join("\n", problems.Take(20)));
            Assert.That(rows.Keys.Select(k => k.Split(' ')[1]).Distinct().Count(), Is.EqualTo(6), "altı takımın hepsi görülmeli");
        }

        [Test]
        public void Holes_CutOnlyDrawnMesh_ByTheirExactArea()
        {
            WorldLedger ledger = Grow(12345, 500).Ledger;
            var planner = new KitPlanner(new KitHistory(12345, ledger, kit.BuildTable()));
            var builder = new StructureGeometryBuilder { SeparateRails = true };
            int cells = 0;
            foreach (StructureCell cell in CellsOf(ledger))
            {
                KitHole[] holes = planner.Plan(cell).Holes;
                if (holes.Length == 0 || cells++ >= 40) continue;

                Aabb box = cell.Bounds.Expanded(1.0);
                var geometry = new StructureGeometry();
                builder.Build(cell, box, geometry);
                double walls = AreaOf(geometry.HasSplitParts ? geometry.RenderWalls : geometry.Walls, geometry.HasSplitParts ? geometry.RenderWallIndexCount : geometry.Walls.IndexCount);
                MeshBuffer plates = geometry.HasSplitParts ? geometry.RenderPlates : geometry.Plates;
                double ceiling = AreaOf(plates, plates.IndexCount), solid = Solid(geometry);
                geometry.CutHoles(holes, box);
                double wallHoles = holes.Where(h => h.Axis != 1).Sum(AreaOf), ceilingHoles = holes.Where(h => h.Axis == 1).Sum(AreaOf);
                Assert.That(walls - AreaOf(geometry.RenderWalls, geometry.RenderWallIndexCount), Is.EqualTo(wallHoles).Within(0.005), $"{cell}: duvar");
                Assert.That(ceiling - AreaOf(geometry.RenderPlates, geometry.RenderPlates.IndexCount), Is.EqualTo(ceilingHoles).Within(0.005), $"{cell}: tavan");
                Assert.That(Solid(geometry), Is.EqualTo(solid).Within(1e-3), $"{cell}: çarpışma değişti");
            }

            TestContext.WriteLine($"{cells} delikli hücre");
            Assert.That(cells, Is.GreaterThan(0));
        }

        private static double Solid(StructureGeometry g) => g.HasSplitParts
            ? AreaOf(g.CollisionWalls, g.CollisionWalls.IndexCount) + AreaOf(g.CollisionPlates, g.CollisionPlates.IndexCount)
            : AreaOf(g.Walls, g.Walls.IndexCount) + AreaOf(g.Plates, g.Plates.IndexCount);

        private static double AreaOf(KitHole hole)
        {
            Vec3 s = hole.Area.Max - hole.Area.Min;
            return hole.Axis == 0 ? s.Y * s.Z : hole.Axis == 1 ? s.X * s.Z : s.X * s.Y;
        }

        private static double AreaOf(MeshBuffer mesh, int count)
        {
            double sum = 0;
            for (int i = 0; i < count; i += 3)
            {
                MeshVertex a = mesh.Vertices[mesh.Indices[i]], b = mesh.Vertices[mesh.Indices[i + 1]], c = mesh.Vertices[mesh.Indices[i + 2]];
                sum += Vector3.Cross(new Vector3(b.X - a.X, b.Y - a.Y, b.Z - a.Z), new Vector3(c.X - a.X, c.Y - a.Y, c.Z - a.Z)).magnitude * 0.5;
            }

            return sum;
        }

        private static double Flat(Vec3 a, Vec3 b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        private static bool Covers(Aabb b, Aabb inner, bool alongX) => b.Min.Y <= inner.Min.Y + Eps && b.Max.Y >= inner.Max.Y - Eps &&
            (alongX ? b.Min.Z <= inner.Min.Z + Eps && b.Max.Z >= inner.Max.Z - Eps : b.Min.X <= inner.Min.X + Eps && b.Max.X >= inner.Max.X - Eps);

        // Odada yerde duran eşya: tavandakiler, yassı ızgara, masanın ve paletin üstündekiler sayılmaz.
        private bool IsStanding(KitPlacement p) => p.Part >= KitPart.Moloz_Yigin && p.Part != KitPart.Ampul_Ciplak && p.Part != KitPart.Monitor && p.Part != KitPart.Zemin_Gideri && p.Part != KitPart.Zincir_Kanca &&
            p.Part != KitPart.Ameliyat_Lambasi && p.Part != KitPart.Alarm_Govde && p.Part != KitPart.Alarm_Kafa && !(p.Part == KitPart.Koli && Math.Abs(p.Position.Y * 20 - Math.Round(p.Position.Y * 20)) > 1e-3);

        // 1.2 m'lik daire her kapının önünden ilk kapıya gidebiliyor mu (10 cm ızgara)?
        private static bool DoorsConnect(Aabb inner, List<Aabb> fronts, List<Aabb> boxes)
        {
            const double Step = 0.1, Radius = RoomLane / 2 - 0.08;
            int nx = (int)((inner.Max.X - inner.Min.X) / Step) + 1, nz = (int)((inner.Max.Z - inner.Min.Z) / Step) + 1;
            bool IsFree(int i, int k)
            {
                double x = inner.Min.X + i * Step, z = inner.Min.Z + k * Step;
                if (x < inner.Min.X + Radius || x > inner.Max.X - Radius || z < inner.Min.Z + Radius || z > inner.Max.Z - Radius) return false;
                foreach (Aabb b in boxes)
                {
                    double dx = Math.Max(0, Math.Max(b.Min.X - x, x - b.Max.X)), dz = Math.Max(0, Math.Max(b.Min.Z - z, z - b.Max.Z));
                    if (dx * dx + dz * dz < Radius * Radius) return false;
                }

                return true;
            }

            var seen = new bool[nx, nz];
            var open = new Queue<(int, int)>();
            (int, int) At(Aabb f) => ((int)(((f.Min.X + f.Max.X) / 2 - inner.Min.X) / Step), (int)(((f.Min.Z + f.Max.Z) / 2 - inner.Min.Z) / Step));
            if (fronts.Count == 0) return true;
            open.Enqueue(At(fronts[0]));
            seen[open.Peek().Item1, open.Peek().Item2] = true;
            while (open.Count > 0)
            {
                (int i, int k) = open.Dequeue();
                foreach ((int a, int b) in new[] { (i + 1, k), (i - 1, k), (i, k + 1), (i, k - 1) })
                {
                    if (a < 0 || b < 0 || a >= nx || b >= nz || seen[a, b] || !IsFree(a, b)) continue;
                    seen[a, b] = true;
                    open.Enqueue((a, b));
                }
            }

            return fronts.All(f => seen[At(f).Item1, At(f).Item2]);
        }

        private static List<Aabb> Fronts(StructureCell cell)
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
                Vec3 a = inside - side * (width / 2), b = inside + side * (width / 2) - forward * DoorClear + new Vec3(0, height, 0);
                result.Add(Aabb.Union(new Aabb(a, a), new Aabb(b, b)));
            }

            return result;
        }

        private static Aabb InnerOf(StructureCell cell)
        {
            PrismRoom room = cell.Rooms[0];
            Vec3[] inner = cell.GetFootprint(0).Inner.Take(room.SideCount).ToArray();
            return new Aabb(new Vec3(inner.Min(v => v.X), room.FloorYMeters, inner.Min(v => v.Z)), new Vec3(inner.Max(v => v.X), room.FloorYMeters + room.HeightMeters, inner.Max(v => v.Z)));
        }

        private static bool Contains(in Aabb a, in Aabb b) =>
            b.Min.X >= a.Min.X && b.Max.X <= a.Max.X && b.Min.Y >= a.Min.Y && b.Max.Y <= a.Max.Y && b.Min.Z >= a.Min.Z && b.Max.Z <= a.Max.Z;

        private static IEnumerable<StructureCell> CellsOf(WorldLedger ledger) => ledger.Pieces.Where(p => !(p.Shape is FacilitySupportShape)).SelectMany(p => p.Cells);

        private GrowthEngine Grow(int seed, int openings)
        {
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            source.UseGrowth(catalog);
            GrowthEngine engine = source.Growth(seed);
            new FacilityExplorer(engine).Open(openings, false);
            return engine;
        }
    }
}
