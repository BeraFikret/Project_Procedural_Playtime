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

        public SiteCache(WorldSettings settings, int capacity, WorldDefinition definition = null)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            cache = new LruCache<SiteKey, Site>(capacity, key => SiteGenerator.Generate(key.Seed, this.settings, key.Coord, definition));
        }

        public Site Get(int worldSeed, SiteCoord coord) => cache.Get(new SiteKey(worldSeed, coord));

        public bool Contains(int worldSeed, SiteCoord coord) => cache.Contains(new SiteKey(worldSeed, coord));

        /// <summary>Arka planda üretilen siteyi saklar (aynı saf fonksiyonun sonucu); varsa bir şey yapmaz.</summary>
        public void Add(Site site, int worldSeed) => cache.Add(new SiteKey(worldSeed, site.Coord), site);

        public void Clear() => cache.Clear();
    }
}
