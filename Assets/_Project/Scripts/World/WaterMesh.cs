using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir hücrenin suyunun tek mesh'i, zeminin birkaç milimetre üstünde. uv.x kaplama payı (kenarda 0), uv.y kenarın
    /// yumuşaklığı; düzensiz çizgiyi shader verir (Shaders/Water).
    /// </summary>
    internal static class WaterMesh
    {
        private const float Lift = 0.004f, InnerRing = 0.72f, FilmStep = 0.5f, FilmFade = 1.1f;

        private static readonly List<Vector3> Vertices = new List<Vector3>();
        private static readonly List<Vector2> Uvs = new List<Vector2>();
        private static readonly List<int> Triangles = new List<int>();

        public static Mesh Build(IReadOnlyList<KitWater> waters)
        {
            if (waters.Count == 0) return null;

            Vertices.Clear();
            Uvs.Clear();
            Triangles.Clear();
            for (int i = 0; i < waters.Count; i++)
            {
                if (waters[i].IsFilm) AddFilm(waters[i]);
                else AddPuddle(waters[i]);
            }

            var mesh = new Mesh { name = "Su", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(Vertices);
            mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static void AddPuddle(KitWater water)
        {
            int first = Vertices.Count, count = water.Rim.Count;
            Vector3 center = Lifted(water.Center);
            Add(center, 1f, 0f);
            for (int i = 0; i < count; i++) Add(Vector3.Lerp(center, Lifted(water.Rim[i]), InnerRing), 0.7f, 0f);
            for (int i = 0; i < count; i++) Add(Lifted(water.Rim[i]), 0f, 0f);
            for (int i = 0; i < count; i++)
            {
                int a = first + 1 + i, b = first + 1 + (i + 1) % count;
                AddUp(first, a, b);
                AddUp(a, a + count, b + count);
                AddUp(a, b + count, b);
            }
        }

        private static void AddFilm(KitWater water)
        {
            Vector3 min = Lifted(water.Area.Min), max = Lifted(water.Area.Max);
            int nx = Mathf.Max(2, Mathf.CeilToInt((max.x - min.x) / FilmStep)), nz = Mathf.Max(2, Mathf.CeilToInt((max.z - min.z) / FilmStep)), first = Vertices.Count;
            for (int z = 0; z <= nz; z++)
            {
                for (int x = 0; x <= nx; x++)
                {
                    var p = new Vector3(Mathf.Lerp(min.x, max.x, x / (float)nx), min.y, Mathf.Lerp(min.z, max.z, z / (float)nz));
                    float wet = 1f;
                    foreach (Aabb sill in water.Sills)
                    {
                        float dx = Mathf.Max(0f, Mathf.Max((float)sill.Min.X - p.x, p.x - (float)sill.Max.X)), dz = Mathf.Max(0f, Mathf.Max((float)sill.Min.Z - p.z, p.z - (float)sill.Max.Z));
                        wet = Mathf.Min(wet, Mathf.Sqrt(dx * dx + dz * dz) / FilmFade);
                    }

                    Add(p, wet, 1f);
                }
            }

            for (int z = 0; z < nz; z++)
            {
                for (int x = 0; x < nx; x++)
                {
                    int a = first + z * (nx + 1) + x;
                    AddUp(a, a + 1, a + nx + 2);
                    AddUp(a, a + nx + 2, a + nx + 1);
                }
            }
        }

        private static Vector3 Lifted(Vec3 p) => KitCellView.ToVector(p) + Vector3.up * Lift;

        private static void Add(Vector3 position, float wet, float soft)
        {
            Vertices.Add(position);
            Uvs.Add(new Vector2(wet, soft));
        }

        // Üçgen yukarı baksın.
        private static void AddUp(int a, int b, int c)
        {
            bool up = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]).y > 0f;
            Triangles.Add(a);
            Triangles.Add(up ? b : c);
            Triangles.Add(up ? c : b);
        }
    }
}
