using System;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>Site ızgarasındaki hücre. (0, 0) kök sitedir (spawn'daki şaft); Z dünyanın Z eksenidir.</summary>
    public readonly struct SiteCoord : IEquatable<SiteCoord>
    {
        public static SiteCoord Root => default;

        public int X { get; }
        public int Z { get; }

        public SiteCoord(int x, int z)
        {
            X = x;
            Z = z;
        }

        /// <summary>Derinlik katmanı: köke Manhattan uzaklığı.</summary>
        public int Tier => Math.Abs(X) + Math.Abs(Z);

        public bool IsRoot => X == 0 && Z == 0;

        /// <summary>Komşu site.</summary>
        public SiteCoord Step(SiteDirection direction)
        {
            switch (direction)
            {
                case SiteDirection.East: return new SiteCoord(X + 1, Z);
                case SiteDirection.North: return new SiteCoord(X, Z + 1);
                case SiteDirection.West: return new SiteCoord(X - 1, Z);
                default: return new SiteCoord(X, Z - 1);
            }
        }

        public bool Equals(SiteCoord other) => X == other.X && Z == other.Z;

        public override bool Equals(object obj) => obj is SiteCoord other && Equals(other);

        // Sadece koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked((X * 73856093) ^ (Z * 83492791));

        public static bool operator ==(SiteCoord left, SiteCoord right) => left.Equals(right);

        public static bool operator !=(SiteCoord left, SiteCoord right) => !left.Equals(right);

        public override string ToString() => $"Site({X}, {Z})";
    }
}
