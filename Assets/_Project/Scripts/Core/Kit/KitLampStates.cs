using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Sites;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Bir hücrenin kırık olmayan lambalarının durumunu verir: sönük, titreyen, yanan. Sönükler sıra boyunca kümelenir
    /// (kitin hasar turu). Yürüme yolunda her 24 m'de en az bir lamba yanar; hücreler ayrı karar verdiği için iki uçta 12 m
    /// pay bırakılır. Yalnızca hücrenin kendi lambalarına ve alanına bakar. Thread-safe değildir.
    /// </summary>
    internal sealed class KitLampStates
    {
        /// <summary>Yanan iki lamba arasındaki en uzun yürüyüş (metre).</summary>
        internal const double MaxGap = 24.0;

        // Hücre sınırındaki pay: iki hücrenin arasındaki duvar kalınlığı da sığsın.
        internal const double EndGap = 11.5;

        private const int One = 10000;

        private readonly List<int> rows = new List<int>(32);
        private readonly List<double> path = new List<double>(32);
        private readonly List<int> row = new List<int>(32);
        private readonly List<bool> rolled = new List<bool>(32);

        public void Clear()
        {
            rows.Clear();
            path.Clear();
        }

        /// <summary>Lambanın sırası (kümeleme sıra içinde) ve yürüme yolundaki yeri (metre); lamba listesiyle aynı sırada.</summary>
        public void Add(int rowIndex, double along)
        {
            rows.Add(rowIndex);
            path.Add(along);
        }

        /// <param name="pathLength">Yürüme yolunun boyu; güvence istenmiyorsa (oda) eksi.</param>
        public void Apply(List<KitLamp> lamps, ulong hash, in KitLighting lighting, double pathLength)
        {
            if (lighting.DarkPercent == 0 && lighting.FlickerPercent == 0) return;

            int lastRow = -1;
            for (int i = 0; i < rows.Count; i++) lastRow = Math.Max(lastRow, rows[i]);
            for (int r = 0; r <= lastRow; r++) RollRow(r, lamps, hash, lighting);
            if (pathLength >= 0.0) KeepPathLit(lamps, hash, pathLength);
        }

        private void RollRow(int index, List<KitLamp> lamps, ulong hash, in KitLighting lighting)
        {
            row.Clear();
            rolled.Clear();
            for (int i = 0; i < rows.Count; i++) if (rows[i] == index) row.Add(i);

            int chance = ChanceFor(lighting.DarkPercent * (One / 100), row.Count);
            for (int k = 0; k < row.Count; k++) rolled.Add(SiteRandom.Pick(hash, 4 * row[k], One) < chance);
            for (int k = 0; k < row.Count; k++)
            {
                int i = row[k];
                if (lamps[i].IsBroken) continue;

                // İki yanı da sönükse söner; yanında sönük olmayan sönüğün yarısı yanar (ilk zarın sonucuna bakılır).
                bool dark = rolled[k];
                if (row.Count > 1)
                {
                    bool before = k > 0 && rolled[k - 1], after = k + 1 < row.Count && rolled[k + 1];
                    if (!dark && before && after) dark = true;
                    else if (dark && !before && !after && SiteRandom.Pick(hash, 4 * i + 1, 2) == 0) dark = false;
                }

                bool flickers = !dark && SiteRandom.Pick(hash, 4 * i + 2, 100 - lighting.DarkPercent) < lighting.FlickerPercent;
                lamps[i] = lamps[i].With(dark ? KitLampState.Dark : flickers ? KitLampState.Flickering : KitLampState.Lit);
            }
        }

        // Kümeleme turu oranı değiştirir: turdan sonra istenen oranı verecek ilk zar (on binde, tamsayı aramayla).
        internal static int ChanceFor(int wanted, int count)
        {
            if (count < 2 || wanted <= 0 || wanted >= One) return wanted;

            int low = 0, high = One;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (AfterClustering(middle, count) < wanted) low = middle + 1;
                else high = middle;
            }

            return low;
        }

        private static long AfterClustering(long p, int count)
        {
            long q = One - p;
            long end = p - p * q / (2 * One);
            long inner = p + q * p / One * p / One - p * q / One * q / (2 * One);
            return (2 * end + (count - 2) * inner) / count;
        }

        // Aralık çok uzunsa içindeki kırık olmayan, hash'i en küçük lamba yanar; hepsi kırıksa sonrakilerin en yakını.
        private void KeepPathLit(List<KitLamp> lamps, ulong hash, double length)
        {
            double last = -EndGap, end = length + EndGap;
            while (true)
            {
                double next = end;
                for (int i = 0; i < path.Count; i++)
                {
                    if (lamps[i].State == KitLampState.Lit && path[i] > last) next = Math.Min(next, path[i]);
                }

                if (next - last > MaxGap)
                {
                    int chosen = -1, best = int.MaxValue;
                    double nearest = double.MaxValue;
                    for (int i = 0; i < path.Count; i++)
                    {
                        if (lamps[i].IsBroken || path[i] <= last || path[i] >= next) continue;

                        bool inside = path[i] <= last + MaxGap;
                        int pick = inside ? SiteRandom.Pick(hash, 4 * i + 3, int.MaxValue) : int.MaxValue;
                        if (inside ? pick < best : best == int.MaxValue && path[i] < nearest)
                        {
                            chosen = i;
                            best = pick;
                            nearest = path[i];
                        }
                    }

                    if (chosen >= 0)
                    {
                        lamps[chosen] = lamps[chosen].With(KitLampState.Lit);
                        next = path[chosen];
                    }
                }

                if (next >= end) return;
                last = next;
            }
        }
    }
}
