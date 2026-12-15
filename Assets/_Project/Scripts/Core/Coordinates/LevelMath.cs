using System;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Core.Coordinates
{
    /// <summary>Kat numarası ile dünya yüksekliği arasındaki dönüşümler.</summary>
    public static class LevelMath
    {
        /// <summary>Katın zemin üst yüzünün yüksekliği (metre). Kat 0 → 0, aşağı indikçe azalır.</summary>
        public static double FloorYOfLevel(WorldSettings settings, int level)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            ThrowIfNegative(level);
            return level == 0 ? 0.0 : -level * settings.LevelHeightMeters;
        }

        /// <summary>
        /// Yüksekliğin ait olduğu kat: [zemin, zemin + kat yüksekliği). Zeminin tam üstü o kata aittir.
        /// Kat 0'ın üstündeki her yükseklik de 0 sayılır.
        /// </summary>
        /// <exception cref="OverflowException">Sonuç int aralığına sığmıyorsa ya da NaN ise.</exception>
        public static int LevelFromY(WorldSettings settings, double y)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (y >= 0.0) return 0;
            return checked((int)Math.Ceiling(-y / settings.LevelHeightMeters));
        }

        internal static void ThrowIfNegative(int level)
        {
            if (level < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(level), level, "Kat negatif olamaz.");
            }
        }
    }
}
