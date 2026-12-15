using System.Text;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Katların haritasını ve rampa kesitini test çıktısına yazar.</summary>
    public class LevelDiagnosticsTests
    {
        private const int Seed = 12345;
        private static readonly WorldSettings Settings = new WorldSettings(enableRamps: true, enableVolumes: false);

        [Test]
        public void AsciiHarita_RampaliChunkinIkiKati()
        {
            Assert.IsTrue(ConnectorRules.TryFindNearestDownRamp(
                Settings, Seed, 0, new CellCoord(0, 0), 8, out Ramp ramp));
            ChunkCoord chunk = WorldMath.CellToChunk(ramp.TopCell, Settings.ChunkSizeInCells);

            TestContext.WriteLine($"{ramp}; {chunk}. vv = rampa (kendi katından iner), ^^ = üstten gelen, .. = iniş alanı");
            string upper = RenderChunk(0, chunk);
            string lower = RenderChunk(1, chunk);
            TestContext.WriteLine($"Kat 0:\n{upper}\nKat 1:\n{lower}");
            StringAssert.Contains("vv", upper);
            StringAssert.Contains("^^", lower);
        }

        [Test]
        public void Rampa_GirisHucresiKapaliKalanlarinOrani()
        {
            // Giriş hücresinin öbür üç kenarı da duvarsa rampaya üst kattan ulaşılamaz (kural bunu açmaz).
            int ramps = 0;
            int closed = 0;
            for (int y = -20; y <= 20; y++)
            {
                for (int x = -20; x <= 20; x++)
                {
                    if (!ConnectorRules.TryGetDownRamp(Settings, Seed, new LevelChunkCoord(0, x, y), out Ramp ramp)) continue;

                    ramps++;
                    CellCoord entry = ramp.EntryCell;
                    bool isClosed = true;
                    foreach (CellCoord neighbor in new[]
                    {
                        ramp.CellAlong(-2),
                        new CellCoord(entry.X + ramp.StepY, entry.Y + ramp.StepX),
                        new CellCoord(entry.X - ramp.StepY, entry.Y - ramp.StepX),
                    })
                    {
                        isClosed &= WallRules.HasWallBetween(Settings, Seed, 0, entry, neighbor);
                    }

                    if (isClosed) closed++;
                }
            }

            TestContext.WriteLine($"Girişi kapalı rampa: {closed}/{ramps}");
            Assert.Less(closed, ramps / 10); // Beklenen 0.35^3 = %4.
        }

        private static string RenderChunk(int level, ChunkCoord chunk)
        {
            int size = Settings.ChunkSizeInCells;
            CellCoord origin = WorldMath.ChunkOriginCell(chunk, size);
            ChunkConnectors connectors = ConnectorRules.GetConnectors(Settings, Seed, new LevelChunkCoord(level, chunk));
            var map = new StringBuilder();
            for (int y = size - 1; y >= -1; y--)
            {
                for (int x = 0; x < size; x++)
                {
                    map.Append(HasWall(level, origin.X + x, origin.Y + y, WallAxis.North) ? "+--" : "+  ");
                }

                map.Append("+\n");
                if (y < 0) break;

                for (int x = -1; x < size; x++)
                {
                    if (x >= 0) map.Append(CellText(connectors, new CellCoord(origin.X + x, origin.Y + y)));
                    map.Append(HasWall(level, origin.X + x, origin.Y + y, WallAxis.East) ? '|' : ' ');
                }

                map.Append('\n');
            }

            return map.ToString();
        }

        private static string CellText(ChunkConnectors connectors, CellCoord cell)
        {
            if (connectors.Down.HasValue && connectors.Down.Value.ContainsCell(cell)) return "vv";
            if (!connectors.FromAbove.HasValue) return "  ";
            if (connectors.FromAbove.Value.ContainsCell(cell)) return "^^";
            return connectors.FromAbove.Value.IsLandingCell(cell) ? ".." : "  ";
        }

        private static bool HasWall(int level, int x, int y, WallAxis axis) =>
            WallRules.HasWall(Settings, Seed, level, new CellCoord(x, y), axis);
    }
}
