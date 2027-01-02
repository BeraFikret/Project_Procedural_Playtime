using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Bir hücrenin kiti: çizilecek parçalar, çarpışma kutuları ve lambalar. Yerinden oynayabilen
    /// eşyanın (IsMovable) kutusu yoktur; onu oyuncu yaklaşınca fizik taşır. Değişmez.</summary>
    public sealed class KitPlan
    {
        public static readonly KitPlan Empty = new KitPlan(Array.Empty<KitPlacement>(), Array.Empty<Aabb>(), Array.Empty<KitLamp>());

        private readonly KitPlacement[] placements;
        private readonly Aabb[] colliders;
        private readonly KitLamp[] lamps;

        private readonly KitWater[] waters;

        public KitPlan(KitPlacement[] placements, Aabb[] colliders, KitLamp[] lamps, KitWater[] waters = null, bool hasSensor = false, KitHole[] holes = null)
        {
            Holes = holes ?? Array.Empty<KitHole>();
            HasSensor = hasSensor;
            this.waters = waters ?? Array.Empty<KitWater>();
            this.placements = placements;
            this.colliders = colliders;
            this.lamps = lamps;
        }

        public IReadOnlyList<KitPlacement> Placements => placements;
        public IReadOnlyList<Aabb> Colliders => colliders;
        public IReadOnlyList<KitLamp> Lamps => lamps;

        /// <summary>Parça fizikle oynar mı (DESIGN.md bölüm 23)?</summary>
        public static bool IsMovable(KitPart part) => KitItem.IsMovable(part);

        /// <summary>Lambalar yalnızca oyuncu yaklaşınca mı yanar (raylı koridorların yarısı)?</summary>
        public bool HasSensor { get; }

        /// <summary>Kopukların tavanda ve duvarda açtığı delikler (yalnızca çizim).</summary>
        public KitHole[] Holes { get; }

        /// <summary>Zemindeki su (yalnızca görünüm); iki su yüzeyi hiç üst üste gelmez.</summary>
        public IReadOnlyList<KitWater> Waters => waters;
    }
}
