using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Nav;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bütün takipçilerin ortak bilgisi (DESIGN.md bölüm 24): oyuncudan ağ üzerinden uzaklık alanı ve oyuncunun izi.
    /// Karede sayılı düğüm işler; dururken bellek ayrılmaz.
    /// </summary>
    internal sealed class StalkerField
    {
        public const float Range = 130f;

        /// <summary>Oyun başında ayrılan düğüm sayısı: diziler oyun sırasında seyrek büyür.</summary>
        public const int Capacity = 16384;
        private const float Every = 0.25f, Jump = 5f;
        private const int Nodes = 48, TrailSize = 256;

        private readonly NavGraph graph;
        private readonly int[] trail = new int[TrailSize];
        private readonly double[] trailAt = new double[TrailSize];
        private NavSearch field, next;
        private int trailCount;
        private float wait;
        private double walked;
        private Vector3 last;
        private bool hasPlayer;

        public StalkerField(NavGraph graph)
        {
            this.graph = graph;
            field = new NavSearch(graph);
            next = new NavSearch(graph);
            field.Reserve(Capacity);
            next.Reserve(Capacity);
        }

        /// <summary>Oyuncu ağda ve uzaklıklar hazır.</summary>
        public bool IsReady { get; private set; }

        /// <summary>Her kopuşta (noclip, düşüş, ayak, ışınlanma) artar: takipçiler yanına taşınır.</summary>
        public int Breaks { get; private set; }

        public void Tick(float deltaTime, in StalkerView view)
        {
            IsReady = false;
            if (view.IsPaused)
            {
                if (hasPlayer) Break();
                hasPlayer = false;
                return;
            }

            int player = graph.Nearest(view.Cell, ToVec(view.Position));
            if (player < 0) return;

            Record(player, view.Position);
            wait -= deltaTime;
            if (next.State == NavSearchState.Running) next.Step(Nodes);
            else if (wait <= 0f && (field.State != NavSearchState.Found || field.Start != player || field.GraphVersion != graph.Version))
            {
                next.Begin(player, -1, Range);
                next.Step(Nodes);
                wait = Every;
            }

            if (next.State == NavSearchState.Found)
            {
                (field, next) = (next, field);
                next.Cancel();
            }

            IsReady = field.State == NavSearchState.Found;
        }

        // Eski uzaklıklar artık yanlıştır.
        private void Break()
        {
            Breaks++;
            field.Cancel();
            next.Cancel();
            wait = 0f;
        }

        // Oyuncunun geçtiği düğümler ve o ana kadar yürüdüğü yol.
        private void Record(int node, Vector3 at)
        {
            float moved = hasPlayer ? Vector3.Distance(at, last) : 0f;
            if (moved > Jump) Break();
            if (!hasPlayer || moved > Jump)
            {
                trailCount = 0;
                walked = 0.0;
                moved = 0f;
            }

            hasPlayer = true;
            last = at;
            walked += moved;
            if (trailCount > 0 && trail[(trailCount - 1) % TrailSize] == node) return;

            trail[trailCount % TrailSize] = node;
            trailAt[trailCount % TrailSize] = walked;
            trailCount++;
        }

        public double DistanceTo(int node) => field.DistanceTo(node);

        public int NodeAt(int index) => field.SettledAt(index);

        /// <summary>Uzaklığı [least, most] olan düğümlerin sıra aralığı (yakından uzağa sıralıdırlar).</summary>
        public void GetRange(double least, double most, out int first, out int count)
        {
            first = LowerBound(least);
            count = LowerBound(most) - first;
        }

        private int LowerBound(double distance)
        {
            int low = 0, high = field.SettledCount;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (field.DistanceTo(field.SettledAt(middle)) < distance) low = middle + 1;
                else high = middle;
            }

            return low;
        }

        /// <summary>Oyuncunun en az behind metre önce geçtiği ve free'nin kabul ettiği en yeni düğüm; yoksa -1.</summary>
        public int TrailNode(double behind, double least, StalkerBrain asker)
        {
            for (int i = trailCount - 1; i >= 0 && i > trailCount - TrailSize; i--)
            {
                int node = trail[i % TrailSize];
                if (walked - trailAt[i % TrailSize] >= behind && DistanceTo(node) >= least && !double.IsInfinity(DistanceTo(node)) && asker.IsGoalFree(node)) return node;
            }

            return -1;
        }

        public static Vec3 ToVec(Vector3 v) => new Vec3(v.x, v.y, v.z);
    }
}
