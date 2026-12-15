using System;

namespace ProjectProceduralPlaytime.Core.Coordinates
{
    /// <summary>3 boyutlu chunk koordinatı. Y yüksekliktir; negatif değerler yeraltıdır.</summary>
    public readonly struct Chunk3Coord : IEquatable<Chunk3Coord>
    {
        public int X { get; }
        public int Y { get; }
        public int Z { get; }

        public Chunk3Coord(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public bool Equals(Chunk3Coord other) => X == other.X && Y == other.Y && Z == other.Z;

        public override bool Equals(object obj) => obj is Chunk3Coord other && Equals(other);

        // Sadece koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked((X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791));

        public static bool operator ==(Chunk3Coord left, Chunk3Coord right) => left.Equals(right);

        public static bool operator !=(Chunk3Coord left, Chunk3Coord right) => !left.Equals(right);

        public override string ToString() => $"Chunk3({X}, {Y}, {Z})";
    }
}
