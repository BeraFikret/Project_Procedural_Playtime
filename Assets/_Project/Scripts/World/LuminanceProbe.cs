using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Görüntünün ortalama parlaklığı (pozlamadan önce, LINEAR): renk küçük bir dokuya indirilir, GPU'dan beklemeden
    /// okunur. Göz alışması bununla çalışır.
    /// </summary>
    internal sealed class LuminanceProbe : ScriptableRenderPass
    {
        private const int Width = 64, Height = 36;

        private readonly RTHandle small;
        private readonly Action<AsyncGPUReadbackRequest> onRead;
        private NativeArray<Color32> pixels;
        private bool isReading, isDestroyed;

        public LuminanceProbe()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            small = RTHandles.Alloc(Width, Height, GraphicsFormat.R8G8B8A8_SRGB, filterMode: FilterMode.Bilinear, name: "OrtalamaParlaklik");
            pixels = new NativeArray<Color32>(Width * Height, Allocator.Persistent);
            onRead = Read;
        }

        /// <summary>Son ölçüm; henüz yoksa eksi.</summary>
        public float Average { get; private set; } = -1f;

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            TextureHandle color = frame.Get<UniversalResourceData>().activeColorTexture;
            if (!color.IsValid()) return;

            graph.AddBlitPass(color, graph.ImportTexture(small), Vector2.one, Vector2.zero, passName: "Ortalama parlaklık");
        }

        /// <summary>Önceki karenin küçük dokusunu okumaya başlar.</summary>
        public void Request()
        {
            if (isReading || !SystemInfo.supportsAsyncGPUReadback) return;

            isReading = true;
            AsyncGPUReadback.RequestIntoNativeArray(ref pixels, small.rt, 0, GraphicsFormat.R8G8B8A8_SRGB, onRead);
        }

        private void Read(AsyncGPUReadbackRequest request)
        {
            isReading = false;
            if (isDestroyed)
            {
                pixels.Dispose();
                return;
            }

            if (request.hasError) return;

            float sum = 0f;
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                float g = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
                sum += Mathf.GammaToLinearSpace(g);
            }

            Average = sum / pixels.Length;
        }

        public void Destroy()
        {
            isDestroyed = true;
            small.Release();
            if (!isReading) pixels.Dispose();
        }
    }
}
