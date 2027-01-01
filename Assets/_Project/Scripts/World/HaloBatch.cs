using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Lamba haleleri (Shaders/LampHalo): her kare doldurulur, tek çağrıyla çizilir.</summary>
    internal sealed class HaloBatch
    {
        private struct Halo
        {
            public Vector3 Position;
            public float Radius;
            public Vector3 Color;
            public float MinPixels;
            public const int Stride = 32;
        }

        private readonly Mesh quad;
        private readonly Material material;
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private GraphicsBuffer buffer;
        private Halo[] halos = new Halo[256];

        public HaloBatch(Shader shader)
        {
            if (shader == null) shader = Shader.Find("ProjectProceduralPlaytime/LampHalo");
            if (shader != null) material = new Material(shader) { hideFlags = HideFlags.DontSave };
            quad = new Mesh { name = "Halo", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-1f, -1f), new Vector3(1f, -1f), new Vector3(1f, 1f), new Vector3(-1f, 1f) };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        }

        public int Count { get; private set; }

        public void Clear() => Count = 0;

        /// <param name="minPixels">Ekrandaki en küçük yarıçap; eksi: toz (büyütülünce parlaklığı alanla azalır).</param>
        public void Add(Vector3 position, float radius, Vector3 color, float minPixels)
        {
            if (Count == halos.Length) Array.Resize(ref halos, halos.Length * 2);
            halos[Count++] = new Halo { Position = position, Radius = radius, Color = color, MinPixels = minPixels };
        }

        public void Draw(in Bounds bounds)
        {
            if (Count == 0 || material == null) return;

            if (buffer == null || buffer.count < halos.Length)
            {
                buffer?.Dispose();
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, halos.Length, Halo.Stride);
                properties.SetBuffer("_Halos", buffer);
            }

            buffer.SetData(halos, 0, 0, Count);
            var p = new RenderParams(material) { worldBounds = bounds, matProps = properties, shadowCastingMode = ShadowCastingMode.Off, renderingLayerMask = uint.MaxValue };
            Graphics.RenderMeshPrimitives(p, quad, 0, Count);
        }

        public bool IsLamp(int index) => halos[index].MinPixels > 0f;
        public Vector3 PositionOf(int index) => halos[index].Position;

        public void Destroy()
        {
            buffer?.Dispose();
            Object.Destroy(quad);
            if (material != null) Object.Destroy(material);
        }
    }
}
