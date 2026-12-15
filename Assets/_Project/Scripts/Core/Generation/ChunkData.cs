using System;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// Bir chunk'ın duvar bilgisi. Saf veridir, GameObject içermez ve oluşturulduktan sonra değişmez.
    /// ChunkGenerator tarafından üretilir.
    /// </summary>
    public sealed class ChunkData
    {
        // Satır satır dizilir: index = localY * SizeInCells + localX.
        private readonly bool[] northWalls;
        private readonly bool[] eastWalls;

        public ChunkCoord Coord { get; }

        /// <summary>Chunk'ın bir kenarındaki hücre sayısı.</summary>
        public int SizeInCells { get; }

        /// <summary>Bu chunk'ın sahip olduğu toplam duvar sayısı (kuzey + doğu).</summary>
        public int WallCount { get; }

        // Diziler kopyalanmaz; bu yüzden ctor yalnızca Core içinden çağrılabilir.
        internal ChunkData(ChunkCoord coord, int sizeInCells, bool[] northWalls, bool[] eastWalls)
        {
            Coord = coord;
            SizeInCells = sizeInCells;
            this.northWalls = northWalls;
            this.eastWalls = eastWalls;

            int count = 0;
            for (int i = 0; i < northWalls.Length; i++)
            {
                if (northWalls[i]) count++;
                if (eastWalls[i]) count++;
            }

            WallCount = count;
        }

        /// <summary>Yerel hücrenin kuzey kenarında duvar var mı?</summary>
        public bool HasNorthWall(int localX, int localY) => northWalls[ToIndex(localX, localY)];

        /// <summary>Yerel hücrenin doğu kenarında duvar var mı?</summary>
        public bool HasEastWall(int localX, int localY) => eastWalls[ToIndex(localX, localY)];

        /// <summary>Koordinat, boyut ve bütün duvarlar birebir aynı mı?</summary>
        public bool ContentEquals(ChunkData other)
        {
            if (ReferenceEquals(this, other)) return true;
            if (other == null || Coord != other.Coord || SizeInCells != other.SizeInCells) return false;

            for (int i = 0; i < northWalls.Length; i++)
            {
                if (northWalls[i] != other.northWalls[i] || eastWalls[i] != other.eastWalls[i]) return false;
            }

            return true;
        }

        private int ToIndex(int localX, int localY)
        {
            if (localX < 0 || localX >= SizeInCells)
            {
                throw new ArgumentOutOfRangeException(nameof(localX), localX, "Chunk sınırları dışında.");
            }

            if (localY < 0 || localY >= SizeInCells)
            {
                throw new ArgumentOutOfRangeException(nameof(localY), localY, "Chunk sınırları dışında.");
            }

            return localY * SizeInCells + localX;
        }
    }
}
