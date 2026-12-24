using System;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Site kararları için tamsayı seçimleri. Her karar kendi numarasıyla (draw) hash'ten türetilir;
    /// numaralar değişirse dünya değişir.
    /// </summary>
    public static class SiteRandom
    {
        /// <summary>Aynı hash'ten bağımsız bir alt hash.</summary>
        public static ulong Draw(ulong hash, int draw) => WorldHash.Mix64(hash ^ WorldHash.Mix64(unchecked((ulong)draw)));

        /// <summary>[0, count) aralığında: hash'in üst 32 biti ölçeklenir.</summary>
        public static int Pick(ulong hash, int count)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count), count, "Pozitif olmalı.");
            return (int)(((hash >> 32) * (ulong)count) >> 32);
        }

        public static int Pick(ulong hash, int draw, int count) => Pick(Draw(hash, draw), count);

        /// <summary>
        /// [0, count) aralığında, büyük değerlere eğilimli seçim: percent olasılıkla iki seçimin büyüğü alınır.
        /// draw, draw + 1 ve draw + 2 numaralarını kullanır.
        /// </summary>
        public static int Biased(ulong hash, int draw, int count, int percent)
        {
            int value = Pick(hash, draw, count);
            if (Pick(hash, draw + 1, 100) < percent) value = Math.Max(value, Pick(hash, draw + 2, count));
            return value;
        }
    }
}
