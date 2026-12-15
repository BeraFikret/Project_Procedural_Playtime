using System;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class WorldSettingsTests
    {
        [Test]
        public void Default_TasarimDegerleriniTasir()
        {
            Assert.AreEqual(4.0, WorldSettings.Default.CellSizeMeters);
            Assert.AreEqual(16, WorldSettings.Default.ChunkSizeInCells);
            Assert.AreEqual(0.35, WorldSettings.Default.WallProbability);
            Assert.AreEqual(1, WorldSettings.Default.SpawnClearRadiusCells);
        }

        [Test]
        public void GecersizDegerler_IstisnaFirlatir()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(cellSizeMeters: 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(cellSizeMeters: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(chunkSizeInCells: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(wallProbability: -0.01));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(wallProbability: 1.01));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(wallProbability: double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(spawnClearRadiusCells: -1));
        }
    }
}
