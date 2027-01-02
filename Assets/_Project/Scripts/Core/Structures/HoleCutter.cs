using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Kit;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Çizilen mesh'te eksenlere paralel dikdörtgen delik açar: deliğin düzlemindeki üçgenler dikdörtgenin dışında kalan
    /// parçalarına bölünür. Tamponları yeniden kullanır; çarpışma mesh'ine dokunmaz.
    /// </summary>
    internal sealed class HoleCutter
    {
        private const float PlaneGap = 0.004f;
        private const int MaxCorners = 12;

        private readonly List<int> kept = new List<int>(1024);
        private MeshVertex[] inside = new MeshVertex[MaxCorners], next = new MeshVertex[MaxCorners];
        private readonly MeshVertex[] outside = new MeshVertex[MaxCorners];

        public static bool HasAny(IReadOnlyList<KitHole> holes, Aabb bounds)
        {
            for (int i = 0; i < holes.Count; i++) if (Touches(holes[i], bounds)) return true;
            return false;
        }

        private static bool Touches(in KitHole hole, Aabb b)
        {
            Aabb a = hole.Area;
            return a.Max.X > b.Min.X - PlaneGap && a.Min.X < b.Max.X + PlaneGap && a.Max.Y > b.Min.Y - PlaneGap && a.Min.Y < b.Max.Y + PlaneGap &&
                a.Max.Z > b.Min.Z - PlaneGap && a.Min.Z < b.Max.Z + PlaneGap;
        }

        /// <summary>İlk count indeksteki yüzleri keser; yeni indeks sayısını döndürür. horizontal: tavan delikleri mi?</summary>
        public int Cut(MeshBuffer mesh, int count, IReadOnlyList<KitHole> holes, Aabb bounds, bool horizontal)
        {
            for (int i = 0; i < holes.Count; i++)
            {
                if (holes[i].Axis == 1 == horizontal && Touches(holes[i], bounds)) count = CutOne(mesh, count, holes[i], bounds.Min);
            }

            return count;
        }

        private int CutOne(MeshBuffer mesh, int count, in KitHole hole, Vec3 origin)
        {
            int n = hole.Axis, u = n == 0 ? 2 : 0, v = n == 1 ? 2 : 1;
            float plane = (float)(Get(hole.Area.Min, n) - Get(origin, n));
            float u0 = (float)(Get(hole.Area.Min, u) - Get(origin, u)), u1 = (float)(Get(hole.Area.Max, u) - Get(origin, u));
            float v0 = (float)(Get(hole.Area.Min, v) - Get(origin, v)), v1 = (float)(Get(hole.Area.Max, v) - Get(origin, v));
            kept.Clear();
            for (int i = 0; i < count; i += 3)
            {
                int ia = mesh.Indices[i], ib = mesh.Indices[i + 1], ic = mesh.Indices[i + 2];
                MeshVertex a = mesh.Vertices[ia], b = mesh.Vertices[ib], c = mesh.Vertices[ic];
                bool hit = Math.Abs(Get(a, n) - plane) < PlaneGap && Math.Abs(Get(b, n) - plane) < PlaneGap && Math.Abs(Get(c, n) - plane) < PlaneGap &&
                    Math.Max(Get(a, u), Math.Max(Get(b, u), Get(c, u))) > u0 && Math.Min(Get(a, u), Math.Min(Get(b, u), Get(c, u))) < u1 &&
                    Math.Max(Get(a, v), Math.Max(Get(b, v), Get(c, v))) > v0 && Math.Min(Get(a, v), Math.Min(Get(b, v), Get(c, v))) < v1;
                if (!hit)
                {
                    kept.Add(ia);
                    kept.Add(ib);
                    kept.Add(ic);
                    continue;
                }

                (inside[0], inside[1], inside[2]) = (a, b, c);
                int corners = Split(mesh, 3, u, u0, 1f);
                corners = Split(mesh, corners, u, u1, -1f);
                corners = Split(mesh, corners, v, v0, 1f);
                Split(mesh, corners, v, v1, -1f);
            }

            mesh.ReplaceIndices(0, count, kept);
            return kept.Count;
        }

        // inside çokgenini axis = at doğrusuyla böler: dışta kalan parça mesh'e yazılır, içte kalan sonraki kenara geçer.
        private int Split(MeshBuffer mesh, int count, int axis, float at, float sign)
        {
            if (count < 3) return 0;

            int inCount = 0, outCount = 0;
            for (int i = 0; i < count; i++)
            {
                MeshVertex a = inside[i], b = inside[(i + 1) % count];
                float da = (Get(a, axis) - at) * sign, db = (Get(b, axis) - at) * sign;
                if (da >= 0f) next[inCount++] = a;
                if (da <= 0f) outside[outCount++] = a;
                if (da > 0f && db < 0f || da < 0f && db > 0f)
                {
                    MeshVertex cross = Lerp(a, b, da / (da - db));
                    next[inCount++] = cross;
                    outside[outCount++] = cross;
                }
            }

            if (outCount >= 3)
            {
                int first = mesh.VertexCount;
                for (int i = 0; i < outCount; i++) mesh.AddVertex(outside[i]);
                for (int i = 2; i < outCount; i++)
                {
                    kept.Add(first);
                    kept.Add(first + i - 1);
                    kept.Add(first + i);
                }
            }

            (inside, next) = (next, inside);
            return inCount;
        }

        /// <summary>Kit kapalıyken delikleri kapatan dörtgenler; tamponun sonuna (korkuluk aralığına) eklenir.</summary>
        public void AddPlugs(MeshBuffer mesh, IReadOnlyList<KitHole> holes, Aabb bounds)
        {
            for (int i = 0; i < holes.Count; i++)
            {
                Aabb a = Clamp(holes[i].Area, bounds);
                if (!Touches(holes[i], bounds)) continue;

                Vec3 size = a.Max - a.Min, at = a.Min - bounds.Min;
                Vec3 u = holes[i].Axis == 0 ? new Vec3(0, 0, size.Z) : new Vec3(size.X, 0, 0);
                Vec3 v = holes[i].Axis == 1 ? new Vec3(0, 0, size.Z) : new Vec3(0, size.Y, 0);
                Vec3 normal = holes[i].Axis == 0 ? new Vec3(1, 0, 0) : holes[i].Axis == 1 ? new Vec3(0, -1, 0) : new Vec3(0, 0, 1);

                // Duvarın hangi yüzü olduğu bilinmez: iki yüzü de eklenir (gri görünüm).
                mesh.AddQuad(at, u, v, normal, 0, 0, 1, 1);
                mesh.AddQuad(at, u, v, normal * -1.0, 0, 0, 1, 1);
            }
        }

        private static Aabb Clamp(Aabb a, Aabb b) => new Aabb(
            new Vec3(Math.Max(a.Min.X, b.Min.X), Math.Max(a.Min.Y, b.Min.Y), Math.Max(a.Min.Z, b.Min.Z)),
            new Vec3(Math.Min(a.Max.X, b.Max.X), Math.Min(a.Max.Y, b.Max.Y), Math.Min(a.Max.Z, b.Max.Z)));

        private static MeshVertex Lerp(in MeshVertex a, in MeshVertex b, float t) => new MeshVertex(
            a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, a.NormalX, a.NormalY, a.NormalZ, a.U + (b.U - a.U) * t, a.V + (b.V - a.V) * t);

        private static double Get(Vec3 p, int axis) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;
        private static float Get(in MeshVertex p, int axis) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;
    }
}
