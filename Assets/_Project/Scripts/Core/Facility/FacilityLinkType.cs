using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Sektör bağlantısının türü (veri satırı): kimlik, ad, uzunluk aralığı (metre, sektör kutusunun dışında), iç kesit
    /// (genişlik × yükseklik, metre), izin verilen alanlar (boş = hepsi; iki uç da izinli olmalı) ve ağırlık.
    /// İleride teleferik, tren, yük asansörü yeni satırla eklenir (docs/ILERIDE.md). Değişmez.
    /// </summary>
    public sealed class FacilityLinkType
    {
        private readonly string[] areas;

        public FacilityLinkType(string id, string name, int minLengthMeters, int maxLengthMeters, double innerWidthMeters,
            double innerHeightMeters, IReadOnlyList<string> areas, int weight = 1)
        {
            Id = id ?? string.Empty;
            Name = string.IsNullOrEmpty(name) ? Id : name;
            MinLengthMeters = minLengthMeters;
            MaxLengthMeters = maxLengthMeters;
            InnerWidthMeters = innerWidthMeters;
            InnerHeightMeters = innerHeightMeters;
            Weight = weight;
            this.areas = areas != null ? new List<string>(areas).ToArray() : new string[0];
        }

        public string Id { get; }
        public string Name { get; }
        public int MinLengthMeters { get; }
        public int MaxLengthMeters { get; }
        public double InnerWidthMeters { get; }
        public double InnerHeightMeters { get; }
        public int Weight { get; }
        public IReadOnlyList<string> Areas => areas;

        /// <summary>Alan bu türde izinli mi (liste boşsa hepsi)?</summary>
        public bool Allows(string areaId) => areas.Length == 0 || System.Array.IndexOf(areas, areaId) >= 0;

        public override string ToString() => $"{Name} {MinLengthMeters}-{MaxLengthMeters} m";
    }
}
