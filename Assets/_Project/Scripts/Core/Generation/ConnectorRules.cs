using System;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// "Bu kat-chunk'tan aşağı rampa iniyor mu, nerede?" sorusunun tek cevap yeri. Saf fonksiyondur.
    /// Her chunk'ta kat başına en fazla bir iniş rampası olur.
    /// </summary>
    public static class ConnectorRules
    {
        // Şerit, chunk'ın kenar hücrelerine taşmaz.
        private const int EdgeMarginCells = 1;

        /// <summary>Kat-chunk'ın iki rampasını birden verir.</summary>
        public static ChunkConnectors GetConnectors(WorldSettings settings, int worldSeed, LevelChunkCoord coord)
        {
            Ramp? down = TryGetDownRamp(settings, worldSeed, coord, out Ramp own) ? own : (Ramp?)null;
            Ramp? fromAbove = null;
            if (coord.Level > 0 &&
                TryGetDownRamp(settings, worldSeed, new LevelChunkCoord(coord.Level - 1, coord.Chunk), out Ramp above))
            {
                fromAbove = above;
            }

            return new ChunkConnectors(down, fromAbove);
        }

        /// <summary>
        /// Bu chunk'tan bir alt kata inen rampa varsa verir. Tek iptal kuralı: şerit, ayrılmış bir
        /// hücreyle (üstten gelen rampanın şeridi ve iniş alanı; kat 0'da spawn bloğu) aynı ya da
        /// kenar komşusuysa rampa iptal edilir. Öncelik her zaman üst kattadır.
        /// </summary>
        public static bool TryGetDownRamp(WorldSettings settings, int worldSeed, LevelChunkCoord coord, out Ramp ramp)
        {
            if (!TryGetCandidate(settings, worldSeed, coord, out ramp)) return false;
            if (TouchesVolume(settings, worldSeed, ramp)) return false; // Çakışmada hacim kazanır.

            if (coord.Level == 0)
            {
                return !TouchesSpawnBlock(settings, ramp);
            }

            // Üstteki rampa da iptal edilmiş olabilir; ancak çakışma varsa yukarı doğru sorulur.
            var aboveCoord = new LevelChunkCoord(coord.Level - 1, coord.Chunk);
            return !TryGetCandidate(settings, worldSeed, aboveCoord, out Ramp above)
                || !Conflicts(above, ramp)
                || !TryGetDownRamp(settings, worldSeed, aboveCoord, out _);
        }

        /// <summary>İptal kuralına bakmadan, yalnızca hash'in önerdiği rampa.</summary>
        public static bool TryGetCandidate(WorldSettings settings, int worldSeed, LevelChunkCoord coord, out Ramp ramp)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            ramp = default;
            if (!settings.EnableRamps) return false;

            int size = settings.ChunkSizeInCells;
            int inner = size - 2 * EdgeMarginCells;
            if (inner < Ramp.LengthInCells) return false; // Rampa sığmıyor.

            int seed = WorldHash.LevelSeed(worldSeed, coord.Level);
            ChunkCoord chunk = coord.Chunk;
            double roll = WorldHash.ToUnitDouble(WorldHash.Hash(seed, chunk.X, chunk.Y, HashChannel.RampExists));
            if (roll >= settings.RampProbability) return false;

            var direction = (RampDirection)Pick(seed, chunk, HashChannel.RampDirection, 4);
            int along = EdgeMarginCells + Pick(seed, chunk, HashChannel.RampAlong, inner - Ramp.LengthInCells + 1);
            int across = EdgeMarginCells + Pick(seed, chunk, HashChannel.RampAcross, inner);

            // along şeridin küçük koordinatlı ucudur; güneye/batıya inen rampada üst hücre öbür uçtadır.
            bool descendsPositive = direction == RampDirection.North || direction == RampDirection.East;
            int top = descendsPositive ? along : along + Ramp.LengthInCells - 1;
            bool runsAlongY = direction == RampDirection.North || direction == RampDirection.South;

            CellCoord origin = WorldMath.ChunkOriginCell(chunk, size);
            CellCoord topCell = runsAlongY
                ? new CellCoord(origin.X + across, origin.Y + top)
                : new CellCoord(origin.X + top, origin.Y + across);
            ramp = new Ramp(coord.Level, topCell, direction);
            return true;
        }

        /// <summary>Verilen hücreye en yakın (üst ucuna göre) aşağı rampa; chunk halkaları dışa doğru taranır.</summary>
        public static bool TryFindNearestDownRamp(
            WorldSettings settings, int worldSeed, int level, CellCoord from, int maxChunkRadius, out Ramp nearest)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            nearest = default;
            bool found = false;
            double bestDistance = double.MaxValue;
            int size = settings.ChunkSizeInCells;
            ChunkCoord center = WorldMath.CellToChunk(from, size);

            for (int radius = 0; radius <= maxChunkRadius; radius++)
            {
                // Bu halkadaki en yakın hücre bile daha uzaksa aramaya gerek yok.
                double ringDistance = (radius - 1.0) * size;
                if (found && radius > 0 && ringDistance * ringDistance > bestDistance) break;

                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;

                        var coord = new LevelChunkCoord(level, center.X + dx, center.Y + dy);
                        if (!TryGetDownRamp(settings, worldSeed, coord, out Ramp ramp)) continue;

                        double distanceX = (double)ramp.TopCell.X - from.X;
                        double distanceY = (double)ramp.TopCell.Y - from.Y;
                        double distance = distanceX * distanceX + distanceY * distanceY;
                        if (distance >= bestDistance) continue;

                        bestDistance = distance;
                        nearest = ramp;
                        found = true;
                    }
                }
            }

            return found;
        }

        // Şerit, giriş hücresi ve iniş alanı; iki katta da hacimlerin en az 1 hücre uzağında olmalı.
        private static bool TouchesVolume(WorldSettings settings, int worldSeed, Ramp ramp)
        {
            if (!settings.EnableVolumes) return false;

            for (int along = -2; along <= Ramp.LengthInCells + 1; along++)
            {
                CellCoord middle = ramp.CellAlong(along);
                for (int across = -2; across <= 2; across++)
                {
                    var cell = new CellCoord(middle.X + ramp.StepY * across, middle.Y + ramp.StepX * across);
                    if (VolumeRules.TryGetVolumeAt(settings, worldSeed, ramp.UpperLevel, cell, out _) ||
                        VolumeRules.TryGetVolumeAt(settings, worldSeed, ramp.UpperLevel + 1, cell, out _))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Alttaki şeridin hücreleri ya da kenar komşuları, üstteki rampanın hücrelerine denk geliyor mu?
        private static bool Conflicts(Ramp above, Ramp below)
        {
            for (int i = 0; i < Ramp.LengthInCells; i++)
            {
                CellCoord cell = below.CellAlong(i);
                if (IsReserved(above, cell) ||
                    IsReserved(above, new CellCoord(cell.X + 1, cell.Y)) ||
                    IsReserved(above, new CellCoord(cell.X - 1, cell.Y)) ||
                    IsReserved(above, new CellCoord(cell.X, cell.Y + 1)) ||
                    IsReserved(above, new CellCoord(cell.X, cell.Y - 1)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsReserved(Ramp above, CellCoord cell) =>
            above.ContainsCell(cell) || above.IsLandingCell(cell);

        private static bool TouchesSpawnBlock(WorldSettings settings, Ramp ramp)
        {
            for (int i = 0; i < Ramp.LengthInCells; i++)
            {
                CellCoord cell = ramp.CellAlong(i);
                int radius = settings.SpawnClearRadiusCells;

                // Blok kare olduğu için "kenar komşusu" = bir eksende 1 fazla, öbüründe blok içinde.
                int outsideX = Math.Max(0, Math.Abs(cell.X) - radius);
                int outsideY = Math.Max(0, Math.Abs(cell.Y) - radius);
                if (outsideX + outsideY <= 1) return true;
            }

            return false;
        }

        // [0, count) aralığında deterministik seçim.
        private static int Pick(int seed, ChunkCoord chunk, HashChannel channel, int count)
        {
            return (int)(WorldHash.ToUnitDouble(WorldHash.Hash(seed, chunk.X, chunk.Y, channel)) * count);
        }
    }
}
