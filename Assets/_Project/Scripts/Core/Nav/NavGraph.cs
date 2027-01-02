using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Nav
{
    /// <summary>
    /// Yürünebilir noktaların ağı (DESIGN.md bölüm 24): düğümler ve iki yönlü, düz, metre cinsinden kenarlar. Yalnızca
    /// büyür; düğüm ve kenar silinmez. Kimin ekleyeceğini NavGraphBuilder bilir.
    /// </summary>
    public sealed class NavGraph
    {
        private Vec3[] positions = new Vec3[256];
        private ulong[] cells = new ulong[256];
        private NavNodeKind[] kinds = new NavNodeKind[256];
        private int[] first = new int[256];
        private int[] edgeTo = new int[1024], edgeNext = new int[1024];
        private double[] edgeLength = new double[1024];

        // Hücrenin düğümleri art ardadır: başı ve sayısı.
        private readonly Dictionary<ulong, (int Start, int Count)> ranges = new Dictionary<ulong, (int, int)>();

        public int NodeCount { get; private set; }

        /// <summary>Yönlü kenar sayısı (her bağlantı iki).</summary>
        public int EdgeCount { get; private set; }

        /// <summary>Her değişiklikte artar.</summary>
        public int Version { get; private set; }

        public Vec3 PositionOf(int node) => positions[node];
        public NavNodeKind KindOf(int node) => kinds[node];

        /// <summary>Düğümün hücresi; kapı eşiğinde kapının sahibi olan taraf.</summary>
        public ulong CellOf(int node) => cells[node];

        /// <summary>Düğümün ilk kenarı; yoksa -1. Sonrakiler NextEdge ile.</summary>
        public int FirstEdge(int node) => first[node];
        public int NextEdge(int edge) => edgeNext[edge];
        public int EdgeTarget(int edge) => edgeTo[edge];
        public double EdgeLength(int edge) => edgeLength[edge];

        public int AddNode(in Vec3 position, NavNodeKind kind, ulong cell)
        {
            if (NodeCount == positions.Length)
            {
                int size = NodeCount * 2;
                Array.Resize(ref positions, size);
                Array.Resize(ref cells, size);
                Array.Resize(ref kinds, size);
                Array.Resize(ref first, size);
            }

            int node = NodeCount++;
            positions[node] = position;
            cells[node] = cell;
            kinds[node] = kind;
            first[node] = -1;
            Version++;
            return node;
        }

        public void Connect(int a, int b)
        {
            if (a == b) return;

            Vec3 d = positions[b] - positions[a];
            double length = Math.Sqrt(Vec3.Dot(d, d));
            AddEdge(a, b, length);
            AddEdge(b, a, length);
            Version++;
        }

        public void SetRange(ulong cell, int start, int count) => ranges[cell] = (start, count);

        /// <summary>Hücre ağda mı ve hangi düğümleri var?</summary>
        public bool TryGetRange(ulong cell, out int start, out int count)
        {
            bool found = ranges.TryGetValue(cell, out (int Start, int Count) range);
            start = range.Start;
            count = range.Count;
            return found;
        }

        /// <summary>Hücrede noktaya en yakın düğüm; yoksa -1. Yükseklik farkı ağır sayılır (merdivende doğru kol).</summary>
        public int Nearest(ulong cell, in Vec3 at)
        {
            if (!TryGetRange(cell, out int start, out int count)) return -1;

            int best = -1;
            double least = double.MaxValue;
            for (int i = start; i < start + count; i++)
            {
                Vec3 d = positions[i] - at;
                double squared = d.X * d.X + 9.0 * d.Y * d.Y + d.Z * d.Z;
                if (squared >= least) continue;
                least = squared;
                best = i;
            }

            return best;
        }

        private void AddEdge(int from, int to, double length)
        {
            if (EdgeCount == edgeTo.Length)
            {
                int size = EdgeCount * 2;
                Array.Resize(ref edgeTo, size);
                Array.Resize(ref edgeNext, size);
                Array.Resize(ref edgeLength, size);
            }

            int edge = EdgeCount++;
            edgeTo[edge] = to;
            edgeLength[edge] = length;
            edgeNext[edge] = first[from];
            first[from] = edge;
        }
    }
}
