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

        public override string ToString() =>
            $"[{Min.X:F2} {Min.Y:F2} {Min.Z:F2} .. {Max.X:F2} {Max.Y:F2} {Max.Z:F2}]";
    }
}
