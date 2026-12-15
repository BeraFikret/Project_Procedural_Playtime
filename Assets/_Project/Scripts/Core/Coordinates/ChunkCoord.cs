using System;

namespace ProjectProceduralPlaytime.Core.Coordinates
{
    /// <summary>
    /// Bir chunk'ın (hücre bloğunun) koordinatı.
    /// X dünyanın X eksenidir; Y ise dünyanın <b>Z</b> eksenidir (yükseklik değil).
    /// </summary>
    public readonly struct ChunkCoord : IEquatable<ChunkCoord>
    {
        /// <summary>Dünya X eksenindeki chunk sırası.</summary>
        public int X { get; }

        /// <summary>Dünya Z eksenindeki chunk sırası.</summary>
        public int Y { get; }

        public ChunkCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(ChunkCoord other) => X == other.X && Y == other.Y;

        public override bool Equals(object obj) => obj is ChunkCoord other && Equals(other);

        // Sadece Dictionary gibi koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked((X * 73856093) ^ (Y * 19349663));

        public static bool operator ==(ChunkCoord left, ChunkCoord right) => left.Equals(right);

        public static bool operator !=(ChunkCoord left, ChunkCoord right) => !left.Equals(right);

        public override string ToString() => $"Chunk({X}, {Y})";
    }
}
