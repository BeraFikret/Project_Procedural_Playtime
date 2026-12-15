using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class WallGeometryTests
    {
        private const int Seed = 12345;
        private const double Tolerance = 1e-9;
        private static readonly WorldSettings Settings = WorldSettings.Default;

        // Beklenen merkezler elle hesaplandı (hücre 4 m): kuzey ((x+0.5)*4, (y+1)*4), doğu ((x+1)*4, (y+0.5)*4).
        [TestCase(0, 0, WallAxis.North, 2.0, 4.0)]
        [TestCase(0, 0, WallAxis.East, 4.0, 2.0)]
        [TestCase(3, 5, WallAxis.North, 14.0, 24.0)]
        [TestCase(3, 5, WallAxis.East, 16.0, 22.0)]
        [TestCase(-1, -1, WallAxis.North, -2.0, 0.0)]
        [TestCase(-1, -1, WallAxis.East, 0.0, -2.0)]
        [TestCase(-17, 16, WallAxis.North, -66.0, 68.0)]
        [TestCase(-17, 16, WallAxis.East, -64.0, 66.0)]
        public void ForEdge_MerkezVeBoyut(int x, int y, WallAxis axis, double centerX, double centerZ)
        {
            WallPlacement wall = WallGeometry.ForEdge(Settings, new CellCoord(x, y), axis);

            Assert.AreEqual(axis, wall.Axis);
            Assert.AreEqual(new CellCoord(x, y), wall.Cell);
            Assert.AreEqual(centerX, wall.CenterX, Tolerance);
            Assert.AreEqual(1.5, wall.CenterY, Tolerance);
            Assert.AreEqual(centerZ, wall.CenterZ, Tolerance);
            Assert.AreEqual(axis == WallAxis.North ? 4.2 : 0.2, wall.SizeX, Tolerance);
            Assert.AreEqual(3.0, wall.SizeY, Tolerance);
            Assert.AreEqual(axis == WallAxis.North ? 0.2 : 4.2, wall.SizeZ, Tolerance);
        }

        [Test]
        public void ForEdge_AyarlariKullanir()
        {
            var settings = new WorldSettings(cellSizeMeters: 2.0, wallHeightMeters: 5.0, wallThicknessMeters: 0.5);
            WallPlacement wall = WallGeometry.ForEdge(settings, new CellCoord(-3, 2), WallAxis.East);

            Assert.AreEqual(-4.0, wall.CenterX, Tolerance);
            Assert.AreEqual(2.5, wall.CenterY, Tolerance);
            Assert.AreEqual(5.0, wall.CenterZ, Tolerance);
            Assert.AreEqual(0.5, wall.SizeX, Tolerance);
            Assert.AreEqual(5.0, wall.SizeY, Tolerance);
            Assert.AreEqual(2.5, wall.SizeZ, Tolerance);
        }

        [Test]
        public void ChunkBlogu_YerlesimlerKurallaAyniVeTekrarsiz()
        {
            // 4 m'lik hücrede merkezler tam sayıdır; ondalık karşılaştırma gerekmez.
            var seenInAllChunks = new HashSet<(long, long)>();
            int totalWalls = 0;

            for (int chunkY = -2; chunkY <= 2; chunkY++)
            {
                for (int chunkX = -2; chunkX <= 2; chunkX++)
                {
                    ChunkData chunk = ChunkGenerator.Generate(Settings, Seed, new ChunkCoord(chunkX, chunkY));
                    HashSet<(long, long)> actual = CentersFromChunkData(chunk);

                    Assert.IsTrue(actual.SetEquals(CentersFromRules(chunkX, chunkY)), $"{chunk.Coord}");
                    Assert.AreEqual(chunk.WallCount, actual.Count, $"{chunk.Coord}");

                    foreach ((long, long) center in actual)
                    {
                        Assert.IsTrue(seenInAllChunks.Add(center), $"{center} iki chunk'ta birden var");
                    }

                    totalWalls += chunk.WallCount;
                }
            }

            Assert.AreEqual(totalWalls, seenInAllChunks.Count);
        }

        private static HashSet<(long, long)> CentersFromChunkData(ChunkData chunk)
        {
            var centers = new HashSet<(long, long)>();
            CellCoord origin = WorldMath.ChunkOriginCell(chunk.Coord, chunk.SizeInCells);
            for (int y = 0; y < chunk.SizeInCells; y++)
            {
                for (int x = 0; x < chunk.SizeInCells; x++)
                {
                    var cell = new CellCoord(origin.X + x, origin.Y + y);
                    if (chunk.HasNorthWall(x, y)) centers.Add(CenterOf(cell, WallAxis.North));
                    if (chunk.HasEastWall(x, y)) centers.Add(CenterOf(cell, WallAxis.East));
                }
            }

            return centers;
        }

        // Formül burada üretim kodundan bağımsız, tamsayıyla yazıldı: kuzey (4x+2, 4y+4), doğu (4x+4, 4y+2).
        private static HashSet<(long, long)> CentersFromRules(int chunkX, int chunkY)
        {
            var centers = new HashSet<(long, long)>();
            for (int y = chunkY * 16; y < chunkY * 16 + 16; y++)
            {
                for (int x = chunkX * 16; x < chunkX * 16 + 16; x++)
                {
                    var cell = new CellCoord(x, y);
                    if (WallRules.HasWall(Settings, Seed, cell, WallAxis.North)) centers.Add((4L * x + 2, 4L * y + 4));
                    if (WallRules.HasWall(Settings, Seed, cell, WallAxis.East)) centers.Add((4L * x + 4, 4L * y + 2));
                }
            }

            return centers;
        }

        private static (long, long) CenterOf(CellCoord cell, WallAxis axis)
        {
            WallPlacement wall = WallGeometry.ForEdge(Settings, cell, axis);
            var center = ((long)wall.CenterX, (long)wall.CenterZ);
            Assert.AreEqual(wall.CenterX, (double)center.Item1);
            Assert.AreEqual(wall.CenterZ, (double)center.Item2);
            return center;
        }
    }
}
