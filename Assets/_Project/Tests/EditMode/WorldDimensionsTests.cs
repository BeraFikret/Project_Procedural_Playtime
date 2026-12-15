using System;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class WorldDimensionsTests
    {
        [Test]
        public void Default_OlculeriTasir()
        {
            Assert.AreEqual(3.0, WorldSettings.Default.WallHeightMeters);
            Assert.AreEqual(0.2, WorldSettings.Default.WallThicknessMeters);
            Assert.AreEqual(0.5, WorldSettings.Default.FloorThicknessMeters);
            Assert.AreEqual(0.2, WorldSettings.Default.CeilingThicknessMeters);
            Assert.AreEqual(64.0, WorldSettings.Default.ChunkWorldSizeMeters);
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void GecersizOlculer_IstisnaFirlatir(double value)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(wallHeightMeters: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(wallThicknessMeters: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(floorThicknessMeters: value));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSettings(ceilingThicknessMeters: value));
        }

        [Test]
        public void DuvarKalinligi_HucredenKucukOlmali()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new WorldSettings(cellSizeMeters: 4.0, wallThicknessMeters: 4.0));
        }
    }
}
