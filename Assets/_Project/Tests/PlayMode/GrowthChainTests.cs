using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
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
    /// Gri perde hatası (A): oyuncu büyümüş bir odanın içinde hiç kıpırdamadan sırayla kapıları açar, en az 5 oda
    /// derinliğe kadar (3 seed, sahnedeki gerçek modül kütüphanesi). Kapının kıpırdadığı karede arkası çizili
    /// (Rendered) ve collider'ı hazır olmalı. Kural (a) ile bağlanan kapıda da (C halkası) aynı.
    /// </summary>
    public sealed class GrowthChainTests : StructureTestBase
    {
        private static readonly int[] Seeds = { 12345, 777, -7 };

        // Oyuncunun odası 0. derinliktir; Levels derinliğe ulaşınca (ya da MaxOpenings kapıda) durulur.
        private const int Levels = 6;
        private const int MaxOpenings = 60;
        private const int MaxStartRooms = 3;
        private const float WaitSeconds = 20f;
        private const string LibraryPath = "Assets/_Project/Prefabs/ModuleTest/ModuleTestLibrary.asset";

        private sealed class Stats
        {
            public int Opened, Locked, Bad;
            public int Connected, ConnectedBad;
            public readonly List<float> Delays = new List<float>();
            public readonly List<string> Problems = new List<string>();
            public float WorstVisibilityMs, WorstRefreshMs;
            public int Rings, Rendered, Panels;
            public readonly List<int> Depths = new List<int>();
            public readonly List<float> Visibility = new List<float>();
            public readonly List<float> Refresh = new List<float>();
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator StandingStill_EveryDoorOpensOntoABuiltRoom_FiveRoomsDeep_AlsoForRuleA()
        {
            var stats = new Stats();
            yield return RunSeeds(-1, stats);
            Report(stats, "akışın varsayılanı");

            Assert.AreEqual(0, stats.Bad, "arkası çizilip collider'ı hazır olmadan açılan kapı");
            Assert.AreEqual(0, stats.ConnectedBad, "kural (a): arkası hazır olmadan açılan kapı");
            Assert.That(stats.Rings, Is.GreaterThan(0), "hiçbir seed'de C halkası kurulamadı");
            Assert.That(stats.Connected, Is.GreaterThan(0), "kural (a) ile bağlanan kapı yok");
            foreach (int depth in stats.Depths) Assert.That(depth, Is.GreaterThanOrEqualTo(5), "5 oda derinliğe inilemedi");
        }

        /// <summary>
        /// Aynı gri perde denetimi tesis yerleşiminde (DESIGN.md bölüm 18): ilk ana koridorda kıpırdamadan, en derindeki
        /// keşfedilmemiş parçanın kapıları açılır; her kapı arkası çizilip collider'ı hazır olunca kıpırdar.
        /// </summary>
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator FacilityWorld_StandingStill_EveryDoorOpensOntoABuiltPiece_FiveDeep()
        {
            ModuleLibrary library = LoadSceneLibrary();
            var stats = new Stats();
            foreach (int seed in Seeds)
            {
                if (streamerObject != null)
                {
                    Object.Destroy(streamerObject);
                    Object.Destroy(targetObject);
                    yield return null;
                }

                CreateStreamer(modules: library, seed: seed, definition: WorldDefinition.Facility);
                yield return WaitUntilIdle();
                GrowthEngine growth = streamer.Growth;
                Assert.AreEqual(1, growth.Ledger.Count, "başlangıçta yalnızca ilk ana koridor hazır olmalı");
                GrowthPiece main = growth.Ledger.Pieces[0];
                streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(main.Cells[0].Rooms[0]));
                yield return WaitUntilIdle();
                Vector3 stand = targetObject.transform.position;

                var open = new List<(ulong Cell, int Depth)> { (main.CellIds[0], 0) };
                int depth = 0, opened = 0;
                while (open.Count > 0 && depth < Levels && opened < MaxOpenings)
                {
                    int pick = 0;
                    for (int i = 1; i < open.Count; i++) if (open[i].Depth > open[pick].Depth) pick = i;
                    (ulong id, int level) = open[pick];
                    open.RemoveAt(pick);
                    for (int guard = 0; guard < 16; guard++)
                    {
                        Assert.IsTrue(growth.Ledger.TryGetCell(id, out StructureCell cell));
                        int slot = FirstDoor(growth, cell);
                        if (slot < 0) break;

                        ulong behind = 0;
                        opened++;
                        yield return OpenAndWatch(cell, slot, stats, false, $"tesis seed {seed} derinlik {level}", value => behind = value);
                        if (behind == 0 || !growth.Ledger.TryGetCell(behind, out StructureCell grown)) continue;

                        depth = Mathf.Max(depth, level + 1);
                        if (CountDoors(growth, grown) > 0) open.Add((behind, level + 1));
                    }
                }

                Assert.AreEqual(stand, targetObject.transform.position, "oyuncu kıpırdadı");
                stats.Depths.Add(depth);
            }

            Report(stats, "tesis yerleşimi");
            Assert.AreEqual(0, stats.Bad, "arkası çizilip collider'ı hazır olmadan açılan kapı");
            Assert.AreEqual(0, stats.ConnectedBad, "kural (a): arkası hazır olmadan açılan kapı");
            foreach (int d in stats.Depths) Assert.That(d, Is.GreaterThanOrEqualTo(5), "5 parça derinliğe inilemedi");
        }

        /// <summary>
        /// Portal sınırının maliyeti (A3): aynı açılışlar 4 ve 8 sınırıyla; bütün kapılar açıkken oyuncunun yerinde
        /// görünürlük ve yenileme süresi, görünen hücre sayısı. Eşik yok (makineye bağlı); karşılaştırma içindir.
        /// </summary>
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Olcum_PortalSiniri([Values(4, 8)] int hops)
        {
            var stats = new Stats();
            yield return RunSeeds(hops, stats);
            Report(stats, $"portal sınırı {hops}");

            // Sınırda kalan açık kapı boşluk göstermez: açıklığı koyu panel kapatır.
            if (stats.Bad > 0) Assert.That(stats.Panels, Is.GreaterThan(0), "sınırdaki açık kapıda koyu panel yok");
        }

        /// <summary>
        /// Portal sınırının maliyeti iskelette (A3): uğrak noktalarında (spawn, şaft, trunk...) sahnedeki gibi uzak
        /// halka açıkken görünürlük ve yenileme süresi, görünen hücre sayısı. Eşik yok.
        /// </summary>
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Olcum_PortalSiniri_IskeletTuru([Values(4, 8)] int hops)
        {
            CreateStreamer(farRange: ChunkStreamer3D.DefaultFarRangeMeters, maxPortalHops: hops);
            yield return WaitUntilIdle();
            var visibility = new List<float>();
            var refresh = new List<float>();
            int rendered = 0;
            for (int stop = 0; stop < TourStops.Count; stop++)
            {
                TeleportToNextStop();
                yield return WaitUntilIdle();
                for (int i = 0; i < 20; i++)
                {
                    streamer.TeleportTarget(targetObject.transform.position);
                    visibility.Add(streamer.LastVisibilityMs);
                    refresh.Add(streamer.LastRefreshMs);
                    rendered = Mathf.Max(rendered, streamer.RenderedCellCount);
                    yield return null;
                }
            }

            TestContext.WriteLine($"iskelet turu, portal sınırı {hops}, {TourStops.Count} durak: görünürlük ortalama " +
                                  $"{visibility.Average():F3} ms, en çok {visibility.Max():F3} ms; yenileme ortalama " +
                                  $"{refresh.Average():F3} ms, en çok {refresh.Max():F3} ms; görünen hücre en çok {rendered}");
        }

        private IEnumerator RunSeeds(int hops, Stats stats)
        {
            ModuleLibrary library = LoadSceneLibrary();
            Assert.IsNotNull(library, "sahnedeki modül kütüphanesi yüklenemedi");
            foreach (int seed in Seeds)
            {
                if (streamerObject != null)
                {
                    Object.Destroy(streamerObject);
                    Object.Destroy(targetObject);
                    yield return null;
                }

                CreateStreamer(modules: library, seed: seed, maxPortalHops: hops);
                yield return WaitUntilIdle();
                Assert.AreEqual(0, streamer.Growth.Ledger.Count, "başlangıçta kayıt boş değil");

                // Kural (a): C halkası (kayıt boşken, ayrı bir motorda denenir, sonra aynı satırlar uygulanır).
                bool ring = false;
                yield return Ring(stats, value => ring = value);
                if (ring) stats.Rings++;

                int reached = 0;
                yield return Chain(seed, stats, value => reached = value);
                stats.Depths.Add(reached);

                // Bütün kapılar açıkken yerinde: görünürlüğün ve yenilemenin süresi.
                yield return WaitUntilIdle();
                for (int i = 0; i < 60; i++)
                {
                    streamer.TeleportTarget(targetObject.transform.position);
                    stats.Visibility.Add(streamer.LastVisibilityMs);
                    stats.Refresh.Add(streamer.LastRefreshMs);
                    stats.Rendered = Mathf.Max(stats.Rendered, streamer.RenderedCellCount);
                    stats.Panels = Mathf.Max(stats.Panels, streamer.CappedPanelCount);
                    yield return null;
                }
            }
        }

        private static void Report(Stats stats, string label)
        {
            float mean = stats.Delays.Count > 0 ? stats.Delays.Average() : 0f;
            float max = stats.Delays.Count > 0 ? stats.Delays.Max() : 0f;
            TestContext.WriteLine($"{label}, {Seeds.Length} seed: {stats.Opened} kapı açıldı ({stats.Locked} kilit), ulaşılan " +
                                  $"derinlik {string.Join("/", stats.Depths)}; arkası hazır olmadan kıpırdayan {stats.Bad}; kural (a) " +
                                  $"halkası {stats.Rings}, bağlanan {stats.Connected}, hazır olmadan kıpırdayan {stats.ConnectedBad}");
            TestContext.WriteLine($"  E'den kıpırdamaya: ortalama {mean:F0} ms, en uzun {max:F0} ms ({stats.Delays.Count} kapı); " +
                                  $"açılışlar sırasında en uzun görünürlük {stats.WorstVisibilityMs:F2} ms, en uzun yenileme " +
                                  $"{stats.WorstRefreshMs:F2} ms");
            if (stats.Visibility.Count > 0)
            {
                TestContext.WriteLine($"  kapılar açıkken yerinde: görünürlük ortalama {stats.Visibility.Average():F3} ms, en çok " +
                                      $"{stats.Visibility.Max():F3} ms; yenileme ortalama {stats.Refresh.Average():F3} ms, en çok " +
                                      $"{stats.Refresh.Max():F3} ms; görünen hücre en çok {stats.Rendered}, koyu panel en çok {stats.Panels}");
            }

            foreach (string line in stats.Problems.Take(20)) TestContext.WriteLine($"  ! {line}");
        }

        // Büyümüş bir odaya ışınlanır, kıpırdamadan kapıları açar: her seferinde en derindeki keşfedilmemiş odanın
        // bütün kapıları (çıkmaz sokakta geri döner). Ulaşılan derinliği bildirir (oyuncunun odası 0). Dünya o odanın
        // çevresinde kapanırsa (kilit, yalnızca kapaklı modül) başka bir büyümüş odadan yeniden dener.
        private IEnumerator Chain(int seed, Stats stats, System.Action<int> reached)
        {
            GrowthEngine growth = streamer.Growth;
            var tried = new HashSet<ulong>();
            int best = 0;
            for (int attempt = 0; attempt < MaxStartRooms && best < Levels; attempt++)
            {
                GrowthPiece start = GrowUntil(p => p.Template.Tag == GrowthTemplates.RoomTag && p.Cells.Length == 1 &&
                                                   !tried.Contains(p.CellIds[0]) && CountDoors(growth, p.Cells[0]) >= 2, out _);
                tried.Add(start.CellIds[0]);
                streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(start.Cells[0].Rooms[0]));
                yield return WaitUntilIdle();
                Vector3 stand = targetObject.transform.position;

                var open = new List<(ulong Cell, int Depth)> { (start.CellIds[0], 0) };
                int depth = 0, opened = 0;
                while (open.Count > 0 && depth < Levels && opened < MaxOpenings)
                {
                    int pick = 0;
                    for (int i = 1; i < open.Count; i++) if (open[i].Depth > open[pick].Depth) pick = i;
                    (ulong id, int level) = open[pick];
                    open.RemoveAt(pick);

                    for (int guard = 0; guard < 16; guard++)
                    {
                        Assert.IsTrue(growth.Ledger.TryGetCell(id, out StructureCell cell));
                        int slot = FirstDoor(growth, cell);
                        if (slot < 0) break;

                        ulong behind = 0;
                        opened++;
                        yield return OpenAndWatch(cell, slot, stats, false, $"seed {seed} oda {attempt} derinlik {level}",
                            value => behind = value);
                        if (behind == 0 || !growth.Ledger.TryGetCell(behind, out StructureCell grown)) continue;

                        depth = Mathf.Max(depth, level + 1);
                        if (CountDoors(growth, grown) > 0) open.Add((behind, level + 1));
                    }
                }

                Assert.AreEqual(stand, targetObject.transform.position, "oyuncu kıpırdadı");
                TestContext.WriteLine($"seed {seed}, {attempt + 1}. başlangıç odası: {opened} kapı, derinlik {depth}");
                best = Mathf.Max(best, depth);
            }

            reached(best);
        }

        // Kapıyı E gibi ister, kıpırdadığı kareye kadar bekler; o karede arkası çizili ve collider'ı hazır mı?
        // Arkasındaki hücreyi bildirir (kilitliyse 0).
        private IEnumerator OpenAndWatch(StructureCell cell, int slot, Stats stats, bool expectConnected, string label,
            System.Action<ulong> result)
        {
            GrowthEngine growth = streamer.Growth;
            var address = new DoorAddress(cell, slot);
            DoorRequestResult request = streamer.RequestOpen(address, ChunkStreamer3D.PlayerRequester, false);
            Assert.AreEqual(DoorRequestResult.Pending, request, $"{label}: {address}");

            float giveUp = Time.realtimeSinceStartup + WaitSeconds;
            DoorView view = null;
            LedgerEntry entry = null;
            while (true)
            {
                yield return null;
                stats.WorstVisibilityMs = Mathf.Max(stats.WorstVisibilityMs, streamer.LastVisibilityMs);
                stats.WorstRefreshMs = Mathf.Max(stats.WorstRefreshMs, streamer.LastRefreshMs);
                Assert.Less(Time.realtimeSinceStartup, giveUp, $"{label}: kapı açılmadı: {streamer.DescribePendingDoors()}");
                if (entry == null && !growth.Ledger.TryGetEntry(address.DoorId, out entry)) continue;

                if (entry.Outcome == GrowthOutcome.Locked)
                {
                    stats.Locked++;
                    result(0);
                    yield break;
                }

                if (streamer.TryGetDoor(WorldLedger.DoorOf(entry), out view))
                {
                    if (view.State == DoorState.Closed) continue;

                    break; // Kapı bu karede kıpırdadı.
                }

                // Görünümü yokken açıldı: oyuncunun odasından görünen kapı sahnede olmalıydı.
                if (streamer.PendingDoorCount == 0 && streamer.GetDoorState(address) != DoorState.Closed)
                {
                    stats.Opened++;
                    stats.Bad++;
                    stats.Problems.Add($"{label}: {entry.Outcome} {address}: kapı sahnede yokken açıldı");
                    result(growth.Ledger.CellBehind(entry, cell.Id));
                    yield break;
                }
            }

            ulong behind = growth.Ledger.CellBehind(entry, cell.Id);
            stats.Opened++;
            stats.Delays.Add(streamer.LastDoorOpenDelayMs);
            bool connected = entry.Outcome == GrowthOutcome.Connected;
            if (connected) stats.Connected++;
            if (expectConnected) Assert.IsTrue(connected, $"{label}: kural (a) beklenirken {entry.Outcome}");

            string problem = WhyNotReady(behind);
            if (problem != null)
            {
                if (connected) stats.ConnectedBad++;
                else stats.Bad++;
                stats.Problems.Add($"{label}: {entry.Outcome} {address}: {problem}");
            }

            float done = Time.realtimeSinceStartup + WaitSeconds;
            while (view.IsMoving && Time.realtimeSinceStartup < done) yield return null;
            result(behind);
        }

        // Hücre çizili mi, istenen bütün parçaları kurulu ve collider'ları açık mı? Değilse neden.
        private string WhyNotReady(ulong cellId)
        {
            CellTier tier = streamer.GetTier(cellId);
            if (tier != CellTier.Rendered) return $"arkası {tier}";
            if (!streamer.IsCellBuilt(cellId)) return "arkasının parçaları kurulmadı";

            if (!streamer.Growth.Ledger.TryGetCell(cellId, out StructureCell cell)) return null; // İskelet hücresi.

            int parts = 0;
            foreach (KeyValuePair<CellPart, ChunkView3D> pair in PartsOf(cell))
            {
                ChunkView3D view = pair.Value;
                parts++;
                if (view.State != ChunkViewState.Ready) return $"parça {pair.Key} {view.State}";
                if (view.HasWalls && !view.WallCollider.enabled) return "duvar collider'ı kapalı";
                if (view.HasPlates && !view.PlateCollider.enabled) return "zemin collider'ı kapalı";
                if (!view.IsShown) return "parça çizilmiyor";
            }

            return parts > 0 ? null : "arkasının hiç parçası yok";
        }

        private IEnumerable<KeyValuePair<CellPart, ChunkView3D>> PartsOf(StructureCell cell)
        {
            WorldSettings settings = WorldSettings.Default;
            Aabb b = cell.Bounds;
            Chunk3Coord min = Chunk3Math.FromWorld(settings, b.Min.X, b.Min.Y, b.Min.Z);
            Chunk3Coord max = Chunk3Math.FromWorld(settings, b.Max.X, b.Max.Y, b.Max.Z);
            for (int y = min.Y; y <= max.Y; y++)
            {
                for (int z = min.Z; z <= max.Z; z++)
                {
                    for (int x = min.X; x <= max.X; x++)
                    {
                        var part = new CellPart(new Chunk3Coord(x, y, z), cell.Id);
                        if (streamer.TryGetPartView(part, out ChunkView3D view)) yield return new KeyValuePair<CellPart, ChunkView3D>(part, view);
                    }
                }
            }
        }

        // C halkası: T kavşaktan sola çıkıp dönerek kavşağın sağ çıkışının tam karşısına gelen halka. Oyuncu kavşakta
        // durur ve sağ kapıyı açar: kural (a) ile halkanın ucuna bağlanır (iki parça da yeniden kurulur).
        private IEnumerator Ring(Stats stats, System.Action<bool> result)
        {
            GrowthEngine growth = streamer.Growth;
            var scratchSource = new SiteStructureSource();
            scratchSource.UseGrowth(growth.Catalog);
            GrowthEngine scratch = scratchSource.Growth(streamer.WorldSeed);

            foreach (StructureCell trunk in RootSite.Trunks)
            {
                for (int p = 0; p < trunk.Portals.Count; p++)
                {
                    if (!trunk.Portals[p].IsExtraOpening() || !growth.IsUnresolved(trunk.Portals[p])) continue;
                    if (scratch.Ledger.Count > 0)
                    {
                        scratchSource = new SiteStructureSource();
                        scratchSource.UseGrowth(growth.Catalog);
                        scratch = scratchSource.Growth(streamer.WorldSeed);
                    }

                    if (!TryRing(scratch, trunk, p, out ulong t1, out int rightSlot)) continue;

                    // Aynı satırlar akışın kaydına: aynı dünya.
                    foreach (LedgerEntry entry in scratch.Ledger.Entries) growth.Ledger.Apply(entry);
                    Assert.IsTrue(growth.Ledger.TryGetCell(t1, out StructureCell junction));
                    streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(junction.Rooms[0]));
                    yield return WaitUntilIdle();
                    Assert.IsTrue(growth.Ledger.TryGetCell(t1, out junction));
                    yield return OpenAndWatch(junction, rightSlot, stats, true, $"seed {streamer.WorldSeed} halka", _ => { });
                    yield return WaitUntilIdle();
                    result(true);
                    yield break;
                }
            }

            TestContext.WriteLine($"seed {streamer.WorldSeed}: C halkası sığmadı");
            result(false);
        }

        private static bool TryRing(GrowthEngine engine, StructureCell trunk, int portal, out ulong junction, out int rightSlot)
        {
            junction = 0;
            rightSlot = -1;
            if (!engine.TryGetSocket(trunk, portal, out GrowthSocket door, out _)) return false;

            SocketFacing heading = door.Facing;
            SocketFacing leftward = Socket.Rotate(heading, 1), rightward = Socket.Rotate(heading, 3);
            if (!TryGrow(engine, door, GrowthTemplates.Junction, 0, out GrowthPiece t1)) return false;
            GrowthSocket right = ExitFacing(t1, rightward);
            if (!TryGrow(engine, ExitFacing(t1, leftward), GrowthTemplates.Corner, 1, out GrowthPiece c1)) return false;
            if (!TryGrow(engine, ExitFacing(c1, heading), GrowthTemplates.Corner, 1, out GrowthPiece c2)) return false;
            if (!TryGrow(engine, ExitFacing(c2, rightward), GrowthTemplates.Junction, 1, out GrowthPiece straight)) return false;
            if (!TryGrow(engine, ExitFacing(straight, rightward), GrowthTemplates.Corner, 1, out GrowthPiece c3)) return false;
            if (!TryGrow(engine, ExitFacing(c3, Socket.Opposite(heading)), GrowthTemplates.Corner, 1, out GrowthPiece c4)) return false;
            if (!ExitFacing(c4, leftward).Faces(right)) return false;

            junction = t1.CellIds[0];
            rightSlot = right.Slot;
            return true;
        }

        private static bool TryGrow(GrowthEngine engine, in GrowthSocket socket, string templateId, int version, out GrowthPiece piece)
        {
            piece = null;
            Assert.That(engine.Catalog.TryGet(templateId, out IGrowthTemplate template));
            if (!engine.TryPlace(socket, template, version, engine.Ledger.Count, out LedgerEntry entry, out _)) return false;

            engine.Ledger.Apply(entry);
            piece = engine.Ledger.Pieces[engine.Ledger.Pieces.Count - 1];
            return true;
        }

        private static GrowthSocket ExitFacing(GrowthPiece piece, SocketFacing facing)
        {
            for (int i = 0; i < piece.Sockets.Length; i++)
            {
                if (i != piece.Entry.EntrySocket && piece.Sockets[i].Facing == facing) return piece.Sockets[i];
            }

            throw new AssertionException($"{piece}: {facing} yönünde çıkış yok");
        }

        private static int CountDoors(GrowthEngine growth, StructureCell cell)
        {
            int count = 0;
            foreach (CellPortal portal in cell.Portals)
            {
                if (growth.IsUnresolved(portal) && GrowthEngine.CanGrow(portal)) count++;
            }

            return count;
        }

        private static int FirstDoor(GrowthEngine growth, StructureCell cell)
        {
            foreach (CellPortal portal in cell.Portals)
            {
                if (growth.IsUnresolved(portal) && GrowthEngine.CanGrow(portal)) return portal.Slot;
            }

            return -1;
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
