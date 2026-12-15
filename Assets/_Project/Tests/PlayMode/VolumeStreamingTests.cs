using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Yüksek hacimlerin sahnedeki hali: ışınlanma, zemin, tavan, duvarlar ve geri dönüş.</summary>
    public class VolumeStreamingTests
    {
        private const int Seed = 12345;
        private const float LevelHeight = 3.5f;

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
        public IEnumerator YuksekHacmeIsinlan_ZeminVeKafaBosluguDogru()
        {
            CreateStreamer();

            // Art arda ışınlanarak birkaç farklı hacim denenir.
            for (int i = 0; i < 6; i++)
            {
                Assert.IsTrue(streamer.TryFindNearestTallVolume(out VolumeSpec volume, out Vector3 position));
                streamer.TeleportTarget(position);

                // Aynı karede hazır: hacim bulunuyor, zemini ve tavanı yerinde.
                Assert.GreaterOrEqual(volume.LevelSpan, 2);
                Assert.IsTrue(streamer.TryGetTargetVolume(out VolumeSpec current));
                Assert.AreEqual(volume, current);
                Assert.AreEqual(volume.FloorLevel, streamer.TargetChunk.Level);

                Physics.SyncTransforms();
                float floorY = -LevelHeight * volume.FloorLevel;
                Assert.IsTrue(Physics.Raycast(position, Vector3.down, out RaycastHit floor, 5f));
                Assert.AreEqual(floorY, floor.point.y, 0.001f, $"{volume}");
                Assert.AreEqual(LayerMask.NameToLayer("Ground"), floor.collider.gameObject.layer);
                Assert.IsTrue(Physics.Raycast(position, Vector3.up, out RaycastHit ceiling, 20f));
                Assert.AreEqual(volume.ClearHeightMeters, ceiling.point.y - floor.point.y, 0.001f, $"{volume}");
                yield return null;
            }
        }

        // Duvarların collider'ı, kutularla tarif edilen duvarlarla aynı yerde durmalı. Görünümler havuzdan
        // defalarca yeniden kullanıldıkça da öyle kalmalı.
        [UnityTest]
        public IEnumerator DuvarCollideri_YenidenKullanimdaDaDuvarlarlaAyniYerde()
        {
            CreateStreamer();
            for (int round = 0; round < 5; round++)
            {
                Assert.IsTrue(streamer.TryFindNearestTallVolume(out VolumeSpec volume, out Vector3 position));
                streamer.TeleportTarget(position);
                Physics.SyncTransforms();
                AssertWallsSolid(volume);

                targetObject.transform.position += Vector3.right * (64f * 12f);
                yield return WaitUntilIdle();
            }

            Assert.Greater(streamer.Pool.ViewsReused, 100);
        }

        private void AssertWallsSolid(VolumeSpec volume)
        {
            int hits = 0;
            for (int level = volume.TopLevel; level <= volume.FloorLevel; level++)
            {
                var coord = new LevelChunkCoord(level, streamer.TargetChunk.Chunk);
                Assert.IsTrue(streamer.TryGetChunkView(coord, out ChunkView view));
                Vector3 origin = view.WallCollider.transform.position;
                foreach (SurfaceBox box in BuildGeometry(coord).WallBoxes)
                {
                    // Her duvara iki yandan, ilk hücresinin ortası hizasından dik ışın.
                    bool alongX = box.SizeX > box.SizeZ;
                    float along = (float)((alongX ? box.CenterX - box.SizeX * 0.5 : box.CenterZ - box.SizeZ * 0.5) + 2.1);
                    float across = (float)(alongX ? box.CenterZ : box.CenterX);
                    Vector3 point = origin + new Vector3(alongX ? along : across, 1.5f, alongX ? across : along);
                    Vector3 normal = alongX ? Vector3.forward : Vector3.right;
                    foreach (Vector3 side in new[] { normal, -normal })
                    {
                        Assert.IsTrue(view.WallCollider.Raycast(new Ray(point + side, -side), out RaycastHit hit, 2f), $"{coord}");
                        Assert.AreEqual(0.9f, hit.distance, 0.001f);
                        hits++;
                    }
                }
            }

            Assert.Greater(hits, 100);
        }

        // Oyuncu ölçüsünde bir kapsül, üst katın kenarından hacme girer ve zeminine düşer.
        [UnityTest]
        public IEnumerator Balkondan_HacmeDusulur_ZemindeDurulur()
        {
            CreateStreamer();

            // Üst kattan girilebilen (açıklığı alçak olmayan) ilk hacmi bul.
            VolumeSpec volume;
            Vector3 position;
            int tries = 0;
            do
            {
                Assert.Less(tries++, 50);
                Assert.IsTrue(streamer.TryFindNearestTallVolume(out volume, out position));
                streamer.TeleportTarget(position);
                yield return null;
            }
            while (volume.TopOpeningMeters(WorldSettings.Default) < VolumeRules.MinOpeningMeters);

            var capsule = targetObject.AddComponent<CapsuleCollider>();
            capsule.radius = 0.5f;
            capsule.height = 2f;
            var body = targetObject.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;

            // Hacmin ortasında, bir üst katın yüksekliğinden bırak.
            streamer.TeleportTarget(position + Vector3.up * LevelHeight);
            for (int i = 0; i < 100; i++) yield return new WaitForFixedUpdate();

            Assert.AreEqual(-LevelHeight * volume.FloorLevel + 1f, body.position.y, 0.05f, $"{volume}");
            Assert.AreEqual(volume.FloorLevel, streamer.TargetChunk.Level);
        }

        [UnityTest]
        public IEnumerator YirmiChunkYuruGeri_HacimBirebirAyni_ObjeSayisiSinirli()
        {
            CreateStreamer();
            Assert.IsTrue(streamer.TryFindNearestTallVolume(out VolumeSpec volume, out Vector3 start));
            streamer.TeleportTarget(start);
            yield return WaitUntilIdle();
            LevelChunkCoord home = streamer.TargetChunk;
            Vector3[] walls = MeshOf(home).WallMesh.vertices;
            Vector3[] plates = MeshOf(home).PlateMesh.vertices;

            int maxObjects = 0;
            for (int step = 1; step <= 40; step++)
            {
                int offset = step <= 20 ? step : 40 - step;
                targetObject.transform.position = start + Vector3.right * (64f * offset);
                yield return WaitUntilIdle();
                maxObjects = Mathf.Max(maxObjects, streamerObject.GetComponentsInChildren<Transform>(true).Length - 1);
                if (step == 20) Assert.IsFalse(streamer.TryGetChunkView(home, out _));
            }

            Assert.IsTrue(streamer.TryGetTargetVolume(out VolumeSpec again));
            Assert.AreEqual(volume, again);
            AssertSame(walls, MeshOf(home).WallMesh.vertices);
            AssertSame(plates, MeshOf(home).PlateMesh.vertices);

            // Üst sınır: kendi katında 9x9, dört komşu katta 5x5 görünüm.
            TestContext.WriteLine($"En çok {maxObjects} GameObject");
            Assert.LessOrEqual(maxObjects, 1 + (81 + 4 * 25) * ChunkView.GameObjectsPerView);
        }

        private ChunkView MeshOf(LevelChunkCoord coord)
        {
            Assert.IsTrue(streamer.TryGetChunkView(coord, out ChunkView view));
            return view;
        }

        // Vector3'ün == işleci yaklaşıktır; Equals birebir karşılaştırır.
        private static void AssertSame(Vector3[] expected, Vector3[] actual)
        {
            Assert.AreEqual(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++) Assert.IsTrue(expected[i].Equals(actual[i]), $"köşe {i}");
        }

        private static ChunkGeometry BuildGeometry(LevelChunkCoord coord)
        {
            WorldSettings settings = WorldSettings.Default;
            var geometry = new ChunkGeometry();
            new ChunkGeometryBuilder(settings, Seed).Build(
                LevelChunkGenerator.Generate(settings, Seed, coord), coord.Level,
                ConnectorRules.GetConnectors(settings, Seed, coord), geometry);
            return geometry;
        }

        private IEnumerator WaitUntilIdle()
        {
            yield return null; // Hedefin yeni yeri Update'te fark edilsin.
            int frames = 0;
            while (!streamer.IsIdle)
            {
                Assert.Less(frames++, 20000, "Streamer işini bitiremedi.");
                yield return null;
            }
        }

        private void CreateStreamer()
        {
            targetObject = new GameObject("Target");
            targetObject.transform.position = new Vector3(2f, 1.1f, 2f);
            streamerObject = new GameObject("Streamer");
            streamerObject.SetActive(false);
            streamer = streamerObject.AddComponent<ChunkStreamer>();
            streamer.Configure(targetObject.transform, Seed, 3, 1, 1, 8f, null, null, null, null, 128);
            streamerObject.SetActive(true);
        }
    }
}
