using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Streaming
{
    /// <summary>
    /// Merkez chunk'a göre neyin yükleneceğine ve neyin boşaltılacağına karar verir.
    /// Sonuç yalnızca girdilere bağlıdır. Boşaltma sınırı yüklemeninkinden unloadMargin kadar uzaktır
    /// (histerezis): sınırda ileri geri yürümek aynı chunk'ı sürekli yıkıp kurmaz.
    /// </summary>
    public sealed class ChunkStreamingPlanner
    {
        private readonly DistanceComparer nearestFirst = new DistanceComparer(1);
        private readonly DistanceComparer farthestFirst = new DistanceComparer(-1);

        /// <summary>Bu Chebyshev mesafesine kadar olan chunk'lar yüklenir.</summary>
        public int LoadRadius { get; }

        /// <summary>LoadRadius + UnloadMargin mesafesinden uzaktaki chunk'lar boşaltılır.</summary>
        public int UnloadMargin { get; }

        public ChunkStreamingPlanner(int loadRadius, int unloadMargin)
        {
            if (loadRadius < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(loadRadius), loadRadius, "En az 1 olmalı.");
            }

            if (unloadMargin < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(unloadMargin), unloadMargin, "Negatif olamaz.");
            }

            LoadRadius = loadRadius;
            UnloadMargin = unloadMargin;
        }

        /// <summary>
        /// toLoad ve toUnload listelerini temizleyip doldurur. toLoad yakından uzağa,
        /// toUnload uzaktan yakına sıralıdır; eşit uzaklıkta önce küçük X, sonra küçük Y gelir.
        /// </summary>
        /// <param name="isLoaded">Şu an yüklü (ya da kurulmakta olan) chunk'lar.</param>
        public void Plan(
            ChunkCoord center, HashSet<ChunkCoord> isLoaded, List<ChunkCoord> toLoad, List<ChunkCoord> toUnload)
        {
            if (isLoaded == null) throw new ArgumentNullException(nameof(isLoaded));
            if (toLoad == null) throw new ArgumentNullException(nameof(toLoad));
            if (toUnload == null) throw new ArgumentNullException(nameof(toUnload));

            toLoad.Clear();
            toUnload.Clear();

            for (int dy = -LoadRadius; dy <= LoadRadius; dy++)
            {
                for (int dx = -LoadRadius; dx <= LoadRadius; dx++)
                {
                    var coord = new ChunkCoord(center.X + dx, center.Y + dy);
                    if (!isLoaded.Contains(coord)) toLoad.Add(coord);
                }
            }

            long unloadDistance = (long)LoadRadius + UnloadMargin;
            foreach (ChunkCoord coord in isLoaded)
            {
                if (ChebyshevDistance(center, coord) > unloadDistance) toUnload.Add(coord);
            }

            // HashSet'in gezilme sırası garanti değildir; sıralama sonucu deterministik yapar.
            nearestFirst.Center = center;
            toLoad.Sort(nearestFirst);
            farthestFirst.Center = center;
            toUnload.Sort(farthestFirst);
        }

        private static long ChebyshevDistance(ChunkCoord a, ChunkCoord b)
        {
            // long: uç koordinatlarda taşma olmasın.
            return Math.Max(Math.Abs((long)a.X - b.X), Math.Abs((long)a.Y - b.Y));
        }

        private sealed class DistanceComparer : IComparer<ChunkCoord>
        {
            private readonly int direction;

            public ChunkCoord Center { get; set; }

            // direction: 1 = yakından uzağa, -1 = uzaktan yakına.
            public DistanceComparer(int direction)
            {
                this.direction = direction;
            }

            public int Compare(ChunkCoord a, ChunkCoord b)
            {
                int byDistance = SquaredDistance(a).CompareTo(SquaredDistance(b));
                if (byDistance != 0) return byDistance * direction;

                int byX = a.X.CompareTo(b.X);
                return byX != 0 ? byX : a.Y.CompareTo(b.Y);
            }

            private double SquaredDistance(ChunkCoord coord)
            {
                // double: tamsayı kareleri makul uzaklıklarda tam, uç değerlerde de taşmaz.
                double dx = (double)coord.X - Center.X;
                double dy = (double)coord.Y - Center.Y;
                return dx * dx + dy * dy;
            }
        }
    }
}
