using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Nav
{
    /// <summary>
    /// Ağda parça parça arama: hedefliyse A*, hedefsizse (goal = -1) başlangıçtan limit metreye kadar bütün uzaklıklar.
    /// Step en çok verilen sayıda düğüm açar, kalan iş sonraki karede sürer. Diziler yalnızca ağ büyüyünce büyür; dururken
    /// bellek ayrılmaz.
    /// </summary>
    public sealed class NavSearch
    {
        private readonly NavGraph graph;
        private double[] cost = Array.Empty<double>(), priority = Array.Empty<double>();
        private int[] parent = Array.Empty<int>(), seen = Array.Empty<int>(), closed = Array.Empty<int>(), slotOf = Array.Empty<int>();
        private int[] heap = Array.Empty<int>(), settled = Array.Empty<int>();
        private int heapCount, stamp;
        private double limit, blockRadius;
        private Vec3 blockCenter;

        public NavSearch(NavGraph graph) => this.graph = graph ?? throw new ArgumentNullException(nameof(graph));

        public NavSearchState State { get; private set; }
        public int Start { get; private set; } = -1;
        public int Goal { get; private set; } = -1;

        /// <summary>Aramanın başladığı andaki ağ sürümü.</summary>
        public int GraphVersion { get; private set; }

        /// <summary>Uzaklığı kesinleşen düğümler, yakından uzağa.</summary>
        public int SettledCount { get; private set; }
        public int SettledAt(int index) => settled[index];

        /// <param name="goal">-1: hedefsiz (uzaklık alanı).</param>
        /// <param name="limit">Bundan uzağa gidilmez (metre).</param>
        /// <param name="blockRadius">Merkeze bundan yakın düğümlere girilmez (0: engel yok). Başlangıç serbesttir.</param>
        public void Begin(int start, int goal, double limit, in Vec3 blockCenter = default, double blockRadius = 0.0)
        {
            Reserve();
            stamp++;
            heapCount = 0;
            SettledCount = 0;
            Start = start;
            Goal = goal;
            this.limit = limit;
            this.blockCenter = blockCenter;
            this.blockRadius = blockRadius;
            GraphVersion = graph.Version;
            State = NavSearchState.Running;
            cost[start] = 0.0;
            parent[start] = -1;
            seen[start] = stamp;
            priority[start] = Estimate(start);
            Push(start);
        }

        public void Cancel() => State = NavSearchState.Idle;

        /// <summary>En çok maxNodes düğüm açar; açılan sayısını döner.</summary>
        public int Step(int maxNodes)
        {
            int opened = 0;
            while (State == NavSearchState.Running && opened < maxNodes)
            {
                if (heapCount == 0)
                {
                    State = Goal < 0 ? NavSearchState.Found : NavSearchState.Failed;
                    break;
                }

                int node = Pop();
                closed[node] = stamp;
                settled[SettledCount++] = node;
                opened++;
                if (node == Goal)
                {
                    State = NavSearchState.Found;
                    break;
                }

                for (int edge = graph.FirstEdge(node); edge >= 0; edge = graph.NextEdge(edge))
                {
                    int next = graph.EdgeTarget(edge);

                    // Arama sürerken ağa eklenen düğüm bu aramada yoktur.
                    if (next >= seen.Length || closed[next] == stamp || IsBlocked(next)) continue;

                    double length = cost[node] + graph.EdgeLength(edge);
                    if (length > limit || seen[next] == stamp && length >= cost[next]) continue;

                    cost[next] = length;
                    parent[next] = node;
                    priority[next] = length + Estimate(next);
                    if (seen[next] == stamp) Up(slotOf[next]);
                    else
                    {
                        seen[next] = stamp;
                        Push(next);
                    }
                }
            }

            return opened;
        }

        /// <summary>Düğümün başlangıca uzaklığı (metre); henüz ya da hiç ulaşılmadıysa sonsuz.</summary>
        public double DistanceTo(int node) =>
            node >= 0 && node < closed.Length && closed[node] == stamp && stamp > 0 ? cost[node] : double.PositiveInfinity;

        /// <summary>Bulunan yol, başlangıçtan hedefe (liste temizlenip doldurulur).</summary>
        public void GetPath(List<int> output)
        {
            output.Clear();
            if (State != NavSearchState.Found || Goal < 0) return;

            for (int node = Goal; node >= 0; node = parent[node]) output.Add(node);
            output.Reverse();
        }

        private bool IsBlocked(int node)
        {
            if (blockRadius <= 0.0) return false;
            Vec3 d = graph.PositionOf(node) - blockCenter;
            return Vec3.Dot(d, d) < blockRadius * blockRadius;
        }

        // Kuş uçuşu uzaklık hiçbir zaman yoldan uzun değildir: bulunan yol en kısadır.
        private double Estimate(int node)
        {
            if (Goal < 0) return 0.0;
            Vec3 d = graph.PositionOf(Goal) - graph.PositionOf(node);
            return Math.Sqrt(Vec3.Dot(d, d));
        }

        private void Reserve() => Reserve(graph.NodeCount);

        /// <summary>Dizileri en az nodes düğüme büyütür (önceden çağrılırsa arama sırasında bellek ayrılmaz).</summary>
        public void Reserve(int nodes)
        {
            if (nodes <= cost.Length) return;

            int size = Math.Max(256, cost.Length);
            while (size < nodes) size *= 2;
            Array.Resize(ref cost, size);
            Array.Resize(ref priority, size);
            Array.Resize(ref parent, size);
            Array.Resize(ref seen, size);
            Array.Resize(ref closed, size);
            Array.Resize(ref slotOf, size);
            Array.Resize(ref heap, size);
            Array.Resize(ref settled, size);
        }

        // Eşitlikte küçük düğüm önce: sonuç hep aynı.
        private bool Before(int a, int b) => priority[a] < priority[b] || priority[a] == priority[b] && a < b;

        private void Push(int node)
        {
            heap[heapCount] = node;
            slotOf[node] = heapCount;
            Up(heapCount++);
        }

        private int Pop()
        {
            int top = heap[0];
            int last = heap[--heapCount];
            if (heapCount > 0)
            {
                heap[0] = last;
                slotOf[last] = 0;
                Down(0);
            }

            return top;
        }

        private void Up(int i)
        {
            int node = heap[i];
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (!Before(node, heap[up])) break;
                heap[i] = heap[up];
                slotOf[heap[i]] = i;
                i = up;
            }

            heap[i] = node;
            slotOf[node] = i;
        }

        private void Down(int i)
        {
            int node = heap[i];
            while (true)
            {
                int child = 2 * i + 1;
                if (child >= heapCount) break;
                if (child + 1 < heapCount && Before(heap[child + 1], heap[child])) child++;
                if (!Before(heap[child], node)) break;
                heap[i] = heap[child];
                slotOf[heap[i]] = i;
                i = child;
            }

            heap[i] = node;
            slotOf[node] = i;
        }
    }
}
