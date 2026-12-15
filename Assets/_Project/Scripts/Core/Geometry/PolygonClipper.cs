using System;

namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>
    /// Dışbükey çokgeni yarı açık [min, max) kutusuna kırpar (Sutherland-Hodgman, 6 düzlem).
    /// Tamponlarını yeniden kullanır; thread-safe değildir.
    /// </summary>
    public sealed class PolygonClipper
    {
        // Bundan küçük kalan parça (metrekare) yüz değil, yalnızca değme çizgisidir.
        private const double MinArea = 1e-9;

        private Vec3[] source = new Vec3[64];
        private Vec3[] target = new Vec3[64];

        /// <summary>Son kırpmanın sonucu; yalnızca dönen sayı kadar elemanı geçerlidir.</summary>
        public Vec3[] Result => source;

        /// <returns>Kalan köşe sayısı; yüzün bu bölgede payı yoksa 0.</returns>
        public int Clip(Vec3[] polygon, int count, Aabb region)
        {
            if (IsOutside(polygon, count, region)) return 0;

            // Her düzlem en çok bir köşe ekler.
            if (source.Length < count + 6)
            {
                source = new Vec3[(count + 6) * 2];
                target = new Vec3[(count + 6) * 2];
            }

            Array.Copy(polygon, source, count);
            for (int axis = 0; axis < 3 && count > 0; axis++)
            {
                double min = Get(region.Min, axis);
                double max = Get(region.Max, axis);
                if (LiesOnPlane(count, axis, max)) return 0; // Üst sınırdaki yüz komşu chunk'ındır.

                count = ClipAgainst(count, axis, min, 1.0);
                count = ClipAgainst(count, axis, max, -1.0);
            }

            return count >= 3 && HasArea(count) ? count : 0;
        }

        // Ucuz ön eleme: çokgenin tamamı bir düzlemin dışında mı?
        private static bool IsOutside(Vec3[] polygon, int count, Aabb region)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                double min = Get(region.Min, axis);
                double max = Get(region.Max, axis);
                bool allBelow = true;
                bool allAbove = true;
                for (int i = 0; i < count; i++)
                {
                    double value = Get(polygon[i], axis);
                    allBelow &= value < min;
                    allAbove &= value >= max;
                }

                if (allBelow || allAbove) return true;
            }

            return false;
        }

        private bool LiesOnPlane(int count, int axis, double plane)
        {
            for (int i = 0; i < count; i++)
            {
                if (Get(source[i], axis) != plane) return false;
            }

            return true;
        }

        // sign = 1: değer >= düzlem olan taraf kalır; -1: değer <= düzlem olan taraf.
        private int ClipAgainst(int count, int axis, double plane, double sign)
        {
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                Vec3 current = source[i];
                Vec3 next = source[i + 1 < count ? i + 1 : 0];
                double a = (Get(current, axis) - plane) * sign;
                double b = (Get(next, axis) - plane) * sign;
                if (a >= 0.0) target[kept++] = current;
                if ((a > 0.0 && b < 0.0) || (a < 0.0 && b > 0.0)) target[kept++] = Intersect(current, next, axis, plane);
            }

            (source, target) = (target, source);
            return kept;
        }

        // Kenarın iki ucu hep aynı sırayla kullanılır: düzlemin iki yanındaki chunk'lar ve kenarı
        // paylaşan iki yüz aynı noktayı bulur, arada çatlak kalmaz.
        private static Vec3 Intersect(Vec3 a, Vec3 b, int axis, double plane)
        {
            if (IsAfter(a, b)) (a, b) = (b, a);

            double t = (plane - Get(a, axis)) / (Get(b, axis) - Get(a, axis));
            return new Vec3(
                axis == 0 ? plane : a.X + (b.X - a.X) * t,
                axis == 1 ? plane : a.Y + (b.Y - a.Y) * t,
                axis == 2 ? plane : a.Z + (b.Z - a.Z) * t);
        }

        private static bool IsAfter(Vec3 a, Vec3 b)
        {
            if (a.X != b.X) return a.X > b.X;
            if (a.Y != b.Y) return a.Y > b.Y;
            return a.Z > b.Z;
        }

        private bool HasArea(int count)
        {
            Vec3 area = default;
            for (int i = 2; i < count; i++) area += Vec3.Cross(source[i - 1] - source[0], source[i] - source[0]);
            return Vec3.Dot(area, area) > 4.0 * MinArea * MinArea;
        }

        private static double Get(Vec3 point, int axis) => axis == 0 ? point.X : axis == 1 ? point.Y : point.Z;
    }
}
