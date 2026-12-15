using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// "Burada hacim var mı?" sorusunun tek cevap yeri. Saf fonksiyondur: komşu chunk'a ya da yükleme
    /// sırasına bakmaz; üst kat chunk'ı, aşağıdan uzanan hacmi kendisi hesaplar.
    /// <para>
    /// Tek eleme kuralı: kapladığı kat aralığı kesişen iki öneri, aralarında en az 1 hücre boşluk yoksa
    /// çakışır; önceliği düşük olan elenir. Öncelik: çok katlı olan, sonra üstteki zemin, sonra slot.
    /// Rakip kendisi elenmiş olsa bile sayılır; böylece karar zincirleme sorgu gerektirmez.
    /// </para>
    /// </summary>
    public static class VolumeRules
    {
        /// <summary>
        /// Hacmin en üst katındaki açıklık bundan alçaksa o katın sınır kenarları dolu duvar olur
        /// (aralıktan sürünülecek yarıklar oluşmasın).
        /// </summary>
        public const double MinOpeningMeters = VolumePlacement.MinClearHeightMeters;

        /// <summary>Listeyi temizler ve bu katta, bu chunk'ta yer kaplayan bütün hacimlerle doldurur.</summary>
        public static void CollectVolumes(
            WorldSettings settings, int worldSeed, LevelChunkCoord coord, List<VolumeSpec> results)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (results == null) throw new ArgumentNullException(nameof(results));

            results.Clear();
            for (int offset = 0; offset < settings.MaxVolumeLevelSpan; offset++)
            {
                var floorCoord = new LevelChunkCoord(coord.Level + offset, coord.Chunk);
                for (int slot = 0; slot < settings.MaxVolumesPerChunk; slot++)
                {
                    if (TryGetVolume(settings, worldSeed, floorCoord, slot, out VolumeSpec volume) &&
                        volume.OccupiesLevel(coord.Level))
                    {
                        results.Add(volume);
                    }
                }
            }
        }

        /// <summary>Zemini bu kat-chunk'ta olan, elenmemiş hacim.</summary>
        public static bool TryGetVolume(
            WorldSettings settings, int worldSeed, LevelChunkCoord coord, int slot, out VolumeSpec volume)
        {
            return TryGetCandidate(settings, worldSeed, coord, slot, out volume)
                && Survives(settings, worldSeed, coord, slot, volume);
        }

        /// <summary>Verilen katta bu hücreyi kaplayan hacim (varsa).</summary>
        public static bool TryGetVolumeAt(
            WorldSettings settings, int worldSeed, int level, CellCoord cell, out VolumeSpec volume)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            LevelMath.ThrowIfNegative(level);

            volume = default;
            if (!settings.EnableVolumes || IsInEdgeMargin(settings, cell)) return false;

            ChunkCoord chunk = WorldMath.CellToChunk(cell, settings.ChunkSizeInCells);
            for (int offset = 0; offset < settings.MaxVolumeLevelSpan; offset++)
            {
                var floorCoord = new LevelChunkCoord(level + offset, chunk);
                for (int slot = 0; slot < settings.MaxVolumesPerChunk; slot++)
                {
                    if (TryGetCandidate(settings, worldSeed, floorCoord, slot, out volume) &&
                        volume.OccupiesLevel(level) && volume.ContainsCell(cell) &&
                        Survives(settings, worldSeed, floorCoord, slot, volume))
                    {
                        return true;
                    }
                }
            }

            volume = default;
            return false;
        }

        /// <summary>
        /// Verilen katta yer kaplayan, en az minLevelSpan katlı, en yakın hacim. from hücresini içeren
        /// hacim sayılmaz. Chunk halkaları dışa doğru taranır.
        /// </summary>
        public static bool TryFindNearest(
            WorldSettings settings, int worldSeed, int level, CellCoord from, int minLevelSpan, int maxChunkRadius,
            out VolumeSpec nearest)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            nearest = default;
            bool found = false;
            int bestDistance = int.MaxValue;
            ChunkCoord center = WorldMath.CellToChunk(from, settings.ChunkSizeInCells);

            for (int radius = 0; radius <= maxChunkRadius; radius++)
            {
                // Bu halkadaki en yakın hücre bile daha uzaksa aramaya gerek yok.
                if (found && (radius - 1) * settings.ChunkSizeInCells > bestDistance) break;

                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;

                        for (int offset = 0; offset < settings.MaxVolumeLevelSpan; offset++)
                        {
                            var coord = new LevelChunkCoord(level + offset, center.X + dx, center.Y + dy);
                            for (int slot = 0; slot < settings.MaxVolumesPerChunk; slot++)
                            {
                                if (!TryGetVolume(settings, worldSeed, coord, slot, out VolumeSpec volume) ||
                                    volume.LevelSpan < minLevelSpan || !volume.OccupiesLevel(level))
                                {
                                    continue;
                                }

                                int distance = volume.DistanceToCell(from);
                                if (distance == 0 || distance >= bestDistance) continue;

                                bestDistance = distance;
                                nearest = volume;
                                found = true;
                            }
                        }
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// Kenarın iki yanındaki hacimlere göre duvar kararı. Hacmin içi her katta açıktır. Sınır kenarı
        /// rastgele duvar kuralına kalır (false döner); tek istisna, alçak açıklıklı en üst kattır.
        /// </summary>
        internal static bool TryGetForcedEdge(
            WorldSettings settings, int level, VolumeSpec? a, VolumeSpec? b, out bool wall)
        {
            wall = false;
            if (!a.HasValue && !b.HasValue) return false;
            if (a.HasValue && b.HasValue && a.Value == b.Value) return true;

            wall = IsClosedBorder(settings, level, a) || IsClosedBorder(settings, level, b);
            return wall;
        }

        /// <summary>En üst katındaki açıklık geçilemeyecek kadar alçak mı? O katın sınırı o zaman dolu duvardır.</summary>
        internal static bool HasClosedTop(WorldSettings settings, VolumeSpec volume) =>
            volume.TopOpeningMeters(settings) < MinOpeningMeters;

        private static bool IsClosedBorder(WorldSettings settings, int level, VolumeSpec? volume) =>
            volume.HasValue && volume.Value.TopLevel == level && HasClosedTop(settings, volume.Value);

        // Chunk'ın kenar hücrelerine hacim konmaz; sınır kenarlarını sorgulamak bu yüzden ucuzdur.
        private static bool IsInEdgeMargin(WorldSettings settings, CellCoord cell)
        {
            int size = settings.ChunkSizeInCells;
            int x = WorldMath.FloorMod(cell.X, size);
            int y = WorldMath.FloorMod(cell.Y, size);
            return Math.Min(x, y) < VolumePlacement.EdgeMarginCells
                || Math.Max(x, y) >= size - VolumePlacement.EdgeMarginCells;
        }

        private static bool TryGetCandidate(
            WorldSettings settings, int worldSeed, LevelChunkCoord coord, int slot, out VolumeSpec candidate)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            candidate = default;
            return settings.EnableVolumes
                && VolumePlacement.TryGetCandidate(settings, worldSeed, coord, slot, out candidate)
                && !TouchesSpawnBlock(settings, candidate);
        }

        private static bool Survives(
            WorldSettings settings, int worldSeed, LevelChunkCoord coord, int slot, VolumeSpec volume)
        {
            // Kat aralığı bizimkiyle kesişebilecek bütün zemin katları.
            int lastFloor = volume.FloorLevel + settings.MaxVolumeLevelSpan - 1;
            for (int floor = volume.TopLevel; floor <= lastFloor; floor++)
            {
                var otherCoord = new LevelChunkCoord(floor, coord.Chunk);
                for (int otherSlot = 0; otherSlot < settings.MaxVolumesPerChunk; otherSlot++)
                {
                    if (floor == coord.Level && otherSlot == slot) continue;
                    if (!TryGetCandidate(settings, worldSeed, otherCoord, otherSlot, out VolumeSpec other)) continue;
                    if (Conflicts(volume, other) && HasPriority(other, otherSlot, volume, slot)) return false;
                }
            }

            return true;
        }

        private static bool Conflicts(VolumeSpec a, VolumeSpec b)
        {
            if (a.TopLevel > b.FloorLevel || b.TopLevel > a.FloorLevel) return false;

            // Aralarında en az bir hücrelik boşluk (çapraz dahil) kalmalı.
            return a.MinCell.X <= b.MinCell.X + b.SizeX && b.MinCell.X <= a.MinCell.X + a.SizeX
                && a.MinCell.Y <= b.MinCell.Y + b.SizeY && b.MinCell.Y <= a.MinCell.Y + a.SizeY;
        }

        private static bool HasPriority(VolumeSpec a, int slotA, VolumeSpec b, int slotB)
        {
            if (a.LevelSpan != b.LevelSpan) return a.LevelSpan > b.LevelSpan;
            if (a.FloorLevel != b.FloorLevel) return a.FloorLevel < b.FloorLevel;
            return slotA < slotB;
        }

        // Spawn bloğu yalnızca kat 0'dadır; aşağıdan uzanan hacim de ona değemez.
        private static bool TouchesSpawnBlock(WorldSettings settings, VolumeSpec volume)
        {
            if (volume.TopLevel > 0) return false;

            int reach = settings.SpawnClearRadiusCells + 1;
            return volume.MinCell.X <= reach && volume.MinCell.X + volume.SizeX - 1 >= -reach
                && volume.MinCell.Y <= reach && volume.MinCell.Y + volume.SizeY - 1 >= -reach;
        }
    }
}
