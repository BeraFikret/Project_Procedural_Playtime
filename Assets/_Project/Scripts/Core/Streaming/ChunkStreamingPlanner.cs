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
        // Bir kat farkı, sıralamada bu kadar (uzaklık karesi) sayılır. 2'den büyük olduğu için
        // oyuncunun katındaki 3x3 her zaman komşu katlardan önce gelir.
        private const double LevelDistanceWeight = 3.0;

        private readonly LevelDistanceComparer nearestLevelFirst = new LevelDistanceComparer(1);
        private readonly LevelDistanceComparer farthestLevelFirst = new LevelDistanceComparer(-1);
        private readonly DistanceComparer nearestFirst = new DistanceComparer(1);
        private readonly DistanceComparer farthestFirst = new DistanceComparer(-1);

        /// <summary>Bu Chebyshev mesafesine kadar olan chunk'lar yüklenir.</summary>
        public int LoadRadius { get; }

        /// <summary>LoadRadius + UnloadMargin mesafesinden uzaktaki chunk'lar boşaltılır.</summary>
        public int UnloadMargin { get; }

        /// <summary>Komşu katlarda yüklenecek yarıçap.</summary>
        public int AdjacentLevelRadius { get; }

        /// <summary>Yukarıda ve aşağıda kaç katın "komşu" sayılacağı.</summary>
        public int LevelReach { get; }

        public ChunkStreamingPlanner(int loadRadius, int unloadMargin, int adjacentLevelRadius = 1, int levelReach = 1)
        {
            if (loadRadius < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(loadRadius), loadRadius, "En az 1 olmalı.");
            }

            if (unloadMargin < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(unloadMargin), unloadMargin, "Negatif olamaz.");
            }

            if (adjacentLevelRadius < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(adjacentLevelRadius), adjacentLevelRadius, "Negatif olamaz.");
            }

            if (levelReach < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(levelReach), levelReach, "Negatif olamaz.");
            }

            LoadRadius = loadRadius;
            LevelReach = levelReach;
            AdjacentLevelRadius = adjacentLevelRadius;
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

        /// <summary>
        /// Çok katlı sürüm: merkezin katında LoadRadius, LevelReach kadar üst ve alt katta
        /// AdjacentLevelRadius yüklenir. UnloadMargin iki yarıçapa da eklenir; daha uzak katlar hemen boşaltılır.
        /// Sıra deterministiktir: uzaklık, kat farkı, kat, X, Y.
        /// </summary>
        public void Plan(
            LevelChunkCoord center, HashSet<LevelChunkCoord> isLoaded,
            List<LevelChunkCoord> toLoad, List<LevelChunkCoord> toUnload)
        {
            if (isLoaded == null) throw new ArgumentNullException(nameof(isLoaded));
            if (toLoad == null) throw new ArgumentNullException(nameof(toLoad));
            if (toUnload == null) throw new ArgumentNullException(nameof(toUnload));

            toLoad.Clear();
            toUnload.Clear();

            for (int levelOffset = -LevelReach; levelOffset <= LevelReach; levelOffset++)
            {
                int level = center.Level + levelOffset;
                if (level < 0) continue;

                int radius = levelOffset == 0 ? LoadRadius : AdjacentLevelRadius;
                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        var coord = new LevelChunkCoord(level, center.Chunk.X + dx, center.Chunk.Y + dy);
                        if (!isLoaded.Contains(coord)) toLoad.Add(coord);
                    }
                }
            }

            foreach (LevelChunkCoord coord in isLoaded)
            {
                if (ShouldUnload(center, coord)) toUnload.Add(coord);
            }

            nearestLevelFirst.Center = center;
            toLoad.Sort(nearestLevelFirst);
            farthestLevelFirst.Center = center;
            toUnload.Sort(farthestLevelFirst);
        }

        private bool ShouldUnload(LevelChunkCoord center, LevelChunkCoord coord)
        {
            int levelDistance = Math.Abs(coord.Level - center.Level);
            if (levelDistance > LevelReach) return true;

            int radius = levelDistance == 0 ? LoadRadius : AdjacentLevelRadius;
            return ChebyshevDistance(center.Chunk, coord.Chunk) > (long)radius + UnloadMargin;
        }

        private static long ChebyshevDistance(ChunkCoord a, ChunkCoord b)
        {
            // long: uç koordinatlarda taşma olmasın.
            return Math.Max(Math.Abs((long)a.X - b.X), Math.Abs((long)a.Y - b.Y));
        }

        private sealed class LevelDistanceComparer : IComparer<LevelChunkCoord>
        {
            private readonly int direction;

            public LevelChunkCoord Center { get; set; }

            // direction: 1 = yakından uzağa, -1 = uzaktan yakına.
            public LevelDistanceComparer(int direction)
            {
                this.direction = direction;
            }

            public int Compare(LevelChunkCoord a, LevelChunkCoord b)
            {
                int byDistance = WeightedDistance(a).CompareTo(WeightedDistance(b));
                if (byDistance != 0) return byDistance * direction;

                int byLevelDistance = LevelDistance(a).CompareTo(LevelDistance(b));
                if (byLevelDistance != 0) return byLevelDistance * direction;

                int byLevel = a.Level.CompareTo(b.Level);
                if (byLevel != 0) return byLevel;

                int byX = a.Chunk.X.CompareTo(b.Chunk.X);
                return byX != 0 ? byX : a.Chunk.Y.CompareTo(b.Chunk.Y);
            }

            private int LevelDistance(LevelChunkCoord coord) => Math.Abs(coord.Level - Center.Level);

            private double WeightedDistance(LevelChunkCoord coord)
            {
                double dx = (double)coord.Chunk.X - Center.Chunk.X;
                double dy = (double)coord.Chunk.Y - Center.Chunk.Y;
                double dl = LevelDistance(coord);
                return dx * dx + dy * dy + dl * dl * LevelDistanceWeight;
            }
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
