using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Bir hücrenin kiti: çizilecek parçalar, çarpışma kutuları (kolon ve kiriş) ve lambalar. Değişmez.</summary>
    public sealed class KitPlan
    {
        public static readonly KitPlan Empty = new KitPlan(Array.Empty<KitPlacement>(), Array.Empty<Aabb>(), Array.Empty<KitLamp>());

        private readonly KitPlacement[] placements;
        private readonly Aabb[] colliders;
        private readonly KitLamp[] lamps;

        private readonly KitWater[] waters;

        public KitPlan(KitPlacement[] placements, Aabb[] colliders, KitLamp[] lamps, KitWater[] waters = null)
        {
            this.waters = waters ?? Array.Empty<KitWater>();
            this.placements = placements;
            this.colliders = colliders;
            this.lamps = lamps;
        }

        public IReadOnlyList<KitPlacement> Placements => placements;
        public IReadOnlyList<Aabb> Colliders => colliders;
        public IReadOnlyList<KitLamp> Lamps => lamps;

        /// <summary>Zemindeki su (yalnızca görünüm).</summary>
        public IReadOnlyList<KitWater> Waters => waters;
    }
}
