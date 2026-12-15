using System;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Katının düzlemsel, dışbükey yüzü: 3 ya da 4 köşe ve dışarı bakan birim normal.</summary>
    public readonly struct ConvexFace
    {
        private readonly Vec3 a;
        private readonly Vec3 b;
        private readonly Vec3 c;
        private readonly Vec3 d;

        public int Count { get; }
        public Vec3 Normal { get; }

        internal ConvexFace(Vec3 a, Vec3 b, Vec3 c, Vec3 inside) : this(a, b, c, c, 3, inside)
        {
        }

        internal ConvexFace(Vec3 a, Vec3 b, Vec3 c, Vec3 d, Vec3 inside) : this(a, b, c, d, 4, inside)
        {
        }

        // inside: katının içinden bir nokta; normal ondan uzağa çevrilir.
        private ConvexFace(Vec3 a, Vec3 b, Vec3 c, Vec3 d, int count, Vec3 inside)
        {
            this.a = a;
            this.b = b;
            this.c = c;
            this.d = d;
            Count = count;

            Vec3 cross = count == 3 ? Vec3.Cross(b - a, c - a) : Vec3.Cross(c - a, d - b);
            Vec3 normal = cross * (1.0 / Math.Sqrt(Vec3.Dot(cross, cross)));
            Normal = Vec3.Dot(normal, a - inside) >= 0.0 ? normal : normal * -1.0;
        }

        public Vec3 Corner(int index) => index == 0 ? a : index == 1 ? b : index == 2 ? c : d;
    }
}
