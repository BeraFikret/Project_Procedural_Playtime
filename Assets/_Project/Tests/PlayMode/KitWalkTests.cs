using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Koridor ve merdiven kiti (DESIGN.md bölüm 20): kitli koridorda ve merdivende yürüyüş, kapının kolon collider'larını
    /// beklemesi, K ile kapanma, kare süresi ve bellek.
    /// </summary>
    public sealed class KitWalkTests : StructureTestBase
    {
        private const int Openings = 400;
        private const float FrameLimitMs = 0.5f;
        private const int MeasureRuns = 3;

        private readonly List<float> kitMs = new List<float>();

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator KitliKoridorda_Yurunur_TakilmaVeDusmeYok([Values(3, 5)] int width)
        {
            yield return CreateWorld(true);
            StructureCell cell = LongestCorridor(width, width == 3 ? 3 : 4, true);
            yield return Enter(cell);
            Assert.Greater(streamer.KitColliderCount, 0, "kolon ve kiriş collider'ı yok");

            CorridorLine(cell, out Vector3 start, out Vector3 along, out Vector3 across, out float length);
            float side = (width - 1.5f) * 0.5f;
            var stats = new WalkStats();
            foreach (float speed in new[] { 5f, 7.5f })
            {
                // Zikzak: kolonların arasından duvara yaklaşıp uzaklaşır.
                int count = Mathf.FloorToInt((length - 3f) / 4f);
                for (int i = 0; i <= count; i++) yield return WalkTo(start + along * (1.5f + 4f * i) + across * (i % 2 == 0 ? side : -side), speed, stats);
                for (int i = count; i >= 0; i--) yield return WalkTo(start + along * (1.5f + 4f * i), speed, stats);
            }

            TestContext.WriteLine($"{cell}: {stats.Distance:F0} m, {stats.Steps} adım, havada {stats.Airborne}, en yüksek {stats.HighestGap:F2} m; " +
                $"{streamer.KitInstanceCount} örnek, {streamer.KitDrawCallCount} çağrı, {streamer.KitColliderCount} collider");
            Assert.Less(stats.HighestGap, 1.3f, "düşme");
            Assert.AreEqual(0, stats.Airborne, "yerden kesildi");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator KitliMerdivende_UcKat_InilirCikilir()
        {
            yield return CreateWorld(true);
            GrowthPiece piece = FindStairs(6);
            Stairwell well = piece.CreateStairwell();
            TestContext.WriteLine($"{piece}: {well.Flights} kol, {well.Flights * well.Rise / 16f:F0} m");
            var path = new List<Vector3>();
            for (int k = 0; k < 6; k++)
            {
                float b = k % 2 == 0 ? 16f : 48f;
                float from = k % 2 == 0 ? 20f : well.Length - 20f;
                path.Add(StairPoint(well, from, b, well.LandingY(k)));
                path.Add(StairPoint(well, well.Length - from, b, well.LandingY(k + 1)));
            }

            yield return Place(path[0]);
            Assert.AreEqual(CellTier.Rendered, streamer.GetTier(piece.CellIds[0]));
            var stats = new WalkStats();
            for (int i = 0; i < path.Count; i++) yield return WalkTo(path[i], 5f, stats);
            Assert.AreEqual(path[path.Count - 1].y, body.position.y - 1f, 0.2f, "üç kat aşağıda değil");
            for (int i = path.Count - 1; i >= 0; i--) yield return WalkTo(path[i], 7.5f, stats);
            TestContext.WriteLine($"{stats.Distance:F0} m, {stats.Steps} adım, havada {stats.Airborne}, en yüksek {stats.HighestGap:F2} m");
            Assert.AreEqual(path[0].y, body.position.y - 1f, 0.2f, "yukarıda değil");
            Assert.Less(stats.HighestGap, 1.6f, "düşme");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Kapi_ArkadakiKolonlarHazirOlmadanAcilmaz_KTusuKapatir()
        {
            yield return CreateWorld(false);
            StructureCell cell = LongestCorridor(5, 4);
            yield return Enter(cell);
            int checkedDoors = 0;
            for (int i = 0; i < cell.Portals.Count && checkedDoors < 4; i++)
            {
                cell = streamer.CurrentCell(cell);
                CellPortal portal = cell.Portals[i];
                if (!streamer.TryGetDoor(portal.DoorId, out DoorView door) || door.State != DoorState.Closed) continue;
                if (!streamer.TryToggleDoor(door)) continue;

                int frames = 0;
                while (door.State == DoorState.Closed && frames++ < 2000) yield return null;
                if (door.State == DoorState.Closed || !streamer.Growth.Ledger.TryGetEntry(portal.DoorId, out LedgerEntry entry)) continue;

                ulong behind = streamer.Growth.Ledger.CellBehind(entry, cell.Id);
                Assert.IsTrue(streamer.TryGetKitPlan(behind, out KitPlan plan), "kapı açıldı, arkasının planı yok");
                Physics.SyncTransforms();
                foreach (Core.Geometry.Aabb box in plan.Colliders)
                {
                    Vector3 middle = ToVector((box.Min + box.Max) * 0.5);
                    if (Vector3.Distance(middle, targetObject.transform.position) > 40f) continue;
                    Assert.IsTrue(Physics.CheckSphere(middle, 0.05f), $"kapı açıldı, kolon collider'ı yok: {middle}");
                }

                checkedDoors++;
            }

            Assert.Greater(checkedDoors, 0, "açılan kapı yok");
            yield return WaitUntilKitIdle();
            int instances = streamer.KitInstanceCount;
            Assert.Greater(instances, 0);
            streamer.IsKitShown = false;
            yield return null;
            yield return null;
            Assert.AreEqual(0, streamer.KitInstanceCount);
            Assert.AreEqual(0, streamer.KitColliderCount);
            streamer.IsKitShown = true;
            yield return WaitUntilKitIdle();
            Assert.AreEqual(instances, streamer.KitInstanceCount);
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Korkuluk_KitAcikkenGizli_KapaninciaCizilir_HepCarpisir()
        {
            yield return CreateWorld(false);
            GrowthPiece piece = FindStairs(2);
            Stairwell well = piece.CreateStairwell();
            yield return Place(StairPoint(well, 20f, 16f, well.TopY));
            long hidden = streamer.CountDrawnTriangles();
            streamer.IsKitShown = false;
            yield return null;
            long shown = streamer.CountDrawnTriangles();
            Assert.Greater(shown, hidden, "kit kapalıyken gri korkuluk çizilmeli");
            streamer.IsKitShown = true;
            yield return null;
            Assert.AreEqual(hidden, streamer.CountDrawnTriangles());

            // İlk kolun iç korkuluğu (şeridin 1.9 m'si) çarpışır.
            Vector3 lane = StairPoint(well, well.Length * 0.5f, 16f, well.TopY - well.Rise * 0.5f) + Vector3.up * 0.5f;
            Vector3 inner = StairPoint(well, well.Length * 0.5f, 40f, well.TopY - well.Rise * 0.5f) + Vector3.up * 0.5f;
            Assert.IsTrue(Physics.Linecast(lane, inner, out RaycastHit hit), "korkuluk çarpışmıyor");
            Assert.AreEqual(0.8f, hit.distance, 0.02f);
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator KitKaresi_YarimMsAltinda_DururkenBellekAyirmaz()
        {
            var worst = new List<float>();
            for (int run = 0; run < MeasureRuns; run++)
            {
                if (run > 0) yield return TearDown();
                yield return CreateWorld(true);
                StructureCell cell = LongestCorridor(5, 4);
                yield return Enter(cell);
                CorridorLine(cell, out Vector3 start, out Vector3 along, out _, out float length);
                var stats = new WalkStats { OnStep = () => kitMs.Add(streamer.LastKitMs) };
                yield return WalkTo(start + along * 2f, 5f, stats);
                kitMs.Clear();
                yield return WalkTo(start + along * (length - 2f), 7.5f, stats);
                yield return WalkTo(start + along * 2f, 7.5f, stats);
                int steps = kitMs.Count;

                // Kapılar da açılır: arkadaki hücreler planlanır, collider'ları konur.
                int doors = 0;
                for (int i = 0; i < cell.Portals.Count; i++)
                {
                    cell = streamer.CurrentCell(cell);
                    if (!streamer.TryGetDoor(cell.Portals[i].DoorId, out DoorView door) || !streamer.TryToggleDoor(door)) continue;

                    doors++;
                    for (int k = 0; k < 60 || (!streamer.IsIdle || !streamer.IsKitIdle) && k < 5000; k++)
                    {
                        yield return null;
                        kitMs.Add(streamer.LastKitMs);
                    }
                }

                Assert.Greater(doors, 0, "denenen kapı yok");
                kitMs.Sort();
                float sum = 0f;
                foreach (float ms in kitMs) sum += ms;
                worst.Add(kitMs[kitMs.Count - 1]);
                TestContext.WriteLine($"{run + 1}. ölçüm: {steps} adım + {doors} kapı ({kitMs.Count} ölçüm), ortalama {sum / kitMs.Count:F3} ms, p99 {kitMs[kitMs.Count * 99 / 100]:F3} ms, " +
                    $"en uzun {worst[run]:F3} ms; {streamer.KitInstanceCount} örnek, {streamer.KitDrawCallCount} çağrı, {streamer.KitColliderCount} collider");
            }

            yield return WaitUntilKitIdle();
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(() => streamer.TickKit(), Is.Not.AllocatingGCMemory());
            worst.Sort();
            Assert.LessOrEqual(worst[MeasureRuns / 2], FrameLimitMs, "kitin en uzun karesi (üç ölçümün ortancası)");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator EsyaliKoridorda_Yurunur_TakilmaYok([Values(Seed, 2024, 99)] int seed)
        {
            yield return CreateWorld(true, seed);
            var planner = new KitPlanner(new KitHistory(seed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));
            StructureCell cell = null;
            int most = 0;
            foreach (GrowthPiece piece in streamer.Growth.Ledger.Pieces)
            {
                if (!(piece.Shape is ModuleGrowthShape) || piece.ModulePlacement != null) continue;
                foreach (StructureCell candidate in piece.Cells)
                {
                    int count = 0;
                    foreach (KitPlacement p in planner.Plan(candidate).Placements) if (p.Part >= KitPart.Moloz_Yigin && p.Part <= KitPart.Yatak) count++;
                    if (count > most) (cell, most) = (candidate, count);
                }
            }

            Assert.IsNotNull(cell, "eşyalı koridor yok");
            CorridorLine(cell, out Vector3 start, out Vector3 along, out Vector3 across, out float length);
            PrismRoom room = cell.Rooms[0];
            float half = Mathf.Min(room.HalfWidth, room.HalfDepth) / 16f, lane = 0f, widest = -1f;
            for (float s = -half + 0.6f; s <= half - 0.6f; s += 0.05f)
            {
                // Bu çizgiye en yakın kutu.
                float clear = half - Mathf.Abs(s);
                foreach (Core.Geometry.Aabb box in planner.Plan(cell).Colliders)
                {
                    if (box.Min.Y > room.FloorYMeters + 2.0) continue;
                    float a = Vector3.Dot(ToVector(box.Min) - start, across) - s, b = Vector3.Dot(ToVector(box.Max) - start, across) - s;
                    clear = Mathf.Min(clear, a <= 0f && b >= 0f ? 0f : Mathf.Min(Mathf.Abs(a), Mathf.Abs(b)));
                }

                if (clear > widest) (widest, lane) = (clear, s);
            }

            Assert.GreaterOrEqual(widest, 0.69f, "1.4 m'lik düz yol yok");
            yield return Place(start + along * 1.5f + across * lane);
            var stats = new WalkStats();
            foreach (float speed in new[] { 5f, 7.5f })
            {
                yield return WalkTo(start + along * (length - 1.5f) + across * lane, speed, stats);
                yield return WalkTo(start + along * 1.5f + across * lane, speed, stats);
            }

            TestContext.WriteLine($"{cell}: {most} eşya, yol payı {2f * widest:F2} m, {stats.Distance:F0} m yürüyüş, {streamer.KitColliderCount} collider");
            Assert.Less(stats.HighestGap, 1.3f, "düşme");
        }

        private IEnumerator CreateWorld(bool withBody, int seed = Seed)
        {
            CreateStreamer(withBody, farRange: 512f, definition: WorldDefinition.Facility, seed: seed, modules: KitTestAssets.LoadLibrary(), kit: KitTestAssets.LoadKit());
            if (withBody) body.isKinematic = true;
            yield return WaitUntilIdle();

            GrowthEngine growth = streamer.Growth;
            growth.Ledger.DeferUnreadyCells = false;
            new FacilityExplorer(growth).Open(Openings, false);
            growth.Ledger.DeferUnreadyCells = true;
            yield return null;
        }

        private IEnumerator WaitUntilKitIdle()
        {
            int frames = 0;
            while (!streamer.IsKitIdle)
            {
                yield return null;
                Assert.Less(++frames, 5000, "Kit bitmiyor.");
            }

            yield return null;
        }

        private IEnumerator Enter(StructureCell cell)
        {
            CorridorLine(cell, out Vector3 start, out Vector3 along, out _, out _);
            yield return Place(start + along * 1.5f);
        }

        private IEnumerator Place(Vector3 foot)
        {
            Vector3 position = foot + Vector3.up * Eye;
            if (body != null) body.position = position;
            streamer.TeleportTarget(position);
            yield return WaitUntilIdle();
            yield return WaitUntilKitIdle();
            for (int i = 0; i < 20; i++) yield return null;
            if (body == null) yield break;

            body.isKinematic = false;
            yield return new WaitForFixedUpdate();
            motor.GroundCheck();
        }

        private StructureCell LongestCorridor(int width, int height, bool isBare = false)
        {
            // isBare: yerde eşya olmayan koridor (zikzak ayrılan 1.4 m'lik yolun dışına çıkar; eşyalısını EsyaliKoridorda dener).
            var planner = new KitPlanner(new KitHistory(Seed, streamer.Growth.Ledger, KitTestAssets.LoadKit().BuildTable()));
            StructureCell best = null;
            int bestLength = 0;
            foreach (GrowthPiece piece in streamer.Growth.Ledger.Pieces)
            {
                if (!(piece.Shape is ModuleGrowthShape) || piece.ModulePlacement != null) continue;
                if (!streamer.Growth.Ledger.Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info)) continue;
                if (info.Kind != FacilityPieceKind.MainCorridor && info.Kind != FacilityPieceKind.SideCorridor) continue;

                foreach (StructureCell cell in piece.Cells)
                {
                    PrismRoom room = cell.Rooms[0];
                    int across = Mathf.Min(room.HalfWidth, room.HalfDepth) * 2, length = Mathf.Max(room.HalfWidth, room.HalfDepth) * 2;
                    if (across != width * 16 || room.Height != height * 16 || length <= bestLength) continue;
                    if (isBare && HasClutter(planner.Plan(cell))) continue;

                    best = cell;
                    bestLength = length;
                }
            }

            Assert.IsNotNull(best, $"{width} x {height} m koridor yok");
            return best;
        }

        private static bool HasClutter(KitPlan plan)
        {
            foreach (KitPlacement p in plan.Placements) if (p.Part >= KitPart.Moloz_Yigin && p.Part <= KitPart.Yatak || KitPlan.IsMovable(p.Part) || p.Part >= KitPart.Cokme_3x3 && p.Part <= KitPart.Cokme_5x4) return true;
            return false;
        }

        private GrowthPiece FindStairs(int flights)
        {
            GrowthEngine growth = streamer.Growth;
            growth.Ledger.DeferUnreadyCells = false;
            var explorer = new FacilityExplorer(growth);
            for (int round = 0; round < 8; round++)
            {
                foreach (GrowthPiece piece in growth.Ledger.Pieces)
                {
                    if (piece.Shape is StairwellGrowthShape stairs && stairs.Flights >= flights) { growth.Ledger.DeferUnreadyCells = true; return piece; }
                }

                explorer.Open(200, false);
            }

            throw new AssertionException($"{flights} kollu merdiven yok");
        }

        private static Vector3 StairPoint(Stairwell well, float a, float b, float y) => new Vector3(
            (float)(well.OriginX + (a * well.AxisX - b * well.AxisZ) / 16.0), y / 16f, (float)(well.OriginZ + (a * well.AxisZ + b * well.AxisX) / 16.0));

        // Koridorun orta çizgisi: uç duvardan başlar.
        private static void CorridorLine(StructureCell cell, out Vector3 start, out Vector3 along, out Vector3 across, out float length)
        {
            PrismRoom room = cell.Rooms[0];
            bool x = room.HalfWidth >= room.HalfDepth;
            along = x ? Vector3.right : Vector3.forward;
            across = x ? Vector3.forward : Vector3.right;
            length = (x ? room.HalfWidth : room.HalfDepth) / 8f;
            start = new Vector3((float)room.CenterXMeters, (float)room.FloorYMeters, (float)room.CenterZMeters) - along * (length * 0.5f);
        }
    }
}
