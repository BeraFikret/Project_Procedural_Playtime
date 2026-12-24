using System;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Son kullanılan sitelerin LRU önbelleği. Site saf fonksiyonla üretildiği için önbellek yalnızca hızdır:
    /// açık ya da kapalı, sonuç aynıdır. Thread-safe değildir.
    /// </summary>
    public sealed class SiteCache
    {
        private readonly WorldSettings settings;
        private readonly LruCache<SiteKey, Site> cache;

        public int Capacity => cache.Capacity;
        public int Count => cache.Count;
        public long Hits => cache.Hits;
        public long Misses => cache.Misses;

        public SiteCache(WorldSettings settings, int capacity)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            cache = new LruCache<SiteKey, Site>(capacity, key => SiteGenerator.Generate(key.Seed, this.settings, key.Coord));
        }

        public Site Get(int worldSeed, SiteCoord coord) => cache.Get(new SiteKey(worldSeed, coord));

        public void Clear() => cache.Clear();
    }
}
