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
        /// Oyuncu bu yüksekliğin altına düşerse spawn'a döner: haritanın dibinin 100 m altı.
        /// </summary>
        public double FallResetY => -(MaxWorldDepthMeters + FallMarginMeters);

        /// <summary>Düşme eşiğinin haritanın dibinden uzaklığı (metre).</summary>
        public const int FallMarginMeters = 100;

        /// <summary>Haritanın derinlik sınırı: şaft yüksekliği PrismRoom.MaxShaftHeight'ı (3004 m) geçmez.</summary>
        public const int MaxSupportedDepthMeters = 3000;

        /// <summary>Yapı hattında site ızgarasının hücre boyu (metre). Her site hücresinin ortasında bir şaft vardır.</summary>
        public int SiteCellSizeMeters { get; }

        /// <summary>Ağaç kenarı olmayan iki komşu site arasında ek (döngü yapan) trunk olma olasılığı, [0, 1].</summary>
        public double ExtraLinkProbability { get; }

        /// <summary>Site önbelleğinin (LRU) kapasitesi.</summary>
        public int SiteCacheCapacity { get; }

        /// <summary>Haritanın toplam derinliği (metre): hiçbir yapının tabanı y = -MaxWorldDepthMeters'ın altına inmez.</summary>
        public int MaxWorldDepthMeters { get; }

        /// <summary>Kök şaftın (spawn şaftı) derinliği (metre).</summary>
        public int RootShaftDepthMeters { get; }

        /// <summary>Kök dışındaki şaftların en az derinliği (metre); en çok MaxWorldDepthMeters.</summary>
        public int MinShaftDepthMeters { get; }

        /// <summary>Dev şaftta sahanlık kapıları arası ortalama iniş (metre, dikey). Kapıların arkası boştur (M8).</summary>
        public int GiantShaftDoorSpacingMeters { get; }

        /// <summary>Orta şaftta sahanlık kapıları arası ortalama iniş (metre, dikey).</summary>
        public int MediumShaftDoorSpacingMeters { get; }

        /// <summary>Trunk'ın iki yanında kapılar arası ortalama uzaklık (metre).</summary>
        public int TrunkDoorSpacingMeters { get; }

        /// <summary>Şaft içi dolgunun bant yüksekliği (metre): her bant (seed, şaft, bant)'tan bağımsız üretilir.</summary>
        public int InteriorBandMeters { get; }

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
            int siteCellSizeMeters = 640,
            double extraLinkProbability = 0.15,
            int siteCacheCapacity = 64,
            int maxWorldDepthMeters = 3000,
            int rootShaftDepthMeters = 900,
            int minShaftDepthMeters = 300,
            int giantShaftDoorSpacingMeters = 28,
            int mediumShaftDoorSpacingMeters = 14,
            int trunkDoorSpacingMeters = 24,
            int interiorBandMeters = 28)
        {
            // Bant en az iki kat (2 × 14 m) olmalı ki içinde her zaman bir rampa sahanlığı bulunsun.
            if (interiorBandMeters < 28 || interiorBandMeters > 84)
            {
                throw new ArgumentOutOfRangeException(nameof(interiorBandMeters), interiorBandMeters, "28 ile 84 arasında olmalı.");
            }

            // Site 2 şaft çapından (256 m) ve iki koridordan geniş olmalı.
            if (siteCellSizeMeters < 320)
            {
                throw new ArgumentOutOfRangeException(nameof(siteCellSizeMeters), siteCellSizeMeters, "En az 320 m olmalı.");
            }

            if (!(extraLinkProbability >= 0.0 && extraLinkProbability <= 1.0))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(extraLinkProbability), extraLinkProbability, "0 ile 1 arasında olmalı.");
            }

            if (siteCacheCapacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(siteCacheCapacity), siteCacheCapacity, "En az 1 olmalı.");
            }

            // Şaft en az 60 m derindir; şaft yüksekliği en çok 3004 m'dir (PrismRoom.MaxShaftHeight).
            if (maxWorldDepthMeters < 60 || maxWorldDepthMeters > MaxSupportedDepthMeters)
            {
                throw new ArgumentOutOfRangeException(nameof(maxWorldDepthMeters), maxWorldDepthMeters, "60 ile 3000 arasında olmalı.");
            }

            if (minShaftDepthMeters < 60 || minShaftDepthMeters > maxWorldDepthMeters)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minShaftDepthMeters), minShaftDepthMeters, "60 ile maxWorldDepthMeters arasında olmalı.");
            }

            // Kök şaftın trunk kapıları en az 14 m aşağıdadır; 60 m altı anlamsız.
            if (rootShaftDepthMeters < 60 || rootShaftDepthMeters > maxWorldDepthMeters)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(rootShaftDepthMeters), rootShaftDepthMeters, "60 ile maxWorldDepthMeters arasında olmalı.");
            }

            // Şaftta iki kapı arasında en az 7 m vardır (rampa tur boşluğu); daha sık kapı istenemez.
            if (giantShaftDoorSpacingMeters < 7)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(giantShaftDoorSpacingMeters), giantShaftDoorSpacingMeters, "En az 7 m olmalı.");
            }

            if (mediumShaftDoorSpacingMeters < 7)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(mediumShaftDoorSpacingMeters), mediumShaftDoorSpacingMeters, "En az 7 m olmalı.");
            }

            // Kapı 1.8 m, iki yana 0.8 m kayar: trunk kapıları arasında en az 6 m.
            if (trunkDoorSpacingMeters < 6)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(trunkDoorSpacingMeters), trunkDoorSpacingMeters, "En az 6 m olmalı.");
            }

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
            SiteCellSizeMeters = siteCellSizeMeters;
            ExtraLinkProbability = extraLinkProbability;
            SiteCacheCapacity = siteCacheCapacity;
            MaxWorldDepthMeters = maxWorldDepthMeters;
            RootShaftDepthMeters = rootShaftDepthMeters;
            MinShaftDepthMeters = minShaftDepthMeters;
            GiantShaftDoorSpacingMeters = giantShaftDoorSpacingMeters;
            MediumShaftDoorSpacingMeters = mediumShaftDoorSpacingMeters;
            TrunkDoorSpacingMeters = trunkDoorSpacingMeters;
            InteriorBandMeters = interiorBandMeters;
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
