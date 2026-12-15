using System;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class ChunkDataCacheTests
    {
        private const int Seed = 12345;
        private static readonly ChunkCoord A = new ChunkCoord(0, 0);
        private static readonly ChunkCoord B = new ChunkCoord(-1, 0);
        private static readonly ChunkCoord C = new ChunkCoord(0, -1);

        [Test]
        public void EnUzunSuredirKullanilmayan_Atilir()
        {
            ChunkDataCache cache = CreateCache(2);
            ChunkData a = cache.Get(A);
            ChunkData b = cache.Get(B);
            Assert.AreSame(a, cache.Get(A)); // A tazelendi, en eski artık B.

            cache.Get(C); // B atılmalı.

            Assert.AreSame(a, cache.Get(A));
            ChunkData newB = cache.Get(B);
            Assert.AreNotSame(b, newB);
            Assert.IsTrue(b.ContentEquals(newB)); // Yeniden üretilen birebir aynı.
        }

        [Test]
        public void Sayaclar_DogruSayar()
        {
            ChunkDataCache cache = CreateCache(2);
            cache.Get(A);
            cache.Get(A);
            cache.Get(B);
            cache.Get(A);
            cache.Get(C);

            Assert.AreEqual(2, cache.Hits);
            Assert.AreEqual(3, cache.Misses);
            Assert.AreEqual(2, cache.Count);
            Assert.AreEqual(2, cache.Capacity);

            cache.Clear();
            Assert.AreEqual(0, cache.Hits);
            Assert.AreEqual(0, cache.Misses);
            Assert.AreEqual(0, cache.Count);
        }

        [Test]
        public void KapasiteBir_Calisir()
        {
            ChunkDataCache cache = CreateCache(1);
            ChunkData a = cache.Get(A);
            Assert.AreSame(a, cache.Get(A));

            cache.Get(B);
            Assert.AreEqual(1, cache.Count);

            ChunkData newA = cache.Get(A);
            Assert.AreNotSame(a, newA);
            Assert.IsTrue(a.ContentEquals(newA));
        }

        [Test]
        public void CacheliVeCachesiz_BirebirAyni()
        {
            // Küçük kapasite + iki tur: hem isabet hem tahliye yolları denenir.
            ChunkDataCache cache = CreateCache(10);
            for (int round = 0; round < 2; round++)
            {
                for (int y = -3; y <= 3; y++)
                {
                    for (int x = -3; x <= 3; x++)
                    {
                        var coord = new ChunkCoord(x, y);
                        ChunkData expected = ChunkGenerator.Generate(WorldSettings.Default, Seed, coord);
                        Assert.IsTrue(expected.ContentEquals(cache.Get(coord)), $"{coord}");
                        Assert.IsTrue(expected.ContentEquals(cache.Get(coord)), $"{coord}");
                    }
                }
            }
        }

        [Test]
        public void Isabet_BellekAyirmaz()
        {
            ChunkDataCache cache = CreateCache(2);
            cache.Get(A);
            cache.Get(B);
            TestDelegate hits = () =>
            {
                cache.Get(A);
                cache.Get(B);
            };
            hits(); // İlk çağrının JIT maliyeti ölçüme karışmasın.

            Assert.That(hits, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void GecersizArgumanlar_IstisnaFirlatir()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateCache(0));
            Assert.Throws<ArgumentNullException>(() => new ChunkDataCache(1, null, Seed));
        }

        private static ChunkDataCache CreateCache(int capacity) =>
            new ChunkDataCache(capacity, WorldSettings.Default, Seed);
    }
}
