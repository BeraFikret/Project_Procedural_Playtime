using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Taşıyıcı ayağın kuralı (veri satırı; DESIGN.md bölüm 19). Bu alanlardan birinin sektör bağlantı kapısı açılınca,
    /// çevrede (yatay ±LoadHorizontal, dikey ±LoadVertical metre) en az MinRooms oda (açılmış + sektör listesinde
    /// ayrılmış) varsa ve SpacingMeters içinde başka ayak yoksa önce ayak denenir. Sığmazsa sırayla: boylar (büyükten
    /// küçüğe), daha kısa derinlik (BelowSteps), daha kısa yaklaşma galerisi (ApproachMeters). Ayağın üstünde
    /// AboveMin-AboveMax, altında BelowSteps kadar kapı aralığı vardır. PullMeters içinde açılan bağlantı kapısı geri
    /// bağlanırken önce ayağın açılmamış kapılarını dener. Galerinin alanı, ayağın üstündeki en yakın sektörün alanıdır;
    /// o AreaGapMeters'tan yukarıdaysa komşuluk tablosunun aşağı satırlarından seçilir. Galerinin uzak ucunda
    /// FarDoorsMin-FarDoorsMax yan bağlantı kapısı olur. Areas boşsa ayak hiç gelmez. Değişmez.
    /// </summary>
    public sealed class FacilitySupportRule
    {
        private readonly string[] areas;
        private readonly FacilitySupportSize[] sizes;
        private readonly int[] belowSteps;
        private readonly int[] approachMeters;

        public FacilitySupportRule(string id, IReadOnlyList<string> areas, int minRooms, int loadHorizontalMeters, int loadVerticalMeters,
            int spacingMeters, IReadOnlyList<FacilitySupportSize> sizes, int aboveMin, int aboveMax, IReadOnlyList<int> belowSteps,
            IReadOnlyList<int> approachMeters, int pullMeters, int areaGapMeters, int farDoorsMin, int farDoorsMax, string description = null,
            FacilitySupportOpening open = null)
        {
            Id = id ?? string.Empty;
            this.areas = Copy(areas);
            MinRooms = minRooms;
            LoadHorizontalMeters = loadHorizontalMeters;
            LoadVerticalMeters = loadVerticalMeters;
            SpacingMeters = spacingMeters;
            this.sizes = Copy(sizes);
            AboveMin = aboveMin;
            AboveMax = aboveMax;
            this.belowSteps = Copy(belowSteps);
            this.approachMeters = Copy(approachMeters);
            PullMeters = pullMeters;
            AreaGapMeters = areaGapMeters;
            FarDoorsMin = farDoorsMin;
            FarDoorsMax = farDoorsMax;
            Description = description ?? string.Empty;
            Open = open ?? FacilitySupportOpening.Default;
        }

        public string Id { get; }

        /// <summary>Ayağın açılabileceği bağlantı kapısının alanları (boşsa ayak yok).</summary>
        public IReadOnlyList<string> Areas => areas;

        public int MinRooms { get; }
        public int LoadHorizontalMeters { get; }
        public int LoadVerticalMeters { get; }
        public int SpacingMeters { get; }

        /// <summary>Denenecek boylar, sırayla (önce büyük).</summary>
        public IReadOnlyList<FacilitySupportSize> Sizes => sizes;

        public int AboveMin { get; }
        public int AboveMax { get; }

        /// <summary>Girişin altındaki kapı aralığı sayıları, sırayla (önce derin).</summary>
        public IReadOnlyList<int> BelowSteps => belowSteps;

        /// <summary>Bağlantı kapısından ayağa giden galerinin boyları (metre), sırayla.</summary>
        public IReadOnlyList<int> ApproachMeters => approachMeters;

        public int PullMeters { get; }
        public int AreaGapMeters { get; }
        public int FarDoorsMin { get; }
        public int FarDoorsMax { get; }
        public string Description { get; }

        /// <summary>Ucu açık şaft, sonsuz düşüş ve asılı küpler (Closed ise eski kapaklı ayak).</summary>
        public FacilitySupportOpening Open { get; }

        public bool Enabled => areas.Length > 0 && sizes.Length > 0 && belowSteps.Length > 0 && approachMeters.Length > 0;

        public bool AppliesTo(string areaId) => System.Array.IndexOf(areas, areaId) >= 0;

        /// <summary>Başlangıç verisi (docs/LORE.md, "Taşıyıcı ayak"; docs/hedef/referans_uretici_v2.py ayak()).</summary>
        public static FacilitySupportRule Default { get; } = new FacilitySupportRule(
            "tasiyici_ayak",
            new[] { FacilityCatalog.Personel, FacilityCatalog.Lojistik, FacilityCatalog.UstDuzey, FacilityCatalog.Gizli },
            80, 300, 150, 700,
            new[] { new FacilitySupportSize(192, 48, 32), new FacilitySupportSize(128, 32, 24) },
            1, 4, new[] { 18, 14, 10, 7 }, new[] { 150, 110, 80, 50 }, 200, 40, 2, 4,
            "Yük taşıyan büyük şaft: çevrede yeterince bölüm olunca büyük galerilerin buluştuğu kavşak.");

        private static T[] Copy<T>(IReadOnlyList<T> source)
        {
            if (source == null) return new T[0];

            var copy = new T[source.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
            return copy;
        }

        public override string ToString() => Id;
    }
}
