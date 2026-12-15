namespace ProjectProceduralPlaytime.Core.Hashing
{
    /// <summary>
    /// Dünya üretiminin tek rastgelelik kaynağı. Durum tutmaz: aynı girdi her zaman aynı sonucu verir.
    /// Buradaki formül değişirse var olan bütün dünyalar değişir.
    /// </summary>
    public static class WorldHash
    {
        // SplitMix64'ün artış sabiti (2^64 / altın oran). Sıfır girdinin sıfır kalmasını önler.
        private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

        // 2^-53: bununla çarpmak 2^53'e bölmekle birebir aynıdır.
        private const double InverseTwoPow53 = 1.0 / (1UL << 53);

        /// <summary>SplitMix64 finalizer: bitleri iyice karıştırır, farklı girdiler hep farklı çıkar.</summary>
        public static ulong Mix64(ulong value)
        {
            unchecked
            {
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }

        /// <summary>(seed, x, y, kanal) dörtlüsünü 64 bitlik bir sayıya çevirir.</summary>
        public static ulong Hash(int worldSeed, int x, int y, HashChannel channel)
        {
            unchecked
            {
                // x üst 32 bite, y alt 32 bite: (x,y) ile (y,x) farklı sayı olur.
                // (uint) dönüşümü negatifleri iki'nin tümleyeni olarak kayıpsız taşır.
                ulong packedCoords = ((ulong)(uint)x << 32) | (uint)y;

                ulong hash = Mix64((ulong)(uint)worldSeed + GoldenGamma);
                hash = Mix64((hash ^ packedCoords) + GoldenGamma);
                return Mix64((hash ^ (uint)channel) + GoldenGamma);
            }
        }

        /// <summary>Hash'in üst 53 bitini [0, 1) aralığında bir double'a çevirir.</summary>
        public static double ToUnitDouble(ulong hash) => (hash >> 11) * InverseTwoPow53;
    }
}
