using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Orijinden yürüyerek ulaşılabilen hücreleri sayar (BFS).</summary>
    internal static class ReachabilityAnalyzer
    {
        private static readonly int[] StepX = { 0, 1, 0, -1 };
        private static readonly int[] StepY = { 1, 0, -1, 0 };

        /// <summary>Orijin merkezli (2*radius+1)² pencerede, pencereden çıkmadan ulaşılabilen hücre oranı.</summary>
        public static double ReachableRatio(WorldSettings settings, int seed, int radius)
        {
            int size = 2 * radius + 1;
            var visited = new bool[size * size];
            var queue = new CellCoord[size * size]; // Her hücre en fazla bir kez girer.
            int head = 0;
            int tail = 0;

            visited[radius * size + radius] = true;
            queue[tail++] = new CellCoord(0, 0);

            while (head < tail)
            {
                CellCoord current = queue[head++];
                for (int i = 0; i < StepX.Length; i++)
                {
                    var next = new CellCoord(current.X + StepX[i], current.Y + StepY[i]);
                    if (next.X < -radius || next.X > radius || next.Y < -radius || next.Y > radius) continue;

                    int index = (next.Y + radius) * size + next.X + radius;
                    if (visited[index] || WallRules.HasWallBetween(settings, seed, current, next)) continue;

                    visited[index] = true;
                    queue[tail++] = next;
                }
            }

            return (double)tail / (size * size);
        }
    }
}
