using System;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>Önbellek anahtarı: aynı site hücresi farklı seed'lerde farklı sitedir.</summary>
    public readonly struct SiteKey : IEquatable<SiteKey>
    {
        public int Seed { get; }
        public SiteCoord Coord { get; }

        public SiteKey(int seed, SiteCoord coord)
        {
            Seed = seed;
            Coord = coord;
        }

        public bool Equals(SiteKey other) => Seed == other.Seed && Coord == other.Coord;

        public override bool Equals(object obj) => obj is SiteKey other && Equals(other);

        // Sadece koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked(Coord.GetHashCode() ^ (Seed * 19349663));
    }
}
