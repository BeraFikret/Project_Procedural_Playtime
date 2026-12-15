using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Mesh verisini dünya koordinatında üçgenlere açar; geometriyi üretim kodundan bağımsız ölçer.</summary>
    internal sealed class TriangleSoup
    {
        internal readonly struct Triangle
        {
            public readonly Vec3 A, B, C;

            /// <summary>Köşelerde yazılı normal.</summary>
            public readonly Vec3 Normal;

            public Triangle(Vec3 a, Vec3 b, Vec3 c, Vec3 normal)
            {
                A = a;
                B = b;
                C = c;
                Normal = normal;
            }

            /// <summary>Dönüş yönünden gelen yön; uzunluğu alanın iki katıdır (Unity'nin ön yüzüne bakar).</summary>
            public Vec3 Winding => Vec3.Cross(B - A, C - A);

            public double Area => Math.Sqrt(Vec3.Dot(Winding, Winding)) / 2.0;

            public Vec3 Center => (A + B + C) * (1.0 / 3.0);
        }

        public List<Triangle> Triangles { get; } = new List<Triangle>();

        public void Add(MeshBuffer buffer, Vec3 origin)
        {
            for (int i = 0; i < buffer.IndexCount; i += 3)
            {
                MeshVertex a = buffer.Vertices[buffer.Indices[i]];
                MeshVertex b = buffer.Vertices[buffer.Indices[i + 1]];
                MeshVertex c = buffer.Vertices[buffer.Indices[i + 2]];
                Triangles.Add(new Triangle(
                    origin + Position(a), origin + Position(b), origin + Position(c),
                    new Vec3(a.NormalX, a.NormalY, a.NormalZ)));
            }
        }

        public double Area
        {
            get
            {
                double sum = 0.0;
                foreach (Triangle t in Triangles) sum += t.Area;
                return sum;
            }
        }

        /// <summary>Yönlü alanların toplamı. Kapalı yüzeyde sıfırdır; bir delik varsa değildir.</summary>
        public Vec3 AreaVector
        {
            get
            {
                Vec3 sum = default;
                foreach (Triangle t in Triangles) sum += t.Winding * 0.5;
                return sum;
            }
        }

        /// <summary>Yüzeyin sardığı katı hacim (diverjans teoremi); normaller katıdan dışarı bakar.</summary>
        public double VolumeAround(Vec3 reference)
        {
            double sum = 0.0;
            foreach (Triangle t in Triangles) sum += Vec3.Dot(t.A - reference, t.Winding) / 6.0;
            return sum;
        }

        /// <summary>Aynı düzlemde üst üste binen ilk üçgen çifti; yoksa null. Yönleri ters olanlar da sayılır.</summary>
        /// <param name="sameDirectionOnly">Yalnızca aynı yöne bakanlar (z-fighting yapabilecekler) sayılsın.</param>
        public string FindCoplanarOverlap(bool sameDirectionOnly = false)
        {
            for (int i = 0; i < Triangles.Count; i++)
            {
                for (int j = i + 1; j < Triangles.Count; j++)
                {
                    if (sameDirectionOnly && Vec3.Dot(Triangles[i].Normal, Triangles[j].Normal) < 0.0) continue;
                    if (OverlapArea(Triangles[i], Triangles[j]) > 1e-4) return $"{i}-{j}: {Triangles[i].Center.X:F2} {Triangles[i].Center.Y:F2} {Triangles[i].Center.Z:F2}";
                }
            }

            return null;
        }

        private static double OverlapArea(in Triangle s, in Triangle t)
        {
            if (Math.Abs(Vec3.Dot(s.Normal, t.Normal)) < 0.99999) return 0.0;
            if (Math.Abs(Vec3.Dot(t.Center - s.Center, s.Normal)) > 1e-3) return 0.0;

            // İki üçgen aynı düzlemde: düzlem içi eksenlerde 2 boyutlu kesişim.
            Vec3 u = Math.Abs(s.Normal.Y) > 0.5 ? new Vec3(1, 0, 0) : new Vec3(-s.Normal.Z, 0.0, s.Normal.X);
            Vec3 v = Math.Abs(s.Normal.Y) > 0.5 ? new Vec3(0, 0, 1) : new Vec3(0, 1, 0);
            List<(double U, double V)> clip = Flatten(t, u, v);
            List<(double U, double V)> result = Flatten(s, u, v);
            for (int i = 0; i < 3 && result.Count > 0; i++)
            {
                (double U, double V) a = clip[i];
                (double U, double V) b = clip[(i + 1) % 3];
                var next = new List<(double U, double V)>();
                for (int k = 0; k < result.Count; k++)
                {
                    (double U, double V) p = result[k];
                    (double U, double V) q = result[(k + 1) % result.Count];
                    double dp = (b.U - a.U) * (p.V - a.V) - (b.V - a.V) * (p.U - a.U);
                    double dq = (b.U - a.U) * (q.V - a.V) - (b.V - a.V) * (q.U - a.U);
                    if (dp >= 0.0) next.Add(p);
                    if (dp * dq < 0.0) next.Add((p.U + (q.U - p.U) * dp / (dp - dq), p.V + (q.V - p.V) * dp / (dp - dq)));
                }

                result = next;
            }

            return Math.Abs(SignedArea(result));
        }

        // Üçgeni (u, v) düzleminde saat yönünün tersine sıralar.
        private static List<(double U, double V)> Flatten(in Triangle t, Vec3 u, Vec3 v)
        {
            var points = new List<(double U, double V)>
            {
                (Vec3.Dot(t.A, u), Vec3.Dot(t.A, v)), (Vec3.Dot(t.B, u), Vec3.Dot(t.B, v)), (Vec3.Dot(t.C, u), Vec3.Dot(t.C, v)),
            };
            if (SignedArea(points) < 0.0) points.Reverse();
            return points;
        }

        private static double SignedArea(List<(double U, double V)> points)
        {
            double sum = 0.0;
            for (int i = 0; i < points.Count; i++)
            {
                (double U, double V) p = points[i];
                (double U, double V) q = points[(i + 1) % points.Count];
                sum += p.U * q.V - q.U * p.V;
            }

            return sum / 2.0;
        }

        private static Vec3 Position(MeshVertex v) => new Vec3(v.X, v.Y, v.Z);
    }
}
