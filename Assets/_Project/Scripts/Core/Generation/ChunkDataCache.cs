using System;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// Tek katlı dünyanın chunk'larını saklayan LRU önbellek.
    /// Üretim saf olduğu için atılan chunk yeniden istendiğinde birebir aynı çıkar.
    /// Thread-safe değildir; tek thread'den kullanılmalıdır.
    /// </summary>
    public sealed class ChunkDataCache
    {
        private readonly LruCache<ChunkCoord, ChunkData> cache;

        /// <summary>En fazla saklanacak chunk sayısı.</summary>
        public int Capacity => cache.Capacity;

        /// <summary>Şu an saklanan chunk sayısı.</summary>
        public int Count => cache.Count;

        /// <summary>Önbellekten karşılanan istek sayısı.</summary>
        public long Hits => cache.Hits;

        /// <summary>Üretim gerektiren istek sayısı.</summary>
        public long Misses => cache.Misses;

        public ChunkDataCache(int capacity, WorldSettings settings, int worldSeed)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            cache = new LruCache<ChunkCoord, ChunkData>(
                capacity, coord => ChunkGenerator.Generate(settings, worldSeed, coord));
        }

        /// <summary>Chunk'ı döndürür; önbellekte yoksa üretip saklar.</summary>
        public ChunkData Get(ChunkCoord coord) => cache.Get(coord);

        /// <summary>Saklanan chunk'ları siler, Hits ve Misses sayaçlarını sıfırlar.</summary>
        public void Clear() => cache.Clear();
    }
}
