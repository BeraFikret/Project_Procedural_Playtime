using System;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Sitenin şaft ölçüleri: saf fonksiyon (seed, site hücresi). Kök şaft sabittir (Ø 256 m, üstü açık,
    /// derinlik WorldSettings.RootShaftDepthMeters); diğerlerinde tür, derinlik ve kapak hash'ten gelir, derinlik
    /// katmanla derine eğilimlidir (MinShaftDepthMeters..MaxWorldDepthMeters).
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
        private const int DrawVariant = 1;
        private const int DrawFullDepth = 2;
        private const int DrawDepth = 3; // 3, 4, 5
        private const int DrawHasCap = 6;
        private const int DrawCapY = 7;
        private const int DrawId = 8;

        public static ShaftShape ShapeOf(int worldSeed, WorldSettings settings, SiteCoord coord)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            if (coord.IsRoot)
            {
                ShaftSpec root = TestComplex.RootShaftSpec;
                return new ShaftShape(
                    root.Id, ShaftVariant.Spiral256, -settings.RootShaftDepthMeters * StructureUnits.PerMeter, root.TopY, false);
            }

            ulong hash = WorldHash.Hash(worldSeed, coord.X, coord.Z, HashChannel.SiteShaft);
            ZoneParams zone = ZoneParams.For(coord.Tier);

            // Tür: %30 Ø 64, %40 Ø 128, %30 Ø 256.
            int roll = SiteRandom.Pick(hash, DrawVariant, 10);
            ShaftVariant variant = roll < 3 ? ShaftVariant.Spiral64 : roll < 7 ? ShaftVariant.Spiral128 : ShaftVariant.Spiral256;

            int maxDepth = settings.MaxWorldDepthMeters;
            int minDepth = settings.MinShaftDepthMeters;
            int depth = SiteRandom.Pick(hash, DrawFullDepth, 100) < zone.FullDepthPercent
                ? maxDepth
                : minDepth + SiteRandom.Biased(hash, DrawDepth, maxDepth - minDepth + 1, zone.DeepPercent);

            bool hasCap = SiteRandom.Pick(hash, DrawHasCap, 2) == 1;
            int topY = hasCap ? HighestCapY - CapStep * SiteRandom.Pick(hash, DrawCapY, CapSteps) : OpenTopY;

            // Küçük kimlikler (1-6) test kompleksinindir; üst bit onlarla çakışmayı önler.
            ulong id = SiteRandom.Draw(hash, DrawId) | (1UL << 63);
            return new ShaftShape(id, variant, -depth * StructureUnits.PerMeter, topY, hasCap);
        }
    }
}
