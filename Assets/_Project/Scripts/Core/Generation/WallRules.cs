using System;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// "Bu kenarda duvar var mı?" sorusunun tek cevap yeri.
    /// Her hücre yalnızca kuzey ve doğu kenarının sahibidir; güney ve batı kenarları komşularındır.
    /// </summary>
    public static class WallRules
    {
        /// <summary>Hücrenin sahibi olduğu kenarda duvar var mı?</summary>
        public static bool HasWall(WorldSettings settings, int worldSeed, CellCoord cell, WallAxis axis)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            CellCoord neighbor;
            HashChannel channel;
            switch (axis)
            {
                case WallAxis.North:
                    neighbor = new CellCoord(cell.X, unchecked(cell.Y + 1));
                    channel = HashChannel.WallNorth;
                    break;
                case WallAxis.East:
                    neighbor = new CellCoord(unchecked(cell.X + 1), cell.Y);
                    channel = HashChannel.WallEast;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(axis), axis, "Bilinmeyen eksen.");
            }

            // Spawn bloğuna değen her kenar (dış güney ve batı dahil) zorunlu açıktır.
            int radius = settings.SpawnClearRadiusCells;
            if (IsInSpawnBlock(cell, radius) || IsInSpawnBlock(neighbor, radius))
            {
                return false;
            }

            ulong hash = WorldHash.Hash(worldSeed, cell.X, cell.Y, channel);
            return WorldHash.ToUnitDouble(hash) < settings.WallProbability;
        }

        /// <summary>Yan yana iki hücrenin arasında duvar var mı? a ile b'nin sırası fark etmez.</summary>
        /// <exception cref="ArgumentException">Hücreler kenar komşusu değilse (çapraz ve aynı hücre dahil).</exception>
        public static bool HasWallBetween(WorldSettings settings, int worldSeed, CellCoord a, CellCoord b)
        {
            // long: uç koordinatlarda taşma olmasın.
            long dx = (long)b.X - a.X;
            long dy = (long)b.Y - a.Y;

            // Kenarın sahibi, güneydeki ya da batıdaki hücredir.
            if (dx == 0 && dy == 1) return HasWall(settings, worldSeed, a, WallAxis.North);
            if (dx == 0 && dy == -1) return HasWall(settings, worldSeed, b, WallAxis.North);
            if (dx == 1 && dy == 0) return HasWall(settings, worldSeed, a, WallAxis.East);
            if (dx == -1 && dy == 0) return HasWall(settings, worldSeed, b, WallAxis.East);

            throw new ArgumentException($"{a} ile {b} kenar komşusu değil.");
        }

        private static bool IsInSpawnBlock(CellCoord cell, int radius)
        {
            return cell.X >= -radius && cell.X <= radius && cell.Y >= -radius && cell.Y <= radius;
        }
    }
}
