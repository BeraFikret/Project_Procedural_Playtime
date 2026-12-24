namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Tam derece için tamsayı kosinüs ve sinüs (×65536, en yakına yuvarlanmış). Yapısal kararlar float
    /// trigonometriye bağlı olmasın diye tablodan okunur.
    /// </summary>
    public static class IntTrig
    {
        public const int One = 65536;

        // round(65536 * cos(d derece)), d = 0..90.
        private static readonly int[] CosTable =
        {
            65536, 65526, 65496, 65446, 65376, 65287, 65177, 65048, 64898, 64729, 64540, 64332, 64104, 63856,
            63589, 63303, 62997, 62672, 62328, 61966, 61584, 61183, 60764, 60326, 59870, 59396, 58903, 58393,
            57865, 57319, 56756, 56175, 55578, 54963, 54332, 53684, 53020, 52339, 51643, 50931, 50203, 49461,
            48703, 47930, 47143, 46341, 45525, 44695, 43852, 42995, 42126, 41243, 40348, 39441, 38521, 37590,
            36647, 35693, 34729, 33754, 32768, 31772, 30767, 29753, 28729, 27697, 26656, 25607, 24550, 23486,
            22415, 21336, 20252, 19161, 18064, 16962, 15855, 14742, 13626, 12505, 11380, 10252, 9121, 7987,
            6850, 5712, 4572, 3430, 2287, 1144, 0,
        };

        /// <summary>Açıyı [0, 360) aralığına getirir.</summary>
        public static int Normalize(int degrees) => ((degrees % 360) + 360) % 360;

        public static int Cos(int degrees)
        {
            int d = Normalize(degrees);
            if (d <= 90) return CosTable[d];
            if (d <= 180) return -CosTable[180 - d];
            if (d <= 270) return -CosTable[d - 180];
            return CosTable[360 - d];
        }

        public static int Sin(int degrees) => Cos(90 - degrees);

        /// <summary>value × q / 65536, en yakına yuvarlanmış (negatifte de tutarlı).</summary>
        public static long Scale(long value, int q) => (value * q + 32768) >> 16;
    }
}
