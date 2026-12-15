using System;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Duvarların kuşbakışı 10 cm'lik karelere boyanmış hali. Duvar yüzleri 10 cm'nin katlarında
    /// durduğu için sonuç tamdır; geometriyi üretim kodundan bağımsız denetlemeye yarar.
    /// </summary>
    internal sealed class WallRaster
    {
        private const double Step = 0.1;

        private readonly double minX;
        private readonly double minZ;
        private readonly int count;
        private readonly bool[] filled;

        public WallRaster(double minX, double minZ, double sideLength)
        {
            this.minX = minX;
            this.minZ = minZ;
            count = (int)Math.Round(sideLength / Step);
            filled = new bool[count * count];
        }

        public void Fill(WallPlacement wall) => Fill(wall.CenterX, wall.CenterZ, wall.SizeX, wall.SizeZ);

        public void Fill(double centerX, double centerZ, double sizeX, double sizeZ)
        {
            int fromX = ToIndex(centerX - sizeX * 0.5 - minX);
            int toX = ToIndex(centerX + sizeX * 0.5 - minX);
            int fromZ = ToIndex(centerZ - sizeZ * 0.5 - minZ);
            int toZ = ToIndex(centerZ + sizeZ * 0.5 - minZ);
            for (int z = fromZ; z < toZ; z++)
            {
                for (int x = fromX; x < toX; x++) filled[z * count + x] = true;
            }
        }

        /// <summary>Nokta pencerenin içindeyse true döner ve dolu olup olmadığını verir.</summary>
        public bool TryGet(double x, double z, out bool isFilled)
        {
            int indexX = (int)Math.Floor((x - minX) / Step);
            int indexZ = (int)Math.Floor((z - minZ) / Step);
            bool inside = indexX >= 0 && indexX < count && indexZ >= 0 && indexZ < count;
            isFilled = inside && filled[indexZ * count + indexX];
            return inside;
        }

        /// <summary>Dolu ile boş kareler arasındaki sınırın toplam uzunluğu (pencere kenarı sayılmaz).</summary>
        public double OutlineLength()
        {
            int edges = 0;
            for (int z = 0; z < count; z++)
            {
                for (int x = 0; x < count; x++)
                {
                    bool value = filled[z * count + x];
                    if (x + 1 < count && filled[z * count + x + 1] != value) edges++;
                    if (z + 1 < count && filled[(z + 1) * count + x] != value) edges++;
                }
            }

            return edges * Step;
        }

        public bool SameAs(WallRaster other) => filled.AsSpan().SequenceEqual(other.filled);

        private int ToIndex(double distance) => Math.Min(count, Math.Max(0, (int)Math.Round(distance / Step)));
    }
}
