using System.Text;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Dünyanın orijin merkezli bir parçasını metin haritası olarak çizer (kuzey üstte).</summary>
    internal static class AsciiMapRenderer
    {
        public static string Render(WorldSettings settings, int seed, int halfWidth, int halfHeight)
        {
            var map = new StringBuilder();
            for (int y = halfHeight; y >= -halfHeight; y--)
            {
                AppendHorizontalEdges(map, settings, seed, halfWidth, y);

                // En soldaki batı kenarının sahibi, pencerenin dışındaki batı komşusudur.
                map.Append(EastWallChar(settings, seed, -halfWidth - 1, y));
                for (int x = -halfWidth; x <= halfWidth; x++)
                {
                    map.Append(x == 0 && y == 0 ? "@@" : "  ");
                    map.Append(EastWallChar(settings, seed, x, y));
                }

                map.Append('\n');
            }

            // En alttaki güney kenarlarının sahibi bir alt satırdır.
            AppendHorizontalEdges(map, settings, seed, halfWidth, -halfHeight - 1);
            return map.ToString();
        }

        private static void AppendHorizontalEdges(StringBuilder map, WorldSettings settings, int seed, int halfWidth, int ownerY)
        {
            for (int x = -halfWidth; x <= halfWidth; x++)
            {
                bool hasWall = WallRules.HasWall(settings, seed, new CellCoord(x, ownerY), WallAxis.North);
                map.Append(hasWall ? "+--" : "+  ");
            }

            map.Append("+\n");
        }

        private static char EastWallChar(WorldSettings settings, int seed, int x, int y)
        {
            return WallRules.HasWall(settings, seed, new CellCoord(x, y), WallAxis.East) ? '|' : ' ';
        }
    }
}
