using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Nav;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Görünmez takipçi oyun sahnesinde (DESIGN.md bölüm 24): açık ve kapalıyken kayıt aynı; 30 dakikalık hızlandırılmış
    /// oyunda iz kuralları, kapanan kapının açılabilmesi, duvardan geçmemesi; kare süresi ve bellek.
    /// </summary>
    public sealed class StalkerTests : SceneShotBase
    {
        private const float SubStep = 0.05f;
        private const int SubSteps = 5;

        private Stalker stalker;
        private int walkStep;

        private IEnumerator Begin()
        {
            yield return LoadScene("Takipci");
            stalker = streamer.GetComponent<Stalker>();
            Assert.IsNotNull(stalker, "sahnede Stalker yok (Takipçi Kur)");
            player.GetComponent<NoclipController>().SetActive(false);
            if (player.GetComponent("CharacterMovement") is Behaviour movement) movement.enabled = false; // Test yürütür.
            player.GetComponent<Rigidbody>().isKinematic = true;
            yield return null;
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator AcikVeKapaliyken_KayitBirebirAyni()
        {
            var texts = new string[2];
            for (int run = 0; run < 2; run++)
            {
                yield return Begin();
                stalker.enabled = run == 1;
                new FacilityExplorer(streamer.Growth).Open(200, true);
                yield return LookFrom(new Vector3(0f, 1f, 0f), new Vector3(5f, 1f, 0f));
                for (int i = 0; i < 400; i++)
                {
                    if (run == 1) Advance(SubSteps);
                    if (i % 20 == 0) new FacilityExplorer(streamer.Growth).Open(5, true);
                    yield return null;
                }

                if (run == 1) Assert.IsTrue(stalker.Brain.IsPlaced, "takipçi hiç yerleşmedi");
                var writer = new StringWriter();
                streamer.Growth.Ledger.Write(writer);
                texts[run] = writer.ToString();
                yield return UnloadScene();
            }

            Assert.AreEqual(texts[0], texts[1]);
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator OtuzDakika_IzKurallari_KapiHepAcilir_KareButcesi()
        {
            yield return Begin();
            FindCorridor(FacilityPieceKind.SideCorridor, FacilityCatalog.EskiTesis, 1.6f, 0, out _, out _, out _);
            var kinds = new int[(int)StalkerTraceKind.None];
            float sum = 0f, longest = 0f;
            int samples = 0, closed = 0;
            string slow = null;
            float late = 0f;
            float last = float.NegativeInfinity;
            StalkerTraceKind lastKind = StalkerTraceKind.None;
            var settings = ScriptableObject.CreateInstance<StalkerSettings>();
            foreach (string area in new[] { FacilityCatalog.HalkaAcik, FacilityCatalog.Personel, FacilityCatalog.Lojistik, FacilityCatalog.UstDuzey, FacilityCatalog.Gizli, FacilityCatalog.EskiTesis })
            {
                if (!TryFindArea(area, out List<int> nodes))
                {
                    TestContext.WriteLine($"{area}: bu dünyada yok");
                    continue;
                }

                NavGraph graph = stalker.Nav.Graph;
                int at = nodes[0];
                yield return LookFrom(StalkerBrain.ToVector(graph.PositionOf(at)) + Vector3.up, StalkerBrain.ToVector(graph.PositionOf(at)) + Vector3.up + Vector3.right);
                int count = stalker.TraceCount, relocations = stalker.Brain.Relocations;
                float entered = stalker.Clock.Now, shortest = float.MaxValue, longestGap = 0f;
                string heard = null;
                var search = new NavSearch(graph);
                var path = new List<int>();
                int next = 0;
                Vector3 before = stalker.Brain.Position;
                ulong lastDoor = 0;
                for (int frame = 0; frame < 1200; frame++) // 300 sn
                {
                    // 3 m/sn ile alanın düğümleri arasında; kapalı kapıyı geçerken açar.
                    for (float left = 3f * SubStep * SubSteps; left > 0f;)
                    {
                        if (next >= path.Count)
                        {
                            search.Begin(at, nodes[(int)(WorldHash.Mix64((ulong)walkStep++) % (ulong)nodes.Count)], 150.0);
                            while (search.State == NavSearchState.Running) search.Step(1000);
                            search.GetPath(path);
                            next = 0;
                            if (path.Count < 2) break;
                        }

                        Vector3 target = StalkerBrain.ToVector(graph.PositionOf(path[next])) + Vector3.up, from = player.transform.position;
                        if ((target - from).sqrMagnitude > 1e-4f)
                        {
                            Vector3 way = target - from;
                            way.y = 0f;
                            if (way.sqrMagnitude > 1e-4f) player.transform.rotation = Quaternion.LookRotation(way);
                            player.transform.position = Vector3.MoveTowards(from, target, left);
                            left -= Vector3.Distance(from, target);
                            if (left < 0f) break;
                        }

                        at = path[next++];
                        if (stalker.Nav.TryGetDoor(at, out NavDoor door) && TryAddress(door, out DoorAddress address)) streamer.RequestOpen(address, ChunkStreamer3D.PlayerRequester, false);
                    }

                    for (int i = 0; i < SubSteps; i++)
                    {
                        int had = stalker.Brain.Relocations;
                        bool wasPlaced = stalker.Brain.IsPlaced;
                        before = stalker.Brain.Position;
                        int collections = System.GC.CollectionCount(0);
                        Advance(1);
                        sum += stalker.LastTickMs;
                        if (stalker.LastTickMs > 0.3f) slow += $"\n  {area} kare {frame}: {stalker.LastTickMs:F2} ms, iz {(stalker.TraceCount != count ? stalker.Tension.Last.ToString() : "-")}, GC {System.GC.CollectionCount(0) - collections}";
                        longest = Mathf.Max(longest, stalker.LastTickMs);
                        if (stalker.Tension.Area != null && settings.TryGetArea(stalker.Tension.Area, out StalkerAreaData limits))
                        {
                            // Üst sınır ancak uygun yer varsa tutulabilir: aşım ölçülür, rapora yazılır.
                            float waited = Mathf.Min(stalker.Clock.Now - stalker.Clock.LastAt, stalker.Tension.SecondsInArea);
                            late = Mathf.Max(late, waited - Mathf.Max(limits.Seconds.y, settings.QuietSeconds));
                        }

                        samples++;
                        if (wasPlaced && had == stalker.Brain.Relocations) Assert.LessOrEqual(Vector3.Distance(before, stalker.Brain.Position), StalkerBrain.FastSpeed * SubStep + 1e-3f, "sıçradı");
                        if (stalker.TraceCount == count) continue;

                        count = stalker.TraceCount;
                        StalkerTraceKind kind = stalker.Tension.Last;
                        kinds[(int)kind]++;
                        float now = stalker.Clock.Now;
                        string here = stalker.Tension.Area; // Yürürken komşu alana geçmiş olabilir.
                        Assert.IsTrue(settings.TryGetArea(here, out StalkerAreaData row) && row.Allows(kind), $"{here}: {kind} izi olmamalıydı");
                        Assert.GreaterOrEqual(stalker.Tension.SecondsInArea, 59.5f, $"{here}: ilk 60 saniyede iz");
                        Assert.AreNotEqual(lastKind, kind, "aynı tür art arda");
                        lastKind = kind;
                        if (!float.IsInfinity(last))
                        {
                            Assert.GreaterOrEqual(now - last, row.Seconds.x - 0.1f, $"{here}: en az süre");
                            shortest = Mathf.Min(shortest, now - last);
                            longestGap = Mathf.Max(longestGap, now - last);
                        }

                        last = now;
                        heard += $" {now - entered:F0}:{kind}({here})";
                        if (kind == StalkerTraceKind.Move) CheckMoved();
                        if (kind == StalkerTraceKind.Door)
                        {
                            lastDoor = stalker.Traces.LastDoorId;
                            Assert.Greater(Vector3.Distance(stalker.Traces.LastPosition, player.transform.position), 7.5f, "yakındaki kapıyı kapattı");
                            closed++;
                        }
                    }

                    yield return null;
                    if (lastDoor == 0) continue;

                    // Kapanan kapı kilitli değildir, yeniden açılır.
                    for (int i = 0; i < 40; i++) yield return null;
                    Assert.IsTrue(TryAddressOf(lastDoor, out DoorAddress shut));
                    DoorRequestResult result = streamer.RequestOpen(shut, ChunkStreamer3D.PlayerRequester, false);
                    Assert.That(result == DoorRequestResult.Started || result == DoorRequestResult.Pending || result == DoorRequestResult.AlreadyDone, $"kapanan kapı açılmadı: {result}");
                    lastDoor = 0;
                }

                TestContext.WriteLine($"{area}: {nodes.Count} düğüm, durum {stalker.Brain.State}, uzaklık {stalker.Brain.NetDistance:F0} m, taşınma {stalker.Brain.Relocations - relocations}, ara {shortest:F0}-{longestGap:F0} sn, izler:{heard}");
            }

            float mean = sum / samples;
            TestContext.WriteLine($"{samples} adım, ortalama {mean:F4} ms, en uzun {longest:F3} ms; üst süre sınırı en çok {late:F0} sn aşıldı; sensör {kinds[0]}, kapı {kinds[1]}, lamba {kinds[2]}, eşya {kinds[3]}, yer {kinds[4]}; kapanan kapı {closed}; yavaşlar:{slow}");
            Assert.Greater(kinds[0] + kinds[1] + kinds[2] + kinds[3] + kinds[4], 0, "hiç iz yok");
            Assert.LessOrEqual(mean, 0.2f, "ortalama kare süresi");
            Assert.LessOrEqual(longest, 1f, "en uzun kare");

            // Dururken bellek ayrılmaz.
            stalker.enabled = false;
            for (int i = 0; i < 200; i++) Advance(1);
            Assert.That(() => { for (int i = 0; i < 20; i++) stalker.Advance(0.016f); }, Is.Not.AllocatingGCMemory());
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Sensor_Lamba_Kapi_Elektrik_TekTek()
        {
            yield return Begin();
            StructureCell cell = BestCell((info, id) => info.Kind == FacilityPieceKind.Gallery || info.Kind == FacilityPieceKind.Link,
                plan => plan.HasSensor ? 1 + plan.Lamps.Count : 0);
            while (!stalker.Nav.IsCurrent) stalker.Nav.Sync(1000, true);
            stalker.enabled = false; // Adımları test atar.
            NavGraph graph = stalker.Nav.Graph;
            Assert.IsTrue(graph.TryGetRange(cell.Id, out int start, out int count));
            int a = start, b = start;
            for (int i = start; i < start + count; i++)
            {
                for (int j = start; j < i; j++)
                {
                    if ((PositionOf(i) - PositionOf(j)).sqrMagnitude > (PositionOf(a) - PositionOf(b)).sqrMagnitude) (a, b) = (i, j);
                }
            }

            float length = Vector3.Distance(PositionOf(a), PositionOf(b));
            TestContext.WriteLine($"{cell}: {length:F0} m");
            Assert.Greater(length, 22f, "sensörlü koridor kısa");
            yield return LookFrom(PositionOf(a) + Vector3.up, PositionOf(b) + Vector3.up);
            player.transform.rotation = Quaternion.LookRotation(PositionOf(b) - PositionOf(a));
            Advance(5);

            // a) Uzaktaki dilim karanlıktır, takipçi geçince yanar, 8 sn sonra söner.
            stalker.Brain.PlaceAt(b);
            StalkerView view = new StalkerView { Position = player.transform.position, Forward = PositionOf(b) - PositionOf(a), Cell = cell.Id };
            Assert.IsNull(stalker.Traces.Try(StalkerTraceKind.Sensor, view), "sensör");
            Assert.IsFalse(streamer.KitViews.TryTouchSensor(cell.Id, PositionOf(b), true), "dilim yanmadı");

            // c) En çok 3 lamba titrer, 2 sn içinde biter; elektrik olayıyla aynı anda olmaz.
            string reason = stalker.Traces.Try(StalkerTraceKind.Lamp, view);
            Assert.IsNull(reason, reason);
            Assert.IsTrue(streamer.Outage.HasShiver(Time.time));
            Assert.IsFalse(streamer.Outage.HasShiver(Time.time + 2.01f), "2 sn'den uzun");
            float until = Time.time + 9f;
            while (Time.time < until) yield return null;
            Assert.IsTrue(streamer.KitViews.TryTouchSensor(cell.Id, PositionOf(b), true), "dilim sönmedi");
            var power = streamer.GetComponent<PowerEvent>();
            Assert.IsTrue(power.Begin(1f));
            StringAssert.Contains("elektrik", stalker.Traces.Try(StalkerTraceKind.Lamp, view));
            while (power.IsRunning) yield return null;

            // b) Oyuncunun açık bıraktığı uzak kapı: takipçi geçer, arkasından kapatır; oyuncu yeniden açabilir.
            NavDoor door = default;
            bool found = false;
            for (int n = 0; n < graph.NodeCount && !found; n++)
            {
                if (!stalker.Nav.TryGetDoor(n, out door) || !TryAddress(door, out DoorAddress maybe) || Vector3.Distance(PositionOf(n), player.transform.position) < 15f) continue;
                DoorRequestResult opened = streamer.RequestOpen(maybe, ChunkStreamer3D.PlayerRequester, false);
                for (int i = 0; i < 60; i++) yield return null;
                found = streamer.GetDoorState(maybe) == DoorState.Open;
            }

            Assert.IsTrue(found, "açılan uzak kapı yok");
            Assert.IsTrue(TryAddress(door, out DoorAddress address));
            stalker.Brain.PassThrough(door.Node, 2f);
            reason = stalker.Traces.Try(StalkerTraceKind.Door, view);
            Assert.IsNull(reason, reason);
            for (int i = 0; i < 60; i++) yield return null;
            Assert.AreEqual(DoorState.Closed, streamer.GetDoorState(address));
            Assert.AreEqual(DoorRequestResult.Started, streamer.RequestOpen(address, ChunkStreamer3D.PlayerRequester, false));
            for (int i = 0; i < 60; i++) yield return null;
            Assert.AreEqual(DoorState.Open, streamer.GetDoorState(address));

            // Oyuncu 8 m'den yakınsa dokunmaz.
            view.Position = PositionOf(door.Node) + Vector3.up;
            stalker.Brain.PassThrough(door.Node, 2f);
            StringAssert.Contains("yakın", stalker.Traces.Try(StalkerTraceKind.Door, view));
        }

        private Vector3 PositionOf(int node) => StalkerBrain.ToVector(stalker.Nav.Graph.PositionOf(node));

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Noclipte_Bekler_GTusuNedenYazar()
        {
            yield return Begin();
            new FacilityExplorer(streamer.Growth).Open(200, true);
            yield return LookFrom(new Vector3(0f, 1f, 0f), new Vector3(5f, 1f, 0f));
            for (int i = 0; i < 200 && (!stalker.Brain.IsPlaced || stalker.Brain.IsPaused); i++)
            {
                Advance(SubSteps);
                yield return null;
            }

            Assert.IsTrue(stalker.Brain.IsPlaced, "takipçi yerleşmedi");
            player.GetComponent<NoclipController>().SetActive(true);
            Advance(1);
            Vector3 at = stalker.Brain.Position;
            for (int i = 0; i < 100; i++) Advance(1);
            Assert.AreEqual(at, stalker.Brain.Position, "noclip'te yürüdü");
            Assert.IsFalse(stalker.TryNow());
            StringAssert.Contains("bekliyor", stalker.Message);
        }

        private void Advance(int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                stalker.Clock?.Skip(SubStep);
                stalker.Advance(SubStep);
            }
        }

        private readonly HashSet<ulong> movedOnce = new HashSet<ulong>();

        // Yer değiştiren sandalye: görünmezken, 1-3 m, bir kez; sabit eşyaya değmez, dik durur.
        private void CheckMoved()
        {
            KitProp prop = stalker.Traces.LastMoved;
            Assert.That(prop.Part == KitPart.Sandalye || prop.Part == KitPart.Tekerlekli_Sandalye, prop.Part.ToString());
            Assert.IsTrue(movedOnce.Add(prop.Id), "aynı eşya iki kez");
            Assert.IsFalse(streamer.KitViews.IsShown(prop.CellId), "oda görünüyor");
            Vector3 way = prop.Position - stalker.Traces.LastMovedFrom;
            way.y = 0f;
            Assert.That(way.magnitude, NUnit.Framework.Is.InRange(1f, 3f));
            Assert.Greater(((Vector3)prop.Pose.GetColumn(1)).y, 0.99f, "dik değil");
            Assert.IsTrue(streamer.KitViews.TryGetProps(prop.CellId, out KitPlan plan, out _));
            foreach (Core.Geometry.Aabb b in plan.Colliders)
            {
                Vector3 p = prop.Position;
                bool touches = p.x + 0.35f > b.Min.X && p.x - 0.35f < b.Max.X && p.z + 0.35f > b.Min.Z && p.z - 0.35f < b.Max.Z && b.Min.Y < p.y + 0.9f && b.Max.Y > p.y + 0.06f;
                Assert.IsFalse(touches, "sabit eşyayla çakışıyor");
            }
        }

        // Alanın en çok düğümlü kümesi: bir düğümünden yürünerek 60 m içinde kalanlar.
        private bool TryFindArea(string area, out List<int> nodes)
        {
            while (!stalker.Nav.IsCurrent) stalker.Nav.Sync(1000, true);
            NavGraph graph = stalker.Nav.Graph;
            WorldLedger ledger = streamer.Growth.Ledger;
            bool IsIn(int node) => graph.KindOf(node) != NavNodeKind.Door && ledger.TryGetPiece(graph.CellOf(node), out GrowthPiece piece) && !(piece.Shape is FacilitySupportShape) &&
                Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) && Facility.TryGetSector(info.Sector, out FacilitySector sector) && sector.Area.Id == area;
            nodes = null;
            var search = new NavSearch(graph);
            int tried = 0;
            for (int n = 0; n < graph.NodeCount && tried < 40; n += 7)
            {
                if (!IsIn(n)) continue;

                tried++;
                search.Begin(n, -1, 60.0);
                while (search.State == NavSearchState.Running) search.Step(1000);
                var found = new List<int> { n };
                for (int i = 1; i < search.SettledCount; i++) if (IsIn(search.SettledAt(i))) found.Add(search.SettledAt(i));
                if (found.Count > (nodes?.Count ?? 3)) nodes = found;
            }

            return nodes != null;
        }

        private bool TryAddress(in NavDoor door, out DoorAddress address)
        {
            StructureCell owner = Core.Sites.Layers.FacilityEntranceLayer.Hall;
            address = default;
            if (door.Cell != owner.Id && !streamer.Growth.Ledger.TryGetCell(door.Cell, out owner)) return false;
            address = new DoorAddress(owner, door.Slot);
            return true;
        }

        private bool TryAddressOf(ulong doorId, out DoorAddress address)
        {
            address = default;
            for (int n = 0; n < stalker.Nav.Graph.NodeCount; n++) if (stalker.Nav.TryGetDoor(n, out NavDoor door) && door.DoorId == doorId) return TryAddress(door, out address);
            return false;
        }
    }
}
