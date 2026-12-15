using System;

namespace ProjectProceduralPlaytime.Core.Coordinates
{
    /// <summary>Belirli bir kattaki chunk. Level 0 ilk yeraltı katıdır, aşağı doğru artar.</summary>
    public readonly struct LevelChunkCoord : IEquatable<LevelChunkCoord>
    {
        public int Level { get; }
        public ChunkCoord Chunk { get; }

        public LevelChunkCoord(int level, ChunkCoord chunk)
        {
            LevelMath.ThrowIfNegative(level);
            Level = level;
            Chunk = chunk;
        }

        public LevelChunkCoord(int level, int chunkX, int chunkY) : this(level, new ChunkCoord(chunkX, chunkY))
        {
        }

        public bool Equals(LevelChunkCoord other) => Level == other.Level && Chunk == other.Chunk;

        public override bool Equals(object obj) => obj is LevelChunkCoord other && Equals(other);

        // Sadece Dictionary gibi koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked(Chunk.GetHashCode() ^ (Level * 83492791));

        public static bool operator ==(LevelChunkCoord left, LevelChunkCoord right) => left.Equals(right);

        public static bool operator !=(LevelChunkCoord left, LevelChunkCoord right) => !left.Equals(right);

        public override string ToString() => $"Level {Level} {Chunk}";
    }
}
