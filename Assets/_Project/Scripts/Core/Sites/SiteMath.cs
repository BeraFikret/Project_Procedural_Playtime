using System;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Site ızgarasının dünya konumları. Izgara, kök şaftın merkezi (0, 0) sitesinin merkezi olacak şekilde
    /// kaydırılmıştır. Konumlar double'dır ama hiçbir karara girmez; kararlar site koordinatından çıkar.
    /// </summary>
    public static class SiteMath
    {
        /// <summary>Site hücresinin merkezi (dünya X, metre). Şaft buradadır.</summary>
        public static double CenterX(WorldSettings settings, SiteCoord coord) =>
            TestComplex.RootShaftCenter.X + coord.X * (double)settings.SiteCellSizeMeters;

        /// <summary>Site hücresinin merkezi (dünya Z, metre).</summary>
        public static double CenterZ(WorldSettings settings, SiteCoord coord) =>
            TestComplex.RootShaftCenter.Z + coord.Z * (double)settings.SiteCellSizeMeters;

        /// <summary>Dünya noktasının (metre) düştüğü site hücresi.</summary>
        public static SiteCoord SiteOf(WorldSettings settings, double x, double z) => new SiteCoord(
            Index(x - TestComplex.RootShaftCenter.X, settings.SiteCellSizeMeters),
            Index(z - TestComplex.RootShaftCenter.Z, settings.SiteCellSizeMeters));

        /// <summary>Site hücresinin yarı kenarı (1/16 m).</summary>
        public static long HalfSizeUnits(WorldSettings settings) => settings.SiteCellSizeMeters * (long)StructureUnits.PerMeter / 2;

        public static SiteDirection Opposite(SiteDirection direction) => (SiteDirection)(((int)direction + 2) % 4);

        /// <summary>Yönün açısı (derece, +X'ten saat yönünün tersine).</summary>
        public static int AngleOf(SiteDirection direction) => (int)direction * 90;

        private static int Index(double offset, int size) => checked((int)Math.Floor(offset / size + 0.5));
    }
}
