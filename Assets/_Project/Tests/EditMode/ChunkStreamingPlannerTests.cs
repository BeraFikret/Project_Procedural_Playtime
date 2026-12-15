using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Streaming;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class ChunkStreamingPlannerTests
    {
        private readonly List<ChunkCoord> toLoad = new List<ChunkCoord>();
        private readonly List<ChunkCoord> toUnload = new List<ChunkCoord>();

        [TestCase(0, 0)]
        [TestCase(-7, 4)]
        public void Bosken_TumAlaniYakindanUzagaYukler(int centerX, int centerY)
        {
            var center = new ChunkCoord(centerX, centerY);
            new ChunkStreamingPlanner(3, 1).Plan(center, new HashSet<ChunkCoord>(), toLoad, toUnload);

            Assert.AreEqual(49, toLoad.Count); // (2*3+1)^2
            Assert.AreEqual(49, new HashSet<ChunkCoord>(toLoad).Count);
            Assert.AreEqual(center, toLoad[0]);
            Assert.IsEmpty(toUnload);
            for (int i = 1; i < toLoad.Count; i++)
            {
                Assert.LessOrEqual(SquaredDistance(center, toLoad[i - 1]), SquaredDistance(center, toLoad[i]));
            }
        }

        [Test]
        public void EsitUzaklikta_OnceXSonraYSirasi()
        {
            new ChunkStreamingPlanner(1, 0).Plan(new ChunkCoord(0, 0), new HashSet<ChunkCoord>(), toLoad, toUnload);

            CollectionAssert.AreEqual(Coords(
                0, 0,
                -1, 0, 0, -1, 0, 1, 1, 0,
                -1, -1, -1, 1, 1, -1, 1, 1), toLoad);
        }

        // Yarıçap 3, pay 1; (0,0) çevresindeki 7x7 yüklüyken merkez kayar.
        [TestCase(0, 0, 0, 0)]
        [TestCase(1, 0, 7, 0)]    // Doğuda 1 yeni sütun; en uzaktaki 4 chunk ötede, pay içinde.
        [TestCase(1, 1, 13, 0)]   // 49 - 6*6 = 13.
        [TestCase(2, 0, 14, 7)]   // x=-3 sütunu 5 chunk ötede kalır.
        [TestCase(-2, -2, 24, 13)] // Yeni: 49 - 5*5. Kalan: 6x6, atılan 49 - 36.
        [TestCase(10, 0, 49, 49)]
        public void MerkezKayinca_BeklenenSayilar(int centerX, int centerY, int loadCount, int unloadCount)
        {
            HashSet<ChunkCoord> loaded = Square(new ChunkCoord(0, 0), 3);
            new ChunkStreamingPlanner(3, 1).Plan(new ChunkCoord(centerX, centerY), loaded, toLoad, toUnload);

            Assert.AreEqual(loadCount, toLoad.Count);
            Assert.AreEqual(unloadCount, toUnload.Count);
            foreach (ChunkCoord coord in toLoad) Assert.IsFalse(loaded.Contains(coord));
            foreach (ChunkCoord coord in toUnload) Assert.IsTrue(loaded.Contains(coord));
            Assert.IsFalse(new HashSet<ChunkCoord>(toLoad).Overlaps(toUnload));
        }

        [Test]
        public void Bosaltma_UzaktanYakina()
        {
            new ChunkStreamingPlanner(3, 1).Plan(
                new ChunkCoord(2, 0), Square(new ChunkCoord(0, 0), 3), toLoad, toUnload);

            CollectionAssert.AreEqual(Coords(-3, -3, -3, 3, -3, -2, -3, 2, -3, -1, -3, 1, -3, 0), toUnload);
        }

        [Test]
        public void AyniGirdi_YuklemeSirasindanBagimsizAyniCikti()
        {
            var planner = new ChunkStreamingPlanner(3, 1);
            var center = new ChunkCoord(-2, 5);
            HashSet<ChunkCoord> loaded = Square(new ChunkCoord(0, 0), 3);
            planner.Plan(center, loaded, toLoad, toUnload);
            var firstLoad = new List<ChunkCoord>(toLoad);
            var firstUnload = new List<ChunkCoord>(toUnload);

            // Aynı küme ters sırayla doldurulur; HashSet'in iç sırası sonucu etkilememeli.
            var reversed = new List<ChunkCoord>(loaded);
            reversed.Reverse();
            planner.Plan(center, new HashSet<ChunkCoord>(reversed), toLoad, toUnload);

            CollectionAssert.AreEqual(firstLoad, toLoad);
            CollectionAssert.AreEqual(firstUnload, toUnload);
        }

        [Test]
        public void GecersizAyarlar_IstisnaFirlatir()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChunkStreamingPlanner(0, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChunkStreamingPlanner(3, -1));
        }

        private static HashSet<ChunkCoord> Square(ChunkCoord center, int radius)
        {
            var coords = new HashSet<ChunkCoord>();
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    coords.Add(new ChunkCoord(center.X + x, center.Y + y));
                }
            }

            return coords;
        }

        private static List<ChunkCoord> Coords(params int[] xyPairs)
        {
            var coords = new List<ChunkCoord>();
            for (int i = 0; i < xyPairs.Length; i += 2)
            {
                coords.Add(new ChunkCoord(xyPairs[i], xyPairs[i + 1]));
            }

            return coords;
        }

        private static int SquaredDistance(ChunkCoord a, ChunkCoord b)
        {
            int dx = a.X - b.X;
            int dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }
    }
}
