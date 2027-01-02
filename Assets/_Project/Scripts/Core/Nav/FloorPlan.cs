using System;
using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Nav
{
    /// <summary>
    /// Odanın yerinde yürüme denetimi: verilen yarıçaplı biri kapılar arasında gidebiliyor mu (0.25 m'lik ızgarada taşma)?
    /// Izgara kabadır, yanlışı hep güvenli yöndedir: dar yolu yok sayabilir, olmayan yolu var saymaz.
    /// </summary>
    public sealed class FloorPlan
    {
        private const double Step = 0.25;

        // Kapının içi, kapıya bu kadar yakın ilk serbest noktadan sayılır.
        private const double Reach = 0.5;

        private byte[] cells = Array.Empty<byte>();
        private int[] queue = Array.Empty<int>();

        public bool Connects(in FloorBox inner, IReadOnlyList<FloorBox> boxes, IReadOnlyList<FloorPoint> doors, double radius)
        {
            int nx = (int)((inner.MaxX - inner.MinX) / Step) + 1, nz = (int)((inner.MaxZ - inner.MinZ) / Step) + 1, size = nx * nz;
            if (cells.Length < size)
            {
                cells = new byte[size];
                queue = new int[size];
            }

            for (int i = 0; i < nx; i++)
            {
                double x = inner.MinX + i * Step;
                for (int k = 0; k < nz; k++) cells[i * nz + k] = IsFree(inner, boxes, radius, x, inner.MinZ + k * Step) ? (byte)1 : (byte)0;
            }

            if (doors.Count == 0) return true;
            int start = NodeAt(inner, nx, nz, doors[0]);
            if (start < 0) return false;

            int head = 0, tail = 0;
            cells[start] = 2;
            queue[tail++] = start;
            while (head < tail)
            {
                int at = queue[head++], i = at / nz, k = at % nz;
                if (i > 0) Visit(at - nz);
                if (i < nx - 1) Visit(at + nz);
                if (k > 0) Visit(at - 1);
                if (k < nz - 1) Visit(at + 1);
            }

            for (int d = 1; d < doors.Count; d++)
            {
                int node = NodeAt(inner, nx, nz, doors[d]);
                if (node < 0 || cells[node] != 2) return false;
            }

            return true;

            void Visit(int next)
            {
                if (cells[next] != 1) return;
                cells[next] = 2;
                queue[tail++] = next;
            }
        }

        private int NodeAt(in FloorBox inner, int nx, int nz, in FloorPoint door)
        {
            int best = -1;
            double least = Reach * Reach;
            int ci = (int)((door.X - inner.MinX) / Step), ck = (int)((door.Z - inner.MinZ) / Step);
            for (int i = Math.Max(0, ci - 2); i <= Math.Min(nx - 1, ci + 3); i++)
            {
                for (int k = Math.Max(0, ck - 2); k <= Math.Min(nz - 1, ck + 3); k++)
                {
                    if (cells[i * nz + k] == 0) continue;
                    double dx = inner.MinX + i * Step - door.X, dz = inner.MinZ + k * Step - door.Z, squared = dx * dx + dz * dz;
                    if (squared > least) continue;
                    least = squared;
                    best = i * nz + k;
                }
            }

            return best;
        }

        private static bool IsFree(in FloorBox inner, IReadOnlyList<FloorBox> boxes, double radius, double x, double z)
        {
            if (x < inner.MinX + radius || x > inner.MaxX - radius || z < inner.MinZ + radius || z > inner.MaxZ - radius) return false;
            for (int i = 0; i < boxes.Count; i++)
            {
                FloorBox b = boxes[i];
                double dx = Math.Max(0.0, Math.Max(b.MinX - x, x - b.MaxX)), dz = Math.Max(0.0, Math.Max(b.MinZ - z, z - b.MaxZ));
                if (dx * dx + dz * dz < radius * radius) return false;
            }

            return true;
        }
    }
}
