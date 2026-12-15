using System;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// ChunkData üretir. Saf fonksiyondur: sonuç yalnızca (ayarlar, seed, koordinat)'a bağlıdır,
    /// chunk'ların hangi sırayla üretildiği fark etmez.
    /// </summary>
    public static class ChunkGenerator
    {
        public static ChunkData Generate(WorldSettings settings, int worldSeed, ChunkCoord chunkCoord)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            int size = settings.ChunkSizeInCells;
            CellCoord origin = WorldMath.ChunkOriginCell(chunkCoord, size);
            var northWalls = new bool[size * size];
            var eastWalls = new bool[size * size];

            for (int localY = 0; localY < size; localY++)
            {
                for (int localX = 0; localX < size; localX++)
                {
                    var cell = new CellCoord(origin.X + localX, origin.Y + localY);
                    int index = localY * size + localX;
                    northWalls[index] = WallRules.HasWall(settings, worldSeed, cell, WallAxis.North);
                    eastWalls[index] = WallRules.HasWall(settings, worldSeed, cell, WallAxis.East);
                }
            }

            return new ChunkData(chunkCoord, size, northWalls, eastWalls);
        }
    }
}
