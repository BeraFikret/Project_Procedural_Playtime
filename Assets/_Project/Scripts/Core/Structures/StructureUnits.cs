using System;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Yapı kararlarının tamsayı (sabit nokta) birimi: 1/16 metre. Buradaki hiçbir karar float
    /// trigonometriye bağlı değildir; işlemciden işlemciye değişemez.
    /// </summary>
    public static class StructureUnits
    {
        public const int PerMeter = 16;

        public const int MinSides = 12;
        public const int MaxSides = 32;
        public const int DefaultSides = 24;

        // floor(65536 * sin(pi / N)), N = 12..32.
        private static readonly int[] SinPiOverN =
        {
            16961, 15683, 14583, 13625, 12785, 12042, 11380, 10786, 10252, 9767, 9326,
            8923, 8554, 8213, 7899, 7608, 7337, 7085, 6850, 6630, 6423,
        };

        public static double ToMeters(int units) => units / (double)PerMeter;

        public static int FromMeters(int meters) => checked(meters * PerMeter);

        /// <summary>Düzgün N-genin kenar uzunluğu (birim, aşağı yuvarlanmış).</summary>
        public static int PolygonEdge(int radius, int sides) =>
            (int)((2L * radius * SinPiOverN[sides - MinSides]) >> 16);

        /// <summary>Tamsayı karekök, aşağı yuvarlanmış.</summary>
        public static int SquareRoot(long value)
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), value, "Negatif olamaz.");

            long low = 0;
            long high = int.MaxValue;
            while (low < high)
            {
                long middle = (low + high + 1) / 2;
                if (middle * middle <= value) low = middle;
                else high = middle - 1;
            }

            return (int)low;
        }
    }
}
