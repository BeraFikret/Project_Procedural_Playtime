using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Sites;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Büyümenin çarpışma denetiminde iskelet: kutunun değdiği siteler (trunk'lar doğuya/kuzeye taştığı için batı ve
    /// güney komşularıyla) seed'den hesaplanır, önbellekte tutulur. Henüz üretilmemiş siteler de ayrılmış sayılır:
    /// sonradan üretilen iskelet büyümüş bir odanın içine düşmez. Dünyanın tabanının altı da doludur.
    /// </summary>
    public sealed class SkeletonVolumes : ISkeletonSpace
    {
        private const int CacheLimit = 4096;

        private readonly int worldSeed;
        private readonly WorldSettings settings;
        private readonly Dictionary<SiteCoord, SkeletonSiteVolume> cache = new Dictionary<SiteCoord, SkeletonSiteVolume>();

        public SkeletonVolumes(int worldSeed, WorldSettings settings)
        {
            this.worldSeed = worldSeed;
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>Dünyanın tabanı (metre): en derin şaftın döşemesinin altı.</summary>
        public double FloorMeters => -settings.MaxWorldDepthMeters - 1.0;

        public bool Overlaps(in Aabb box, double tolerance, out string reason)
        {
            if (box.Min.Y < FloorMeters - tolerance)
            {
                reason = "dünyanın tabanı";
                return true;
            }

            SiteCoord low = SiteMath.SiteOf(settings, box.Min.X, box.Min.Z);
            SiteCoord high = SiteMath.SiteOf(settings, box.Max.X, box.Max.Z);
            for (int z = low.Z - 1; z <= high.Z; z++)
            {
                for (int x = low.X - 1; x <= high.X; x++)
                {
                    if (Get(new SiteCoord(x, z)).Overlaps(box, tolerance, out reason)) return true;
                }
            }

            reason = null;
            return false;
        }

        public SkeletonSiteVolume Get(SiteCoord coord)
        {
            if (cache.TryGetValue(coord, out SkeletonSiteVolume volume)) return volume;

            if (cache.Count >= CacheLimit) cache.Clear();
            volume = new SkeletonSiteVolume(worldSeed, settings, coord);
            cache.Add(coord, volume);
            return volume;
        }
    }
}
