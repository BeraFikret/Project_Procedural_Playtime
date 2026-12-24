using System;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Sitenin şaft ölçüleri: saf fonksiyon (seed, site hücresi). Kök şaft sabittir (Ø 256 m çokgen, üstü açık,
    /// derinlik WorldSettings.RootShaftDepthMeters); diğerlerinde biçim, ölçek, ölçüler, derinlik ve kapak
    /// hash'ten gelir, derinlik katmanla derine eğilimlidir (MinShaftDepthMeters..MaxWorldDepthMeters).
    /// <para>
    /// Ölçek: %50 Dev (128-256 m), %50 Orta (32-64 m). Biçim: %50 çokgen, %50 kare/dikdörtgen (bunun yarısı tam
    /// kare). Çokgen çapları: Dev 128/192/256 m (32/48/64 kenar, kenar ~12.5 m), Orta 32/48/64 m (16 kenar).
    /// Dikdörtgen kenarları: Dev 128-256 m (16 m adımlı), Orta 32-64 m (4 m adımlı).
    /// </para>
    /// </summary>
    public static class SiteShafts
    {
        /// <summary>Üstü açık şaftın duvarı yüzeye (+3.5 m) kadar çıkar.</summary>
        public const int OpenTopY = 56;

        // Kapak (tavanın alt yüzü) -14 ile -28 m arasında, 3.5 m adımlı.
        private const int HighestCapY = -224;
        private const int CapSteps = 5;
        private const int CapStep = 56;

        // Her karar kendi numarasını kullanır; numaralar değişirse dünya değişir.
        // 1 eski tür kararıydı (M5); artık kullanılmıyor.
        private const int DrawFullDepth = 2;
        private const int DrawDepth = 3; // 3, 4, 5
        private const int DrawHasCap = 6;
        private const int DrawCapY = 7;
        private const int DrawId = 8;
        private const int DrawSize = 9;
        private const int DrawForm = 10;
        private const int DrawDiameter = 11;
        private const int DrawSquare = 12;
        private const int DrawHalfWidth = 13;
        private const int DrawHalfDepth = 14;
        private const int DrawLayout = 15;

        // Dikdörtgen yarı kenarları (1/16 m): Dev 64-128 m 8 m adımlı, Orta 16-32 m 2 m adımlı.
        private const int GiantHalfMin = 1024;
        private const int GiantHalfStep = 128;
        private const int MediumHalfMin = 256;
        private const int MediumHalfStep = 32;
        private const int HalfSteps = 9;

        /// <summary>
        /// Şaft içi dolgu türü. Her ölçekte %15 boş. Dev dikdörtgen: %55 merkez kule, %30 köprüler; dev çokgen:
        /// %65 köprüler, %20 labirent (kule yalnızca eksenlere hizalı dikdörtgende); orta: %55 labirent, %30 köprüler.
        /// </summary>
        public static InteriorLayout LayoutOf(int worldSeed, SiteCoord coord, in ShaftShape shape)
        {
            ulong hash = WorldHash.Hash(worldSeed, coord.X, coord.Z, HashChannel.SiteShaft);
            int roll = SiteRandom.Pick(hash, DrawLayout, 100);
            if (roll < 15) return InteriorLayout.Empty;

            if (shape.Size != ShaftSize.Giant) return roll < 70 ? InteriorLayout.StairMaze : InteriorLayout.Catwalks;
            if (shape.Form == ShaftForm.Rectangle) return roll < 70 ? InteriorLayout.CentralCore : InteriorLayout.Catwalks;
            return roll < 80 ? InteriorLayout.Catwalks : InteriorLayout.StairMaze;
        }

        public static ShaftShape ShapeOf(int worldSeed, WorldSettings settings, SiteCoord coord)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            if (coord.IsRoot)
            {
                ShaftSpec root = TestComplex.RootShaftSpec;
                return ShaftShape.Polygon(root.Id, ShaftSize.Giant, root.Radius, root.Sides,
                    -settings.RootShaftDepthMeters * StructureUnits.PerMeter, root.TopY, false);
            }

            ulong hash = WorldHash.Hash(worldSeed, coord.X, coord.Z, HashChannel.SiteShaft);
            ZoneParams zone = ZoneParams.For(coord.Tier);


            int maxDepth = settings.MaxWorldDepthMeters;
            int minDepth = settings.MinShaftDepthMeters;
            int depth = SiteRandom.Pick(hash, DrawFullDepth, 100) < zone.FullDepthPercent
                ? maxDepth
                : minDepth + SiteRandom.Biased(hash, DrawDepth, maxDepth - minDepth + 1, zone.DeepPercent);

            bool hasCap = SiteRandom.Pick(hash, DrawHasCap, 2) == 1;
            int topY = hasCap ? HighestCapY - CapStep * SiteRandom.Pick(hash, DrawCapY, CapSteps) : OpenTopY;

            // Küçük kimlikler (1-6) test kompleksinindir; üst bit onlarla çakışmayı önler.
            ulong id = SiteRandom.Draw(hash, DrawId) | (1UL << 63);
            int floorY = -depth * StructureUnits.PerMeter;
            ShaftSize size = SiteRandom.Pick(hash, DrawSize, 2) == 0 ? ShaftSize.Giant : ShaftSize.Medium;
            bool giant = size == ShaftSize.Giant;
            if (SiteRandom.Pick(hash, DrawForm, 2) == 0)
            {
                int pick = SiteRandom.Pick(hash, DrawDiameter, 3);
                int radius = (giant ? 1024 : 256) * (2 + pick) / 2;
                int sides = giant ? 32 * (2 + pick) / 2 : 16;
                return ShaftShape.Polygon(id, size, radius, sides, floorY, topY, hasCap);
            }

            int halfMin = giant ? GiantHalfMin : MediumHalfMin;
            int halfStep = giant ? GiantHalfStep : MediumHalfStep;
            int halfWidth = halfMin + halfStep * SiteRandom.Pick(hash, DrawHalfWidth, HalfSteps);
            int halfDepth = SiteRandom.Pick(hash, DrawSquare, 2) == 0
                ? halfWidth
                : halfMin + halfStep * SiteRandom.Pick(hash, DrawHalfDepth, HalfSteps);
            return ShaftShape.Rectangle(id, size, halfWidth, halfDepth, floorY, topY, hasCap);
        }
    }
}
