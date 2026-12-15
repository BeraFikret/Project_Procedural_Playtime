using System;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>Dünya üretim ayarları. Oluşturulduktan sonra değişmez (immutable).</summary>
    public sealed class WorldSettings
    {
        /// <summary>DESIGN.md'deki başlangıç değerleri.</summary>
        public static WorldSettings Default { get; } = new WorldSettings();

        /// <summary>Dünyayı hangi hat üretsin?</summary>
        public GeneratorMode GeneratorMode { get; }

        /// <summary>Yapı hattında 3 boyutlu chunk'ın yüksekliği (metre).</summary>
        public double ChunkHeightMeters { get; }

        /// <summary>
        /// Oyuncu bu yüksekliğin altına düşerse spawn'a döner. GEÇİCİ: düşme kuralı tasarlanınca değişecek.
        /// </summary>
        public double FallResetY { get; }

        /// <summary>Bir hücrenin kenar uzunluğu (metre).</summary>
        public double CellSizeMeters { get; }

        /// <summary>Chunk'ın bir kenarındaki hücre sayısı.</summary>
        public int ChunkSizeInCells { get; }

        /// <summary>Bir kenarda duvar OLMA olasılığı, [0, 1].</summary>
        public double WallProbability { get; }

        /// <summary>Orijin çevresinde duvarsız tutulan bloğun yarıçapı (1 → 3x3 hücre).</summary>
        public int SpawnClearRadiusCells { get; }

        /// <summary>Duvar yüksekliği; tavanın alt yüzü de bu yüksekliktedir (metre).</summary>
        public double WallHeightMeters { get; }

        /// <summary>Duvar kalınlığı; duvar, kenar çizgisinin ortasında durur (metre).</summary>
        public double WallThicknessMeters { get; }

        /// <summary>Zemin kutusunun kalınlığı; üst yüzü y=0'dadır (metre).</summary>
        public double FloorThicknessMeters { get; }

        /// <summary>Tavan kutusunun kalınlığı (metre).</summary>
        public double CeilingThicknessMeters { get; }

        /// <summary>Katlar arası rampalar üretilsin mi? Rampa şimdilik yer tutucudur ve kapalıdır.</summary>
        public bool EnableRamps { get; }

        /// <summary>Farklı tavan yüksekliği olan hacimler üretilsin mi?</summary>
        public bool EnableVolumes { get; }

        /// <summary>Zemini aynı kat-chunk'ta olabilecek en fazla hacim.</summary>
        public int MaxVolumesPerChunk { get; }

        /// <summary>Bir hacmin kaplayabileceği en fazla kat (1..3).</summary>
        public int MaxVolumeLevelSpan { get; }

        /// <summary>Her hacim yerinin dolu olma olasılığı, [0, 1] (çakışma elemesinden önce).</summary>
        public double VolumeProbability { get; }

        /// <summary>Hacmin bir kenarındaki en az hücre sayısı.</summary>
        public int MinVolumeSizeCells { get; }

        /// <summary>Hacmin bir kenarındaki en çok hücre sayısı.</summary>
        public int MaxVolumeSizeCells { get; }

        /// <summary>Bir kat-chunk'ta aşağı iniş rampası olma olasılığı, [0, 1]. EnableRamps açıksa geçerlidir.</summary>
        public double RampProbability { get; }

        /// <summary>İki katın zemini arasındaki yükseklik farkı: duvar + aradaki plaka (metre).</summary>
        public double LevelHeightMeters => WallHeightMeters + FloorThicknessMeters;

        /// <summary>Chunk'ın bir kenarının dünyadaki uzunluğu (metre).</summary>
        public double ChunkWorldSizeMeters => CellSizeMeters * ChunkSizeInCells;

        public WorldSettings(
            double cellSizeMeters = 4.0,
            int chunkSizeInCells = 16,
            double wallProbability = 0.35,
            int spawnClearRadiusCells = 1,
            double wallHeightMeters = 3.0,
            double wallThicknessMeters = 0.2,
            double floorThicknessMeters = 0.5,
            double ceilingThicknessMeters = 0.2,
            double rampProbability = 0.5,
            bool enableRamps = false,
            bool enableVolumes = true,
            int maxVolumesPerChunk = 2,
            int maxVolumeLevelSpan = VolumeSpec.MaxSupportedLevelSpan,
            double volumeProbability = 0.5,
            int minVolumeSizeCells = 2,
            int maxVolumeSizeCells = 5,
            GeneratorMode generatorMode = GeneratorMode.Structures,
            double chunkHeightMeters = 32.0,
            double fallResetY = -400.0)
        {
            ThrowIfNotPositiveFinite(cellSizeMeters, nameof(cellSizeMeters));

            if (chunkSizeInCells <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSizeInCells), chunkSizeInCells, "Pozitif olmalı.");
            }

            // Ters yazılan koşul NaN'ı da yakalar.
            if (!(wallProbability >= 0.0 && wallProbability <= 1.0))
            {
                throw new ArgumentOutOfRangeException(nameof(wallProbability), wallProbability, "0 ile 1 arasında olmalı.");
            }

            if (!(rampProbability >= 0.0 && rampProbability <= 1.0))
            {
                throw new ArgumentOutOfRangeException(nameof(rampProbability), rampProbability, "0 ile 1 arasında olmalı.");
            }

            if (!(volumeProbability >= 0.0 && volumeProbability <= 1.0))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(volumeProbability), volumeProbability, "0 ile 1 arasında olmalı.");
            }

            if (maxVolumesPerChunk < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxVolumesPerChunk), maxVolumesPerChunk, "Negatif olamaz.");
            }

            if (maxVolumeLevelSpan < 1 || maxVolumeLevelSpan > VolumeSpec.MaxSupportedLevelSpan)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxVolumeLevelSpan), maxVolumeLevelSpan, "1 ile 3 arasında olmalı.");
            }

            if (minVolumeSizeCells < 1 || maxVolumeSizeCells < minVolumeSizeCells)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minVolumeSizeCells), minVolumeSizeCells, "En az 1 ve en çok maxVolumeSizeCells olmalı.");
            }

            if (spawnClearRadiusCells < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(spawnClearRadiusCells), spawnClearRadiusCells, "Negatif olamaz.");
            }

            if (double.IsNaN(fallResetY) || double.IsInfinity(fallResetY))
            {
                throw new ArgumentOutOfRangeException(nameof(fallResetY), fallResetY, "Sonlu olmalı.");
            }

            ThrowIfNotPositiveFinite(chunkHeightMeters, nameof(chunkHeightMeters));
            ThrowIfNotPositiveFinite(wallHeightMeters, nameof(wallHeightMeters));
            ThrowIfNotPositiveFinite(wallThicknessMeters, nameof(wallThicknessMeters));
            ThrowIfNotPositiveFinite(floorThicknessMeters, nameof(floorThicknessMeters));
            ThrowIfNotPositiveFinite(ceilingThicknessMeters, nameof(ceilingThicknessMeters));

            if (wallThicknessMeters >= cellSizeMeters)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(wallThicknessMeters), wallThicknessMeters, "Hücre boyutundan küçük olmalı.");
            }

            GeneratorMode = generatorMode;
            ChunkHeightMeters = chunkHeightMeters;
            FallResetY = fallResetY;
            CellSizeMeters = cellSizeMeters;
            ChunkSizeInCells = chunkSizeInCells;
            WallProbability = wallProbability;
            SpawnClearRadiusCells = spawnClearRadiusCells;
            WallHeightMeters = wallHeightMeters;
            WallThicknessMeters = wallThicknessMeters;
            FloorThicknessMeters = floorThicknessMeters;
            CeilingThicknessMeters = ceilingThicknessMeters;
            RampProbability = rampProbability;
            EnableRamps = enableRamps;
            EnableVolumes = enableVolumes;
            MaxVolumesPerChunk = maxVolumesPerChunk;
            MaxVolumeLevelSpan = maxVolumeLevelSpan;
            VolumeProbability = volumeProbability;
            MinVolumeSizeCells = minVolumeSizeCells;
            MaxVolumeSizeCells = maxVolumeSizeCells;
        }

        private static void ThrowIfNotPositiveFinite(double value, string paramName)
        {
            // Ters yazılan koşul NaN'ı da yakalar.
            if (!(value > 0.0) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Pozitif ve sonlu olmalı.");
            }
        }
    }
}
