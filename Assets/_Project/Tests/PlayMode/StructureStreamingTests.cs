using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;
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

        [UnityTest]
        public IEnumerator YuvarlakOda_KapidanGecilir_PenceredenGecilmez()
        {
            CreateStreamer(true);
            int doors = 0, windows = 0;
            foreach (StructureCell cell in RandomCells(r => r.Shape == RoomShape.Round && r.HasFloor && r.FloorYMeters > -150.0))
            {
                PrismRoom room = cell.Rooms[0];
                for (int edge = 0; edge < room.SideCount; edge++)
                {
                    EdgeState state = room.GetEdge(edge);
                    bool isDoor = state == EdgeState.Door && doors < 5;
                    if (!isDoor && (state != EdgeState.Window || windows >= 5)) continue;

                    float passed = 0f;
                    yield return WalkThrough(cell, edge, isDoor, value => passed = value);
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

        [UnityTest]
        public IEnumerator RastgeleOdalar_ZeminTavanVeDuvarlarOdaVerisiyleAyni()
        {
            CreateStreamer();
            int low = 0, tall = 0;
            List<StructureCell> cells = RandomCells(r => r.HasFloor);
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

            TestContext.WriteLine($"40 oda: alçak {low}, yüksek {tall}");
            Assert.Greater(low, 0);
            Assert.Greater(tall, 0);
        }

        [UnityTest]
        public IEnumerator F5_KompleksinDuraklariniSiraylaGezer()
        {
            CreateStreamer();
            var expected = new[] { TestComplex.Corridor, TestComplex.ShaftCell, TestComplex.ShaftCell, TestComplex.Spawn };
            var heights = new[] { 0f, 0f, -112f, 0f };
            for (int i = 0; i < 8; i++)
            {
                streamer.TeleportToNextStop();
                Physics.SyncTransforms();
                Assert.AreSame(expected[i % 4], streamer.TargetCell);
                Assert.IsTrue(Physics.Raycast(targetObject.transform.position, Vector3.down, out RaycastHit floor, 2f));
                Assert.AreEqual(heights[i % 4], floor.point.y, 0.001f);
                Assert.AreEqual(LayerMask.NameToLayer("Ground"), floor.collider.gameObject.layer);
                yield return null;
            }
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
                AssertHeadroom(PlaceholderStructureSource.SpawnRoom);
            }
        }

        [UnityTest]
        public IEnumerator UzunYuruyus_ObjeSayisiSinirli_HavuzSabitlenir()
        {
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

        // Kompleksin dört durağı ve on rastgele oda.
        private IEnumerator Lap()
        {
            List<StructureCell> cells = RandomCells(r => r.HasFloor);
            for (int i = 0; i < 14; i++)
            {
                if (i < 4) streamer.TeleportToNextStop();
                else streamer.TeleportTarget(ChunkStreamer3D.StandingPosition(cells[i].Rooms[0]));
                yield return null;
                yield return WaitUntilIdle();
            }
        }

        [UnityTest]
        public IEnumerator YarimKalanKurulum_IptalEdilir_HataVermez()
        {
            CreateStreamer(false, 0f);
            List<StructureCell> cells = RandomCells(r => r.HasFloor);
            for (int i = 0; i < 30; i++)
            {
                // Her karede başka hücreye sıçra: arka planda pişen mesh'ler yarıda bırakılır.
                targetObject.transform.position = i % 2 == 0
                    ? ToVector(TestComplex.Stops[2 + i / 2 % 2]) + Vector3.up * Eye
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
            // Eşiğin 1 m altı (M5: -460, haritanın dibi -360'tan 100 m aşağıda).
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
        public IEnumerator Olcum_Yapilar([Values(1, 2, 3)] int round, [Values("spawn", "saft")] string place)
        {
            var watch = Stopwatch.StartNew();
            CreateStreamer();
            if (place == "saft")
            {
                yield return WaitUntilIdle();
                streamer.TeleportToNextStop();
                yield return WaitUntilIdle();
                watch.Restart();
                streamer.TeleportToNextStop();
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
