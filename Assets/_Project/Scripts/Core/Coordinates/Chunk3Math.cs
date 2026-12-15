using System;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Coordinates
{
    /// <summary>Dünya konumu ile 3 boyutlu chunk arasındaki dönüşümler.</summary>
    public static class Chunk3Math
    {
        /// <summary>Noktanın içinde bulunduğu chunk. Sınır düzlemi pozitif taraftaki chunk'a aittir.</summary>
        /// <exception cref="OverflowException">Sonuç int aralığına sığmıyorsa ya da NaN ise.</exception>
        public static Chunk3Coord FromWorld(WorldSettings settings, double x, double y, double z)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            return new Chunk3Coord(
                FloorDiv(x, settings.ChunkWorldSizeMeters),
                FloorDiv(y, settings.ChunkHeightMeters),
                FloorDiv(z, settings.ChunkWorldSizeMeters));
        }

        /// <summary>Chunk'ın yarı açık [min, max) kutusu.</summary>
        public static Aabb BoundsOf(WorldSettings settings, Chunk3Coord coord)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            double side = settings.ChunkWorldSizeMeters;
            double height = settings.ChunkHeightMeters;

            // Üst sınır komşunun alt sınırıyla aynı ifadeden gelir; iki chunk birebir aynı düzlemi görür.
            return new Aabb(
                new Vec3(coord.X * side, coord.Y * height, coord.Z * side),
                new Vec3((coord.X + 1.0) * side, (coord.Y + 1.0) * height, (coord.Z + 1.0) * side));
        }

        private static int FloorDiv(double value, double size) => checked((int)Math.Floor(value / size));
    }
}
