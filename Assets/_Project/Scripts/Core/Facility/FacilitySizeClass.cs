namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Sektör boyu: ad, oda aralığı ve çekiliş ağırlığı (küçük 4-8, orta 10-18, büyük 20-40). Değişmez.</summary>
    public sealed class FacilitySizeClass
    {
        public FacilitySizeClass(string id, int minRooms, int maxRooms, int weight, bool hasHub, int links)
        {
            Id = id ?? string.Empty;
            MinRooms = minRooms;
            MaxRooms = maxRooms;
            Weight = weight;
            HasHub = hasHub;
            Links = links;
        }

        public string Id { get; }
        public int MinRooms { get; }
        public int MaxRooms { get; }
        public int Weight { get; }

        /// <summary>Ana koridorda merkez (18 × 14 × 6 m) olur mu?</summary>
        public bool HasHub { get; }

        /// <summary>Yeni sektör bağlantısı sayısı (en az 2).</summary>
        public int Links { get; }

        public override string ToString() => $"{Id} {MinRooms}-{MaxRooms}";
    }
}
