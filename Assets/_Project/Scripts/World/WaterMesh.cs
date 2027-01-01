using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir su şeklinin mesh'i: zeminin birkaç milimetre üstünde tek ızgara. uv.x noktanın kenara oranıdır (0 merkez, 1
    /// kenar); büyümeyi ve düzensiz kenarı shader verir (Shaders/Water).
    /// </summary>
    internal static class WaterMesh
    {
        private const float Lift = 0.004f, Step = 0.14f, Outside = 1.5f;

        private static readonly List<Vector3> Vertices = new List<Vector3>();
        private static readonly List<Vector2> Uvs = new List<Vector2>();
        private static readonly List<int> Triangles = new List<int>();

        public static Mesh Build(KitWater water)
        {
            Vertices.Clear();
            Uvs.Clear();
            Triangles.Clear();
            Vector3 min = KitCellView.ToVector(water.Area.Min), max = KitCellView.ToVector(water.Area.Max);
            int nx = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / Step)), nz = Mathf.Max(1, Mathf.CeilToInt((max.z - min.z) / Step));
            for (int z = 0; z <= nz; z++)
            {
                for (int x = 0; x <= nx; x++)
                {
                    var p = new Vector3(Mathf.Lerp(min.x, max.x, x / (float)nx), min.y + Lift, Mathf.Lerp(min.z, max.z, z / (float)nz));
                    Vertices.Add(p);
                    Uvs.Add(new Vector2((float)System.Math.Min(Outside, water.Ratio(p.x, p.z)), 0f));
                }
            }

            for (int z = 0; z < nz; z++)
            {
                for (int x = 0; x < nx; x++)
                {
                    int a = z * (nx + 1) + x, b = a + 1, c = a + nx + 1, d = c + 1;
                    AddInside(a, c, d);
                    AddInside(a, d, b);
                }
            }

            var mesh = new Mesh { name = "Su", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(Vertices);
            mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static void AddInside(int a, int b, int c)
        {
            if (Uvs[a].x >= 1f && Uvs[b].x >= 1f && Uvs[c].x >= 1f) return;

            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }
    }
}
