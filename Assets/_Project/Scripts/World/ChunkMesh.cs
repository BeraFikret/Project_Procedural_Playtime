using ProjectProceduralPlaytime.Core.Geometry;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Core'un MeshBuffer'ını Unity Mesh'ine kopyalayan ortak yardımcılar.</summary>
    internal static class ChunkMesh
    {
        private const MeshUpdateFlags UploadFlags =
            MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds |
            MeshUpdateFlags.DontResetBoneBounds;

        // Core'daki MeshVertex'in alanlarıyla aynı sırada olmalı.
        private static readonly VertexAttributeDescriptor[] VertexLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };

        /// <summary>Objeye boş bir mesh ve onu çizen bileşenleri ekler. Mesh'i yok etmek çağırana düşer.</summary>
        public static Mesh Create(GameObject owner, string name, ShadowCastingMode shadows, params Material[] materials)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            owner.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows;
            renderer.receiveShadows = true;
            return mesh;
        }

        /// <summary>Köşe ve indeksleri kopyalar; ardından her parça için SetSubMesh çağrılmalıdır.</summary>
        public static void Upload(Mesh mesh, MeshBuffer buffer, int subMeshCount, Bounds bounds)
        {
            mesh.Clear();
            mesh.SetVertexBufferParams(buffer.VertexCount, VertexLayout);
            mesh.SetVertexBufferData(buffer.Vertices, 0, 0, buffer.VertexCount, 0, UploadFlags);
            mesh.SetIndexBufferParams(buffer.IndexCount, IndexFormat.UInt32);
            mesh.SetIndexBufferData(buffer.Indices, 0, 0, buffer.IndexCount, UploadFlags);

            mesh.subMeshCount = subMeshCount;

            // Sınırları köşelerden hesaplatmak yerine chunk'ın bilinen kutusu verilir.
            mesh.bounds = bounds;
        }

        public static void SetSubMesh(
            Mesh mesh, int index, int indexStart, int indexCount, int vertexCount, Bounds bounds)
        {
            mesh.SetSubMesh(
                index,
                new SubMeshDescriptor(indexStart, indexCount)
                {
                    bounds = bounds,
                    firstVertex = 0,
                    vertexCount = vertexCount,
                },
                UploadFlags);
        }
    }
}
