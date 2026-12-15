using System;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class WorldMathTests
    {
        [TestCase(-1, -1, 15)]
        [TestCase(-16, -1, 0)]
        [TestCase(-17, -2, 15)]
        [TestCase(0, 0, 0)]
        [TestCase(15, 0, 15)]
        [TestCase(16, 1, 0)]
        [TestCase(-15, -1, 1)]
        [TestCase(-32, -2, 0)]
        [TestCase(-33, -3, 15)]
        [TestCase(17, 1, 1)]
        [TestCase(31, 1, 15)]
        [TestCase(32, 2, 0)]
        [TestCase(int.MaxValue, 134217727, 15)]
        [TestCase(int.MinValue, -134217728, 0)]
        public void FloorDivVeFloorMod_Tablo(int a, int expectedDiv, int expectedMod)
        {
            Assert.AreEqual(expectedDiv, WorldMath.FloorDiv(a, 16));
            Assert.AreEqual(expectedMod, WorldMath.FloorMod(a, 16));
        }

        [TestCase(1)]
        [TestCase(7)]
        [TestCase(16)]
        public void FloorDivVeFloorMod_BolmeOzdesliginiSaglar(int b)
        {
            for (int a = -1000; a <= 1000; a++)
            {
                int div = WorldMath.FloorDiv(a, b);
                int mod = WorldMath.FloorMod(a, b);
                Assert.AreEqual(a, div * b + mod, $"a={a}");
                Assert.That(mod, Is.InRange(0, b - 1), $"a={a}");
            }
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(-16)]
        public void PozitifOlmayanBolen_IstisnaFirlatir(int b)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => WorldMath.FloorDiv(5, b));
            Assert.Throws<ArgumentOutOfRangeException>(() => WorldMath.FloorMod(5, b));
        }

        [TestCase(0.0, 0)]
        [TestCase(3.999, 0)]
        [TestCase(4.0, 1)]
        [TestCase(-0.0001, -1)]
        [TestCase(-4.0, -1)]
        [TestCase(-4.0001, -2)]
        public void WorldToCell_Sinirlar(double position, int expected)
        {
            Assert.AreEqual(new CellCoord(expected, 0), WorldMath.WorldToCell(position, 0.0, 4.0));
            Assert.AreEqual(new CellCoord(0, expected), WorldMath.WorldToCell(0.0, position, 4.0));
        }

        [TestCase(0.0)]
        [TestCase(-4.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void WorldToCell_GecersizHucreBoyutu_IstisnaFirlatir(double cellSize)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => WorldMath.WorldToCell(0.0, 0.0, cellSize));
        }

        [Test]
        public void ChunkVeYerelKoordinat_HucreyeGeriDoner()
        {
            for (int y = -40; y <= 40; y++)
            {
                for (int x = -40; x <= 40; x++)
                {
                    var cell = new CellCoord(x, y);
                    CellCoord origin = WorldMath.ChunkOriginCell(WorldMath.CellToChunk(cell, 16), 16);
                    WorldMath.CellToLocal(cell, 16, out int localX, out int localY);

                    Assert.That(localX, Is.InRange(0, 15));
                    Assert.That(localY, Is.InRange(0, 15));
                    Assert.AreEqual(cell, new CellCoord(origin.X + localX, origin.Y + localY));
                }
            }
        }
    }
}
