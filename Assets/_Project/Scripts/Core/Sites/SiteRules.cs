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

        // Dikdörtgen koridorun uçları: batı (geldiği yer) ve doğu (gittiği yer).
        internal const int West = 3;
        internal const int East = 1;

        internal const int FloorSlab = 8;   // 0.5 m
        internal const int CeilingSlab = 4; // 0.2 m, yukarı yuvarlanmış
        // Trunk şeridinin yarı genişliği: iç yarı genişlik + 0.3 m'lik duvar (yukarı yuvarlanmış).
        internal const int CorridorReserveAcross = CorridorHalfWidth + 5;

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

        internal static DoorState DefaultState(ulong cellId, int slot) => DoorId.DefaultState(DoorId.Create(cellId, slot));
    }
}
