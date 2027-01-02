using System;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Kit parçasının dünyadaki yeri. Turns: Y çevresinde çeyrek tur (Unity yönü: 0 -> +Z dışarı, 1 -> +X, 2 -> -Z, 3 -> -X).
    /// ScaleX boyunca ölçek (eksi ise ayna), Slope eğim: yerel y += x * Slope (dönme değil; dik ölçü sabit kalır).
    /// </summary>
    public readonly struct KitPlacement
    {
        public KitPlacement(KitPart part, Vec3 position, int turns, double scaleX = 1.0, double slope = 0.0, KitMount mount = KitMount.Upright, float yaw = 0f)
        {
            Yaw = yaw;
            Part = part;
            Position = position;
            Turns = turns & 3;
            ScaleX = (float)scaleX;
            Slope = (float)slope;
            Mount = mount;
        }

        public KitPart Part { get; }
        public Vec3 Position { get; }
        public int Turns { get; }
        public float ScaleX { get; }
        public float Slope { get; }
        public KitMount Mount { get; }

        /// <summary>Çeyrek tura ek küçük dönüş (derece, Unity'nin +Y yönü); yalnızca yerdeki eşyalarda.</summary>
        public float Yaw { get; }

        /// <summary>Parçanın +X ve +Z'sinin dünyadaki yönü, küçük dönüş dahil.</summary>
        public void GetAxes(out Vec3 ax, out Vec3 az)
        {
            ax = AxisX(Turns);
            az = AxisZ(Turns);
            if (Yaw == 0f) return;

            double a = Yaw * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
            Vec3 x = ax;
            ax = ax * c - az * s;
            az = az * c + x * s;
        }

        /// <summary>Duruşla birlikte modelin üç ekseni dünyada.</summary>
        public void GetBasis(out Vec3 x, out Vec3 y, out Vec3 z)
        {
            GetAxes(out Vec3 ax, out Vec3 az);
            KitItem.GetBasis(Mount, ax, az, out x, out y, out z);
        }

        /// <summary>Yerel +X'in dünyadaki yönü.</summary>
        public static Vec3 AxisX(int turns)
        {
            switch (turns & 3)
            {
                case 0: return new Vec3(1, 0, 0);
                case 1: return new Vec3(0, 0, -1);
                case 2: return new Vec3(-1, 0, 0);
                default: return new Vec3(0, 0, 1);
            }
        }

        /// <summary>Yerel +Z'nin (dışarının) dünyadaki yönü; tavana yatırılmamış parçada.</summary>
        public static Vec3 AxisZ(int turns) => AxisX(turns + 3);

        /// <summary>Dışarısı (x, z) yönü olan parçanın çeyrek turu.</summary>
        public static int TurnsFacing(double x, double z) => z > 0.5 ? 0 : x > 0.5 ? 1 : z < -0.5 ? 2 : 3;

        /// <summary>Yerel nokta (modelin metresi) dünyada; çizim matrisi bununla aynıdır.</summary>
        public Vec3 ToWorld(double x, double y, double z)
        {
            x *= ScaleX;
            y += x * Slope;
            GetAxes(out Vec3 ax, out Vec3 az);
            KitItem.GetBasis(Mount, ax, az, out Vec3 bx, out Vec3 by, out Vec3 bz);
            return Position + bx * x + by * y + bz * z;
        }

        /// <summary>Modelin sınır kutusunun dünyadaki sınırı.</summary>
        public Aabb BoundsOf(in Aabb local)
        {
            Vec3 first = ToWorld(local.Min.X, local.Min.Y, local.Min.Z);
            var box = new Aabb(first, first);
            for (int i = 1; i < 8; i++)
            {
                Vec3 p = ToWorld((i & 1) == 0 ? local.Min.X : local.Max.X, (i & 2) == 0 ? local.Min.Y : local.Max.Y,
                    (i & 4) == 0 ? local.Min.Z : local.Max.Z);
                box = Aabb.Union(box, new Aabb(p, p));
            }

            return box;
        }

        public override string ToString() => $"{Part} @ {Position.X:F3},{Position.Y:F3},{Position.Z:F3} t{Turns} x{ScaleX:F3} e{Slope:F3} {Mount}" + (Yaw == 0f ? "" : $" y{Yaw:F0}");
    }
}
