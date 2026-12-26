using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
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
    /// M8 sahnede: çözülmemiş kapı E ile denenince karar aynı karede verilir (ana iş parçacığı &lt; 4 ms), kapı
    /// arkası çizilip collider'ı hazır olunca açılır; 200 m uzaklaşıp dönünce aynı odalar gelir (kayıt kalıcı).
    /// </summary>
    public class GrowthDoorTests : StructureTestBase
    {
        private const float Floor = SocketTestLayer.FloorY / 16f;
        private const float MaxOpeningFrameMs = 4f;

        [UnityTest]
        public IEnumerator KapiDenenince_ArkasiKurulur_SonraAcilir_VeDonunceAyniOdalar()
        {
            CreateStreamer(definition: WorldDefinition.Default.With(new SocketTestLayer()));
            Vector3 home = new Vector3(-1.5f, Floor + Eye, 0f);
            targetObject.transform.position = home;
            yield return WaitUntilIdle();

            Assert.IsTrue(RootSite.TryGetCell(SocketTestLayer.IdA, out StructureCell a));
            DoorView spare = DoorAtSlot(a, CellPortal.ExtraSlotOf(0, 1));
            ulong doorId = spare.DoorId;
            GrowthEngine growth = streamer.Growth;
            Assert.IsTrue(growth.IsUnresolved(spare.Portal));
            int pieces = growth.Ledger.Pieces.Count;
            Assert.AreEqual(0, pieces, "hiçbir kapı açılmadan parça var");

            // E: karar bu karede. Kapı hemen açılmaz; arkası kurulana kadar bekler.
            int collections = System.GC.CollectionCount(0);
            Assert.IsTrue(streamer.TryToggleDoor(spare), "çözülmemiş kapı denenemedi");
            float attemptMs = streamer.LastDoorAttemptMs;
            bool collected = System.GC.CollectionCount(0) != collections;
            Assert.IsTrue(growth.Ledger.TryGetEntry(doorId, out LedgerEntry entry));
            Assert.AreEqual(GrowthOutcome.Grown, entry.Outcome, entry.ToLine());
            ulong behind = growth.Ledger.CellBehind(entry, a.Id);
            Assert.IsTrue(streamer.TryGetDoor(doorId, out DoorView door));
            Assert.AreEqual(DoorState.Closed, door.State, "arkası kurulmadan açıldı");

            float worstBuildMs = 0f;
            int frames = 0;
            while (door.State == DoorState.Closed)
            {
                yield return null;
                worstBuildMs = Mathf.Max(worstBuildMs, streamer.LastBuildMs);
                Assert.Less(++frames, 600, "kapı açılmadı");
                Assert.IsTrue(streamer.TryGetDoor(doorId, out door));
            }

            // Kapı açılmaya başladığı karede arkası çizili ve collider'ları hazır.
            Assert.AreEqual(CellTier.Rendered, streamer.GetTier(behind));
            Assert.IsTrue(growth.Ledger.TryGetCell(behind, out StructureCell grown));
            int parts = AssertReady(grown);
            Assert.Greater(parts, 0);
            TestContext.WriteLine($"{growth.LastDecision}: deneme {attemptMs:F2} ms, karar {growth.LastDecisionMilliseconds:F3} ms, " +
                                  $"{frames} kare bekledi, en uzun kurulum karesi {worstBuildMs:F2} ms, denemede GC {(collected ? "var" : "yok")}");
            Assert.Less(attemptMs, MaxOpeningFrameMs, "açılış karesinde ana iş parçacığı");

            while (door.IsMoving) yield return null;
            yield return WaitUntilIdle();

            // Açık kapıdan bakınca parçanın duvarına değer (dünya kapalı).
            Assert.IsTrue(Physics.Raycast(new Vector3(2f, Floor + 1f, 1.75f), Vector3.right, out RaycastHit hit, 60f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "kapının arkası boşluk");
            Assert.Greater(hit.point.x, 4.3f, "açık kapıdan geçilemiyor");

            // 200 m'den uzağa gidip dönünce: aynı kayıt, aynı odalar, kapı açık.
            var cells = new List<StructureCell>();
            foreach (GrowthPiece piece in growth.Ledger.Pieces) cells.AddRange(piece.Cells);
            Dictionary<CellPart, Vector3[]> before = Snapshot(cells);
            string ledger = Text(growth.Ledger);

            // Gizlenen hücrenin görünümü bekleme süresi dolunca bırakılır (CellDoorTests ile aynı süre).
            streamer.TeleportTarget(home + new Vector3(260f, 0f, 0f));
            yield return WaitUntilIdle();
            yield return new WaitForSeconds(3.2f);
            yield return WaitUntilIdle();
            Assert.AreEqual(CellTier.Hidden, streamer.GetTier(behind), "uzakta parça hâlâ yüklü");
            Assert.AreEqual(0, Snapshot(cells).Count, "uzakta parçanın görünümü kaldı");

            streamer.TeleportTarget(home);
            yield return WaitUntilIdle();
            Assert.AreEqual(ledger, Text(growth.Ledger), "dönüşte kayıt değişti");
            Assert.IsTrue(streamer.TryGetDoor(doorId, out door));
            Assert.AreEqual(DoorState.Open, door.State);
            AssertSame(before, Snapshot(cells));
        }

        // Hücrenin sahnedeki bütün parçaları hazır ve collider'ı açık mı? Parça sayısı.
        private int AssertReady(StructureCell cell)
        {
            int count = 0;
            foreach (KeyValuePair<CellPart, Vector3[]> pair in Snapshot(new[] { cell }))
            {
                Assert.IsTrue(streamer.TryGetPartView(pair.Key, out ChunkView3D view));
                Assert.AreEqual(ChunkViewState.Ready, view.State);
                Assert.IsTrue(!view.HasWalls || view.WallCollider.enabled, "duvar collider'ı hazır değil");
                Assert.IsTrue(!view.HasPlates || view.PlateCollider.enabled, "zemin collider'ı hazır değil");
                count++;
            }

            return count;
        }

        private static string Text(WorldLedger ledger)
        {
            var writer = new System.IO.StringWriter();
            ledger.Write(writer);
            return writer.ToString();
        }
    }
}
