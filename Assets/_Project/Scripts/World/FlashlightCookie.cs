using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Fenerin ışık deseni, kodla: parlak merkez, yumuşak ikinci halka, hafif düzensiz kenar ve mercek lekeleri. Düz daire
    /// olmasın diye hiçbir halka tam yuvarlak değildir.
    /// </summary>
    internal static class FlashlightCookie
    {
        private const int Size = 512;

        // Mercek lekeleri: yer (-1..1), yarıçap, koyuluk.
        private static readonly Vector4[] Spots =
        {
            new Vector4(0.24f, 0.17f, 0.11f, 0.28f), new Vector4(-0.33f, 0.09f, 0.07f, 0.22f), new Vector4(-0.1f, -0.38f, 0.14f, 0.2f),
            new Vector4(0.45f, -0.27f, 0.06f, 0.3f), new Vector4(-0.5f, 0.42f, 0.1f, 0.25f), new Vector4(0.08f, 0.55f, 0.05f, 0.3f),
        };

        public static Texture2D Create()
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
            {
                name = "FenerDeseni", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    byte value = (byte)Mathf.RoundToInt(255f * Level((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f));
                    pixels[y * Size + x] = new Color32(value, value, value, value);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>Desenin parlaklığı (0-1); x ve y -1..1.</summary>
        internal static float Level(float x, float y)
        {
            float angle = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y);

            // Kenar ve halkalar açıyla hafifçe dalgalanır (açıda kesintisiz).
            float wobble = 0.022f * Mathf.Sin(3f * angle + 0.7f) + 0.014f * Mathf.Sin(7f * angle + 2.1f) + 0.009f * Mathf.Sin(13f * angle);
            float q = r * (1f + wobble);
            float core = Mathf.Exp(-q * q / (2f * 0.17f * 0.17f));
            float body = 0.5f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.3f, 0.95f, q)) + 0.12f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.84f, 0.93f, q));
            float ring = 0.17f * Mathf.Exp(-Mathf.Pow((q - 0.76f) / 0.06f, 2f));
            float spill = 0.05f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.85f, 0.97f, q));
            float value = Mathf.Max(core, body) + 0.25f * Mathf.Min(core, body) + ring + spill;

            foreach (Vector4 spot in Spots)
            {
                float d = new Vector2(x - spot.x, y - spot.y).magnitude / spot.z;
                value *= 1f - spot.w * Mathf.SmoothStep(1f, 0f, d);
            }

            return Mathf.Clamp01(value / 1.15f);
        }
    }
}
