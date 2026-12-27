using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Kapı parçalarının gri kutu mesh'leri; aynı ölçüdeki kutu listesi bir kez kurulur (milimetrelik anahtar).
    /// </summary>
    internal sealed class CoverMeshCache
    {
        private static readonly Vector3[] Corners =
        {
            new Vector3(-1, -1, -1), new Vector3(1, -1, -1), new Vector3(1, 1, -1), new Vector3(-1, 1, -1),
            new Vector3(-1, -1, 1), new Vector3(1, -1, 1), new Vector3(1, 1, 1), new Vector3(-1, 1, 1),
        };

        // Her yüz: dört köşe ve dışa bakan normal (saat yönü önden).
        private static readonly int[][] Faces =
        {
            new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 }, new[] { 0, 4, 7, 3 },
            new[] { 1, 2, 6, 5 }, new[] { 0, 1, 5, 4 }, new[] { 3, 7, 6, 2 },
        };

        private static readonly Vector3[] Normals =
        {
            Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.down, Vector3.up,
        };

        private readonly Dictionary<ulong, Mesh> meshes = new Dictionary<ulong, Mesh>();

        public int Count => meshes.Count;

        public Mesh Get(List<CoverBox> boxes)
        {
            ulong key = Key(boxes);
            if (meshes.TryGetValue(key, out Mesh mesh)) return mesh;

            mesh = Build(boxes);
            meshes.Add(key, mesh);
            return mesh;
        }

        public void Destroy()
        {
            foreach (Mesh mesh in meshes.Values) Object.Destroy(mesh);
            meshes.Clear();
        }

        private static ulong Key(List<CoverBox> boxes)
        {
            ulong hash = 14695981039346656037UL;
            foreach (CoverBox box in boxes)
            {
                hash = Mix(hash, box.Center.X);
                hash = Mix(hash, box.Center.Y);
                hash = Mix(hash, box.Center.Z);
                hash = Mix(hash, box.Size.X);
                hash = Mix(hash, box.Size.Y);
                hash = Mix(hash, box.Size.Z);
            }

            return hash;
        }

        private static ulong Mix(ulong hash, double value)
        {
            long mm = (long)System.Math.Round(value * 1000.0);
            return unchecked((hash ^ (ulong)mm) * 1099511628211UL);
        }

        private static Mesh Build(List<CoverBox> boxes)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            foreach (CoverBox box in boxes)
            {
                var center = new Vector3((float)box.Center.X, (float)box.Center.Y, (float)box.Center.Z);
                var half = new Vector3((float)box.Size.X, (float)box.Size.Y, (float)box.Size.Z) * 0.5f;
                for (int f = 0; f < Faces.Length; f++)
                {
                    int first = vertices.Count;
                    foreach (int corner in Faces[f])
                    {
                        vertices.Add(center + Vector3.Scale(Corners[corner], half));
                        normals.Add(Normals[f]);
                    }

                    triangles.Add(first);
                    triangles.Add(first + 1);
                    triangles.Add(first + 2);
                    triangles.Add(first);
                    triangles.Add(first + 2);
                    triangles.Add(first + 3);
                }
            }

            var mesh = new Mesh { name = "Cover" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
