using System;

namespace ProjectProceduralPlaytime.Core.Coordinates
{
    /// <summary>
    /// Izgaradaki bir hücrenin koordinatı.
    /// X dünyanın X eksenidir; Y ise dünyanın <b>Z</b> eksenidir (yükseklik değil).
    /// </summary>
    public readonly struct CellCoord : IEquatable<CellCoord>
    {
        /// <summary>Dünya X eksenindeki hücre sırası.</summary>
        public int X { get; }

        /// <summary>Dünya Z eksenindeki hücre sırası.</summary>
        public int Y { get; }

        public CellCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(CellCoord other) => X == other.X && Y == other.Y;

        public override bool Equals(object obj) => obj is CellCoord other && Equals(other);

        // Sadece Dictionary gibi koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked((X * 73856093) ^ (Y * 19349663));

        public static bool operator ==(CellCoord left, CellCoord right) => left.Equals(right);

        public static bool operator !=(CellCoord left, CellCoord right) => !left.Equals(right);

        public override string ToString() => $"Cell({X}, {Y})";
    }
}
