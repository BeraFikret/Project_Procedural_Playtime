using System;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Streaming
{
    /// <summary>Akışın birimi: bir hücrenin bir chunk'a düşen parçası. Her parçanın kendi mesh'leri olur.</summary>
    public readonly struct CellPart : IEquatable<CellPart>
    {
        public Chunk3Coord Chunk { get; }
        public ulong CellId { get; }

        public CellPart(Chunk3Coord chunk, ulong cellId)
        {
            Chunk = chunk;
            CellId = cellId;
        }

        public bool Equals(CellPart other) => CellId == other.CellId && Chunk.Equals(other.Chunk);

        public override bool Equals(object obj) => obj is CellPart other && Equals(other);

        // Sadece koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked((Chunk.GetHashCode() * 397) ^ (int)(CellId ^ (CellId >> 32)));

        public override string ToString() => $"{Chunk} / {CellId:X}";
    }
}
