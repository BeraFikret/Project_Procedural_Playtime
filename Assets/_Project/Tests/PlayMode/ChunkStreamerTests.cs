using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    public class ChunkStreamerTests
    {
        private const int Seed = 12345;
        private const int LoadRadius = 3;
        private const int UnloadMargin = 1;
        private const int MaxFramesToSettle = 20000;

        private GameObject targetObject;
        private GameObject streamerObject;
        private ChunkStreamer streamer;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(streamerObject);
            Object.Destroy(targetObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator IlkKare_YakinCevreHazirVeZeminVar()
        {
            CreateStreamer(2f, 3000);
            yield return null;

            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    Assert.IsTrue(streamer.TryGetChunkView(new ChunkCoord(x, y), out ChunkView view), $"({x}, {y})");
                    Assert.AreEqual(ChunkViewState.Ready, view.State, $"({x}, {y})");
                }
            }

            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(targetObject.transform.position, Vector3.down, out RaycastHit hit, 10f));
            Assert.AreEqual(LayerMask.NameToLayer("Ground"), hit.collider.gameObject.layer);
            Assert.AreEqual(0f, hit.point.y, 0.001f);

            Assert.IsTrue(Physics.Raycast(targetObject.transform.position, Vector3.up, out RaycastHit ceilingHit, 10f));
            Assert.AreEqual(3f, ceilingHit.point.y, 0.001f);
            Assert.AreEqual(0, ceilingHit.collider.gameObject.layer);
        }

        [UnityTest]
        public IEnumerator Yukleme_KarelereYayilirVeTamamlanir()
        {
            // Bütçe 0: her karede tam bir adım atılmalı.
            CreateStreamer(0f, 3000);
            Assert.AreEqual(9, streamer.LoadedChunkCount);
            Assert.IsFalse(streamer.IsIdle);

            // Bir chunk 1 (zemin + tavan) + 16 (satır) = 17 adımdır; kalan 40 chunk 680 kare sürer.
            int frames = 0;
            while (!streamer.IsIdle)
            {
                yield return null;
                frames++;
                Assert.Less(frames, 700);
            }

            Assert.That(frames, Is.InRange(679, 681));
            Assert.AreEqual(49, streamer.LoadedChunkCount);
            AssertWallsMatchLoadedChunks();
        }

        [UnityTest]
        public IEnumerator HedefTasininca_YenidenMerkezlenirVeDesenAyniKalir()
        {
            CreateStreamer(8f, 3000);
            yield return WaitUntilIdle();
            Assert.AreEqual(49, streamer.LoadedChunkCount);
            AssertWallsMatchLoadedChunks();
            List<Vector3> originalWalls = SortedWallCenters(new ChunkCoord(0, 0));
            Assert.Greater(originalWalls.Count, 0);

            // 3 chunk doğu: x = -3 ve -2 sütunları pay sınırının (4) ötesinde kalır.
            MoveTargetToChunk(3);
            yield return WaitUntilIdle();
            Assert.AreEqual(new ChunkCoord(3, 0), streamer.TargetChunk);
            Assert.AreEqual(8 * 7, streamer.LoadedChunkCount); // x: -1..6, y: -3..3
            Assert.IsFalse(streamer.TryGetChunkView(new ChunkCoord(-2, 0), out _));
            Assert.IsTrue(streamer.TryGetChunkView(new ChunkCoord(-1, 0), out _));
            AssertWallsMatchLoadedChunks();

            MoveTargetToChunk(0);
            yield return WaitUntilIdle();
            AssertSameCenters(originalWalls, SortedWallCenters(new ChunkCoord(0, 0)));

            // 3 chunk'ta (0,0) hiç sökülmez; gerçekten yeniden kurulduğunu görmek için daha uzağa git.
            MoveTargetToChunk(10);
            yield return WaitUntilIdle();
            Assert.IsFalse(streamer.TryGetChunkView(new ChunkCoord(0, 0), out _));
            MoveTargetToChunk(0);
            yield return WaitUntilIdle();
            AssertSameCenters(originalWalls, SortedWallCenters(new ChunkCoord(0, 0)));
            AssertWallsMatchLoadedChunks();
        }

        [UnityTest]
        public IEnumerator KurulumYaridayken_UzaklasincaIptalEdilir()
        {
            CreateStreamer(0f, 3000);

            // Kurulumun ortasında dur (zemin + birkaç satır).
            for (int i = 0; i < 6; i++) yield return null;
            Assert.AreEqual(1, streamer.BuildingChunkCount);

            MoveTargetToChunk(20);
            yield return WaitUntilIdle();

            Assert.AreEqual(49, streamer.LoadedChunkCount);
            AssertWallsMatchLoadedChunks();
        }

        [UnityTest]
        public IEnumerator UzunYuruyus_ObjeSayisiSinirliKalir()
        {
            // Varsayılan 3000'de adım adım yürüyüş sınıra ulaşmaz (adım başına ~1250 duvar).
            // Yok etme yolunu da denemek için havuz burada bilerek küçük tutulur.
            const int maxRetained = 500;
            CreateStreamer(8f, maxRetained);
            yield return WaitUntilIdle();

            // Chunk başına tek olan parçalar: kök, zemin, tavan (aktif + boşta), artı şablonlar ve kökler.
            int maxSide = 2 * (LoadRadius + UnloadMargin) + 1;
            int smallConstant = 2 * 3 * maxSide * maxSide + 10;

            for (int step = 1; step <= 40; step++)
            {
                MoveTargetToChunk(step <= 20 ? step : 40 - step);
                yield return WaitUntilIdle();
                yield return null; // Object.Destroy kare sonunda gerçekleşir.

                Assert.LessOrEqual(streamer.InactiveWallCount, maxRetained);
                int objectCount = streamerObject.GetComponentsInChildren<Transform>(true).Length;
                Assert.LessOrEqual(objectCount, streamer.ActiveWallCount + maxRetained + smallConstant, $"adım {step}");
            }

            Assert.Greater(streamer.WallsDestroyed, 0);
            Assert.AreEqual(
                streamer.WallsCreated,
                streamer.ActiveWallCount + streamer.InactiveWallCount + streamer.WallsDestroyed);
            AssertWallsMatchLoadedChunks();
            TestContext.WriteLine(
                $"Sınır 500: created={streamer.WallsCreated} reused={streamer.WallsReused} " +
                $"destroyed={streamer.WallsDestroyed} active={streamer.ActiveWallCount}");
        }

        [UnityTest]
        public IEnumerator VarsayilanHavuz_YuruyusteYeniDuvarUretimiDurur()
        {
            CreateStreamer(8f, 3000);
            yield return WaitUntilIdle();

            for (int step = 1; step <= 5; step++)
            {
                MoveTargetToChunk(step);
                yield return WaitUntilIdle();
            }

            long createdAfterWarmup = streamer.WallsCreated;
            for (int step = 6; step <= 20; step++)
            {
                MoveTargetToChunk(step);
                yield return WaitUntilIdle();
            }

            TestContext.WriteLine(
                $"Sınır 3000: ısınma sonrası created={createdAfterWarmup}, 15 chunk sonra={streamer.WallsCreated}, " +
                $"destroyed={streamer.WallsDestroyed}, active={streamer.ActiveWallCount}");

            // Chunk'ların duvar sayısı biraz değişir; bir sütunluk (~1250) artıştan azı "sabit" sayılır.
            Assert.Less(streamer.WallsCreated - createdAfterWarmup, 1250);
        }

        private void CreateStreamer(float buildBudgetMs, int wallPoolMaxRetained)
        {
            targetObject = new GameObject("Target");
            targetObject.transform.position = new Vector3(2f, 1.1f, 2f);

            // Configure Awake'ten önce çalışsın diye obje kapalıyken kurulur.
            streamerObject = new GameObject("Streamer");
            streamerObject.SetActive(false);
            streamer = streamerObject.AddComponent<ChunkStreamer>();
            streamer.Configure(
                targetObject.transform, Seed, LoadRadius, UnloadMargin, buildBudgetMs,
                null, null, null, wallPoolMaxRetained, 128);
            streamerObject.SetActive(true);
        }

        private void MoveTargetToChunk(int chunkX)
        {
            targetObject.transform.position = new Vector3(chunkX * 64f + 2f, 1.1f, 2f);
        }

        private IEnumerator WaitUntilIdle()
        {
            // Önce bir kare: hedefin yeni yeri Update'te fark edilsin.
            yield return null;
            int frames = 0;
            while (!streamer.IsIdle)
            {
                Assert.Less(frames++, MaxFramesToSettle, "Streamer işini bitiremedi.");
                yield return null;
            }
        }

        private void AssertWallsMatchLoadedChunks()
        {
            int chunkCount = 0;
            int expectedWalls = 0;
            ChunkCoord center = streamer.TargetChunk;
            const int range = LoadRadius + UnloadMargin;
            for (int y = center.Y - range; y <= center.Y + range; y++)
            {
                for (int x = center.X - range; x <= center.X + range; x++)
                {
                    if (!streamer.TryGetChunkView(new ChunkCoord(x, y), out ChunkView view)) continue;

                    chunkCount++;
                    int wallCount = ChunkGenerator.Generate(WorldSettings.Default, Seed, view.Coord).WallCount;
                    Assert.AreEqual(wallCount, view.Walls.Count, $"{view.Coord}");
                    expectedWalls += wallCount;
                }
            }

            Assert.AreEqual(streamer.LoadedChunkCount, chunkCount);
            Assert.AreEqual(expectedWalls, streamer.ActiveWallCount);
        }

        private List<Vector3> SortedWallCenters(ChunkCoord coord)
        {
            Assert.IsTrue(streamer.TryGetChunkView(coord, out ChunkView view));
            var centers = new List<Vector3>();
            foreach (GameObject wall in view.Walls)
            {
                Assert.IsTrue(wall.activeInHierarchy);
                centers.Add(wall.transform.position);
            }

            centers.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
            return centers;
        }

        // Vector3'ün == işleci yaklaşık karşılaştırır; Equals birebir karşılaştırır.
        private static void AssertSameCenters(List<Vector3> expected, List<Vector3> actual)
        {
            Assert.AreEqual(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.IsTrue(expected[i].Equals(actual[i]), $"{i}: {expected[i]} != {actual[i]}");
            }
        }
    }
}
