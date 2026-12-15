using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    public class ChunkSurfacesTests
    {
        private const double Tolerance = 1e-9;
        private static readonly WorldSettings Settings = WorldSettings.Default;

        [TestCase(0, 0, 32.0, 32.0)]
        [TestCase(2, -1, 160.0, -32.0)]
        [TestCase(-3, -2, -160.0, -96.0)]
        public void ZeminVeTavan_YerVeYukseklik(int x, int y, double centerX, double centerZ)
        {
            SurfaceBox floor = ChunkSurfaces.Floor(Settings, new ChunkCoord(x, y));
            SurfaceBox ceiling = ChunkSurfaces.Ceiling(Settings, new ChunkCoord(x, y));

            foreach (SurfaceBox box in new[] { floor, ceiling })
            {
                Assert.AreEqual(centerX, box.CenterX, Tolerance);
                Assert.AreEqual(centerZ, box.CenterZ, Tolerance);
                Assert.AreEqual(64.0, box.SizeX, Tolerance);
                Assert.AreEqual(64.0, box.SizeZ, Tolerance);
            }

            Assert.AreEqual(0.5, floor.SizeY, Tolerance);
            Assert.AreEqual(0.0, floor.CenterY + floor.SizeY / 2, Tolerance); // Zeminin üst yüzü.
            Assert.AreEqual(0.2, ceiling.SizeY, Tolerance);
            Assert.AreEqual(3.0, ceiling.CenterY - ceiling.SizeY / 2, Tolerance); // Tavanın alt yüzü.
        }

        [Test]
        public void KomsuChunklar_BosluksuzVeBindirmesizBirlesir()
        {
            for (int y = -3; y <= 3; y++)
            {
                for (int x = -3; x <= 3; x++)
                {
                    SurfaceBox box = ChunkSurfaces.Floor(Settings, new ChunkCoord(x, y));
                    SurfaceBox east = ChunkSurfaces.Floor(Settings, new ChunkCoord(x + 1, y));
                    SurfaceBox north = ChunkSurfaces.Floor(Settings, new ChunkCoord(x, y + 1));

                    Assert.AreEqual(box.CenterX + box.SizeX / 2, east.CenterX - east.SizeX / 2, Tolerance);
                    Assert.AreEqual(box.CenterZ, east.CenterZ, Tolerance);
                    Assert.AreEqual(box.CenterZ + box.SizeZ / 2, north.CenterZ - north.SizeZ / 2, Tolerance);
                    Assert.AreEqual(box.CenterX, north.CenterX, Tolerance);

                    // Zemin, chunk'ın ilk hücresinin köşesinden başlar.
                    CellCoord origin = WorldMath.ChunkOriginCell(new ChunkCoord(x, y), 16);
                    Assert.AreEqual(origin.X * 4.0, box.CenterX - box.SizeX / 2, Tolerance);
                    Assert.AreEqual(origin.Y * 4.0, box.CenterZ - box.SizeZ / 2, Tolerance);
                }
            }
        }
    }
}
