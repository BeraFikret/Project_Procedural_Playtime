using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Zemindeki su: birbirine değen birikintilerin TEK şekli. Her birikinti (blob) bir merkez ve çevresindeki kenar
    /// noktalarıdır; şekil bunların birleşimidir, bu yüzden aynı yerde iki su yüzeyi olmaz. Değişmez.
    /// </summary>
    public sealed class KitWater
    {
        // Kenarları bu orana kadar yaklaşan iki birikinti birleşir (1: tam değme).
        private const double TouchRatio = 1.08, TouchStep = 0.08;

        public readonly struct Blob
        {
            public Blob(Vec3 center, Vec3[] rim)
            {
                Center = center;
                Rim = rim;
            }

            public Vec3 Center { get; }
            public Vec3[] Rim { get; }

            /// <summary>Noktanın merkezden kenara oranı: 0 merkezde, 1 kenarda.</summary>
            public double Ratio(double x, double z)
            {
                double px = x - Center.X, pz = z - Center.Z;
                for (int i = 0; i < Rim.Length; i++)
                {
                    Vec3 a = Rim[i], b = Rim[(i + 1) % Rim.Length];
                    double ax = a.X - Center.X, az = a.Z - Center.Z, bx = b.X - Center.X, bz = b.Z - Center.Z, area = ax * bz - az * bx;
                    if (Math.Abs(area) < 1e-12) continue;

                    // p = u a + v b; dilimin içindeyse oran u + v'dir.
                    double u = (px * bz - pz * bx) / area, v = (ax * pz - az * px) / area;
                    if (u >= -1e-9 && v >= -1e-9) return u + v;
                }

                return double.MaxValue;
            }
        }

        private readonly Blob[] blobs;

        public KitWater(Blob[] blobs, Vec3? drip = null)
        {
            this.blobs = blobs;
            Drip = drip;
            var area = new Aabb(blobs[0].Center, blobs[0].Center);
            foreach (Blob b in blobs) foreach (Vec3 p in b.Rim) area = Aabb.Union(area, new Aabb(p, p));
            Area = area;
        }

        public IReadOnlyList<Blob> Blobs => blobs;
        public Vec3 Center => blobs[0].Center;

        /// <summary>Üstünden damlayan borunun ya da kablonun altındaki nokta (yoksa null).</summary>
        public Vec3? Drip { get; }

        /// <summary>Suyun sınır kutusu (düz).</summary>
        public Aabb Area { get; }

        /// <summary>Noktanın en yakın birikintideki oranı: 1'den küçükse su son boyunda oradadır.</summary>
        public double Ratio(double x, double z)
        {
            double least = double.MaxValue;
            foreach (Blob b in blobs) least = Math.Min(least, b.Ratio(x, z));
            return least;
        }

        public bool Touches(KitWater other)
        {
            double x0 = Math.Max(Area.Min.X, other.Area.Min.X) - TouchStep, x1 = Math.Min(Area.Max.X, other.Area.Max.X) + TouchStep;
            double z0 = Math.Max(Area.Min.Z, other.Area.Min.Z) - TouchStep, z1 = Math.Min(Area.Max.Z, other.Area.Max.Z) + TouchStep;
            for (double x = x0; x <= x1; x += TouchStep)
            {
                for (double z = z0; z <= z1; z += TouchStep)
                {
                    if (Ratio(x, z) < TouchRatio && other.Ratio(x, z) < TouchRatio) return true;
                }
            }

            return false;
        }

        public KitWater Merge(KitWater other)
        {
            var all = new List<Blob>(blobs);
            all.AddRange(other.blobs);
            return new KitWater(all.ToArray());
        }

        public KitWater WithDrip(Vec3 at) => new KitWater(blobs, at);

        public override string ToString() => $"su {Center.X:F3},{Center.Z:F3} x{blobs.Length} {Area}";
    }
}
