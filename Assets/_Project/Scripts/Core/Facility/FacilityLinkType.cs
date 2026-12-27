using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Sektör bağlantısının türü (veri satırı): kimlik, ad, tür (yatay, merdiven, kare şaft), uzunluk aralığı (yatayda
    /// metre, dikeyde kat), iç kesit (genişlik × yükseklik, metre), izin verilen hedef alanlar (boş = hepsi) ve ağırlık.
    /// İleride teleferik, tren, yük asansörü yeni satırla eklenir (docs/ILERIDE.md). Değişmez.
    /// </summary>
    public sealed class FacilityLinkType
    {
        private readonly string[] areas;

        public FacilityLinkType(string id, string name, FacilityLinkKind kind, int min, int max, double innerWidthMeters,
            double innerHeightMeters, IReadOnlyList<string> areas, int weight = 1)
        {
            Id = id ?? string.Empty;
            Name = string.IsNullOrEmpty(name) ? Id : name;
            Kind = kind;
            Min = min;
            Max = max;
            InnerWidthMeters = innerWidthMeters;
            InnerHeightMeters = innerHeightMeters;
            Weight = weight;
            this.areas = areas != null ? new List<string>(areas).ToArray() : new string[0];
        }

        public string Id { get; }
        public string Name { get; }
        public FacilityLinkKind Kind { get; }

        /// <summary>Yatayda metre, merdiven ve şaftta kat.</summary>
        public int Min { get; }
        public int Max { get; }

        public double InnerWidthMeters { get; }
        public double InnerHeightMeters { get; }
        public int Weight { get; }
        public IReadOnlyList<string> Areas => areas;

        public bool IsVertical => Kind == FacilityLinkKind.Stairs || Kind == FacilityLinkKind.Shaft;

        /// <summary>Taşıyıcı ayağın büyük galerisi mi (sıradan dallarda seçilmez)?</summary>
        public bool IsGallery => Kind == FacilityLinkKind.Gallery;

        /// <summary>Hedef alan bu türde izinli mi (liste boşsa hepsi)?</summary>
        public bool Allows(string areaId) => areas.Length == 0 || System.Array.IndexOf(areas, areaId) >= 0;

        public override string ToString() => $"{Name} {Min}-{Max} {(IsVertical ? "kat" : "m")}";
    }
}
