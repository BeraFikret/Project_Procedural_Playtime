using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Alan verisi (tesisin bir bölümü, örn. Laboratuvar): kimlik, ad, erişim, renk (yalnızca bilgi; harita ve HUD),
    /// oda sayısı aralığı, destek oranı (binde), komşu alanlar ve ağırlıkları. OnlyBelow: yalnızca var olan bir
    /// sektörün altına iniş ile kurulur (Eski Tesis); DeepPerMille: komşusu böyle bir alansa sektörün derin iniş
    /// alma olasılığı (binde). Değişmez.
    /// </summary>
    public sealed class FacilityArea
    {
        private readonly FacilityAreaLink[] neighbours;

        public FacilityArea(string id, string name, int access, int colorRgb, int minRooms, int maxRooms, int supportPerMille,
            IReadOnlyList<FacilityAreaLink> neighbours, bool onlyBelow = false, int deepPerMille = 0)
        {
            Id = id ?? string.Empty;
            Name = string.IsNullOrEmpty(name) ? Id : name;
            Access = access;
            ColorRgb = colorRgb & 0xFFFFFF;
            MinRooms = minRooms;
            MaxRooms = maxRooms;
            SupportPerMille = supportPerMille;
            OnlyBelow = onlyBelow;
            DeepPerMille = deepPerMille;
            this.neighbours = neighbours != null ? new List<FacilityAreaLink>(neighbours).ToArray() : new FacilityAreaLink[0];
        }

        public string Id { get; }
        public string Name { get; }
        public int Access { get; }

        /// <summary>0xRRGGBB.</summary>
        public int ColorRgb { get; }

        public int MinRooms { get; }
        public int MaxRooms { get; }
        public int SupportPerMille { get; }
        public bool OnlyBelow { get; }
        public int DeepPerMille { get; }
        public IReadOnlyList<FacilityAreaLink> Neighbours => neighbours;

        public override string ToString() => $"{Name} (erişim {Access})";
    }
}
