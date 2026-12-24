using System;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Dikey aralık listesi için hızlı arama. Liste, dipleri ve tepeleri aşağı doğru sıralı (artmayan)
    /// ardışık parçalara bölünür; her parçada iki ikili arama yeter. Şaftın rampa dilimleri ve bölümleri
    /// tek parçadır: sorgunun maliyeti şaftın boyuna bağlı olmaz. Değişmez.
    /// </summary>
    public sealed class VerticalRuns
    {
        // Kenara tam değen aralık da aday sayılsın (asıl denetimi çağıran yapar).
        private const double Tolerance = 1e-9;

        private readonly double[] bottoms;
        private readonly double[] tops;
        private readonly int[] runStarts;

        /// <summary>Aralık sayısı.</summary>
        public int Count => bottoms.Length;

        /// <summary>Sıralı parça sayısı.</summary>
        public int RunCount => runStarts.Length - 1;

        /// <param name="bottoms">Her aralığın dibi. Diziler kopyalanır.</param>
        /// <param name="tops">Her aralığın tepesi.</param>
        public VerticalRuns(double[] bottoms, double[] tops)
        {
            if (bottoms == null) throw new ArgumentNullException(nameof(bottoms));
            if (tops == null) throw new ArgumentNullException(nameof(tops));
            if (bottoms.Length != tops.Length) throw new ArgumentException("Diziler aynı uzunlukta olmalı.", nameof(tops));

            this.bottoms = (double[])bottoms.Clone();
            this.tops = (double[])tops.Clone();

            int runs = bottoms.Length > 0 ? 1 : 0;
            for (int i = 1; i < bottoms.Length; i++) if (StartsRun(i)) runs++;

            runStarts = new int[runs + 1];
            int run = 0;
            for (int i = 0; i < bottoms.Length; i++) if (i == 0 || StartsRun(i)) runStarts[run++] = i;
            runStarts[runs] = bottoms.Length;
        }

        /// <summary>
        /// Parçada [low, high] aralığına değebilecek indeksler: [start, end). Kesin değme denetimini çağıran
        /// yapar; dışarıda kalan hiçbir aralık burada eksik olmaz. Sıra korunur.
        /// </summary>
        public void GetRange(int run, double low, double high, out int start, out int end)
        {
            int first = runStarts[run];
            int last = runStarts[run + 1];

            // Dipler azalır: dibi high'ın altında kalanlar bir sonektir.
            int lo = first, hi = last;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (bottoms[mid] <= high + Tolerance) hi = mid;
                else lo = mid + 1;
            }

            start = lo;

            // Tepeler azalır: tepesi low'un üstünde kalanlar bir önektir.
            lo = start;
            hi = last;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (tops[mid] >= low - Tolerance) lo = mid + 1;
                else hi = mid;
            }

            end = lo;
        }

        private bool StartsRun(int i) => bottoms[i] > bottoms[i - 1] || tops[i] > tops[i - 1];
    }
}
