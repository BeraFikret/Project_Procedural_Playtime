using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Alan verisi (tesisin bir bölümü, örn. Lojistik): kimlik, ad, erişim, renk (yalnızca bilgi; harita ve HUD), oda
    /// sayısı aralığı, destek oranı (binde), yönlü komşuluk satırları (yan/aşağı/yukarı ve ağırlık), yasak komşular
    /// (çevrede varsa bu alan gelemez), aynı alana yan bağlantının yine de dikey olma olasılığı (binde) ve alt
    /// bölümler. Değişmez.
    /// </summary>
    public sealed class FacilityArea
    {
        private readonly FacilityAreaLink[] neighbours;
        private readonly string[] forbidden;
        private readonly FacilitySubSection[] subSections;

        public FacilityArea(string id, string name, int access, int colorRgb, int minRooms, int maxRooms, int supportPerMille,
            IReadOnlyList<FacilityAreaLink> neighbours, IReadOnlyList<string> forbidden = null, int verticalPerMille = 0,
            IReadOnlyList<FacilitySubSection> subSections = null)
        {
            Id = id ?? string.Empty;
            Name = string.IsNullOrEmpty(name) ? Id : name;
            Access = access;
            ColorRgb = colorRgb & 0xFFFFFF;
            MinRooms = minRooms;
            MaxRooms = maxRooms;
            SupportPerMille = supportPerMille;
            VerticalPerMille = verticalPerMille;
            this.neighbours = neighbours != null ? new List<FacilityAreaLink>(neighbours).ToArray() : new FacilityAreaLink[0];
            this.forbidden = forbidden != null ? new List<string>(forbidden).ToArray() : new string[0];
            this.subSections = subSections != null ? new List<FacilitySubSection>(subSections).ToArray() : new FacilitySubSection[0];
        }

        public string Id { get; }
        public string Name { get; }
        public int Access { get; }

        /// <summary>0xRRGGBB.</summary>
        public int ColorRgb { get; }

        public int MinRooms { get; }
        public int MaxRooms { get; }
        public int SupportPerMille { get; }

        /// <summary>Aynı alana yan bağlantının yine de merdiven ya da şaft olma olasılığı (binde).</summary>
        public int VerticalPerMille { get; }

        /// <summary>Buradan gidilebilen alanlar (yönlü komşuluk tablosu).</summary>
        public IReadOnlyList<FacilityAreaLink> Neighbours => neighbours;

        /// <summary>Bu alanın yakınında olamayacağı alanlar.</summary>
        public IReadOnlyList<string> Forbidden => forbidden;

        public IReadOnlyList<FacilitySubSection> SubSections => subSections;

        public bool Forbids(string areaId) => System.Array.IndexOf(forbidden, areaId) >= 0;

        public FacilitySubSection SubSection(string id)
        {
            foreach (FacilitySubSection s in subSections)
            {
                if (s.Id == id) return s;
            }

            return null;
        }

        public override string ToString() => $"{Name} (erişim {Access})";
    }
}
