using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Katmanların ortak ölçüleri ve kuralları (1/16 m). Çarpışma kararları tamsayı şekillerle (ReservedShape,
    /// site merkezine göre) verilir; gerçek konumlar double'dır ve yalnızca kapıları hizalar.
    /// </summary>
    public static class SiteRules
    {
        /// <summary>Bir şaftın iki kapısı arasındaki en az yükseklik farkı (7 m): rampa hepsine uğrayabilsin.</summary>
        public const int MinPortalSpacing = 112;

        /// <summary>Koridorlar: iç genişlik 4 m, yükseklik 3 m.</summary>
        public const int CorridorHalfWidth = 32;
        public const int CorridorHeight = 48;

        /// <summary>Oda kolunda koridor uzunluğu (metre).</summary>
        public const int MinChamberCorridorMeters = 8;
        public const int MaxChamberCorridorMeters = 40;

        /// <summary>Yapılar arasında bırakılan en az boşluk (1/16 m): 1 m.</summary>
        public const long Gap = 16;

        /// <summary>Oda kolları site hücresinin kenarından en az bu kadar içeride kalır (1/16 m): 2 m.</summary>
        public const long RegionMargin = 32;

        /// <summary>Yeni bir oda en yüksek hâliyle bile y = +3.5 m'yi geçmez (tavan plakası dahil).</summary>
        public const int SurfaceY = 56;

        // Dikdörtgen koridorun uçları: batı (geldiği yer) ve doğu (gittiği yer).
        internal const int West = 3;
        internal const int East = 1;

        internal const int FloorSlab = 8;   // 0.5 m
        internal const int CeilingSlab = 4; // 0.2 m, yukarı yuvarlanmış
        internal const int CorridorReserveAcross = CorridorHalfWidth + ChamberShapes.WallUnits;

        /// <summary>
        /// Şaftın verilen kapısının hücredeki numarası (CellPortal.Slot): bölüm × 64 + kenar. Bölümler sabittir
        /// (ShaftShape.SectionOf), bu yüzden komşu site bunu yalnızca şaftın ölçülerinden hesaplar.
        /// </summary>
        public static int SlotOnShaft(int worldSeed, WorldSettings settings, SiteCoord coord, int edge, int y) =>
            CellPortal.SlotOf(SiteShafts.ShapeOf(worldSeed, settings, coord).SectionOf(y), edge);

        // En yüksek kapı en üst platformdur; eşitlikte küçük kenar (RampPlanner ile aynı sıra).
        internal static ShaftSpec SpecFor(in ShaftShape shape, List<RampPortal> portals)
        {
            RampPortal top = portals[0];
            for (int i = 1; i < portals.Count; i++)
            {
                RampPortal p = portals[i];
                if (p.Y > top.Y || (p.Y == top.Y && p.Edge < top.Edge)) top = p;
            }

            return shape.ToSpec(top.Y, top.Edge);
        }

        // Kapıların konabileceği basamak aralığı (y = -Step × k): oda kollarıyla aynı kural.
        internal static void GetStepRange(SiteCoord coord, in ShaftShape shape, out int minSteps, out int maxSteps)
        {
            minSteps = Math.Max(0, -WorldMath.FloorDiv(shape.MaxPortalY, SiteTrunks.Step));
            if (coord.IsRoot) minSteps = Math.Max(minSteps, SiteTrunks.RootMinSteps);
            maxSteps = WorldMath.FloorDiv(-shape.MinPortalY, SiteTrunks.Step);
        }

        internal static ulong CellIdOf(ulong hash, int draw) => SiteRandom.Draw(hash, draw) | (1UL << 63);

        internal static DoorState DefaultState(ulong cellId, int slot) => DoorId.DefaultState(DoorId.Create(cellId, slot));
    }
}
