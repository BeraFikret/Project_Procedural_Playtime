using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    public class ChunkStreamerTests
    {
        private const int Seed = 12345;
        private const int LoadRadius = 3;
        private const int AdjacentRadius = 1;
        private const int UnloadMargin = 1;
        private const int MaxFramesToSettle = 20000;
        private const int OwnLevelChunks = 49;
        private const int AdjacentLevelChunks = 9;

        // 3 katlı hacimlerin dibi ve tepesi birlikte görünsün diye ikişer komşu kat yüklenir.
        private const int LevelReach = 2;

        // Havuzun sınırı: kendi katında 9x9, komşu katlarda 5x5.
        private const int MaxViews = 81 + 2 * LevelReach * 25;

        private static readonly WorldSettings Settings = WorldSettings.Default;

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
            CreateStreamer(0f);

            // Senkron kurulum: daha hiç kare geçmeden hazır olmalı.
            AssertReady(0, 0, 0, 1);
            Assert.AreEqual(9, streamer.LoadedChunkCount);
            yield return null;

            Physics.SyncTransforms();
            Vector3 position = targetObject.transform.position;
            Assert.IsTrue(Physics.Raycast(position, Vector3.down, out RaycastHit hit, 10f));
            Assert.AreEqual(LayerMask.NameToLayer("Ground"), hit.collider.gameObject.layer);
            Assert.AreEqual(0f, hit.point.y, 0.001f);

            Assert.IsTrue(Physics.Raycast(position, Vector3.up, out RaycastHit ceilingHit, 10f));
            Assert.AreEqual(3f, ceilingHit.point.y, 0.001f);
            Assert.AreEqual(0, ceilingHit.collider.gameObject.layer);
        }

        [UnityTest]
        public IEnumerator Yukleme_KarelereYayilirVeTamamlanir()
        {
            // Bütçe 0: her karede tam bir adım atılmalı.
            CreateStreamer(0f);
            Assert.IsFalse(streamer.IsIdle);

            // Chunk başına: veri+geometri, duvar mesh'i, plaka mesh'i, kutular, duvar fiziği, duvar collider'ı.
            int expectedFrames = 0;
            foreach (LevelChunkCoord coord in ExpectedChunks(new LevelChunkCoord(0, 0, 0), LoadRadius, AdjacentRadius))
            {
                bool isInitial = coord.Level == 0 && Mathf.Abs(coord.Chunk.X) <= 1 && Mathf.Abs(coord.Chunk.Y) <= 1;
                if (!isInitial) expectedFrames += 6;
            }

            int frames = 0;
            while (!streamer.IsIdle)
            {
                yield return null;
                frames++;
                Assert.LessOrEqual(frames, expectedFrames + 1);
            }

            Assert.That(frames, Is.InRange(expectedFrames - 1, expectedFrames + 1));
            Assert.AreEqual(OwnLevelChunks + LevelReach * AdjacentLevelChunks, streamer.LoadedChunkCount);
            AssertViewsMatchWorld();
        }

        [UnityTest]
        public IEnumerator YuruGeriDon_ChunkBirebirAynidir()
        {
            CreateStreamer(8f);
            yield return WaitUntilIdle();
            var origin = new LevelChunkCoord(0, 0, 0);
            Vector3[] originalVertices = VerticesOf(origin);
            Assert.Greater(originalVertices.Length, 0);

            // 3 chunk doğu: x = -3 ve -2 sütunları pay sınırının (4) ötesinde kalır.
            MoveTargetTo(3, 0);
            yield return WaitUntilIdle();
            Assert.AreEqual(8 * 7, streamer.CountChunksOnLevel(0)); // x: -1..6, y: -3..3
            Assert.AreEqual(4 * 3, streamer.CountChunksOnLevel(1)); // Yarıçap 1 + pay 1; x: 1..4, y: -1..1
            Assert.IsFalse(streamer.TryGetChunkView(new LevelChunkCoord(0, -2, 0), out _));
            Assert.IsTrue(streamer.TryGetChunkView(new LevelChunkCoord(0, -1, 0), out _));
            AssertViewsMatchWorld();

            // (0,0)'ın gerçekten sökülüp yeniden kurulması için daha uzağa git.
            MoveTargetTo(10, 0);
            yield return WaitUntilIdle();
            Assert.IsFalse(streamer.TryGetChunkView(origin, out _));
            MoveTargetTo(0, 0);
            yield return WaitUntilIdle();

            AssertSameVectors(originalVertices, VerticesOf(origin));
            AssertViewsMatchWorld();
        }

        [UnityTest]
        public IEnumerator KurulumYaridayken_UzaklasincaIptalEdilir()
        {
            CreateStreamer(0f);

            // Plaka collider'ları açık, duvarınki henüz değilken dur.
            ChunkView building = null;
            for (int i = 0; i < 100 && building == null; i++)
            {
                yield return null;
                foreach (LevelChunkCoord coord in ExpectedChunks(streamer.TargetChunk, LoadRadius, AdjacentRadius))
                {
                    if (streamer.TryGetChunkView(coord, out ChunkView view) &&
                        view.State == ChunkViewState.Building && view.ActivePlateColliderCount > 0)
                    {
                        building = view;
                    }
                }
            }

            Assert.IsNotNull(building);
            MoveTargetTo(20, 0);
            yield return WaitUntilIdle();

            Assert.AreEqual(OwnLevelChunks + LevelReach * AdjacentLevelChunks, streamer.LoadedChunkCount);
            AssertViewsMatchWorld();
        }

        [UnityTest]
        public IEnumerator YirmiChunkYuruGeri_ObjeSayisiSinirliVeHavuzYenidenKullanilir()
        {
            CreateStreamer(8f);
            yield return WaitUntilIdle();

            // İlk tur ısınmadır; ikinci turda hiçbir şey yaratılmamalıdır.
            yield return WalkAndReturn();
            ChunkViewPool pool = streamer.Pool;
            long views = pool.ViewsCreated;
            long meshes = pool.MeshesCreated;
            long colliders = pool.CollidersCreated;
            long reused = pool.ViewsReused;

            yield return WalkAndReturn();
            TestContext.WriteLine(
                $"1. tur: chunk={views} mesh={meshes} collider={colliders}; 2. tur: chunk={pool.ViewsCreated} " +
                $"mesh={pool.MeshesCreated} collider={pool.CollidersCreated} reused={pool.ViewsReused}");
            Assert.AreEqual(views, pool.ViewsCreated);
            Assert.AreEqual(meshes, pool.MeshesCreated);
            Assert.Greater(pool.ViewsReused, reused);

            // Plaka kutusu sayısı hacimlere göre değişir; bir görünüm ilk kez kalabalık bir chunk alırsa
            // birkaç collider eklenebilir.
            Assert.Less(pool.CollidersCreated - colliders, colliders * 0.05);
            AssertViewsMatchWorld();
        }

        [UnityTest]
        public IEnumerator KatDegisince_YeniKatYuklenirUzakKatBosaltilir()
        {
            CreateStreamer(8f);
            yield return WaitUntilIdle();
            Assert.AreEqual(new LevelChunkCoord(0, 0, 0), streamer.TargetChunk);

            targetObject.transform.position = new Vector3(2f, -10.5f + 1.1f, 2f);
            yield return WaitUntilIdle();

            Assert.AreEqual(new LevelChunkCoord(3, 0, 0), streamer.TargetChunk);
            Assert.AreEqual(0, streamer.CountChunksOnLevel(0));
            Assert.AreEqual(AdjacentLevelChunks, streamer.CountChunksOnLevel(1));
            Assert.AreEqual(AdjacentLevelChunks, streamer.CountChunksOnLevel(2));
            Assert.AreEqual(OwnLevelChunks, streamer.CountChunksOnLevel(3));
            Assert.AreEqual(AdjacentLevelChunks, streamer.CountChunksOnLevel(4));
            Assert.AreEqual(AdjacentLevelChunks, streamer.CountChunksOnLevel(5));
            AssertViewsMatchWorld();
        }

        [UnityTest]
        public IEnumerator Isinlanma_AltKatHemenHazirVeHizSifir()
        {
            CreateStreamer(0f, new WorldSettings(enableRamps: true));
            var body = targetObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.linearVelocity = new Vector3(3f, -4f, 5f);

            Assert.IsTrue(streamer.TryFindNearestDownRamp(out Ramp ramp, out Vector3 entry));
            streamer.TeleportTarget(entry);

            // Aynı karede: iki katta da 3x3 hazır.
            ChunkCoord chunk = WorldMath.CellToChunk(ramp.TopCell, Settings.ChunkSizeInCells);
            Assert.AreEqual(new LevelChunkCoord(0, chunk), streamer.TargetChunk);
            AssertReady(0, chunk.X, chunk.Y, 1);
            AssertReady(1, chunk.X, chunk.Y, 1);
            Assert.AreEqual(Vector3.zero, body.linearVelocity);
            Assert.AreEqual(ramp.EntryCell, streamer.TargetCell);

            // Rampanın ortasında yüzey gerçekten iki katın arasında.
            Physics.SyncTransforms();
            CellCoord middle = ramp.CellAlong(1);
            var above = new Vector3((middle.X + 0.5f) * 4f, 1f, (middle.Y + 0.5f) * 4f);
            Assert.IsTrue(Physics.Raycast(above, Vector3.down, out RaycastHit hit, 10f));
            Assert.AreEqual(-1.75f, hit.point.y, 0.001f);
            Assert.AreEqual(LayerMask.NameToLayer("Ground"), hit.collider.gameObject.layer);
            yield return null;
        }

        private IEnumerator WalkAndReturn()
        {
            const int steps = 20;
            for (int step = 1; step <= 2 * steps; step++)
            {
                MoveTargetTo(step <= steps ? step : 2 * steps - step, 0);
                yield return WaitUntilIdle();

                int objectCount = streamerObject.GetComponentsInChildren<Transform>(true).Length - 1;
                Assert.AreEqual(streamer.GameObjectCount, objectCount);
                Assert.LessOrEqual(objectCount, 1 + MaxViews * ChunkView.GameObjectsPerView, $"adım {step}");
            }
        }

        private void CreateStreamer(float buildBudgetMs, WorldSettings settings = null)
        {
            targetObject = new GameObject("Target");
            targetObject.transform.position = new Vector3(2f, 1.1f, 2f);

            // Configure Awake'ten önce çalışsın diye obje kapalıyken kurulur.
            streamerObject = new GameObject("Streamer");
            streamerObject.SetActive(false);
            streamer = streamerObject.AddComponent<ChunkStreamer>();
            streamer.Configure(
                targetObject.transform, Seed, LoadRadius, AdjacentRadius, UnloadMargin, buildBudgetMs,
                null, null, null, null, 128, settings);
            streamerObject.SetActive(true);
        }

        private void MoveTargetTo(int chunkX, int chunkY)
        {
            targetObject.transform.position = new Vector3(chunkX * 64f + 2f, 1.1f, chunkY * 64f + 2f);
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

        private void AssertReady(int level, int chunkX, int chunkY, int radius)
        {
            for (int y = chunkY - radius; y <= chunkY + radius; y++)
            {
                for (int x = chunkX - radius; x <= chunkX + radius; x++)
                {
                    var coord = new LevelChunkCoord(level, x, y);
                    Assert.IsTrue(streamer.TryGetChunkView(coord, out ChunkView view), $"{coord}");
                    Assert.AreEqual(ChunkViewState.Ready, view.State, $"{coord}");
                }
            }
        }

        // Yüklü her chunk'ın sahnedeki hali, sıfırdan hesaplanan geometriyle birebir aynı olmalı.
        private void AssertViewsMatchWorld()
        {
            int chunkCount = 0;
            int colliderCount = 0;
            foreach (LevelChunkCoord coord in ExpectedChunks(
                streamer.TargetChunk, LoadRadius + UnloadMargin, AdjacentRadius + UnloadMargin))
            {
                if (!streamer.TryGetChunkView(coord, out ChunkView view)) continue;

                ChunkGeometry expected = BuildGeometry(coord);
                chunkCount++;
                var ceilings = new List<SurfaceBox>(expected.VolumeCeilingBoxes);
                if (expected.TopCeilingBox.HasValue) ceilings.Add(expected.TopCeilingBox.Value);
                colliderCount += 1 + expected.PlateBoxes.Count + ceilings.Count + (expected.Ramp.HasValue ? 1 : 0);

                Assert.AreEqual(coord, view.Coord);
                Assert.AreEqual(ChunkViewState.Ready, view.State);
                Assert.IsTrue(view.WallCollider.enabled && view.WallCollider.sharedMesh == view.WallMesh, $"{coord}");
                AssertBoxes(ceilings, view.CeilingColliders, view.ActiveCeilingColliderCount, coord);
                AssertBoxes(expected.PlateBoxes, view.PlateColliders, view.ActivePlateColliderCount, coord);
                Assert.AreEqual(expected.Ramp.HasValue, view.HasRamp, $"{coord}");
                Assert.AreEqual(expected.Walls.VertexCount, view.WallMesh.vertexCount, $"{coord}");
                Assert.AreEqual(expected.Plates.VertexCount, view.PlateMesh.vertexCount, $"{coord}");
                Assert.AreEqual(expected.Walls.IndexCount, view.WallMesh.GetIndexCount(0), $"{coord}");
                Assert.AreEqual(expected.PlateFloorIndexCount, view.PlateMesh.GetIndexCount(0), $"{coord}");
                Assert.AreEqual(
                    expected.Plates.IndexCount - expected.PlateTopCeilingIndexStart, view.PlateMesh.GetIndexCount(2), $"{coord}");
            }

            Assert.AreEqual(streamer.LoadedChunkCount, chunkCount);
            Assert.AreEqual(chunkCount, streamer.Pool.ActiveViewCount);
            Assert.AreEqual(colliderCount, streamer.Pool.ActiveColliderCount);

            // Sayaçlara değil, gerçek bileşenlere de bak: eski chunk'tan açık kalan collider olmamalı.
            int enabledCount = 0;
            foreach (Collider item in streamerObject.GetComponentsInChildren<Collider>())
            {
                if (item.enabled) enabledCount++;
            }

            Assert.AreEqual(colliderCount, enabledCount);
        }

        private static void AssertBoxes(
            IReadOnlyList<SurfaceBox> expected, IReadOnlyList<BoxCollider> actual, int activeCount, LevelChunkCoord coord)
        {
            Assert.AreEqual(expected.Count, activeCount, $"{coord}");
            var chunkOrigin = new Vector3(coord.Chunk.X * 64f, coord.Level * -3.5f, coord.Chunk.Y * 64f);
            for (int i = 0; i < activeCount; i++)
            {
                SurfaceBox box = expected[i];
                Assert.IsTrue(actual[i].enabled && actual[i].gameObject.activeInHierarchy);
                Assert.IsTrue(actual[i].transform.position.Equals(chunkOrigin), $"{coord}");
                Assert.IsTrue(actual[i].center.Equals(
                    new Vector3((float)box.CenterX, (float)box.CenterY, (float)box.CenterZ)), $"{coord} {i}");
                Assert.IsTrue(actual[i].size.Equals(
                    new Vector3((float)box.SizeX, (float)box.SizeY, (float)box.SizeZ)), $"{coord} {i}");
            }
        }

        private static IEnumerable<LevelChunkCoord> ExpectedChunks(LevelChunkCoord center, int ownRadius, int adjacentRadius)
        {
            for (int level = Mathf.Max(0, center.Level - LevelReach); level <= center.Level + LevelReach; level++)
            {
                int radius = level == center.Level ? ownRadius : adjacentRadius;
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        yield return new LevelChunkCoord(level, center.Chunk.X + x, center.Chunk.Y + y);
                    }
                }
            }
        }

        private static ChunkGeometry BuildGeometry(LevelChunkCoord coord)
        {
            var geometry = new ChunkGeometry();
            new ChunkGeometryBuilder(Settings, Seed).Build(
                LevelChunkGenerator.Generate(Settings, Seed, coord), coord.Level,
                ConnectorRules.GetConnectors(Settings, Seed, coord), geometry);
            return geometry;
        }

        private Vector3[] VerticesOf(LevelChunkCoord coord)
        {
            Assert.IsTrue(streamer.TryGetChunkView(coord, out ChunkView view));
            return view.WallMesh.vertices;
        }

        // Vector3'ün == işleci yaklaşık karşılaştırır; Equals birebir karşılaştırır.
        private static void AssertSameVectors(IReadOnlyList<Vector3> expected, IReadOnlyList<Vector3> actual)
        {
            Assert.AreEqual(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.IsTrue(expected[i].Equals(actual[i]), $"{i}: {expected[i]} != {actual[i]}");
            }
        }
    }
}
