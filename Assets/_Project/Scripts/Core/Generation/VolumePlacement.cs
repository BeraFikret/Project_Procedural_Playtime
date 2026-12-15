using System;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// YER TUTUCU yerleştirme: "bu kat-chunk hangi hacimleri öneriyor?" sorusunu basit hash'lerle cevaplar.
    /// Modüller geldiğinde değişecek tek yer burasıdır; çakışma eleme ve sorgular VolumeRules'tadır.
    /// </summary>
    internal static class VolumePlacement
    {
        /// <summary>Ayak izi chunk'ın kenar hücrelerine taşmaz; komşu chunk'ların hacimleri hiç değmez.</summary>
        public const int EdgeMarginCells = 1;

        /// <summary>Bir hacmin en düşük iç yüksekliği (metre).</summary>
        public const double MinClearHeightMeters = 2.5;

        /// <summary>Yükseklik bu adımlarla seçilir (metre).</summary>
        public const double ClearHeightStepMeters = 0.5;

        /// <summary>Zemini bu kat-chunk'ta olan, slot sırasındaki hacim önerisi.</summary>
        public static bool TryGetCandidate(
            WorldSettings settings, int worldSeed, LevelChunkCoord coord, int slot, out VolumeSpec candidate)
        {
            candidate = default;
            int inner = settings.ChunkSizeInCells - 2 * EdgeMarginCells;
            if (inner < settings.MinVolumeSizeCells) return false; // Hacim sığmıyor.

            int seed = WorldHash.LevelSeed(worldSeed, coord.Level);
            if (Roll(seed, coord.Chunk, HashChannel.VolumeExists, slot) >= settings.VolumeProbability) return false;

            int maxSize = Math.Min(settings.MaxVolumeSizeCells, inner);
            int sizeChoices = maxSize - settings.MinVolumeSizeCells + 1;
            int sizeX = settings.MinVolumeSizeCells + Pick(seed, coord.Chunk, HashChannel.VolumeSizeX, slot, sizeChoices);
            int sizeY = settings.MinVolumeSizeCells + Pick(seed, coord.Chunk, HashChannel.VolumeSizeY, slot, sizeChoices);
            int localX = EdgeMarginCells + Pick(seed, coord.Chunk, HashChannel.VolumeX, slot, inner - sizeX + 1);
            int localY = EdgeMarginCells + Pick(seed, coord.Chunk, HashChannel.VolumeY, slot, inner - sizeY + 1);

            // Hacim yukarı uzar ve kat 0'ı aşamaz; bu yüzden kat 0'da hep tek katlıdır.
            int maxSpan = Math.Min(settings.MaxVolumeLevelSpan, coord.Level + 1);
            int span = 1 + Pick(seed, coord.Chunk, HashChannel.VolumeSpan, slot, maxSpan);

            CellCoord origin = WorldMath.ChunkOriginCell(coord.Chunk, settings.ChunkSizeInCells);
            candidate = new VolumeSpec(
                coord.Level, span, new CellCoord(origin.X + localX, origin.Y + localY), sizeX, sizeY,
                PickClearHeight(settings, seed, coord.Chunk, slot, span));
            return true;
        }

        // Alt sınır, en üst katı gerçekten gerektiren yüksekliktir; yoksa o kat boşuna kaplanırdı.
        private static double PickClearHeight(WorldSettings settings, int seed, ChunkCoord chunk, int slot, int span)
        {
            double min = span == 1 ? MinClearHeightMeters : (span - 1) * settings.LevelHeightMeters;
            double max = span * settings.LevelHeightMeters - settings.FloorThicknessMeters;

            // Küçük pay: 0.5'in katı olan farklar kayan nokta yüzünden bir adım eksik sayılmasın.
            int steps = Math.Max(0, (int)Math.Floor((max - min) / ClearHeightStepMeters + 1e-9));
            return min + Pick(seed, chunk, HashChannel.VolumeClearHeight, slot, steps + 1) * ClearHeightStepMeters;
        }

        private static double Roll(int seed, ChunkCoord chunk, HashChannel channel, int slot)
        {
            // Aynı chunk'taki hacimler bağımsız olsun diye slot da karıştırılır.
            ulong hash = WorldHash.Hash(seed, chunk.X, chunk.Y, channel);
            return WorldHash.ToUnitDouble(WorldHash.Mix64(unchecked(hash + (ulong)slot)));
        }

        // [0, count) aralığında deterministik seçim.
        private static int Pick(int seed, ChunkCoord chunk, HashChannel channel, int slot, int count) =>
            (int)(Roll(seed, chunk, channel, slot) * count);
    }
}
