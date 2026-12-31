using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Yapı hattının sahnedeki hali: zemin, duvar, kapı, pencere, ışınlanma, havuz ve düşme.</summary>
    public class StructureStreamingTests : StructureTestBase
    {
        // Awake'ten hemen sonra, hiç kare beklemeden: oyuncu ilk fizik adımında düşmemeli.
        [UnityTest]
        public IEnumerator SpawnOdasi_ZeminTavanVeDuvarlarHemenHazir()
        {
            CreateStreamer();
            Physics.SyncTransforms();
            Assert.AreSame(TestComplex.Spawn, streamer.TargetCell);
            AssertHeadroom(TestComplex.Spawn.Rooms[0]);
            AssertEdges(TestComplex.Spawn);
            yield return null;
        }

        // M8: odalar kapı açılınca büyür (dikdörtgen parçalar; yuvarlak ve sekizgen oda kolları kaldırıldı).
        // Büyümüş parçaların bağlı kapılarından içeriden dışarı yürünür.
        [UnityTest]
        public IEnumerator BuyuyenOdalar_KapidanGecilir()
        {
            CreateStreamer(true);
            int doors = 0;
            foreach (StructureCell grown in GrownCells(r => r.HasFloor && r.HeightMeters >= 2.5, 12))
            {
                Assert.IsTrue(streamer.Growth.Ledger.TryGetCell(grown.Id, out StructureCell cell));
                for (int p = 0; p < cell.Portals.Count && doors < 5; p++)
                {
                    CellPortal portal = cell.Portals[p];
                    if (portal.Kind != EdgeState.Door || !portal.HasLink || !GrowthEngineCanWalk(portal)) continue;

                    float passed = 0f;
                    yield return WalkThroughPortal(cell, portal, value => passed = value);
                    Assert.Greater(passed, 1.5f, $"Kapıdan geçemedi: {cell} portal {portal.Slot}");
                    doors++;
                }

                if (doors >= 5) break;
            }

            Assert.AreEqual(5, doors);
        }

        private static bool GrowthEngineCanWalk(in CellPortal portal) =>
            portal.Socket.Facing != SocketFacing.Up && portal.Socket.Facing != SocketFacing.Down;

        // Kapının 2 m içinden kapıyı açıp dışarı doğru yürür; kapsül merkezinin kapı düzlemini ne kadar geçtiği.
        private IEnumerator WalkThroughPortal(StructureCell cell, CellPortal portal, Action<float> passed)
        {
            DoorPlacement.Get(cell, portal, out Vec3 origin, out Vec3 forward, out _, out _, out _);
            Vector3 middle = ToVector(origin);
            Vector3 outward = new Vector3((float)forward.X, 0f, (float)forward.Z).normalized;
            Vec3 inside = origin - forward * 2.0;
            Aabb b = cell.Bounds;
            bool inBox = inside.X > b.Min.X && inside.X < b.Max.X && inside.Z > b.Min.Z && inside.Z < b.Max.Z;
            if (!inBox) outward = -outward;

            streamer.TeleportTarget(middle - outward * 2f + Vector3.up * Eye);
            yield return WaitUntilIdle();
            Assert.IsTrue(streamer.TryGetDoor(portal.DoorId, out DoorView door), $"{cell}: kapı sahnede yok");
            yield return SetDoor(door, true);
            float farthest = float.NegativeInfinity;
            for (int step = 0; step < 60; step++)
            {
                body.linearVelocity = new Vector3(outward.x * 5f, body.linearVelocity.y, outward.z * 5f);
                yield return new WaitForFixedUpdate();
                farthest = Mathf.Max(farthest, Vector3.Dot(body.position - middle, outward));
            }

            passed(farthest);
        }

        // Duvarın iç yüzüne 2 m kala başlar, dışarı doğru yürür; kapsül merkezinin iç yüzü ne kadar geçtiğini verir.
        private IEnumerator WalkThrough(StructureCell cell, int edge, bool isDoor, Action<float> passed)
        {
            PrismRoom room = cell.Rooms[0];
            MiddleOf(room, edge, out Vector3 middle, out Vector3 outward);
            streamer.TeleportTarget(middle - outward * 2f + Vector3.up * Eye);
            if (isDoor) yield return SetDoor(DoorAt(cell, edge), true);
            float farthest = float.NegativeInfinity;
            for (int step = 0; step < 60; step++)
            {
                body.linearVelocity = new Vector3(outward.x * 5f, body.linearVelocity.y, outward.z * 5f);
                yield return new WaitForFixedUpdate();
                farthest = Mathf.Max(farthest, Vector3.Dot(body.position - middle, outward));
            }

            passed(farthest);
        }

        // Havuzdaki görünüm: çizilen ve ayrı çarpışma mesh'i arasında gidip gelir, bazen hiç gösterilmeden bırakılır.
        // Unity 6.6 bu sırada atamayı yutabiliyordu; ışın her zaman son verilen mesh'e değmeli.
        [Test]
        public void HavuzdanGelenCollider_HerZamanSonMesheDeger()
        {
            var holder = new GameObject("Collider");
            var collider = holder.AddComponent<MeshCollider>();
            collider.enabled = false;
            Mesh[] meshes = { new Mesh(), new Mesh() };
            int wrong = 0;

            // Her turun bitleri: hangi mesh, gösterildi mi (altı kullanımlık bütün sıralar).
            for (int order = 0; order < 4096; order++)
            {
                for (int step = 0; step < 6; step++)
                {
                    int bits = order >> (2 * step);
                    Mesh mesh = meshes[bits & 1];
                    bool shown = (bits & 2) != 0;
                    float x = 1f + (order * 6 + step) % 90;
                    mesh.Clear();
                    mesh.vertices = new[] { new Vector3(x, -9f, -9f), new Vector3(x, 9f, -9f), new Vector3(x, 0f, 9f) };
                    mesh.triangles = new[] { 0, 1, 2, 0, 2, 1 };
                    Physics.BakeMesh(mesh.GetEntityId(), false);
                    ChunkView3D.Assign(collider, mesh);
                    collider.enabled = shown;
                    if (shown && (!collider.Raycast(new Ray(Vector3.zero, Vector3.right), out RaycastHit hit, 200f) ||
                                  Mathf.Abs(hit.distance - x) > 0.01f)) wrong++;
                    collider.enabled = false;
                }
            }

            UnityEngine.Object.Destroy(holder);
            foreach (Mesh mesh in meshes) UnityEngine.Object.Destroy(mesh);
            Assert.AreEqual(0, wrong, "collider eski mesh'in şeklini koruyor");
        }

        [UnityTest]
        public IEnumerator RastgeleOdalar_ZeminTavanVeDuvarlarOdaVerisiyleAyni()
        {
            CreateStreamer();
            int low = 0, tall = 0;
            List<StructureCell> cells = GrownCells(r => r.HasFloor, 40);
            for (int i = 0; i < 40; i++)
            {
                PrismRoom room = cells[i].Rooms[0];
                streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(room));
                Physics.SyncTransforms();
                Assert.AreEqual(cells[i].Id, streamer.TargetCell.Id);
                AssertEdges(cells[i]);
                if (room.HeightMeters >= 20.0)
                {
                    // Yüksek tavan 3x3x3'lük anlık çevrenin dışında kalabilir; bütçeli kurulum beklenir.
                    yield return WaitUntilIdle();
                    Physics.SyncTransforms();
                }

                AssertHeadroom(room);
                if (room.HeightMeters <= 3.0) low++;
                if (room.HeightMeters >= 20.0) tall++;
                yield return null;
            }

            // M8: büyüyen parçaların tavanı en çok ~6 m; 20 m'lik salonlar kaldırılan oda kollarındaydı.
            TestContext.WriteLine($"40 büyümüş oda: alçak {low}, yüksek {tall}");
            Assert.Greater(low, 0);
        }

        [UnityTest]
        public IEnumerator UgrakNoktalari_ZemindeVeHepsiBaskaHucrede()
        {
            CreateStreamer();
            Assert.AreEqual(6, TourStops.Count);
            // Sıra: kök şaft, trunk ortası, komşu şaft, ikinci trunk ortası (M8: oda kolu yok), başka çaplı şaft, spawn.
            var kinds = new[] { CellKind.Shaft, CellKind.Trunk, CellKind.Shaft, CellKind.Trunk, CellKind.Shaft, CellKind.Room };
            var seen = new HashSet<ulong>();
            for (int i = 0; i < 12; i++)
            {
                TeleportToNextStop();
                Physics.SyncTransforms();
                Vec3 stop = TourStops[(i + 1) % 6];
                Assert.IsNotNull(streamer.TargetCell, $"durak {i + 1}");
                Assert.AreEqual(kinds[i % 6], streamer.TargetCell.Kind, $"durak {i + 1}");
                Assert.IsTrue(Physics.Raycast(targetObject.transform.position, Vector3.down, out RaycastHit floor, 2f));
                Assert.AreEqual((float)stop.Y, floor.point.y, 0.001f);
                Assert.AreEqual(LayerMask.NameToLayer("Ground"), floor.collider.gameObject.layer);
                if (i < 6) Assert.IsTrue(seen.Add(streamer.TargetCell.Id), "her durak başka bir hücre");
                yield return null;
            }

            // Son şaft kökünkinden başka biçim ya da ölçüdedir.
            Site other = streamer.Source.GetSite(Seed, SiteMath.SiteOf(WorldSettings.Default, TourStops[SiteTour.OtherShaftTop].X, TourStops[SiteTour.OtherShaftTop].Z));
            Assert.AreNotEqual(SiteTour.ShapeKey(RootSite.Shape), SiteTour.ShapeKey(other.Shape));
            Assert.AreSame(TestComplex.Spawn, streamer.TargetCell);
        }

        [UnityTest]
        public IEnumerator YuruVeGeriDon_ColliderMeshleriBirebirAyni()
        {
            CreateStreamer();
            yield return WaitUntilIdle();
            Dictionary<CellPart, Vector3[]> before = Snapshot();
            Assert.Greater(before.Count, 5);

            for (int round = 0; round < 3; round++)
            {
                for (int step = 0; step < 12; step++)
                {
                    targetObject.transform.position += new Vector3(64f, -16f, 0f);
                    yield return null;
                }

                yield return WaitUntilIdle();
                targetObject.transform.position = ChunkStreamer3D.SpawnPosition;
                yield return null;
                yield return WaitUntilIdle();

                Dictionary<CellPart, Vector3[]> after = Snapshot();
                AssertSame(before, after);

                // Mesh aynı ama fizik motoru eskisini tutuyor olabilir: ışınlarla da denetlenir.
                Physics.SyncTransforms();
                AssertEdges(TestComplex.Spawn);
                AssertHeadroom(SiteStructureSource.SpawnRoom);
            }
        }

        [UnityTest]
        public IEnumerator UzunYuruyus_ObjeSayisiSinirli_HavuzSabitlenir()
        {
            lapCells = null;
            CreateStreamer(false, 0f);
            yield return Lap();
            yield return Lap();
            long created = streamer.ViewsCreated;
            long doors = streamer.DoorsCreated;
            int objects = streamer.GameObjectCount;
            yield return Lap();
            yield return Lap();

            Assert.AreEqual(created, streamer.ViewsCreated, "Isınan havuz yeni görünüm yaratmamalı.");
            Assert.AreEqual(doors, streamer.DoorsCreated, "Kapılar da havuzdan gelmeli.");
            Assert.AreEqual(objects, streamer.GameObjectCount);
            Assert.AreEqual(objects, streamerObject.GetComponentsInChildren<Transform>(true).Length - 1);
            Assert.Greater(streamer.ViewsReused, created);
            TestContext.WriteLine($"GameObject {objects}, yaratılan parça {created}, kapı {doors}");
        }

        // Turun altı durağı ve sekiz büyümüş oda (ilk turda büyür, kayıt kalıcı: sonraki turlar aynı odalar).
        private List<StructureCell> lapCells;

        private IEnumerator Lap()
        {
            List<StructureCell> cells = lapCells ?? (lapCells = GrownCells(r => r.HasFloor, 14));
            for (int i = 0; i < 14; i++)
            {
                if (i < 6) TeleportToNextStop();
                else streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(cells[i].Rooms[0]));
                yield return null;
                yield return WaitUntilIdle();
            }
        }

        [UnityTest]
        public IEnumerator YarimKalanKurulum_IptalEdilir_HataVermez()
        {
            CreateStreamer(false, 0f);
            List<StructureCell> cells = GrownCells(r => r.HasFloor, 30);
            for (int i = 0; i < 30; i++)
            {
                // Her karede başka hücreye sıçra: arka planda pişen mesh'ler yarıda bırakılır.
                targetObject.transform.position = i % 2 == 0
                    ? ToVector(TourStops[1 + i / 2 % 5]) + Vector3.up * Eye
                    : ChunkStreamer3D.StandingPosition(cells[i].Rooms[0]);
                yield return null;
            }

            targetObject.transform.position = ChunkStreamer3D.SpawnPosition;
            yield return null;
            yield return WaitUntilIdle();
            Physics.SyncTransforms();
            AssertEdges(TestComplex.Spawn);
            int expected = 0;
            foreach (Collider item in streamerObject.GetComponentsInChildren<Collider>()) if (item.enabled) expected++;
            Assert.AreEqual(expected, streamer.CountActiveColliders());
        }

        [UnityTest]
        public IEnumerator CokAsagiDusen_SpawnaDoner()
        {
            CreateStreamer(true);
            // Eşiğin 1 m altı: -(MaxWorldDepth + 100), haritanın dibinden 100 m aşağıda.
            var deep = new Vector3(500f, (float)WorldSettings.Default.FallResetY - 1f, 300f);
            targetObject.transform.position = deep;
            body.position = deep;
            body.linearVelocity = new Vector3(3f, -80f, 0f);
            yield return null;
            yield return null;

            Assert.Less(Vector3.Distance(ChunkStreamer3D.SpawnPosition, targetObject.transform.position), 0.5f);
            Assert.Less(body.linearVelocity.magnitude, 2f);
            for (int i = 0; i < 50; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(1f, body.position.y, 0.05f, "Spawn odasının zemininde durmalı.");
        }

        [UnityTest]
        public IEnumerator ModSecici_YalnizcaSecilenHattiAcar([Values] GeneratorMode mode)
        {
            streamerObject = new GameObject("Root");
            streamerObject.SetActive(false);
            var legacy = new GameObject("Legacy");
            var structures = new GameObject("Structures");
            legacy.transform.SetParent(streamerObject.transform);
            structures.transform.SetParent(streamerObject.transform);
            legacy.SetActive(false);
            structures.SetActive(false);
            streamerObject.AddComponent<WorldModeSelector>().Configure(mode, legacy, structures);
            streamerObject.SetActive(true);
            yield return null;

            Assert.AreEqual(mode == GeneratorMode.LegacyGrid, legacy.activeSelf);
            Assert.AreEqual(mode == GeneratorMode.Structures, structures.activeSelf);
        }

        // StreamingMeasurementTests ile aynı ölçüler; ilk tur JIT derlemesini de içerir.
        [UnityTest]
        public IEnumerator Olcum_Yapilar([Values(1, 2, 3)] int round, [Values("spawn", "saft", "trunk", "derin3000")] string place)
        {
            var watch = Stopwatch.StartNew();
            CreateStreamer();
            if (place != "spawn")
            {
                // M4b'de "saft" koridordan şafta ışınlanmaydı; M5'te tur spawn'dan doğrudan şafta gider.
                // Hedef ölçümden önce bulunur; aramanın ürettiği siteler ölçüme girmez.
                Vec3 floor = place == "saft" ? TourStops[SiteTour.RootShaftTop]
                    : place == "trunk" ? TourStops[SiteTour.TrunkMiddle]
                    : DeepestLanding(out _);
                yield return WaitUntilIdle();
                watch.Restart();
                streamer.TeleportTarget(ToVector(floor) + Vector3.up * Eye);
            }

            double initialMs = watch.Elapsed.TotalMilliseconds;
            double workMs = initialMs, worstFrame = 0.0;
            int frames = 0;
            while (!streamer.IsIdle)
            {
                yield return null;
                workMs += streamer.LastBuildMs;
                worstFrame = Math.Max(worstFrame, streamer.LastBuildMs);
                Assert.Less(++frames, 20000);
            }

            TestContext.WriteLine(
                $"OLCUM {place} tur={round} rendered={streamer.RenderedCellCount} prepared={streamer.PreparedCellCount} " +
                $"parca={streamer.LoadedPartCount} dolu={streamer.FilledPartCount} gameObject={streamer.GameObjectCount + 1} " +
                $"collider={streamer.CountActiveColliders()} mesh={streamer.CountMeshes(true)}/{streamer.CountMeshes(false)} " +
                $"ilkMs={initialMs:F2} toplamIsMs={workMs:F2} enUzunKareMs={worstFrame:F2} bakeMs={streamer.TotalBakeMs:F2} kare={frames}");
            Assert.Greater(streamer.CountActiveColliders(), 0);
        }
    }
}
