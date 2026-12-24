using System;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Çarpışma denetimi için kaba, tamsayı (1/16 m, site merkezine göre) şekil: dışbükey dörtgen ya da daire,
    /// artı Y aralığı. Gerçek köşeler double'dır; bu şekil onları en çok birkaç birim yanılır, kararlar ise
    /// yalnızca bundan çıkar (float trigonometri yok). Denetimler 1 m boşlukla yapıldığı için güvenlidir.
    /// </summary>
    public readonly struct ReservedShape
    {
        private const int Corners = 4;

        private readonly long[] xs;
        private readonly long[] zs;

        public bool IsCircle { get; }
        public long CenterX { get; }
        public long CenterZ { get; }
        public long Radius { get; }

        /// <summary>Alt ve üst sınır (1/16 m), plakalar dahil.</summary>
        public int Bottom { get; }
        public int Top { get; }

        private ReservedShape(bool isCircle, long centerX, long centerZ, long radius, long[] xs, long[] zs, int bottom, int top)
        {
            IsCircle = isCircle;
            CenterX = centerX;
            CenterZ = centerZ;
            Radius = radius;
            this.xs = xs;
            this.zs = zs;
            Bottom = bottom;
            Top = top;
        }

        /// <summary>Merkezi çevresinde angle derece dönmüş dikdörtgen; halfAlong dönmüş X boyuncadır.</summary>
        public static ReservedShape Box(long centerX, long centerZ, long halfAlong, long halfAcross, int angle, int bottom, int top)
        {
            int cos = IntTrig.Cos(angle);
            int sin = IntTrig.Sin(angle);
            var xs = new long[Corners];
            var zs = new long[Corners];
            for (int i = 0; i < Corners; i++)
            {
                long a = i == 1 || i == 2 ? halfAlong : -halfAlong;
                long b = i >= 2 ? halfAcross : -halfAcross;
                xs[i] = centerX + IntTrig.Scale(a, cos) - IntTrig.Scale(b, sin);
                zs[i] = centerZ + IntTrig.Scale(a, sin) + IntTrig.Scale(b, cos);
            }

            return new ReservedShape(false, centerX, centerZ, 0, xs, zs, bottom, top);
        }

        public static ReservedShape Circle(long centerX, long centerZ, long radius, int bottom, int top) =>
            new ReservedShape(true, centerX, centerZ, radius, null, null, bottom, top);

        /// <summary>İki şekil arasında gap'ten az boşluk var mı (XZ'de ve Y'de birlikte)?</summary>
        public bool Overlaps(in ReservedShape other, long gap)
        {
            if (Top + gap <= other.Bottom || other.Top + gap <= Bottom) return false;
            if (IsCircle && other.IsCircle)
            {
                long dx = CenterX - other.CenterX;
                long dz = CenterZ - other.CenterZ;
                long reach = Radius + other.Radius + gap;
                return dx * dx + dz * dz < reach * reach;
            }

            if (IsCircle) return other.Overlaps(this, gap);

            // Ayıran eksen: iki dörtgenin kenar normalleri (daireyle: dörtgenin normalleri + en yakın köşe).
            for (int i = 0; i < Corners; i++)
            {
                if (Separates(this, other, xs[(i + 1) % Corners] - xs[i], zs[(i + 1) % Corners] - zs[i], gap, true)) return false;
            }

            if (other.IsCircle)
            {
                int nearest = 0;
                long best = long.MaxValue;
                for (int i = 0; i < Corners; i++)
                {
                    long dx = xs[i] - other.CenterX;
                    long dz = zs[i] - other.CenterZ;
                    if (dx * dx + dz * dz < best) (best, nearest) = (dx * dx + dz * dz, i);
                }

                return !Separates(this, other, xs[nearest] - other.CenterX, zs[nearest] - other.CenterZ, gap, false);
            }

            for (int i = 0; i < Corners; i++)
            {
                int j = (i + 1) % Corners;
                if (Separates(this, other, other.xs[j] - other.xs[i], other.zs[j] - other.zs[i], gap, true)) return false;
            }

            return true;
        }

        /// <summary>Şekil, merkezi orijinde olan ve yarı kenarı half olan karenin içinde mi?</summary>
        public bool IsInsideSquare(long half)
        {
            if (IsCircle)
            {
                return Math.Abs(CenterX) + Radius <= half && Math.Abs(CenterZ) + Radius <= half;
            }

            for (int i = 0; i < Corners; i++)
            {
                if (Math.Abs(xs[i]) > half || Math.Abs(zs[i]) > half) return false;
            }

            return true;
        }

        // Verilen eksen (kenar yönü verilirse onun dik açısı) iki şekli en az gap kadar ayırıyor mu?
        private static bool Separates(in ReservedShape a, in ReservedShape b, long dx, long dz, long gap, bool isEdge)
        {
            long nx = isEdge ? dz : dx;
            long nz = isEdge ? -dx : dz;
            long length = StructureUnits.SquareRoot(nx * nx + nz * nz);
            if (length == 0) return false;

            a.Project(nx, nz, length, out long minA, out long maxA);
            b.Project(nx, nz, length, out long minB, out long maxB);
            long margin = gap * length;
            return minB - maxA >= margin || minA - maxB >= margin;
        }

        private void Project(long nx, long nz, long length, out long min, out long max)
        {
            if (IsCircle)
            {
                long center = CenterX * nx + CenterZ * nz;
                min = center - Radius * length;
                max = center + Radius * length;
                return;
            }

            min = long.MaxValue;
            max = long.MinValue;
            for (int i = 0; i < Corners; i++)
            {
                long d = xs[i] * nx + zs[i] * nz;
                if (d < min) min = d;
                if (d > max) max = d;
            }
        }
    }
}
