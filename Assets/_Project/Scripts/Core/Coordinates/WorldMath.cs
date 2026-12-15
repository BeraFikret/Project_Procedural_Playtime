using System;

namespace ProjectProceduralPlaytime.Core.Coordinates
{
    /// <summary>Dünya konumu, hücre ve chunk koordinatları arasındaki dönüşümler.</summary>
    public static class WorldMath
    {
        /// <summary>Aşağı (eksi sonsuza) yuvarlayan tamsayı bölmesi. Örn: FloorDiv(-1, 16) = -1.</summary>
        public static int FloorDiv(int a, int b)
        {
            ThrowIfNotPositive(b, nameof(b));

            // ~a = -a - 1. Negatif a için ~a >= 0 olur; '/' hep negatif olmayan sayıyla çalışır.
            return a >= 0 ? a / b : ~(~a / b);
        }

        /// <summary>FloorDiv'in kalanı; sonuç her zaman [0, b) aralığındadır. Örn: FloorMod(-1, 16) = 15.</summary>
        public static int FloorMod(int a, int b)
        {
            ThrowIfNotPositive(b, nameof(b));
            return a >= 0 ? a % b : b - 1 - (~a % b);
        }

        /// <summary>Dünya konumunu (x, z) içinde bulunduğu hücreye çevirir.</summary>
        /// <exception cref="OverflowException">Sonuç int aralığına sığmıyorsa ya da NaN ise.</exception>
        public static CellCoord WorldToCell(double x, double z, double cellSize)
        {
            // Ters yazılan koşul NaN'ı da yakalar.
            if (!(cellSize > 0.0) || double.IsInfinity(cellSize))
            {
                throw new ArgumentOutOfRangeException(nameof(cellSize), cellSize, "Hücre boyutu pozitif ve sonlu olmalı.");
            }

            return new CellCoord(
                checked((int)Math.Floor(x / cellSize)),
                checked((int)Math.Floor(z / cellSize)));
        }

        /// <summary>Hücrenin ait olduğu chunk.</summary>
        public static ChunkCoord CellToChunk(CellCoord cell, int chunkSizeInCells)
        {
            return new ChunkCoord(FloorDiv(cell.X, chunkSizeInCells), FloorDiv(cell.Y, chunkSizeInCells));
        }

        /// <summary>Hücrenin kendi chunk'ı içindeki yeri; iki değer de [0, chunkSizeInCells) aralığındadır.</summary>
        public static void CellToLocal(CellCoord cell, int chunkSizeInCells, out int localX, out int localY)
        {
            localX = FloorMod(cell.X, chunkSizeInCells);
            localY = FloorMod(cell.Y, chunkSizeInCells);
        }

        /// <summary>Chunk'ın güneybatı köşesindeki (yerel 0,0) hücre.</summary>
        public static CellCoord ChunkOriginCell(ChunkCoord chunk, int chunkSizeInCells)
        {
            ThrowIfNotPositive(chunkSizeInCells, nameof(chunkSizeInCells));
            return new CellCoord(checked(chunk.X * chunkSizeInCells), checked(chunk.Y * chunkSizeInCells));
        }

        private static void ThrowIfNotPositive(int value, string paramName)
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Değer pozitif olmalı.");
            }
        }
    }
}
