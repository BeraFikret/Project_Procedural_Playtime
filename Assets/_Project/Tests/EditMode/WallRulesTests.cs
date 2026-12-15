using System;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class WallRulesTests
    {
        private const int Seed = 12345;
        private static readonly WorldSettings Settings = WorldSettings.Default;

        [Test]
        public void SpawnBlogunaDegenKenarlar_Aciktir()
        {
            int wallsOutsideBlock = 0;
            for (int y = -6; y <= 6; y++)
            {
                for (int x = -6; x <= 6; x++)
                {
                    foreach (WallAxis axis in new[] { WallAxis.North, WallAxis.East })
                    {
                        bool hasWall = WallRules.HasWall(Settings, Seed, new CellCoord(x, y), axis);
                        if (TouchesSpawnBlock(x, y, axis))
                        {
                            Assert.IsFalse(hasWall, $"({x}, {y}) {axis} açık olmalıydı");
                        }
                        else if (hasWall)
                        {
                            wallsOutsideBlock++;
                        }
                    }
                }
            }

            Assert.Greater(wallsOutsideBlock, 0);
        }

        [Test]
        public void DuvarOrani_OlasiligaYakindir()
        {
            int walls = 0;
            int edges = 0;
            for (int y = -100; y <= 100; y++)
            {
                for (int x = -100; x <= 100; x++)
                {
                    foreach (WallAxis axis in new[] { WallAxis.North, WallAxis.East })
                    {
                        if (TouchesSpawnBlock(x, y, axis)) continue;

                        edges++;
                        if (WallRules.HasWall(Settings, Seed, new CellCoord(x, y), axis)) walls++;
                    }
                }
            }

            double ratio = (double)walls / edges;
            TestContext.WriteLine($"Duvar oranı: {ratio:F4} ({walls}/{edges})");
            Assert.That(ratio, Is.EqualTo(0.35).Within(0.01));
        }

        [Test]
        public void HasWallBetween_SimetriktirVeKenarSahibiyleAynidir()
        {
            for (int y = -20; y <= 20; y++)
            {
                for (int x = -20; x <= 20; x++)
                {
                    var cell = new CellCoord(x, y);
                    AssertEdge(cell, new CellCoord(x, y + 1), WallAxis.North);
                    AssertEdge(cell, new CellCoord(x + 1, y), WallAxis.East);
                }
            }
        }

        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(-1, 1)]
        [TestCase(2, 0)]
        [TestCase(0, -2)]
        public void HasWallBetween_KomsuDegilse_IstisnaFirlatir(int dx, int dy)
        {
            var a = new CellCoord(10, 10);
            var b = new CellCoord(10 + dx, 10 + dy);
            Assert.Throws<ArgumentException>(() => WallRules.HasWallBetween(Settings, Seed, a, b));
        }

        // İlk sayı kenarın sahibi olan (batıdaki/güneydeki) hücre, ikincisi öbür chunk'taki komşusu.
        [TestCase(15, 16)]
        [TestCase(-1, 0)]
        [TestCase(-17, -16)]
        public void ChunkSiniri_IkiYondenVeChunkDatadanAynidir(int owner, int neighbor)
        {
            int size = Settings.ChunkSizeInCells;
            Assert.AreNotEqual(WorldMath.FloorDiv(owner, size), WorldMath.FloorDiv(neighbor, size));

            for (int along = -40; along <= 40; along++)
            {
                AssertBorder(new CellCoord(owner, along), new CellCoord(neighbor, along), WallAxis.East);
                AssertBorder(new CellCoord(along, owner), new CellCoord(along, neighbor), WallAxis.North);
            }
        }

        private static void AssertBorder(CellCoord owner, CellCoord neighbor, WallAxis axis)
        {
            int size = Settings.ChunkSizeInCells;
            ChunkData chunk = ChunkGenerator.Generate(Settings, Seed, WorldMath.CellToChunk(owner, size));
            WorldMath.CellToLocal(owner, size, out int localX, out int localY);
            bool fromChunk = axis == WallAxis.North
                ? chunk.HasNorthWall(localX, localY)
                : chunk.HasEastWall(localX, localY);

            Assert.AreEqual(fromChunk, WallRules.HasWallBetween(Settings, Seed, owner, neighbor), $"{owner}->{neighbor}");
            Assert.AreEqual(fromChunk, WallRules.HasWallBetween(Settings, Seed, neighbor, owner), $"{neighbor}->{owner}");
        }

        private static void AssertEdge(CellCoord owner, CellCoord neighbor, WallAxis axis)
        {
            bool expected = WallRules.HasWall(Settings, Seed, owner, axis);
            Assert.AreEqual(expected, WallRules.HasWallBetween(Settings, Seed, owner, neighbor));
            Assert.AreEqual(expected, WallRules.HasWallBetween(Settings, Seed, neighbor, owner));
        }

        // Kural burada üretim kodundan bağımsız olarak yeniden yazıldı (3x3 blok: -1..1).
        private static bool TouchesSpawnBlock(int x, int y, WallAxis axis)
        {
            int otherX = axis == WallAxis.East ? x + 1 : x;
            int otherY = axis == WallAxis.North ? y + 1 : y;
            return (Math.Abs(x) <= 1 && Math.Abs(y) <= 1) || (Math.Abs(otherX) <= 1 && Math.Abs(otherY) <= 1);
        }
    }
}
