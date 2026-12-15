using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// Bir katın ChunkData'sını üretir; hacim ve rampa kuralları duvarlara işlenmiştir.
    /// Sonuç yalnızca (ayarlar, seed, kat, koordinat)'a bağlıdır.
    /// </summary>
    public static class LevelChunkGenerator
    {
        public static ChunkData Generate(WorldSettings settings, int worldSeed, LevelChunkCoord coord)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            int size = settings.ChunkSizeInCells;
            ChunkCoord chunk = coord.Chunk;
            CellCoord origin = WorldMath.ChunkOriginCell(chunk, size);
            var northWalls = new bool[size * size];
            var eastWalls = new bool[size * size];

            // Sınır kenarının öbür yanındaki chunk'ın iniş alanı da kenarı açabilir.
            ChunkConnectors own = ConnectorRules.GetConnectors(settings, worldSeed, coord);
            ChunkConnectors north = ConnectorRules.GetConnectors(
                settings, worldSeed, new LevelChunkCoord(coord.Level, chunk.X, chunk.Y + 1));
            ChunkConnectors east = ConnectorRules.GetConnectors(
                settings, worldSeed, new LevelChunkCoord(coord.Level, chunk.X + 1, chunk.Y));

            var volumes = new List<VolumeSpec>();
            VolumeRules.CollectVolumes(settings, worldSeed, coord, volumes);

            for (int localY = 0; localY < size; localY++)
            {
                for (int localX = 0; localX < size; localX++)
                {
                    var cell = new CellCoord(origin.X + localX, origin.Y + localY);
                    int index = localY * size + localX;
                    VolumeSpec? volume = FindVolume(volumes, cell);
                    northWalls[index] = WallRules.HasWall(
                        settings, worldSeed, coord.Level, cell, WallAxis.North, own, localY == size - 1 ? north : own,
                        volume, FindVolume(volumes, WallRules.NeighborAcross(cell, WallAxis.North)));
                    eastWalls[index] = WallRules.HasWall(
                        settings, worldSeed, coord.Level, cell, WallAxis.East, own, localX == size - 1 ? east : own,
                        volume, FindVolume(volumes, WallRules.NeighborAcross(cell, WallAxis.East)));
                }
            }

            return new ChunkData(chunk, size, northWalls, eastWalls);
        }

        // Komşu chunk'taki hücreye bakmaya gerek yok: hacimler chunk'ın kenar hücrelerine taşmaz.
        private static VolumeSpec? FindVolume(List<VolumeSpec> volumes, CellCoord cell)
        {
            for (int i = 0; i < volumes.Count; i++)
            {
                if (volumes[i].ContainsCell(cell)) return volumes[i];
            }

            return null;
        }
    }
}
