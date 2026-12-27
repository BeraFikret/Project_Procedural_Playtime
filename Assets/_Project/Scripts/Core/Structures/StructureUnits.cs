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
        public const int MaxSides = 64;

        /// <summary>Sıradan yuvarlak odaların üst sınırı; daha fazlası yalnızca dev şaftlar içindir.</summary>
        public const int MaxRoomSides = 32;

        public const int DefaultSides = 24;

        // floor(65536 * sin(pi / N)), N = 12..64.
        private static readonly int[] SinPiOverN =
        {
            16961, 15683, 14583, 13625, 12785, 12042, 11380, 10786, 10252, 9767, 9326,
            8923, 8554, 8213, 7899, 7608, 7337, 7085, 6850, 6630, 6423,
            6229, 6046, 5874, 5711, 5557, 5411, 5273, 5141, 5016, 4897, 4783,
            4675, 4571, 4472, 4377, 4286, 4198, 4115, 4034, 3956, 3882, 3810,
            3741, 3674, 3610, 3548, 3487, 3429, 3373, 3319, 3266, 3215,
        };

        public static double ToMeters(int units) => units / (double)PerMeter;

        /// <summary>Tam santimetreyle verilen kalınlıklar için.</summary>
        public static double CentimetersToMeters(int centimeters) => centimeters / 100.0;

        public static int FromMeters(int meters) => checked(meters * PerMeter);

        /// <summary>Düzgün N-genin kenar uzunluğu (birim, aşağı yuvarlanmış).</summary>
        public static int PolygonEdge(int radius, int sides) =>
            (int)((2L * radius * SinPiOverN[sides - MinSides]) >> 16);

        /// <summary>65536 * sin(pi / sides), aşağı yuvarlanmış (tablo).</summary>
        public static int SinQ16(int sides) => SinPiOverN[sides - MinSides];

        /// <summary>
        /// 65536 × (cos, sin) (2π·k / sides): çokgenin k. kenarının normali (kenar 0 +X'e bakar, artarken saat yönünün
        /// tersi). Yalnızca tamsayı: çeyrek turlar tam, aradakiler tablodan tekrarlı çarpımla (yuvarlanmış; birkaç
        /// birimlik hata). Aynı girdi her makinede aynı sonucu verir.
        /// </summary>
        public static void EdgeNormalQ16(int sides, int k, out int cos, out int sin)
        {
            k = ((k % sides) + sides) % sides;
            int quarter = sides % 4 == 0 ? sides / 4 : sides;
            int turns = k / quarter;
            int rest = k % quarter;

            long s = SinQ16(sides);
            long c = CosQ16(sides) + 1;
            long stepCos = 65536 - ((2 * s * s + 32768) >> 16);
            long stepSin = (2 * s * c + 32768) >> 16;
            long x = 65536, y = 0;
            for (int i = 0; i < rest; i++)
            {
                long nx = (x * stepCos - y * stepSin + 32768) >> 16;
                long ny = (y * stepCos + x * stepSin + 32768) >> 16;
                x = nx;
                y = ny;
            }

            for (int i = 0; i < turns; i++)
            {
                long t = x;
                x = -y;
                y = t;
            }

            cos = (int)x;
            sin = (int)y;
        }

        /// <summary>65536 * cos(pi / sides), aşağı yuvarlanmış (en çok 2 eksik).</summary>
        public static int CosQ16(int sides)
        {
            long sin = SinPiOverN[sides - MinSides];
            return SquareRoot((1L << 32) - sin * sin) - 1;
        }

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
