using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Alanların ışık renkleri ve tüp malzemeleri. Tüpün parlaklığı malzemededir: alan başına tam ve yarım, bir de sönük.
    /// Malzemeler çalışırken üretilen kopyalardır; varlıklar değişmez.
    /// </summary>
    internal sealed class LampPalette
    {
        public const int MaxTints = 8;

        /// <summary>Tüp kovaları: 0 sönük, sonra renk başına yarım ve tam.</summary>
        public const int BucketCount = 1 + 2 * MaxTints;

        // Renk sıcaklığının payı: göz ortama alıştığı için tam değeri fazla sarı/mavi görünür.
        private const float TintShare = 0.55f;
        private const float TubeGlow = 2.2f;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private readonly Dictionary<string, int> byArea = new Dictionary<string, int>();
        private readonly KitHistory history;
        private readonly Material source;

        /// <summary>Rengin alanı.</summary>
        public string[] Areas { get; } = new string[MaxTints];
        public Color[] Colors { get; } = new Color[MaxTints];

        /// <summary>Aynı renkler, LINEAR.</summary>
        public Color[] Linear { get; } = new Color[MaxTints];
        public float[] Intensities { get; } = new float[MaxTints];
        public Material[] Tubes { get; } = new Material[BucketCount];

        public LampPalette(KitHistory history, Material tube)
        {
            this.history = history;
            source = tube;
            if (tube == null) return;

            Tubes[0] = Copy(Color.black);
            Tubes[0].SetColor(BaseColor, new Color(0.55f, 0.55f, 0.53f));
        }

        /// <summary>level: LampFlicker.LevelIndex.</summary>
        public static int BucketOf(int tint, int level) => level == 0 ? 0 : 2 * tint + level;

        public int TintOf(string areaId)
        {
            areaId ??= "";
            if (byArea.TryGetValue(areaId, out int tint)) return tint;
            if (byArea.Count >= MaxTints) return 0;

            tint = byArea.Count;
            byArea.Add(areaId, tint);
            Areas[tint] = areaId;
            KitLighting lighting = history.RuleOf(areaId).Lighting;
            Color linear = LinearTint(lighting);
            Linear[tint] = linear;
            Colors[tint] = linear.gamma;
            Intensities[tint] = lighting.Intensity;
            if (source == null) return tint;

            Tubes[BucketOf(tint, 1)] = Copy(linear * (TubeGlow * LampFlicker.Half));
            Tubes[BucketOf(tint, 2)] = Copy(linear * TubeGlow);
            return tint;
        }

        /// <summary>Alanın ışık rengi, LINEAR, en parlak kanalı 1.</summary>
        public static Color LinearTint(in KitLighting lighting)
        {
            Color c = Color.Lerp(Color.white, Mathf.CorrelatedColorTemperatureToRGB(lighting.Kelvin), TintShare);
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return new Color(c.r / max, c.g / max, c.b / max, 1f);
        }

        private Material Copy(Color emission)
        {
            var material = new Material(source) { hideFlags = HideFlags.DontSave };
            material.SetColor(EmissionColor, emission);
            return material;
        }

        public void Destroy()
        {
            foreach (Material material in Tubes) if (material != null) Object.Destroy(material);
        }
    }
}
