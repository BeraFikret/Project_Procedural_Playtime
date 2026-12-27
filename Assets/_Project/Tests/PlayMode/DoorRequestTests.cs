using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Aynı anda birçok kapı (oyuncular, ileride canavarlar): aynı karede 10 istek, 5'i görüş dışında. Hepsi kayda
    /// girer (sıra: kare, eşitse kapı kimliği), çakışma yok, karar karesi bütçede; görünen kapılar arkası
    /// kurulunca açılır, görünmeyenler oraya gidilince açık ve arkası yerinde. Bir kapı açılırken başka bir kapı
    /// açılıp kapatılabilir.
    /// </summary>
    public class DoorRequestTests : StructureTestBase
    {
        private const int Visible = 5;
        private const int Hidden = 5;
        private const float MaxOpeningFrameMs = 4f;
        private const float WaitSeconds = 20f;

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator OnKapi_AyniKarede_BesiGorusDisinda_HepsiKayitta_CakismaYok()
        {
            CreateStreamer();
            yield return WaitUntilIdle();
            GrowthEngine growth = streamer.Growth;

            // Kök şaftın sahanlıklarından en çok çözülmemiş kapı görüneni: oradan görünenler ve görünmeyenler (uzakta).
            var seen = new List<DoorAddress>();
            var unseen = new List<DoorAddress>();
            Vector3 best = Vector3.zero;
            int bestCount = -1;
            for (int landing = 0; landing < 6; landing++)
            {
                Vector3 at = ToVector(RootSite.Shaft.GetLandingCenter(landing)) + Vector3.up * Eye;
                streamer.TeleportTarget(at);
                yield return WaitUntilIdle();
                CollectDoors(growth, seen, unseen);
                if (seen.Count > bestCount)
                {
                    bestCount = seen.Count;
                    best = at;
                }
            }

            streamer.TeleportTarget(best);
            yield return WaitUntilIdle();
            CollectDoors(growth, seen, unseen);

            TestContext.WriteLine($"çözülmemiş kapı: sahnede {seen.Count}, görüş dışında {unseen.Count}");
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(Visible + 1), "sahnede yeterli kapı yok");
            Assert.That(unseen.Count, Is.GreaterThanOrEqualTo(Hidden), "görüş dışında yeterli kapı yok");

            // B: önce açılır; sonra öbür kapılar beklerken kapatılıp yeniden açılacak.
            // Kilitlenen kapı B olamaz; sıradaki görünen kapı denenir.
            DoorAddress other = default;
            while (seen.Count > Visible)
            {
                other = seen[seen.Count - 1];
                seen.RemoveAt(seen.Count - 1);
                Assert.AreEqual(DoorRequestResult.Pending, streamer.RequestOpen(other, ChunkStreamer3D.PlayerRequester, false));
                yield return WaitOpen(other);
                if (streamer.GetDoorState(other) == DoorState.Open) break;

                other = default;
            }

            Assert.IsTrue(other.IsValid, "açılabilen bir B kapısı bulunamadı");
            CollectDoors(growth, seen, unseen);
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(Visible), "B'den sonra sahnede yeterli kapı yok");

            // Aynı karede 10 istek, ters sırayla (kayıt sırası çağrı sırasına bağlı olmamalı).
            List<DoorAddress> requested = seen.Take(Visible).Concat(unseen.Take(Hidden)).ToList();
            int ledgerBefore = growth.Ledger.Count;
            for (int i = requested.Count - 1; i >= 0; i--)
            {
                Assert.AreEqual(DoorRequestResult.Pending, streamer.RequestOpen(requested[i], 1 + i, false), $"{requested[i]}");
            }

            // Kararlar karenin sonunda, kare bütçesine bölünerek.
            // Öbür 10 kapı sıradayken B kapatılır (hemen kıpırdar); kapanırken 10 kapı ilerlemeye devam eder.
            Assert.AreEqual(10, streamer.PendingDoorCount);
            Assert.AreEqual(DoorRequestResult.Started, streamer.RequestClose(other, ChunkStreamer3D.PlayerRequester));
            Assert.IsTrue(streamer.TryGetDoor(other.DoorId, out DoorView b) && b.IsClosing, "B kapanmıyor");

            int frames = 0;
            bool reopened = false;
            float giveUp = Time.realtimeSinceStartup + WaitSeconds;
            while (streamer.PendingDoorCount > 0 || !reopened || b.IsMoving)
            {
                yield return null;
                frames++;
                Assert.Less(Time.realtimeSinceStartup, giveUp,
                    $"kapılar açılmadı (B yeniden açıldı {reopened}, B hareket {b.IsMoving}): {streamer.DescribePendingDoors()}");
                Assert.IsTrue(streamer.TryGetDoor(other.DoorId, out b), "B sahneden çıktı");
                if (!reopened && !b.IsMoving)
                {
                    Assert.AreEqual(DoorState.Closed, b.State, "B kapanmadı");
                    Assert.AreEqual(DoorRequestResult.Started, streamer.RequestOpen(other, ChunkStreamer3D.PlayerRequester, false),
                        "kararı verilmiş kapı hemen açılmalı");
                    reopened = true;
                }
            }

            Assert.AreEqual(DoorState.Open, b.State, "B yeniden açılmadı");

            // 10'u da kayıtta; sıra kapı kimliğine göre (hepsi aynı karede istendi).
            var entries = new List<LedgerEntry>();
            foreach (DoorAddress address in requested)
            {
                Assert.IsTrue(growth.Ledger.TryGetEntry(address.DoorId, out LedgerEntry entry), $"{address}: kayıtta yok");
                Assert.GreaterOrEqual(entry.Sequence, ledgerBefore);
                entries.Add(entry);
            }

            List<ulong> bySequence = entries.OrderBy(e => e.Sequence).Select(e => e.SocketId).ToList();
            CollectionAssert.AreEqual(bySequence.OrderBy(id => id).ToList(), bySequence, "kayıt sırası kapı kimliğine göre değil");
            int locked = entries.Count(e => e.Outcome == GrowthOutcome.Locked);
            int collisions = CountCollisions(growth.Ledger);
            TestContext.WriteLine($"10 istek: {frames} karede bitti, {locked} kilit; en uzun karar karesi " +
                                  $"{streamer.LongestDoorAttemptMs:F2} ms; E'den kıpırdamaya son {streamer.LastDoorOpenDelayMs:F0} ms, " +
                                  $"en uzun {streamer.LongestDoorOpenDelayMs:F0} ms; çakışma {collisions}");
            Assert.AreEqual(0, collisions, "parçalar çakışıyor");
            Assert.Less(streamer.LongestDoorAttemptMs, MaxOpeningFrameMs, "karar karesi bütçeyi aştı");

            // Görünen kapılar: açık (kilitli değilse).
            for (int i = 0; i < Visible; i++)
            {
                if (entries[i].Outcome == GrowthOutcome.Locked) continue;

                Assert.AreEqual(DoorState.Open, streamer.GetDoorState(requested[i]), $"{requested[i]}: açılmadı");
            }

            // Görüş dışındakiler: kararı ve durumu hemen; oraya gidilince kapı açık, arkası çizili, kayıt aynı.
            string ledger = Text(growth.Ledger);
            for (int i = Visible; i < requested.Count; i++)
            {
                DoorAddress address = requested[i];
                if (entries[i].Outcome == GrowthOutcome.Locked) continue;

                Assert.AreEqual(DoorState.Open, streamer.GetDoorState(address), $"{address}: görüş dışında açılmadı");
                StructureCell owner = address.Owner;
                CellPortal portal = PortalAtSlot(owner, address.Slot);
                DoorPlacement.Get(owner, portal, out Vec3 origin, out Vec3 forward, out _, out _, out _);
                Vector3 stand = ToVector(origin) - ToVector(forward) * 1.2f + Vector3.up * Eye;
                streamer.TeleportTarget(stand);
                yield return WaitUntilIdle();

                Assert.IsTrue(streamer.TryGetDoor(address.DoorId, out DoorView view), $"{address}: yanına gidince kapı yok");
                Assert.AreEqual(DoorState.Open, view.State, $"{address}: yanına gidince açık değil");
                ulong behind = growth.Ledger.CellBehind(entries[i], owner.Id);
                Assert.AreEqual(CellTier.Rendered, streamer.GetTier(behind), $"{address}: arkası çizilmedi");
            }

            Assert.AreEqual(ledger, Text(growth.Ledger), "gidince kayıt değişti");
        }

        private void CollectDoors(GrowthEngine growth, List<DoorAddress> seen, List<DoorAddress> unseen)
        {
            seen.Clear();
            unseen.Clear();
            foreach (StructureCell cell in RootSite.Cells)
            {
                foreach (CellPortal portal in cell.Portals)
                {
                    if (portal.Kind != EdgeState.Door || !growth.IsUnresolved(portal) || !GrowthEngine.CanGrow(portal)) continue;

                    (streamer.TryGetDoor(portal.DoorId, out _) ? seen : unseen).Add(new DoorAddress(cell, portal.Slot));
                }
            }
        }

        // Kare sayısı değil süre: grafiksiz koşuda kare çok kısadır, kapının kayması 0.4 sn sürer.
        private IEnumerator WaitOpen(DoorAddress address)
        {
            float giveUp = Time.realtimeSinceStartup + WaitSeconds;
            while (Time.realtimeSinceStartup < giveUp && (streamer.PendingDoorCount > 0 || IsMoving(address))) yield return null;
        }

        private bool IsMoving(DoorAddress address) => streamer.TryGetDoor(address.DoorId, out DoorView view) && view.IsMoving;

        private static IEnumerator WaitWhileMoving(DoorView door)
        {
            float giveUp = Time.realtimeSinceStartup + WaitSeconds;
            while (Time.realtimeSinceStartup < giveUp && door.IsMoving) yield return null;
        }

        // Ayrı parçaların hücreleri birbirine girmiyor (değmek serbest).
        private static int CountCollisions(WorldLedger ledger)
        {
            int count = 0;
            IReadOnlyList<GrowthPiece> pieces = ledger.Pieces;
            for (int a = 0; a < pieces.Count; a++)
            {
                for (int b = a + 1; b < pieces.Count; b++)
                {
                    foreach (Aabb x in pieces[a].Boxes)
                    {
                        foreach (Aabb y in pieces[b].Boxes)
                        {
                            if (WorldLedger.Intersect(x, y, GrowthEngine.Tolerance)) count++;
                        }
                    }
                }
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
