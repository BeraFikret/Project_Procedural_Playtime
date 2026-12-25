using System;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Tamsayı kutu (1/16 m), yarı açık [Min, Max). Değen kutular çakışmaz.</summary>
    public readonly struct GridBox
    {
        public int MinX { get; }
        public int MinY { get; }
        public int MinZ { get; }
        public int MaxX { get; }
        public int MaxY { get; }
        public int MaxZ { get; }

        public GridBox(int minX, int minY, int minZ, int maxX, int maxY, int maxZ)
        {
            if (maxX <= minX || maxY <= minY || maxZ <= minZ) throw new ArgumentException("Kutunun her boyu pozitif olmalı.");

            MinX = minX;
            MinY = minY;
            MinZ = minZ;
            MaxX = maxX;
            MaxY = maxY;
            MaxZ = maxZ;
        }

        public bool Overlaps(in GridBox other) =>
            MinX < other.MaxX && other.MinX < MaxX && MinY < other.MaxY && other.MinY < MaxY && MinZ < other.MaxZ &&
            other.MinZ < MaxZ;

        /// <summary>Nokta kutunun içinde ya da yüzünde mi?</summary>
        public bool Touches(int x, int y, int z) => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY && z >= MinZ && z <= MaxZ;

        /// <summary>Y ekseni çevresinde çeyrek tur (saat yönünün tersine: +X, +Z'ye döner), sonra kaydırma.</summary>
        public GridBox Placed(int quarterTurns, int dx, int dy, int dz)
        {
            int x0 = MinX, x1 = MaxX, z0 = MinZ, z1 = MaxZ;
            for (int i = 0; i < (quarterTurns % 4 + 4) % 4; i++)
            {
                int nx0 = -z1, nx1 = -z0;
                z0 = x0;
                z1 = x1;
                x0 = nx0;
                x1 = nx1;
            }

            return new GridBox(x0 + dx, MinY + dy, z0 + dz, x1 + dx, MaxY + dy, z1 + dz);
        }

        public override string ToString() => $"[{MinX}, {MaxX}) x [{MinY}, {MaxY}) x [{MinZ}, {MaxZ})";
    }
}
