using System;
using System.Collections.Generic;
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
    /// Kit 2 ve suyun kabulü (DESIGN.md bölüm 22): 10 seed × 500 açılış. Kit 1 kararları aynı kalır; eşya kapı önüne ve
    /// 1.4 m'lik yürüme yoluna girmez, çakışmaz.
    /// </summary>
    public sealed class KitDecorTests
    {
        private const int Openings = 500;
        private const double DoorClear = 1.5, Lane = 1.4, Eps = 1e-3;
        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };

        // Yatak yalnızca Eski Tesis'te durur; o da 500 açılışta her seed'de çıkmaz: ardışık 10 seed daha denetlenir.
        private static readonly int[] MoreSeeds = { 1000, 1001, 1002, 1003, 1004, 1005, 1006, 1007, 1008, 1009 };

        private KitSet kit;
        private Aabb[] bounds;
        private GrowthCatalog catalog;

        [OneTimeSetUp]
        public void Load()
        {
            kit = AssetDatabase.LoadAssetAtPath<KitSet>("Assets/_Project/Models/Kit/Koridor_Kiti.asset");
            Assert.That(kit, Is.Not.Null);
            bounds = Array.ConvertAll((KitPart[])Enum.GetValues(typeof(KitPart)), p =>
            {
                Bounds b = kit.BoundsOf(p);
                return new Aabb(new Vec3(b.min.x, b.min.y, b.min.z), new Vec3(b.max.x, b.max.y, b.max.z));
            });
            catalog = SceneModules.LoadFacilityCatalog(out _);
        }

        [Test]
        public void TenSeeds_Kit1DecisionsStayIdentical()
        {
            int cells = 0, bulbs = 0;
            foreach (int seed in Seeds)
            {
                WorldLedger ledger = Grow(seed, out _).Ledger;
                var with = new KitPlanner(new KitHistory(seed, ledger, kit.BuildTable()));
                var without = new KitPlanner(new KitHistory(seed, ledger, kit.BuildTable(_ => KitDecorRule.None)));
                foreach (StructureCell cell in CellsOf(ledger))
                {
                    // Ameliyathane ve işkence odasının tavan lambaları takımındır (bölüm 23).
                    KitRoomSet set = with.History.ContextOf(cell).Piece.RoomSet;
                    if (set == KitRoomSet.Surgery || set == KitRoomSet.Torture) continue;

                    KitPlan a = without.Plan(cell), b = with.Plan(cell);
                    cells++;

                    // Ampul, floresanın yerine aynı noktaya gelir; durumu da aynıdır.
                    List<string> kit1 = b.Placements.Where(p => p.Part <= KitPart.Korkuluk_Uc || p.Part == KitPart.Ampul_Ciplak)
                        .Select(p => p.Part == KitPart.Ampul_Ciplak ? new KitPlacement(KitPart.Lamba_Floresan, p.Position, p.Turns).ToString() : p.ToString()).ToList();
                    bulbs += b.Placements.Count(p => p.Part == KitPart.Ampul_Ciplak);
                    Assert.That(kit1, Is.EqualTo(a.Placements.Where(p => p.Part <= KitPart.Korkuluk_Uc).Select(p => p.Part == KitPart.Lamba_Floresan || p.Part == KitPart.Lamba_Tavan_Bozuk ? Plain(p, b) : p.ToString())), $"seed {seed} {cell}");
                    bool isCollapsed = a.Placements.Any(p => p.Part >= KitPart.Cokme_3x3 && p.Part <= KitPart.Cokme_5x4); // Yıkıntının kutuları (bölüm 23) en sondadır.
                    if (!isCollapsed) Assert.That(b.Colliders.Take(a.Colliders.Count), Is.EqualTo(a.Colliders), $"seed {seed} {cell}: kutular");
                    Assert.That(b.Lamps.Take(a.Lamps.Count).Select(l => l.State), Is.EqualTo(a.Lamps.Select(l => l.State)), $"seed {seed} {cell}: lamba durumları");
                    Assert.That(a.Waters, Is.Empty);
                }
            }

            TestContext.WriteLine($"{cells} hücre, {bulbs} ampul");
            Assert.That(bulbs, Is.GreaterThan(0));
        }

        // Ampulle değişen lambada yalnızca yer karşılaştırılır (ampulün duruşu kendinindir).
        private static string Plain(in KitPlacement p, KitPlan other)
        {
            Vec3 at = p.Position;
            foreach (KitPlacement o in other.Placements)
            {
                if (o.Part == KitPart.Ampul_Ciplak && (o.Position - at).Equals(default(Vec3))) return new KitPlacement(KitPart.Lamba_Floresan, at, o.Turns).ToString();
            }

            return p.ToString();
        }

        // Tavandaki alarm dik ve tavana bitişik; duvardaki yatay, tabanı bir kapı duvarının yüzünde, camı odaya bakar.
        private static double Far(Vec3 a, Vec3 b) => Math.Sqrt(Vec3.Dot(a - b, a - b));

        private static void CheckAlarm(StructureCell cell, KitPlan plan, KitPlacement p, string where, List<string> problems)
        {
            p.GetBasis(out Vec3 x, out Vec3 axis, out _);
            KitPlacement head = plan.Placements.First(h => h.Part == KitPart.Alarm_Kafa && Far(h.Position, p.Position) < 1e-9);
            if (head.Mount != p.Mount || head.Turns != p.Turns) problems.Add($"{where}: kafa gövdeden farklı duruyor");
            if (!plan.Lamps.Any(l => l.Kind == KitLampKind.Alarm && Far(l.Position, p.Position - axis * 0.1) < 1e-6)) problems.Add($"{where}: ışık kafada değil");
            if (p.Mount == KitMount.Upright)
            {
                if (axis.Y < 0.9999 || !cell.Rooms.Any(r => Math.Abs(r.FloorYMeters + r.HeightMeters - p.Position.Y) < 1e-6)) problems.Add($"{where}: alarm tavana bitişik değil");
                return;
            }

            bool isMounted = false;
            foreach (CellPortal portal in cell.Portals)
            {
                if (portal.IsExtraOpening() && cell.Rooms[portal.RoomIndex].ExtraOpenings[portal.Socket.OpeningIndex].IsHorizontal) continue;

                DoorPlacement.Get(cell, portal, out Vec3 origin, out Vec3 f, out _, out double width, out double height);
                PrismRoom room = cell.Rooms[portal.RoomIndex];
                Vec3 off = p.Position - (origin - f * room.WallMeters);
                double gap = Math.Abs(off.X * f.X + off.Z * f.Z), along = Math.Abs(off.X * f.Z - off.Z * f.X);
                double angle = Math.Acos(Math.Min(1.0, axis.X * f.X + axis.Y * f.Y + axis.Z * f.Z)) * 180 / Math.PI;
                bool isAbove = along < 1e-6 && Math.Abs(off.Y - height - 0.25) < 1e-6, isBeside = Math.Abs(along - width / 2 - 0.35) < 1e-6 && off.Y > 1.5;
                if (gap <= 0.01 && angle < 1.0 && (isAbove || isBeside) && off.Y <= room.FloorYMeters + room.HeightMeters - origin.Y - 0.12 - 0.1 + 1e-6) isMounted = true;
            }

            if (!isMounted) problems.Add($"{where}: duvardaki alarm yerinde değil: {p}");
        }

        // Işık ile kafanın modeli aynı açıda; iki koni takılan yüzeyden uzağa eğik.
        [Test]
        public void AlarmCones_TurnWithHead_AndLeanAwayFromMount([Values(KitMount.Upright, KitMount.Back)] KitMount mount, [Values(0, 1, 2, 3)] int turns)
        {
            var placement = new KitPlacement(KitPart.Alarm_Kafa, new Vec3(1, 2, 3), turns, mount: mount);
            placement.GetBasis(out Vec3 x, out Vec3 y, out Vec3 z);
            UnityEngine.Vector3 V(Vec3 v) => new UnityEngine.Vector3((float)v.X, (float)v.Y, (float)v.Z);
            const float Phase = 0.3f;
            var alarm = new KitAlarm(1UL, V(placement.Position), V(y), V(x), Phase * 360f);
            var mover = new KitMover(KitPart.Alarm_Kafa, KitViewSet.MatrixOf(placement), 0, KitLampState.Lit, Phase);
            float tilt = mount == KitMount.Upright ? 11f : 15f;
            for (float degrees = 0f; degrees < 360f; degrees += 37f)
            {
                UnityEngine.Vector3 a = alarm.ConeAt(degrees, 0) * UnityEngine.Vector3.forward, b = alarm.ConeAt(degrees, 1) * UnityEngine.Vector3.forward;
                Assert.That(UnityEngine.Vector3.Angle(a, b), NUnit.Framework.Is.EqualTo(180f - 2f * tilt).Within(0.05f));
                Assert.That(UnityEngine.Vector3.Angle(a, -alarm.Axis), NUnit.Framework.Is.EqualTo(90f - tilt).Within(0.05f), "yüzeyden uzağa eğilmeli");
                UnityEngine.Vector3 head = mover.At(0f, degrees).GetColumn(0);
                Assert.That(UnityEngine.Vector3.Angle(head, UnityEngine.Vector3.ProjectOnPlane(a, alarm.Axis)), NUnit.Framework.Is.LessThan(0.1f), "ışık ile kafa ayrı açıda");
                if (mount != KitMount.Upright) continue;

                // Tavandakinin eski formülü.
                float yaw = UnityEngine.Mathf.Atan2(-(float)x.Z, (float)x.X) * UnityEngine.Mathf.Rad2Deg + Phase * 360f;
                Assert.That(UnityEngine.Quaternion.Angle(alarm.ConeAt(degrees, 0), UnityEngine.Quaternion.Euler(11f, yaw + degrees + 90f, 0f)), NUnit.Framework.Is.LessThan(0.1f));
            }
        }

        // Bölüm 1 kuralları: parçada tek lamba türü, üst üste su yok, fan kanalla aynı duvarda değil, projektörün önü açık.
        [Test]
        public void TenSeeds_LampTypeWaterFanProjectorAndAlarmRules()
        {
            var problems = new List<string>();
            var corridors = new SortedDictionary<string, (int All, int Bulb)>();
            Bounds solid = kit.SolidBoundsOf(KitPart.Projektor);
            var projector = new Aabb(new Vec3(solid.min.x, solid.min.y, solid.min.z), new Vec3(solid.max.x, solid.max.y, solid.max.z));
            Assert.That(solid.min.x, Is.EqualTo(-0.21f).Within(0.01f));
            Assert.That(solid.max.x, Is.EqualTo(0.21f).Within(0.01f));
            Assert.That(solid.max.y, Is.EqualTo(0.43f).Within(0.01f));
            Assert.That(Mathf.Max(-solid.min.z, solid.max.z), Is.EqualTo(0.23f).Within(0.01f));
            var poses = new SortedDictionary<KitMount, int>();
            int shapes = 0, merged = 0, drips = 0, fans = 0, projectors = 0, alarms = 0, onWall = 0, tracks = 0, sensors = 0;
            foreach (int seed in Seeds)
            {
                WorldLedger ledger = Grow(seed, out _).Ledger;
                var planner = new KitPlanner(new KitHistory(seed, ledger, kit.BuildTable()));
                foreach (GrowthPiece piece in ledger.Pieces.Where(p => !(p.Shape is FacilitySupportShape)))
                {
                    int tubes = 0, bulbs = 0;
                    string area = null;
                    bool? sensor = null;
                    foreach (StructureCell cell in piece.Cells)
                    {
                        KitPlan plan = planner.Plan(cell);
                        KitCellContext context = planner.History.ContextOf(cell);
                        string where = $"seed {seed} {cell}";
                        foreach (KitPlacement p in plan.Placements.Where(p => p.Part == KitPart.Alarm_Govde))
                        {
                            alarms++;
                            if (p.Mount != KitMount.Upright) onWall++;
                            CheckAlarm(cell, plan, p, where, problems);
                        }

                        foreach (KitPlacement p in plan.Placements.Where(p => p.Part == KitPart.Projektor))
                        {
                            // Çarpışma kutusu (kablosuz) her duruşta zemine oturur.
                            poses[p.Mount] = poses.TryGetValue(p.Mount, out int n) ? n + 1 : 1;
                            double low = p.BoundsOf(projector).Min.Y - cell.Rooms[0].FloorYMeters;
                            if (Math.Abs(low) > 0.02) problems.Add($"{where}: projektör ({p.Mount}) zeminden {low:F3} m");
                        }

                        foreach (KitPlacement p in plan.Placements.Where(p => p.Part == KitPart.Moloz_Yigin))
                        {
                            Aabb pile = p.BoundsOf(bounds[(int)p.Part]);
                            if (plan.Colliders.Any(c => c.Min.Y < pile.Min.Y + 0.1 && c.Max.Y < pile.Min.Y + 0.7 && Contains(pile.Expanded(0.1), c))) problems.Add($"{where}: moloz yığınının kutusu var");
                        }

                        if (context.Coverage != KitCoverage.Corridor) continue;

                        area = context.Piece.AreaId;
                        bulbs += plan.Placements.Count(p => p.Part == KitPart.Ampul_Ciplak);
                        tubes += plan.Placements.Count(p => p.Part == KitPart.Lamba_Floresan || p.Part == KitPart.Lamba_Tavan_Bozuk);
                        if (plan.Placements.Any(p => p.Part == KitPart.Ray_Duz))
                        {
                            if (sensor == null) { tracks++; if (plan.HasSensor) sensors++; }
                            else if (sensor != plan.HasSensor) problems.Add($"{where}: sensör parçada değişiyor");
                            sensor = plan.HasSensor;
                        }
                        else if (plan.HasSensor) problems.Add($"{where}: raysız sensör");

                        CheckWater(plan, where, problems);
                        shapes += plan.Waters.Count;
                        merged += plan.Waters.Count(w => w.Blobs.Count > 1);
                        drips += plan.Waters.Count(w => w.Drip.HasValue);
                        Aabb inner = InnerOf(cell);
                        bool alongX = inner.Max.X - inner.Min.X >= inner.Max.Z - inner.Min.Z;
                        double Side(Vec3 p) => alongX ? p.Z - (inner.Min.Z + inner.Max.Z) / 2 : p.X - (inner.Min.X + inner.Max.X) / 2;
                        List<KitPlacement> ducts = plan.Placements.Where(p => p.Part == KitPart.Kanal_Duz).ToList();
                        foreach (KitPlacement fan in plan.Placements.Where(p => p.Part == KitPart.Fan_Govde))
                        {
                            fans++;
                            if (ducts.Count > 0 && Side(ducts[0].Position) * Side(fan.Position) > 0) problems.Add($"{where}: fan kanalla aynı duvarda");
                        }

                        foreach (KitLamp lamp in plan.Lamps.Where(l => l.Kind == KitLampKind.Projector && Math.Abs(l.Facing.Y) < 0.5))
                        {
                            projectors++;
                            Vec3 a = lamp.Position, b = a + lamp.Facing * 5.9;
                            var beam = Aabb.Union(new Aabb(a, a), new Aabb(b, b));
                            if (!Contains(inner.Expanded(0.3), beam)) problems.Add($"{where}: projektörün önünde 6 m yok");
                            foreach (Aabb box in plan.Colliders) if (!Contains(box.Expanded(0.06), new Aabb(a, a)) && WorldLedger.Intersect(box, beam.Expanded(0.05), Eps)) // Projektörün kendi kutusu sayılmaz.
                                problems.Add($"{where}: projektörün önü kapalı: ışık {beam}, kutu {box}");
                        }
                    }

                    if (tubes > 0 && bulbs > 0) problems.Add($"seed {seed} parça {piece.Index}: {tubes} floresan ve {bulbs} ampul");
                    if (area == null || tubes + bulbs == 0) continue;
                    corridors.TryGetValue(area, out var row);
                    corridors[area] = (row.All + 1, row.Bulb + (bulbs > 0 ? 1 : 0));
                }
            }

            foreach (var row in corridors) TestContext.WriteLine($"{row.Key}: {row.Value.All} koridor, %{100.0 * row.Value.Bulb / row.Value.All:F0} ampullü");
            TestContext.WriteLine("projektör duruşları: " + string.Join(", ", poses.Select(p => $"{p.Key} {p.Value}")));
            TestContext.WriteLine($"{shapes} su şekli ({merged} birleşik, {drips} damlayan), {fans} fan, {projectors} projektör, {alarms} alarm ({onWall} duvar yanında), raylı {tracks}, sensörlü {sensors}");
            Assert.That(problems, Is.Empty, $"{problems.Count} sorun:\n" + string.Join("\n", problems.Take(20)));
            Assert.That(merged, Is.GreaterThan(0));
            Assert.That(drips, Is.GreaterThan(0));
            Assert.That(alarms, Is.GreaterThan(0));
            Assert.That(fans * projectors, Is.GreaterThan(0));
            Assert.That(100.0 * sensors / tracks, Is.InRange(30.0, 70.0), "raylı koridorların yarısı sensörlü");
        }

        // Aynı noktada iki su yüzeyi olmaz: bir şeklin içindeki hiçbir nokta başka şeklin içinde değildir.
        private static void CheckWater(KitPlan plan, string where, List<string> problems)
        {
            for (int i = 0; i < plan.Waters.Count; i++)
            {
                for (int k = i + 1; k < plan.Waters.Count; k++)
                {
                    KitWater a = plan.Waters[i], b = plan.Waters[k];
                    for (double x = Math.Max(a.Area.Min.X, b.Area.Min.X); x <= Math.Min(a.Area.Max.X, b.Area.Max.X); x += 0.04)
                    {
                        for (double z = Math.Max(a.Area.Min.Z, b.Area.Min.Z); z <= Math.Min(a.Area.Max.Z, b.Area.Max.Z); z += 0.04)
                        {
                            if (a.Ratio(x, z) >= 1.0 || b.Ratio(x, z) >= 1.0) continue;
                            problems.Add($"{where}: iki su yüzeyi üst üste ({x:F2}, {z:F2})");
                            return;
                        }
                    }
                }
            }
        }

        [Test]
        public void TenSeeds_ClutterKeepsDoorsLaneAndPartsClear()
        {
            var problems = new List<string>();
            var perPart = new int[bounds.Length];
            var byArea = new SortedDictionary<string, (double Meters, int Clutter, int Puddles, int Drips, int Corridors, int Projectors, int Fans)>();
            double meters = 0;
            foreach (int seed in Seeds.Concat(MoreSeeds))
            {
                WorldLedger ledger = Grow(seed, out _).Ledger;
                var planner = new KitPlanner(new KitHistory(seed, ledger, kit.BuildTable()));
                foreach (StructureCell cell in CellsOf(ledger))
                {
                    KitPlan plan = planner.Plan(cell);
                    foreach (KitPlacement p in plan.Placements) perPart[(int)p.Part]++;
                    KitCellContext context = planner.History.ContextOf(cell);
                    if (context.Coverage != KitCoverage.Corridor) continue;

                    Aabb inner = InnerOf(cell);
                    double length = Math.Max(inner.Max.X - inner.Min.X, inner.Max.Z - inner.Min.Z);
                    meters += length;
                    List<(KitPlacement P, Aabb Box)> floor = plan.Placements.Where(p => IsFloorItem(p.Part)).Select(p => (p, p.BoundsOf(bounds[(int)p.Part]))).ToList();
                    byArea.TryGetValue(context.Piece.AreaId, out var row);
                    byArea[context.Piece.AreaId] = (row.Meters + length, row.Clutter + floor.Count(f => f.P.Part != KitPart.Ray_Tampon && f.P.Part != KitPart.Projektor),
                        row.Puddles + plan.Waters.Count, row.Drips + plan.Waters.Count(w => w.Drip.HasValue), row.Corridors + 1,
                        row.Projectors + plan.Lamps.Count(l => l.Kind == KitLampKind.Projector), row.Fans + plan.Lamps.Count(l => l.Kind == KitLampKind.Fan));

                    string where = $"seed {seed} {context.Piece.AreaId} {cell}";
                    foreach (Aabb front in Fronts(cell))
                    {
                        foreach ((KitPlacement p, Aabb box) in floor) if (WorldLedger.Intersect(front, box, Eps)) problems.Add($"{where}: kapı önünde {p}");
                    }

                    List<Aabb> columns = plan.Placements.Where(p => p.Part == KitPart.Kolon_Kaide).Select(p => p.BoundsOf(bounds[(int)p.Part])).ToList();
                    for (int i = 0; i < floor.Count; i++)
                    {
                        // Paletin üstündeki koli paletin içindedir.
                        if (floor[i].P.Position.Y > inner.Min.Y + 0.1) continue;
                        if (!Contains(inner.Expanded(0.01), floor[i].Box)) problems.Add($"{where}: duvarın içinde {floor[i].P}");
                        foreach (Aabb column in columns) if (WorldLedger.Intersect(column, floor[i].Box, Eps)) problems.Add($"{where}: kolonun içinde {floor[i].P}");
                        for (int k = i + 1; k < floor.Count; k++)
                        {
                            if (floor[k].P.Position.Y < inner.Min.Y + 0.1 && WorldLedger.Intersect(floor[i].Box, floor[k].Box, Eps)) problems.Add($"{where}: {floor[i].P} ile {floor[k].P} çakışıyor");
                        }
                    }

                    if (floor.Count > 0 && !HasLane(inner, columns.Concat(floor.Select(f => f.Box)).ToList()) && HasLane(inner, columns)) problems.Add($"{where}: {Lane} m yol yok");
                }
            }

            foreach (var row in byArea)
            {
                TestContext.WriteLine($"{row.Key}: {row.Value.Meters:F0} m, {row.Value.Clutter} eşya, {row.Value.Puddles} birikinti (bölme başına %{400.0 * row.Value.Puddles / row.Value.Meters:F1}), " +
                    $"{row.Value.Drips} damlayan su, {row.Value.Corridors} koridor, {row.Value.Projectors} projektör, {row.Value.Fans} fan");
            }

            for (int i = (int)KitPart.Tutamak_Duz; i < perPart.Length; i++) TestContext.WriteLine($"  {(KitPart)i}: {perPart[i]}");
            TestContext.WriteLine($"{meters:F0} m koridor, yatak {perPart[(int)KitPart.Yatak]}");
            Assert.That(problems, Is.Empty, $"{problems.Count} sorun:\n" + string.Join("\n", problems.Take(20)));
            Assert.That(perPart[(int)KitPart.Yatak] * 300.0, Is.LessThanOrEqualTo(meters), "300 m'de en çok bir yatak");
            for (int i = (int)KitPart.Tutamak_Duz; i <= (int)KitPart.Duvar_Krater; i++) Assert.That(perPart[i], Is.GreaterThan(0), $"{(KitPart)i} hiç yok");
        }

        [Test]
        public void TenSeeds_SameOrder_SameDecorAndWater_After200MoreOpeningsAndWriteRead()
        {
            foreach (int seed in Seeds)
            {
                WorldLedger ledger = Grow(seed, out FacilityExplorer explorer).Ledger;
                List<string> before = Describe(seed, ledger, int.MaxValue);
                Assert.That(Describe(seed, Grow(seed, out _).Ledger, int.MaxValue), Is.EqualTo(before), $"seed {seed}: aynı sıra");

                var text = new StringWriter();
                ledger.Write(text);
                Assert.That(Describe(seed, WorldLedger.Read(new StringReader(text.ToString()), catalog, ledger.Facility.Catalog), int.MaxValue), Is.EqualTo(before), $"seed {seed}: Write/Read");

                int pieces = ledger.Pieces.Count;
                explorer.Open(200, false);
                Assert.That(ledger.Pieces.Count, Is.GreaterThan(pieces));
                Assert.That(Describe(seed, ledger, pieces), Is.EqualTo(before), $"seed {seed}: 200 kapı sonra");
            }
        }

        private List<string> Describe(int seed, WorldLedger ledger, int maxPieces)
        {
            var planner = new KitPlanner(new KitHistory(seed, ledger, kit.BuildTable()));
            return CellsOf(ledger, maxPieces).Select(cell =>
            {
                KitPlan plan = planner.Plan(cell);
                return $"{cell.Id:X}: " + string.Join(" | ", plan.Placements) + " # " + string.Join(" ", plan.Colliders) + " # " +
                    string.Join(",", plan.Lamps.Select(l => $"{l.Kind} {l.State} {l.Position}")) + " # " + string.Join(" ", plan.Waters.Select(Describe)) + " # " + string.Join(" ", plan.Holes);
            }).ToList();
        }

        private static string Describe(KitWater water) => $"{string.Join(" ", water.Blobs.Select(b => $"{b.Center} {string.Join(",", b.Rim)}"))} damla {water.Drip}";

        private static bool IsFloorItem(KitPart part) => part >= KitPart.Moloz_Yigin && part <= KitPart.Yatak && part != KitPart.Moloz_Serpinti || part == KitPart.Kova || part == KitPart.Gaz_Tupu || part == KitPart.Projektor || part == KitPart.Ray_Tampon;

        // Lane çapındaki bir daire koridorun bir ucundan öbürüne gidebiliyor mu (5 cm ızgara)?
        private static bool HasLane(in Aabb inner, List<Aabb> obstacles)
        {
            const double Step = 0.05;
            bool alongX = inner.Max.X - inner.Min.X >= inner.Max.Z - inner.Min.Z;
            double length = alongX ? inner.Max.X - inner.Min.X : inner.Max.Z - inner.Min.Z, width = alongX ? inner.Max.Z - inner.Min.Z : inner.Max.X - inner.Min.X;
            double radius = Lane / 2 - 0.011, u0 = alongX ? inner.Min.X : inner.Min.Z, v0 = alongX ? inner.Min.Z : inner.Min.X;
            int nu = (int)(length / Step) + 1, nv = (int)(width / Step) + 1;
            var blocked = new bool[nu, nv];
            foreach (Aabb o in obstacles)
            {
                double a0 = (alongX ? o.Min.X : o.Min.Z) - u0, a1 = (alongX ? o.Max.X : o.Max.Z) - u0, b0 = (alongX ? o.Min.Z : o.Min.X) - v0, b1 = (alongX ? o.Max.Z : o.Max.X) - v0;
                for (int i = Math.Max(0, (int)((a0 - radius) / Step)); i < nu && i * Step <= a1 + radius; i++)
                {
                    for (int k = Math.Max(0, (int)((b0 - radius) / Step)); k < nv && k * Step <= b1 + radius; k++)
                    {
                        double du = Math.Max(0, Math.Max(a0 - i * Step, i * Step - a1)), dv = Math.Max(0, Math.Max(b0 - k * Step, k * Step - b1));
                        if (du * du + dv * dv < radius * radius) blocked[i, k] = true;
                    }
                }
            }

            var open = new Queue<(int, int)>();
            bool IsFree(int i, int k) => i >= 0 && i < nu && k * Step >= radius && k * Step <= width - radius && !blocked[i, k];
            for (int k = 0; k < nv; k++) if (IsFree(0, k)) { open.Enqueue((0, k)); blocked[0, k] = true; }
            while (open.Count > 0)
            {
                (int i, int k) = open.Dequeue();
                if (i == nu - 1) return true;
                foreach ((int a, int b) in new[] { (i + 1, k), (i - 1, k), (i, k + 1), (i, k - 1) })
                {
                    if (!IsFree(a, b)) continue;
                    blocked[a, b] = true;
                    open.Enqueue((a, b));
                }
            }

            return false;
        }

        // Kapının önü: açıklık × içeri 1.5 m (açık koridor ucu sayılmaz).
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

        private static IEnumerable<StructureCell> CellsOf(WorldLedger ledger, int maxPieces = int.MaxValue) => ledger.Pieces.Take(maxPieces)
            .Where(p => !(p.Shape is FacilitySupportShape)).SelectMany(p => p.Cells);

        private GrowthEngine Grow(int seed, out FacilityExplorer explorer)
        {
            var source = new SiteStructureSource(definition: WorldDefinition.Facility);
            source.UseGrowth(catalog);
            GrowthEngine engine = source.Growth(seed);
            explorer = new FacilityExplorer(engine);
            explorer.Open(Openings, false);
            return engine;
        }
    }
}
