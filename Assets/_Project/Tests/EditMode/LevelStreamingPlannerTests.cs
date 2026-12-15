using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Streaming;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Planlayıcının çok katlı sürümü: kendi katında yarıçap 3, komşu katlarda 1, pay 1.</summary>
    public class LevelStreamingPlannerTests
    {
        private readonly ChunkStreamingPlanner planner = new ChunkStreamingPlanner(3, 1, 1);
        private readonly List<LevelChunkCoord> toLoad = new List<LevelChunkCoord>();
        private readonly List<LevelChunkCoord> toUnload = new List<LevelChunkCoord>();

        [TestCase(0, 49 + 9)]      // Üstte kat yok.
        [TestCase(1, 49 + 9 + 9)]
        [TestCase(7, 49 + 9 + 9)]
        public void Bosken_IkiYaricapiDaYukler(int level, int expectedCount)
        {
            var center = new LevelChunkCoord(level, -2, 5);
            planner.Plan(center, new HashSet<LevelChunkCoord>(), toLoad, toUnload);

            Assert.IsEmpty(toUnload);
            Assert.AreEqual(expectedCount, toLoad.Count);
            CollectionAssert.AreEquivalent(Area(center, 3, 1), toLoad);
        }

        [Test]
        public void Sira_OnceKendiKatindaki3x3SonraKomsuKatlar()
        {
            var center = new LevelChunkCoord(4, 10, 10);
            planner.Plan(center, new HashSet<LevelChunkCoord>(), toLoad, toUnload);

            Assert.AreEqual(center, toLoad[0]);
            for (int i = 0; i < 9; i++)
            {
                Assert.AreEqual(4, toLoad[i].Level);
                Assert.LessOrEqual(Distance(center, toLoad[i]), 1);
            }

            // Hemen ardından oyuncunun tam üstü ve altı gelir.
            Assert.AreEqual(new LevelChunkCoord(3, 10, 10), toLoad[9]);
            Assert.AreEqual(new LevelChunkCoord(5, 10, 10), toLoad[10]);

            // Aynı ağırlıkta (2 chunk ötesi = 1 kat + 1 chunk) önce oyuncunun katı.
            Assert.AreEqual(4, toLoad[11].Level);
            Assert.AreEqual(2, Distance(center, toLoad[11]));
        }

        [Test]
        public void KatDegisince_BeklenenKumeler()
        {
            // Kat 0'dan kat 1'e inildi.
            var loaded = new HashSet<LevelChunkCoord>(Area(new LevelChunkCoord(0, 0, 0), 3, 1));
            planner.Plan(new LevelChunkCoord(1, 0, 0), loaded, toLoad, toUnload);

            // Yeni: kat 1'de 49 - 9, kat 2'de 9.
            Assert.AreEqual(40 + 9, toLoad.Count);
            foreach (LevelChunkCoord coord in toLoad) Assert.IsFalse(loaded.Contains(coord));

            // Kat 0 artık komşu kat: 1 + 1 = 2 uzaklığa kadar kalır, 3. halka (24) gider.
            Assert.AreEqual(24, toUnload.Count);
            foreach (LevelChunkCoord coord in toUnload)
            {
                Assert.AreEqual(0, coord.Level);
                Assert.AreEqual(3, Distance(new LevelChunkCoord(0, 0, 0), coord));
            }
        }

        [Test]
        public void IkiKatOtesi_HemenBosaltilir()
        {
            var loaded = new HashSet<LevelChunkCoord>
            {
                new LevelChunkCoord(0, 0, 0), new LevelChunkCoord(1, 0, 0),
                new LevelChunkCoord(3, 0, 0), new LevelChunkCoord(4, 0, 0),
            };
            planner.Plan(new LevelChunkCoord(2, 0, 0), loaded, toLoad, toUnload);
            CollectionAssert.AreEqual(new[] { new LevelChunkCoord(0, 0, 0), new LevelChunkCoord(4, 0, 0) }, toUnload);
        }

        [TestCase(1, 0, 0)]  // Kendi katında 4, komşu katta 2 uzaklık: ikisi de pay içinde.
        [TestCase(2, 7, 3)]  // Kendi katında x=-3 sütunu (7), komşu katta x=-1 sütunu (3) pay dışında.
        public void Histerezis_IkiYaricapaDaUygulanir(int centerX, int ownUnload, int adjacentUnload)
        {
            var loaded = new HashSet<LevelChunkCoord>(Area(new LevelChunkCoord(5, 0, 0), 3, 1));
            planner.Plan(new LevelChunkCoord(5, centerX, 0), loaded, toLoad, toUnload);

            Assert.AreEqual(ownUnload, toUnload.FindAll(c => c.Level == 5).Count);
            Assert.AreEqual(adjacentUnload, toUnload.FindAll(c => c.Level == 4).Count);
            Assert.AreEqual(adjacentUnload, toUnload.FindAll(c => c.Level == 6).Count);
        }

        [Test]
        public void SinirdaGidipGelme_HicbirSeyYuklemezVeBosaltmaz()
        {
            var loaded = new HashSet<LevelChunkCoord>(Area(new LevelChunkCoord(1, 0, 0), 3, 1));
            loaded.UnionWith(Area(new LevelChunkCoord(1, 1, 0), 3, 1));
            for (int i = 0; i < 4; i++)
            {
                planner.Plan(new LevelChunkCoord(1, i % 2, 0), loaded, toLoad, toUnload);
                Assert.IsEmpty(toLoad);
                Assert.IsEmpty(toUnload);
            }
        }

        [Test]
        public void AyniGirdi_KumeSirasindanBagimsizAyniCikti()
        {
            var center = new LevelChunkCoord(3, 2, -1);
            List<LevelChunkCoord> loaded = Area(new LevelChunkCoord(2, 0, 0), 3, 1);
            planner.Plan(center, new HashSet<LevelChunkCoord>(loaded), toLoad, toUnload);
            var firstLoad = new List<LevelChunkCoord>(toLoad);
            var firstUnload = new List<LevelChunkCoord>(toUnload);
            Assert.IsNotEmpty(firstLoad);
            Assert.IsNotEmpty(firstUnload);

            loaded.Reverse();
            planner.Plan(center, new HashSet<LevelChunkCoord>(loaded), toLoad, toUnload);
            CollectionAssert.AreEqual(firstLoad, toLoad);
            CollectionAssert.AreEqual(firstUnload, toUnload);
        }

        [Test]
        public void KomsuYaricapiSifir_YalnizcaTamUstVeAlt()
        {
            new ChunkStreamingPlanner(1, 0, 0).Plan(
                new LevelChunkCoord(1, 0, 0), new HashSet<LevelChunkCoord>(), toLoad, toUnload);
            Assert.AreEqual(9 + 2, toLoad.Count);
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChunkStreamingPlanner(3, 1, -1));
        }

        // Beklenen küme, planlayıcıdan bağımsız hesaplanır.
        private static List<LevelChunkCoord> Area(LevelChunkCoord center, int ownRadius, int adjacentRadius)
        {
            var coords = new List<LevelChunkCoord>();
            for (int level = Math.Max(0, center.Level - 1); level <= center.Level + 1; level++)
            {
                int radius = level == center.Level ? ownRadius : adjacentRadius;
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        coords.Add(new LevelChunkCoord(level, center.Chunk.X + x, center.Chunk.Y + y));
                    }
                }
            }

            return coords;
        }

        private static int Distance(LevelChunkCoord a, LevelChunkCoord b) =>
            Math.Max(Math.Abs(a.Chunk.X - b.Chunk.X), Math.Abs(a.Chunk.Y - b.Chunk.Y));
    }
}
