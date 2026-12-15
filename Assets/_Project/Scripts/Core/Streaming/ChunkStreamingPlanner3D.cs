using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Streaming
{
    /// <summary>
    /// 3 boyutlu chunk'lar için yükleme/boşaltma planı. Yatay ve dikey yarıçap ayrıdır; unloadMargin
    /// ikisine de eklenir (histerezis). Sonuç ve sırası yalnızca girdilere bağlıdır.
    /// </summary>
    public sealed class ChunkStreamingPlanner3D
    {
        private readonly RingComparer nearestFirst = new RingComparer(1);
        private readonly RingComparer farthestFirst = new RingComparer(-1);

        public int LoadRadius { get; }
        public int VerticalRadius { get; }
        public int UnloadMargin { get; }

        public ChunkStreamingPlanner3D(int loadRadius, int verticalRadius, int unloadMargin)
        {
            if (loadRadius < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(loadRadius), loadRadius, "En az 1 olmalı.");
            }

            if (verticalRadius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(verticalRadius), verticalRadius, "Negatif olamaz.");
            }

            if (unloadMargin < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(unloadMargin), unloadMargin, "Negatif olamaz.");
            }

            LoadRadius = loadRadius;
            VerticalRadius = verticalRadius;
            UnloadMargin = unloadMargin;
        }

        /// <summary>
        /// Listeleri temizleyip doldurur. toLoad halka halka yakından uzağa (önce merkez, sonra çevresindeki
        /// 3x3x3), toUnload uzaktan yakına sıralıdır; eşitlikte önce küçük Y, sonra Z, sonra X gelir.
        /// </summary>
        public void Plan(
            Chunk3Coord center, HashSet<Chunk3Coord> isLoaded, List<Chunk3Coord> toLoad, List<Chunk3Coord> toUnload)
        {
            if (isLoaded == null) throw new ArgumentNullException(nameof(isLoaded));
            if (toLoad == null) throw new ArgumentNullException(nameof(toLoad));
            if (toUnload == null) throw new ArgumentNullException(nameof(toUnload));

            toLoad.Clear();
            toUnload.Clear();
            for (int dy = -VerticalRadius; dy <= VerticalRadius; dy++)
            {
                for (int dz = -LoadRadius; dz <= LoadRadius; dz++)
                {
                    for (int dx = -LoadRadius; dx <= LoadRadius; dx++)
                    {
                        var coord = new Chunk3Coord(center.X + dx, center.Y + dy, center.Z + dz);
                        if (!isLoaded.Contains(coord)) toLoad.Add(coord);
                    }
                }
            }

            foreach (Chunk3Coord coord in isLoaded)
            {
                if (!IsInKeepRange(center, coord)) toUnload.Add(coord);
            }

            // HashSet'in gezilme sırası garanti değildir; sıralama sonucu deterministik yapar.
            nearestFirst.Center = center;
            toLoad.Sort(nearestFirst);
            farthestFirst.Center = center;
            toUnload.Sort(farthestFirst);
        }

        /// <summary>Chunk yükleme sınırı artı histerezis payı içinde mi? Değilse boşaltılır.</summary>
        public bool IsInKeepRange(Chunk3Coord center, Chunk3Coord coord) =>
            HorizontalDistance(center, coord) <= (long)LoadRadius + UnloadMargin &&
            VerticalDistance(center, coord) <= (long)VerticalRadius + UnloadMargin;

        // long: uç koordinatlarda taşma olmasın.
        private static long HorizontalDistance(Chunk3Coord a, Chunk3Coord b) =>
            Math.Max(Math.Abs((long)a.X - b.X), Math.Abs((long)a.Z - b.Z));

        private static long VerticalDistance(Chunk3Coord a, Chunk3Coord b) => Math.Abs((long)a.Y - b.Y);

        /// <summary>Plan'daki yükleme sırası: halka, uzaklık, Y, Z, X.</summary>
        internal static int CompareNearestFirst(Chunk3Coord center, Chunk3Coord a, Chunk3Coord b)
        {
            int byRing = Ring(center, a).CompareTo(Ring(center, b));
            return byRing != 0 ? byRing : CompareInRing(center, a, b, 1);
        }

        private static int CompareInRing(Chunk3Coord center, Chunk3Coord a, Chunk3Coord b, int direction)
        {
            int byDistance = SquaredDistance(center, a).CompareTo(SquaredDistance(center, b));
            if (byDistance != 0) return byDistance * direction;

            int byY = a.Y.CompareTo(b.Y);
            if (byY != 0) return byY;

            int byZ = a.Z.CompareTo(b.Z);
            return byZ != 0 ? byZ : a.X.CompareTo(b.X);
        }

        private static long Ring(Chunk3Coord center, Chunk3Coord coord) =>
            Math.Max(HorizontalDistance(coord, center), VerticalDistance(coord, center));

        private static double SquaredDistance(Chunk3Coord center, Chunk3Coord coord)
        {
            double dx = (double)coord.X - center.X;
            double dy = (double)coord.Y - center.Y;
            double dz = (double)coord.Z - center.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        private sealed class RingComparer : IComparer<Chunk3Coord>
        {
            private readonly int direction;

            public Chunk3Coord Center { get; set; }

            // direction: 1 = yakından uzağa, -1 = uzaktan yakına.
            public RingComparer(int direction)
            {
                this.direction = direction;
            }

            public int Compare(Chunk3Coord a, Chunk3Coord b)
            {
                int byRing = Ring(Center, a).CompareTo(Ring(Center, b));
                return byRing != 0 ? byRing * direction : CompareInRing(Center, a, b, direction);
            }
        }
    }
}
