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

            return HasRandomWall(settings, worldSeed, cell, NeighborAcross(cell, axis), axis, true);
        }

        /// <summary>
        /// Belirli bir katta, hücrenin sahibi olduğu kenarda duvar var mı? Sıra: hacim, rampa, rastgele kural.
        /// Hacme ve rampaya değmeyen kenarlar kat 0'da tek katlı dünyayla birebir aynıdır.
        /// </summary>
        public static bool HasWall(WorldSettings settings, int worldSeed, int level, CellCoord cell, WallAxis axis)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            int size = settings.ChunkSizeInCells;
            ChunkCoord chunk = WorldMath.CellToChunk(cell, size);
            CellCoord neighbor = NeighborAcross(cell, axis);
            ChunkCoord neighborChunk = WorldMath.CellToChunk(neighbor, size);
            ChunkConnectors own = ConnectorRules.GetConnectors(settings, worldSeed, new LevelChunkCoord(level, chunk));
            ChunkConnectors other = neighborChunk == chunk
                ? own
                : ConnectorRules.GetConnectors(settings, worldSeed, new LevelChunkCoord(level, neighborChunk));
            VolumeSpec? volume = VolumeRules.TryGetVolumeAt(settings, worldSeed, level, cell, out VolumeSpec a)
                ? a : (VolumeSpec?)null;
            VolumeSpec? neighborVolume = VolumeRules.TryGetVolumeAt(settings, worldSeed, level, neighbor, out VolumeSpec b)
                ? b : (VolumeSpec?)null;
            return HasWall(settings, worldSeed, level, cell, axis, own, other, volume, neighborVolume);
        }

        // own: hücrenin chunk'ının, neighborSide: kenarın öbür yanındaki chunk'ın rampaları.
        // volume / neighborVolume: kenarın iki yanındaki hücreyi bu katta kaplayan hacimler.
        internal static bool HasWall(
            WorldSettings settings, int worldSeed, int level, CellCoord cell, WallAxis axis,
            in ChunkConnectors own, in ChunkConnectors neighborSide, VolumeSpec? volume, VolumeSpec? neighborVolume)
        {
            CellCoord neighbor = NeighborAcross(cell, axis);
            if (VolumeRules.TryGetForcedEdge(settings, level, volume, neighborVolume, out bool wall)) return wall;
            if (own.TryGetForcedEdge(cell, neighbor, out wall)) return wall;
            if (neighborSide.TryGetForcedEdge(cell, neighbor, out wall)) return wall;

            // Spawn yalnızca kat 0'dadır.
            int levelSeed = WorldHash.LevelSeed(worldSeed, level);
            return HasRandomWall(settings, levelSeed, cell, neighbor, axis, level == 0);
        }

        /// <summary>Yan yana iki hücrenin arasında duvar var mı? a ile b'nin sırası fark etmez.</summary>
        /// <exception cref="ArgumentException">Hücreler kenar komşusu değilse (çapraz ve aynı hücre dahil).</exception>
        public static bool HasWallBetween(WorldSettings settings, int worldSeed, CellCoord a, CellCoord b)
        {
            FindEdgeOwner(a, b, out CellCoord owner, out WallAxis axis);
            return HasWall(settings, worldSeed, owner, axis);
        }

        /// <summary>HasWallBetween'in kat farkında sürümü; rampa kuralları dahildir.</summary>
        /// <exception cref="ArgumentException">Hücreler kenar komşusu değilse (çapraz ve aynı hücre dahil).</exception>
        public static bool HasWallBetween(WorldSettings settings, int worldSeed, int level, CellCoord a, CellCoord b)
        {
            FindEdgeOwner(a, b, out CellCoord owner, out WallAxis axis);
            return HasWall(settings, worldSeed, level, owner, axis);
        }

        // Kenarın sahibi, güneydeki ya da batıdaki hücredir.
        private static void FindEdgeOwner(CellCoord a, CellCoord b, out CellCoord owner, out WallAxis axis)
        {
            // long: uç koordinatlarda taşma olmasın.
            long dx = (long)b.X - a.X;
            long dy = (long)b.Y - a.Y;
            if (Math.Abs(dx) + Math.Abs(dy) != 1)
            {
                throw new ArgumentException($"{a} ile {b} kenar komşusu değil.");
            }

            axis = dx == 0 ? WallAxis.North : WallAxis.East;
            owner = dx + dy > 0 ? a : b;
        }

        private static bool HasRandomWall(
            WorldSettings settings, int seed, CellCoord cell, CellCoord neighbor, WallAxis axis, bool clearSpawn)
        {
            // Spawn bloğuna değen her kenar (dış güney ve batı dahil) zorunlu açıktır.
            int radius = settings.SpawnClearRadiusCells;
            if (clearSpawn && (IsInSpawnBlock(cell, radius) || IsInSpawnBlock(neighbor, radius)))
            {
                return false;
            }

            HashChannel channel = axis == WallAxis.North ? HashChannel.WallNorth : HashChannel.WallEast;
            return WorldHash.ToUnitDouble(WorldHash.Hash(seed, cell.X, cell.Y, channel)) < settings.WallProbability;
        }

        internal static CellCoord NeighborAcross(CellCoord cell, WallAxis axis)
        {
            switch (axis)
            {
                case WallAxis.North: return new CellCoord(cell.X, unchecked(cell.Y + 1));
                case WallAxis.East: return new CellCoord(unchecked(cell.X + 1), cell.Y);
                default: throw new ArgumentOutOfRangeException(nameof(axis), axis, "Bilinmeyen eksen.");
            }
        }

        private static bool IsInSpawnBlock(CellCoord cell, int radius)
        {
            return cell.X >= -radius && cell.X <= radius && cell.Y >= -radius && cell.Y <= radius;
        }
    }
}
