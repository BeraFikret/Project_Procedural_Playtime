using System;

namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>Eksenlere paralel kutu (metre).</summary>
    public readonly struct Aabb
    {
        public Vec3 Min { get; }
        public Vec3 Max { get; }

        public Aabb(Vec3 min, Vec3 max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>
        /// Bu kapalı kutunun, yarı açık [min, max) bölgesinde payı var mı? Bölgenin alt sınırına tam
        /// değen yüz o bölgeye aittir, üst sınırına değen değildir.
        /// </summary>
        public bool TouchesRegion(Aabb region) =>
            Max.X >= region.Min.X && Min.X < region.Max.X &&
            Max.Y >= region.Min.Y && Min.Y < region.Max.Y &&
            Max.Z >= region.Min.Z && Min.Z < region.Max.Z;

        /// <summary>Noktanın kutuya uzaklığının karesi; içerideyse 0.</summary>
        public double SquaredDistanceTo(Vec3 p)
        {
            double x = Math.Max(0.0, Math.Max(Min.X - p.X, p.X - Max.X));
            double y = Math.Max(0.0, Math.Max(Min.Y - p.Y, p.Y - Max.Y));
            double z = Math.Max(0.0, Math.Max(Min.Z - p.Z, p.Z - Max.Z));
            return x * x + y * y + z * z;
        }

        /// <summary>Her yönde bu kadar büyütülmüş kutu.</summary>
        public Aabb Expanded(double margin) => new Aabb(
            new Vec3(Min.X - margin, Min.Y - margin, Min.Z - margin),
            new Vec3(Max.X + margin, Max.Y + margin, Max.Z + margin));

        /// <summary>İki kutuyu da içine alan en küçük kutu.</summary>
        public static Aabb Union(Aabb a, Aabb b) => new Aabb(
            new Vec3(Math.Min(a.Min.X, b.Min.X), Math.Min(a.Min.Y, b.Min.Y), Math.Min(a.Min.Z, b.Min.Z)),
            new Vec3(Math.Max(a.Max.X, b.Max.X), Math.Max(a.Max.Y, b.Max.Y), Math.Max(a.Max.Z, b.Max.Z)));

        public override string ToString() =>
            $"[{Min.X:F2} {Min.Y:F2} {Min.Z:F2} .. {Max.X:F2} {Max.Y:F2} {Max.Z:F2}]";
    }
}
