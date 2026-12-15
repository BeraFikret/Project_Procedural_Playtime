using System;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class ChunkDataTests
    {
        private const int Seed = 12345;
        private static readonly WorldSettings Settings = WorldSettings.Default;

        [TestCase(0, 0)]
        [TestCase(3, 7)]
        [TestCase(-1, -1)]
        [TestCase(-5, 12)]
        [TestCase(1000, -1000)]
        public void AyniGirdi_BirebirAyniChunk(int x, int y)
        {
            var coord = new ChunkCoord(x, y);
            ChunkData first = ChunkGenerator.Generate(Settings, Seed, coord);
            ChunkData second = ChunkGenerator.Generate(Settings, Seed, coord);

            Assert.AreNotSame(first, second);
            Assert.IsTrue(first.ContentEquals(second));
            Assert.IsTrue(WallsEqual(first, second));
            Assert.AreEqual(coord, first.Coord);
            Assert.AreEqual(first.WallCount, second.WallCount);
        }

        [Test]
        public void FarkliSeedYaDaKoordinat_FarkliDuvarlar()
        {
            ChunkData original = ChunkGenerator.Generate(Settings, Seed, new ChunkCoord(2, 3));
            ChunkData[] others =
            {
                ChunkGenerator.Generate(Settings, Seed + 1, new ChunkCoord(2, 3)),
                ChunkGenerator.Generate(Settings, Seed, new ChunkCoord(3, 2)),
                ChunkGenerator.Generate(Settings, Seed, new ChunkCoord(-2, 3)),
                ChunkGenerator.Generate(Settings, Seed, new ChunkCoord(2, -3)),
            };

            foreach (ChunkData other in others)
            {
                Assert.IsFalse(original.ContentEquals(other));

                // ContentEquals koordinata da bakar; duvarların da gerçekten farklı olduğunu ayrıca doğrula.
                Assert.IsFalse(WallsEqual(original, other));
            }

            Assert.IsFalse(original.ContentEquals(null));
        }

        [TestCase(0, 0)]
        [TestCase(-1, -1)]
        [TestCase(-2, 1)]
        public void Chunk_DuvarKuraliylaAyni(int chunkX, int chunkY)
        {
            ChunkData chunk = ChunkGenerator.Generate(Settings, Seed, new ChunkCoord(chunkX, chunkY));
            int walls = 0;
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    var cell = new CellCoord(chunkX * 16 + x, chunkY * 16 + y);
                    Assert.AreEqual(WallRules.HasWall(Settings, Seed, cell, WallAxis.North), chunk.HasNorthWall(x, y));
                    Assert.AreEqual(WallRules.HasWall(Settings, Seed, cell, WallAxis.East), chunk.HasEastWall(x, y));
                    if (chunk.HasNorthWall(x, y)) walls++;
                    if (chunk.HasEastWall(x, y)) walls++;
                }
            }

            Assert.AreEqual(walls, chunk.WallCount);
        }

        [TestCase(-1, 0)]
        [TestCase(0, -1)]
        [TestCase(16, 0)]
        [TestCase(0, 16)]
        public void SinirDisi_IstisnaFirlatir(int localX, int localY)
        {
            ChunkData chunk = ChunkGenerator.Generate(Settings, Seed, new ChunkCoord(0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => chunk.HasNorthWall(localX, localY));
            Assert.Throws<ArgumentOutOfRangeException>(() => chunk.HasEastWall(localX, localY));
        }

        private static bool WallsEqual(ChunkData a, ChunkData b)
        {
            for (int y = 0; y < a.SizeInCells; y++)
            {
                for (int x = 0; x < a.SizeInCells; x++)
                {
                    if (a.HasNorthWall(x, y) != b.HasNorthWall(x, y)) return false;
                    if (a.HasEastWall(x, y) != b.HasEastWall(x, y)) return false;
                }
            }

            return true;
        }
    }
}
