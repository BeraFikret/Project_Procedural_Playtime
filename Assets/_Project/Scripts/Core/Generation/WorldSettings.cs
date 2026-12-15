using System;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>Dünya üretim ayarları. Oluşturulduktan sonra değişmez (immutable).</summary>
    public sealed class WorldSettings
    {
        /// <summary>DESIGN.md'deki başlangıç değerleri.</summary>
        public static WorldSettings Default { get; } = new WorldSettings();

        /// <summary>Bir hücrenin kenar uzunluğu (metre).</summary>
        public double CellSizeMeters { get; }

        /// <summary>Chunk'ın bir kenarındaki hücre sayısı.</summary>
        public int ChunkSizeInCells { get; }

        /// <summary>Bir kenarda duvar OLMA olasılığı, [0, 1].</summary>
        public double WallProbability { get; }

        /// <summary>Orijin çevresinde duvarsız tutulan bloğun yarıçapı (1 → 3x3 hücre).</summary>
        public int SpawnClearRadiusCells { get; }

        public WorldSettings(
            double cellSizeMeters = 4.0,
            int chunkSizeInCells = 16,
            double wallProbability = 0.35,
            int spawnClearRadiusCells = 1)
        {
            // Ters yazılan koşullar NaN'ı da yakalar.
            if (!(cellSizeMeters > 0.0) || double.IsInfinity(cellSizeMeters))
            {
                throw new ArgumentOutOfRangeException(nameof(cellSizeMeters), cellSizeMeters, "Pozitif ve sonlu olmalı.");
            }

            if (chunkSizeInCells <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSizeInCells), chunkSizeInCells, "Pozitif olmalı.");
            }

            if (!(wallProbability >= 0.0 && wallProbability <= 1.0))
            {
                throw new ArgumentOutOfRangeException(nameof(wallProbability), wallProbability, "0 ile 1 arasında olmalı.");
            }

            if (spawnClearRadiusCells < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(spawnClearRadiusCells), spawnClearRadiusCells, "Negatif olamaz.");
            }

            CellSizeMeters = cellSizeMeters;
            ChunkSizeInCells = chunkSizeInCells;
            WallProbability = wallProbability;
            SpawnClearRadiusCells = spawnClearRadiusCells;
        }
    }
}
