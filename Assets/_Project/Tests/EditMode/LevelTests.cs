using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Kat seed'i ile kat numarası / yükseklik dönüşümleri.</summary>
    public class LevelTests
    {
        private static readonly WorldSettings Settings = WorldSettings.Default;

        [TestCase(0)]
        [TestCase(12345)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        public void KatSifir_WorldSeedinKendisidir(int seed)
        {
            Assert.AreEqual(seed, WorldHash.LevelSeed(seed, 0));
        }

        // ALTIN DEĞERLER: C# kodundan bağımsız bir Python betiğiyle hesaplandı. Güncellenmez; test
        // kırılırsa formül eski haline getirilir, yoksa var olan bütün alt katlar değişir.
        [TestCase(0, 1, 146079144)]
        [TestCase(0, 2, -674457996)]
        [TestCase(0, 1000, 1190653078)]
        [TestCase(12345, 1, -665905643)]
        [TestCase(12345, 2, -1959553396)]
        [TestCase(12345, 1000, 1608606493)]
        [TestCase(-1, 1, 859241000)]
        [TestCase(-1, 2, -1619515099)]
        [TestCase(-1, 1000, 321655318)]
        public void KatSeedi_AltinDegerler(int seed, int level, int expected)
        {
            Assert.AreEqual(expected, WorldHash.LevelSeed(seed, level));
        }

        // Duvar hash'inin WorldHashTests'teki altın değerleri, kat 0 üzerinden de aynı çıkmalı.
        [TestCase(1, 2, 0x19BAC715DA135327UL)]
        [TestCase(2, 1, 0x9AA43937332AAA26UL)]
        [TestCase(-1, -1, 0x34887A0EFF761B07UL)]
        public void KatSifir_EskiAltinDegerleriVerir(int x, int y, ulong expected)
        {
            Assert.AreEqual(expected, WorldHash.Hash(WorldHash.LevelSeed(12345, 0), x, y, HashChannel.WallNorth));
            Assert.AreNotEqual(expected, WorldHash.Hash(WorldHash.LevelSeed(12345, 1), x, y, HashChannel.WallNorth));
        }

        [Test]
        public void KatSeedleri_BirbirindenFarklidir()
        {
            var seen = new HashSet<int>();
            for (int level = 0; level < 1000; level++) seen.Add(WorldHash.LevelSeed(12345, level));
            Assert.AreEqual(1000, seen.Count);
        }

        [TestCase(0, 0.0)]
        [TestCase(1, -3.5)]
        [TestCase(2, -7.0)]
        [TestCase(10, -35.0)]
        public void FloorYOfLevel_Tablo(int level, double expected)
        {
            Assert.AreEqual(expected, LevelMath.FloorYOfLevel(Settings, level));
        }

        [TestCase(100.0, 0)]
        [TestCase(3.5, 0)]
        [TestCase(1.1, 0)]
        [TestCase(0.0, 0)]
        [TestCase(-0.001, 1)]   // Kat 1'in tavan plakasının içi.
        [TestCase(-0.5, 1)]
        [TestCase(-2.4, 1)]
        [TestCase(-3.5, 1)]     // Zeminin tam üstü.
        [TestCase(-3.501, 2)]
        [TestCase(-7.0, 2)]
        [TestCase(-7.001, 3)]
        [TestCase(-35.0, 10)]
        public void LevelFromY_Tablo(double y, int expected)
        {
            Assert.AreEqual(expected, LevelMath.LevelFromY(Settings, y));
        }

        [Test]
        public void ZemindeDuranOyuncu_KendiKatindadir()
        {
            for (int level = 0; level < 500; level++)
            {
                double floor = LevelMath.FloorYOfLevel(Settings, level);
                Assert.AreEqual(level, LevelMath.LevelFromY(Settings, floor));
                Assert.AreEqual(level, LevelMath.LevelFromY(Settings, (float)floor + 1.1f));
            }
        }

        [Test]
        public void GecersizKat_IstisnaFirlatir()
        {
            var cell = new CellCoord(0, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => WorldHash.LevelSeed(1, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => LevelMath.FloorYOfLevel(Settings, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new LevelChunkCoord(-1, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Ramp(-1, cell, RampDirection.North));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => WallRules.HasWall(Settings, 1, -1, cell, WallAxis.North));
            Assert.Throws<OverflowException>(() => LevelMath.LevelFromY(Settings, double.NaN));
        }

        [Test]
        public void LevelChunkCoord_KatiDaKarsilastirir()
        {
            Assert.AreEqual(new LevelChunkCoord(2, 3, 4), new LevelChunkCoord(2, new ChunkCoord(3, 4)));
            Assert.AreNotEqual(new LevelChunkCoord(2, 3, 4), new LevelChunkCoord(1, 3, 4));
            Assert.AreNotEqual(new LevelChunkCoord(2, 3, 4), new LevelChunkCoord(2, 4, 3));
        }
    }
}
