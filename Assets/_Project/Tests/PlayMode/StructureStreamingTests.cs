using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Yapı hattının sahnedeki hali: zemin, duvar, kapı, pencere, ışınlanma, havuz ve düşme.</summary>
    public class StructureStreamingTests
    {
        private const int Seed = 12345;
        private const float Eye = 1.1f;

        private GameObject targetObject;
        private GameObject streamerObject;
        private ChunkStreamer3D streamer;
        private PhysicsMaterial noFriction;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(streamerObject);
            Object.Destroy(targetObject);
            Object.Destroy(noFriction);
            yield return null;
        }

        // Awake'ten hemen sonra, hiç kare beklemeden: oyuncu ilk fizik adımında düşmemeli.
        [UnityTest]
        public IEnumerator SpawnOdasi_ZeminTavanVeDuvarlarHemenHazir()
        {
            CreateStreamer();
            Physics.SyncTransforms();
            Assert.IsTrue(streamer.TryGetTargetRoom(out PrismRoom room));
            Assert.AreEqual(PlaceholderStructureSource.SpawnRoom, room);
            AssertHeadroom(room);
            AssertEdges(room);
            yield return null;
        }

        [UnityTest]
        public IEnumerator YuvarlakOda_KapidanGecilir_PenceredenGecilmez()
        {
            CreateStreamer(true);
            int doors = 0, windows = 0;
            foreach (PrismRoom room in Rooms(r => r.Shape == RoomShape.Round && r.HasFloor && r.FloorYMeters > -150.0))
            {
                for (int edge = 0; edge < room.SideCount; edge++)
                {
                    EdgeState state = room.GetEdge(edge);
                    bool isDoor = state == EdgeState.Door && doors < 5;
                    if (!isDoor && (state != EdgeState.Window || windows >= 5)) continue;

                    float passed = 0f;
                    yield return WalkThrough(room, edge, value => passed = value);
                    if (isDoor) Assert.Greater(passed, 1.5f, $"Kapıdan geçemedi: {room} kenar {edge}");
                    else Assert.Less(passed, 0f, $"Pencereden geçti: {room} kenar {edge}");
                    if (isDoor) doors++;
                    else windows++;
                }

                if (doors >= 5 && windows >= 5) break;
            }

            Assert.AreEqual(5, doors);
            Assert.AreEqual(5, windows);
        }

        // Duvarın iç yüzüne 2 m kala başlar, dışarı doğru yürür; kapsül merkezinin iç yüzü ne kadar geçtiğini verir.
        private IEnumerator WalkThrough(PrismRoom room, int edge, Action<float> passed)
        {
            MiddleOf(room, edge, out Vector3 middle, out Vector3 outward);
            streamer.TeleportTarget(middle - outward * 2f + Vector3.up * Eye);
            var body = targetObject.GetComponent<Rigidbody>();
            float farthest = float.NegativeInfinity;
            for (int step = 0; step < 60; step++)
            {
                body.linearVelocity = new Vector3(outward.x * 5f, body.linearVelocity.y, outward.z * 5f);
                yield return new WaitForFixedUpdate();
                farthest = Mathf.Max(farthest, Vector3.Dot(body.position - middle, outward));
            }

            passed(farthest);
        }

        [UnityTest]
        public IEnumerator F5Turu_ZeminTavanVeDuvarlarOdaVerisiyleAyni()
        {
            CreateStreamer();
            int low = 0, tall = 0, unloadedCeiling = 0;
            PrismRoom previous = PlaceholderStructureSource.SpawnRoom;
            for (int i = 0; i < 40; i++)
            {
                Assert.IsTrue(streamer.TryTeleportToNextRoom(out PrismRoom room));
                Physics.SyncTransforms();
                Assert.AreNotEqual(previous, room);
                previous = room;
                Assert.IsTrue(streamer.TryGetTargetRoom(out PrismRoom current));
                Assert.AreEqual(room, current);

                AssertEdges(room);

                // Bilinen sınır: 32 m'den yüksek tavan, dikey yarıçap 1 iken yüklü alanın dışında kalabilir.
                int ceilingChunk = Mathf.FloorToInt((float)(room.FloorYMeters + room.HeightMeters) / 32f);
                if (room.HasCeiling && ceilingChunk - streamer.TargetChunk.Y > 1) unloadedCeiling++;
                else AssertHeadroom(room);
                if (room.HeightMeters <= 3.0) low++;
                if (room.HeightMeters >= 20.0) tall++;
                yield return null;
            }

            TestContext.WriteLine($"40 oda: alçak {low}, yüksek {tall}, tavanı yüklü alanın dışında {unloadedCeiling}");
            Assert.Greater(low, 0);
            Assert.Greater(tall, 0);
        }

        [UnityTest]
        public IEnumerator YuruVeGeriDon_ColliderMeshleriBirebirAyni()
        {
            CreateStreamer();
            yield return WaitUntilIdle();
            Dictionary<Chunk3Coord, Vector3[]> before = Snapshot();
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

                Dictionary<Chunk3Coord, Vector3[]> after = Snapshot();
                CollectionAssert.AreEquivalent(before.Keys, after.Keys);
                foreach (KeyValuePair<Chunk3Coord, Vector3[]> pair in before)
                {
                    CollectionAssert.AreEqual(pair.Value, after[pair.Key], pair.Key.ToString());
                }

                // Mesh aynı ama fizik motoru eskisini tutuyor olabilir: ışınlarla da denetlenir.
                Physics.SyncTransforms();
                AssertEdges(PlaceholderStructureSource.SpawnRoom);
                AssertHeadroom(PlaceholderStructureSource.SpawnRoom);
            }
        }

        [UnityTest]
        public IEnumerator UzunYuruyus_ObjeSayisiSinirli_HavuzSabitlenir()
        {
            CreateStreamer();
            yield return Lap();
            yield return Lap();
            long created = streamer.ViewsCreated;
            int objects = streamer.GameObjectCount;
            yield return Lap();
            yield return Lap();

            Assert.AreEqual(created, streamer.ViewsCreated, "Isınan havuz yeni görünüm yaratmamalı.");
            Assert.AreEqual(objects, streamer.GameObjectCount);
            Assert.AreEqual(objects, streamerObject.GetComponentsInChildren<Transform>(true).Length - 1);
            Assert.Greater(streamer.ViewsReused, created);
            Assert.Less(streamer.FilledChunkCount, streamer.LoadedChunkCount / 2, "Dünya seyrek olmalı.");
        }

        private IEnumerator Lap()
        {
            var corners = new[] { new Vector3(512f, -60f, 0f), new Vector3(512f, -120f, 512f), new Vector3(0f, -60f, 512f), Vector3.zero };
            foreach (Vector3 corner in corners)
            {
                while (targetObject.transform.position != corner)
                {
                    targetObject.transform.position = Vector3.MoveTowards(targetObject.transform.position, corner, 32f);
                    yield return null;
                }

                yield return WaitUntilIdle();
            }
        }

        [UnityTest]
        public IEnumerator YarimKalanKurulum_IptalEdilir_HataVermez()
        {
            CreateStreamer();
            for (int i = 0; i < 30; i++)
            {
                // Her karede uzağa sıçra: arka planda pişen mesh'ler yarıda bırakılır.
                targetObject.transform.position = new Vector3(i % 2 * 700f, -50f, i * 90f);
                yield return null;
            }

            targetObject.transform.position = ChunkStreamer3D.SpawnPosition;
            yield return null;
            yield return WaitUntilIdle();
            Physics.SyncTransforms();
            AssertEdges(PlaceholderStructureSource.SpawnRoom);
            int expected = 0;
            foreach (MeshCollider item in streamerObject.GetComponentsInChildren<MeshCollider>()) if (item.enabled) expected++;
            Assert.AreEqual(expected, streamer.CountActiveColliders());
        }

        [UnityTest]
        public IEnumerator CokAsagiDusen_SpawnaDoner()
        {
            CreateStreamer(true);
            var body = targetObject.GetComponent<Rigidbody>();
            var deep = new Vector3(500f, -401f, 300f);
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
        public IEnumerator Olcum_Yapilar([Values(1, 2, 3)] int round)
        {
            var watch = Stopwatch.StartNew();
            CreateStreamer();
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
                $"OLCUM yapi tur={round} chunk={streamer.LoadedChunkCount} dolu={streamer.FilledChunkCount} " +
                $"gameObject={streamer.GameObjectCount + 1} collider={streamer.CountActiveColliders()} " +
                $"mesh={streamer.CountActiveMeshes()} ilkMs={initialMs:F2} toplamIsMs={workMs:F2} " +
                $"enUzunKareMs={worstFrame:F2} bakeMs={streamer.TotalBakeMs:F2} kare={frames}");
            Assert.Greater(streamer.CountActiveColliders(), 0);
        }

        private void CreateStreamer(bool withBody = false)
        {
            targetObject = new GameObject("Target");
            targetObject.transform.position = ChunkStreamer3D.SpawnPosition;
            if (withBody)
            {
                noFriction = new PhysicsMaterial { dynamicFriction = 0f, staticFriction = 0f };
                var capsule = targetObject.AddComponent<CapsuleCollider>();
                capsule.height = 2f;
                capsule.radius = 0.5f;
                capsule.material = noFriction;
                targetObject.AddComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation;
            }

            streamerObject = new GameObject("Streamer");
            streamerObject.SetActive(false);
            streamer = streamerObject.AddComponent<ChunkStreamer3D>();
            streamer.Configure(targetObject.transform, Seed, 3, 1, 1, 2f, null, null, null);
            streamerObject.SetActive(true);
        }

        private IEnumerator WaitUntilIdle()
        {
            int frames = 0;
            while (!streamer.IsIdle)
            {
                yield return null;
                Assert.Less(++frames, 5000, "Akış bitmiyor.");
            }
        }

        private static IEnumerable<PrismRoom> Rooms(Predicate<PrismRoom> match)
        {
            var rooms = new List<PrismRoom>();
            new PlaceholderStructureSource().Query(
                Seed, new Aabb(new Vec3(-700, -300, -700), new Vec3(700, 100, 700)), rooms);

            // Test kompleksi ayrı testlerde yürünür; burada rastgele odalar denenir.
            return rooms.FindAll(r => match(r) && !TestComplex.TryGetCell(r.Id, out _));
        }

        private static void AssertHeadroom(PrismRoom room)
        {
            Vector3 position = ChunkStreamer3D.StandingPosition(room);
            Assert.IsTrue(Physics.Raycast(position, Vector3.down, out RaycastHit floor, 3f), $"zemin yok: {room}");
            Assert.AreEqual((float)room.FloorYMeters, floor.point.y, 0.001f);
            Assert.AreEqual(LayerMask.NameToLayer("Ground"), floor.collider.gameObject.layer);

            bool hit = Physics.Raycast(position, Vector3.up, out RaycastHit ceiling, 45f);
            Assert.AreEqual(room.HasCeiling, hit, $"tavan: {room}");
            if (hit) Assert.AreEqual(room.HeightMeters, ceiling.point.y - floor.point.y, 0.001f, $"{room}");
        }

        // Her kenarın ortasına içeriden, 1.7 m yükseklikte (kapının ve pencerenin içinde) ışın atar.
        private static void AssertEdges(PrismRoom room)
        {
            for (int edge = 0; edge < room.SideCount; edge++)
            {
                MiddleOf(room, edge, out Vector3 middle, out Vector3 outward);
                Vector3 origin = middle - outward * 1f + Vector3.up * 1.7f;
                bool hit = Physics.Raycast(origin, outward, out RaycastHit wall, 1.5f);
                Assert.AreEqual(room.GetEdge(edge) == EdgeState.Solid, hit, $"{room} kenar {edge} {room.GetEdge(edge)}");
                if (hit) Assert.AreEqual(1f, wall.distance, 0.002f);
            }
        }

        private static void MiddleOf(PrismRoom room, int edge, out Vector3 middle, out Vector3 outward)
        {
            var footprint = new RoomFootprint();
            footprint.Compute(room);
            Vec3 m = (footprint.Inner[edge] + footprint.Inner[footprint.Next(edge)]) * 0.5;
            Vec3 n = footprint.Normals[edge];
            middle = new Vector3((float)m.X, (float)room.FloorYMeters, (float)m.Z);
            outward = new Vector3((float)n.X, 0f, (float)n.Z);
        }

        // Yükleme yarıçapındaki dolu chunk'ların collider mesh'lerinin köşeleri.
        private Dictionary<Chunk3Coord, Vector3[]> Snapshot()
        {
            var result = new Dictionary<Chunk3Coord, Vector3[]>();
            for (int y = -1; y <= 1; y++)
            {
                for (int z = -3; z <= 3; z++)
                {
                    for (int x = -3; x <= 3; x++)
                    {
                        var coord = new Chunk3Coord(x, y, z);
                        if (!streamer.TryGetChunkView(coord, out ChunkView3D view)) continue;
                        Assert.AreEqual(ChunkViewState.Ready, view.State);
                        var vertices = new List<Vector3>();
                        if (view.WallCollider.enabled) vertices.AddRange(view.WallCollider.sharedMesh.vertices);
                        if (view.PlateCollider.enabled) vertices.AddRange(view.PlateCollider.sharedMesh.vertices);
                        result.Add(coord, vertices.ToArray());
                    }
                }
            }

            return result;
        }
    }
}
