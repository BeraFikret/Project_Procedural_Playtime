using System;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>Chunk'ın tamamını kaplayan zemin ve tavan kutuları.</summary>
    public static class ChunkSurfaces
    {
        /// <summary>Üst yüzü y=0'da olan zemin.</summary>
        public static SurfaceBox Floor(WorldSettings settings, ChunkCoord chunk)
        {
            ThrowIfNull(settings);
            double thickness = settings.FloorThicknessMeters;
            return CreateBox(settings, chunk, -thickness * 0.5, thickness);
        }

        /// <summary>Alt yüzü duvarların tepesinde olan tavan.</summary>
        public static SurfaceBox Ceiling(WorldSettings settings, ChunkCoord chunk)
        {
            ThrowIfNull(settings);
            double thickness = settings.CeilingThicknessMeters;
            return CreateBox(settings, chunk, settings.WallHeightMeters + thickness * 0.5, thickness);
        }

        private static SurfaceBox CreateBox(WorldSettings settings, ChunkCoord chunk, double centerY, double thickness)
        {
            double size = settings.ChunkWorldSizeMeters;
            return new SurfaceBox(
                (chunk.X + 0.5) * size, centerY, (chunk.Y + 0.5) * size,
                size, thickness, size);
        }

        private static void ThrowIfNull(WorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }
        }
    }
}
