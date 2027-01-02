using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Taşıyıcı ayak (DESIGN.md bölüm 19): bir galeriden ayağa girilir, rampadan üç kapı aşağı inilir, oradaki büyük
    /// kapı açılıp galeriye çıkılır. Düşme, delik ya da gri boşluk yok (her adımda zemin, geçilen hücreler çizili);
    /// akışın ana iş parçacığındaki en uzun karesi ≤ 6 ms; büyük kapı ≤ 1.5 s bekler. Uzak halka açık (sahnedeki gibi).
    /// </summary>
    public sealed class SupportShaftWalkTests : StructureTestBase
    {
        private const string LibraryPath = "Assets/_Project/Prefabs/ModuleTest/ModuleTestLibrary.asset";
        private const int LegSeed = 12345;
        private const int Openings = 1000;
        private const int DoorsDown = 3;
        private const float FrameLimitMs = 6f;
        private const float DoorWaitSeconds = 1.5f;
        private const float Speed = 5f;
        private const int MeasureRuns = 3;

        private float worstStreamerMs, worstFrameMs;
        private string worstDetail = string.Empty;
        private int frames;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator GaleridenAyagaGir_UcKapiIn_GaleriyeCik_DusmeDelikYok_KareAltiMs()
        {
            ModuleLibrary library = LoadSceneLibrary();
            Assert.IsNotNull(library, "sahnenin modül kütüphanesi yok");
            ResetMeasure();
            CreateStreamer(withBody: true, farRange: 512f, definition: WorldDefinition.Facility, modules: library, seed: LegSeed);
            body.isKinematic = true;
            yield return WaitUntilIdle();

            // Kapıları yalnızca kayıtta açar (sahne izlemez); ayak kurulana kadar.
            GrowthEngine growth = streamer.Growth;
            growth.Ledger.DeferUnreadyCells = false;
            new FacilityExplorer(growth).Open(Openings, false);
            growth.Ledger.DeferUnreadyCells = true;
            FacilitySupport leg = FindLeg(growth.Ledger.Facility, out int first);
            Assert.IsNotNull(leg, $"seed {LegSeed}, {Openings} açılışta kurulu, {DoorsDown + 1} ardışık kapılı ayak yok");

            GrowthPiece piece = growth.Ledger.Pieces[leg.PieceIndex];
            var shape = (FacilitySupportShape)piece.Shape;
            LedgerEntry e = piece.Entry;
            Shaft shaft = shape.ShaftOf(piece.CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ);
            ulong legCell = piece.CellIds[0];
            GrowthSocket from = piece.Sockets[first], to = piece.Sockets[first + DoorsDown];
            TestContext.WriteLine($"{leg}: kapı {first} → {first + DoorsDown} ({from} → {to})");

            // 1) Galerinin ağzında başla (kapının 6 m dışı), ayağın büyük kapısını aç.
            Vector3 fromDoor = DoorPoint(from), outFrom = Outward(from.Facing);
            body.position = fromDoor + outFrom * 6f + Vector3.up * Eye;
            streamer.TeleportTarget(body.position);
            yield return WaitUntilIdleMeasured();
            body.isKinematic = false;
            yield return OpenBigDoor(legCell, from.Slot, "giriş");
            Assert.AreEqual(CellTier.Rendered, streamer.GetTier(legCell), "ayak çizili değil (gri boşluk)");

            var stats = new WalkStats { OnStep = Measure };
            yield return WalkTo(fromDoor + outFrom * 1f, Speed, stats);
            yield return WalkTo(fromDoor - outFrom * 3f, Speed, stats);

            // 2) Rampadan üç kapı aşağı.
            int startLanding = LandingOf(shaft, legCell, from), endLanding = LandingOf(shaft, legCell, to);
            List<Vector3> path = RampPath(shaft, startLanding, endLanding);
            foreach (Vector3 point in path) yield return WalkTo(point, Speed, stats);

            Assert.That(body.position.y, Is.EqualTo(to.Y / 16f + 1f).Within(1.0f), "üç kapı aşağıdaki platformda değil");

            // 3) Oradaki büyük kapıyı aç, galeriye çık.
            yield return OpenBigDoor(legCell, to.Slot, "çıkış");
            Vector3 toDoor = DoorPoint(to), outTo = Outward(to.Facing);
            yield return WalkTo(toDoor - outTo * 1f, Speed, stats);
            yield return WalkTo(toDoor + outTo * 8f, Speed, stats);
            Assert.IsTrue(streamer.Growth.Ledger.TryGetEntry(to.Id, out LedgerEntry exit) && exit.Outcome == GrowthOutcome.Grown,
                "çıkış kapısının arkasında galeri yok");
            ulong gallery = streamer.Growth.Ledger.CellBehind(exit, legCell);
            Assert.AreEqual(CellTier.Rendered, streamer.GetTier(gallery), "çıkış galerisi çizili değil");

            TestContext.WriteLine($"yürüyüş {stats.Distance:F0} m, {stats.Steps} adım, havada {stats.Airborne}, en yüksek boşluk {stats.HighestGap:F2} m; " +
                                  $"{frames} kare, akışın en uzun karesi {worstStreamerMs:F2} ms, en uzun ham kare {worstFrameMs:F1} ms");
            Assert.That(stats.HighestGap, Is.LessThan(2.5f), "düşme (zeminle arası açıldı)");
            Assert.That(worstStreamerMs, Is.LessThanOrEqualTo(FrameLimitMs), "akışın ana iş parçacığındaki en uzun kare");
        }

        /// <summary>
        /// Ayağın ilk açılışı: yaklaşma galerisinin ucundaki büyük kapı istenir; karar o karede, rampa, şaft ve iç dolgu
        /// arka planda kurulur. Kapı ≤ 1.5 s içinde kıpırdar, arkası çizilidir. Akışın en uzun karesi üç ayrı dünyada
        /// (her biri soğuk kurulum) ölçülür; ortancası ≤ 6 ms olmalı, en uzunu yazdırılır (yüklü makinede tek bir sıçrama
        /// testi düşürmesin; docs/ILERIDE.md, "Performans"). (Önbellekte olmasın diye ilk testten farklı seed'ler.)
        /// </summary>
        [UnityTest]
        [Timeout(3600000)]
        public IEnumerator AyaginIlkAcilisi_BuyukKapiBirBucukSaniyeyiGecmez_KareAltiMs([Values(0, -7)] int seed)
        {
            ModuleLibrary library = LoadSceneLibrary();
            var worst = new List<float>();
            for (int run = 0; run < MeasureRuns; run++)
            {
                if (run > 0)
                {
                    yield return TearDown();
                }

                CreateStreamer(withBody: false, farRange: 512f, definition: WorldDefinition.Facility, modules: library, seed: seed);
                yield return WaitUntilIdle();

                GrowthEngine growth = streamer.Growth;
                growth.Ledger.DeferUnreadyCells = false;
                var explorer = new FacilityExplorer(growth);
                FacilitySupport leg = null;
                // Birer birer: ayak aynı partide hem planlanıp hem kurulursa kurulmamış hâli kaçar.
                for (int opened = 0; opened < 2000 && leg == null; opened++)
                {
                    explorer.Open(1, false);
                    foreach (FacilitySupport s in growth.Ledger.Facility.Supports) if (!s.IsBuilt) leg = s;
                }

                growth.Ledger.DeferUnreadyCells = true;
                Assert.IsNotNull(leg, $"seed {seed}: kurulmamış ayak yok");
                Assert.IsTrue(growth.Ledger.TryGetExit(leg.EntryDoor, out GrowthSocket door), "yaklaşma galerisinin büyük kapısı yok");
                Assert.IsTrue(growth.Ledger.TryGetCell(door.CellId, out StructureCell gallery));

                Vector3 stand = DoorPoint(door) - Outward(door.Facing) * 4f + Vector3.up * Eye;
                streamer.TeleportTarget(stand);
                yield return WaitUntilIdleMeasured();
                ResetMeasure();
                yield return OpenBigDoor(gallery.Id, door.Slot, $"seed {seed} ilk açılış ({run + 1}/{MeasureRuns})");

                Assert.IsTrue(growth.Ledger.TryGetEntry(door.Id, out LedgerEntry entry) && entry.Outcome == GrowthOutcome.Grown);
                ulong legCell = growth.Ledger.CellBehind(entry, gallery.Id);
                Assert.AreEqual(CellTier.Rendered, streamer.GetTier(legCell), "ayak çizili değil");
                Assert.IsTrue(streamer.IsCellBuilt(legCell), "ayağın parçaları kurulmadı");
                TestContext.WriteLine($"seed {seed} ({run + 1}/{MeasureRuns}): {leg}: {frames} kare, akışın en uzun karesi {worstStreamerMs:F2} ms ({worstDetail}), " +
                                      $"en uzun ham kare {worstFrameMs:F1} ms");
                worst.Add(worstStreamerMs);
            }

            worst.Sort();
            float median = worst[worst.Count / 2], longest = worst[worst.Count - 1];
            TestContext.WriteLine($"seed {seed}: akışın en uzun karesi {MeasureRuns} ölçümde ortanca {median:F2} ms, en uzun {longest:F2} ms");
            Assert.That(median, Is.LessThanOrEqualTo(FrameLimitMs), "akışın ana iş parçacığındaki en uzun karenin ortancası");
        }

        // Ayağın büyük kapısını oyuncu gibi ister; 1.5 s içinde kıpırdamalı, açılınca arkası çizili olmalı.
        private IEnumerator OpenBigDoor(ulong ownerCell, int slot, string label)
        {
            Assert.IsTrue(streamer.Growth.Ledger.TryGetCell(ownerCell, out StructureCell cell), $"{label}: kapının hücresi hazır değil");
            CellPortal portal = PortalAtSlot(cell, slot);
            DoorRequestResult request = streamer.RequestOpen(new DoorAddress(cell, slot), ChunkStreamer3D.PlayerRequester, false);
            float start = Time.realtimeSinceStartup;
            DoorView view = null;
            float decided = -1f, ready = -1f, rendered = -1f, bandsDone = -1f;
            int maxQueued = 0, maxBands = 0, lastPending = -1, lastQueued = -100;
            var timeline = new System.Text.StringBuilder();
            GrowthEngine growth = streamer.Growth;
            while (view == null || view.State == DoorState.Closed)
            {
                yield return null;
                Measure();
                float waited = Time.realtimeSinceStartup - start;
                Assert.Less(waited, 20f, $"{label}: kapı açılmadı ({request}): {streamer.DescribePendingDoors()}");
                if (view == null) streamer.TryGetDoor(portal.DoorId, out view);

                // Aşamalar: karar, arkasının hücresi (arka plan kurulumu), çizili; bekleyen parça sayısı.
                maxQueued = Mathf.Max(maxQueued, streamer.QueuedPartCount + streamer.BuildingPartCount);
                if (!growth.Ledger.TryGetEntry(portal.DoorId, out LedgerEntry entry)) continue;
                if (decided < 0f) decided = waited;
                ulong behind = growth.Ledger.CellBehind(entry, cell.Id);
                if (ready < 0f && growth.Ledger.TryGetCell(behind, out _)) ready = waited;
                if (growth.Ledger.TryGetCell(behind, out StructureCell legCell) && legCell.Interior is Core.Interiors.ShaftInterior inside)
                {
                    int pendingNow = inside.PendingBandCount, queuedNow = streamer.QueuedPartCount + streamer.BuildingPartCount;
                    if (pendingNow != lastPending || queuedNow / 20 != lastQueued / 20)
                    {
                        timeline.Append($" [{waited:F2} s: bant {pendingNow}, parça {queuedNow}, üretilen {inside.GeneratedBandCount}]");
                        lastPending = pendingNow;
                        lastQueued = queuedNow;
                    }

                    maxBands = Mathf.Max(maxBands, pendingNow);
                    if (bandsDone < 0f && maxBands > 0 && inside.PendingBandCount == 0) bandsDone = waited;
                }
                if (rendered < 0f && streamer.GetTier(behind) == CellTier.Rendered) rendered = waited;
            }

            float delay = Time.realtimeSinceStartup - start;
            TestContext.WriteLine($"{label} kapısı {delay:F2} s bekledi ({view.Width:F1} × {view.Height:F1} m): karar {decided:F2} s, " +
                                  $"hücre hazır {ready:F2} s, çizili {rendered:F2} s, en çok {maxQueued} bekleyen parça, " +
                                  $"iç dolgu {maxBands} bant ({bandsDone:F2} s'de bitti);{timeline}");
            Assert.That(delay, Is.LessThanOrEqualTo(DoorWaitSeconds), $"{label}: büyük kapı çok bekledi");
            Assert.That(view.Width, Is.EqualTo(6f).Within(0.01f), $"{label}: kapı 6 m değil");
            while (view.IsMoving)
            {
                yield return null;
                Measure();
            }
        }

        private IEnumerator WaitUntilIdleMeasured()
        {
            int guard = 0;
            while (!streamer.IsIdle)
            {
                yield return null;
                Assert.Less(++guard, 5000, "Akış bitmiyor.");
            }
        }

        // NUnit aynı nesneyi testler arasında kullanır: ölçüm her testte sıfırlanır.
        private void ResetMeasure()
        {
            worstStreamerMs = 0f;
            worstFrameMs = 0f;
            worstDetail = string.Empty;
            frames = 0;
        }

        // Akışın bu karede ana iş parçacığında harcadığı süre (kurma + yenileme + kapı denemesi).
        private void Measure()
        {
            frames++;
            float ms = streamer.LastBuildMs;
            bool refreshed = streamer.LastRefreshFrame == Time.frameCount;
            if (refreshed) ms += streamer.LastRefreshMs;
            if (ms > worstStreamerMs)
            {
                worstStreamerMs = ms;
                worstDetail = refreshed
                    ? $"kurma {streamer.LastBuildMs:F2}, görünürlük {streamer.LastVisibilityMs:F2}, plan {streamer.LastPlanMs:F2}, yakın çevre {streamer.LastNeighborhoodMs:F2} ms"
                    : $"kurma {streamer.LastBuildMs:F2} ms";
            }
            worstFrameMs = Mathf.Max(worstFrameMs, Time.unscaledDeltaTime * 1000f);
        }

        // Kurulu, en az dört ardışık kapısı olan ilk ayak; first giriş kapısıdır (aşağıda üç kapı daha var).
        private static FacilitySupport FindLeg(FacilityState state, out int first)
        {
            foreach (FacilitySupport leg in state.Supports)
            {
                if (!leg.IsBuilt || leg.Layout.DoorCount < DoorsDown + 1) continue;

                first = leg.Layout.Entry + DoorsDown < leg.Layout.DoorCount ? leg.Layout.Entry : leg.Layout.DoorCount - DoorsDown - 1;
                return leg;
            }

            first = -1;
            return null;
        }

        private static int LandingOf(Shaft shaft, ulong legCell, in GrowthSocket socket)
        {
            StructureCell cell = shaft.ToCell();
            CellPortal portal = cell.Portals[cell.IndexOfSlot(socket.Slot)];
            RoomOpening opening = cell.Rooms[portal.RoomIndex].ExtraOpenings[portal.Socket.OpeningIndex];
            return LandingIndexOf(shaft, opening.Edge, socket.Y / 16.0);
        }

        private static Vector3 DoorPoint(in GrowthSocket socket) => new Vector3((float)socket.X, socket.Y / 16f, (float)socket.Z);

        private static Vector3 Outward(SocketFacing facing)
        {
            switch (facing)
            {
                case SocketFacing.East: return Vector3.right;
                case SocketFacing.North: return Vector3.forward;
                case SocketFacing.West: return Vector3.left;
                default: return Vector3.back;
            }
        }

        private static ModuleLibrary LoadSceneLibrary()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<ModuleLibrary>(LibraryPath);
#else
            return null;
#endif
        }
    }
}
