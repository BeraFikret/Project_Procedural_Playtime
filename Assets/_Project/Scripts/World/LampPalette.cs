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
        public const int MaxTints = 32;

        /// <summary>Tüp kovaları: 0 sönük, sonra renk başına yarım, tam ve kısık (sensör).</summary>
        public const int BucketCount = 1 + 3 * MaxTints;

        // Renk sıcaklığının payı: göz ortama alıştığı için tam değeri fazla sarı/mavi görünür.
        private const float TintShare = 0.55f;
        private const float TubeGlow = 2.2f, BulbGlow = 3f;

        // Işıklı parçaların rengi ve gücü; ampulünki alanın gücüyle çarpılır.
        private const int BulbKelvin = 2700, ProjectorKelvin = 3800, FanKelvin = 4200, SurgicalKelvin = 4600, XrayKelvin = 9000;
        private const float AlarmGlow = 5f, ProjectorPower = 3.5f, FanPower = 2.2f, SurgicalPower = 1.9f, XrayPower = 0.22f;
        private static readonly Color AlarmRed = new Color(1f, 0.05f, 0.03f);
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private readonly Dictionary<(string, KitLampKind), int> byArea = new Dictionary<(string, KitLampKind), int>();
        private readonly KitHistory history;
        private readonly Material source;

        /// <summary>Rengin alanı.</summary>
        public string[] Areas { get; } = new string[MaxTints];
        public Color[] Colors { get; } = new Color[MaxTints];

        /// <summary>Aynı renkler, LINEAR.</summary>
        public Color[] Linear { get; } = new Color[MaxTints];
        public float[] Intensities { get; } = new float[MaxTints];
        public Material[] Tubes { get; } = new Material[BucketCount];

        /// <summary>Ampul camı: sönük, yarım, tam, kısık (LampFlicker kademeleri).</summary>
        public Material[] Bulbs { get; } = new Material[4];

        /// <summary>Alarmın camı ve kafası; yalnızca olayda ışır (ShowAlarm).</summary>
        public Material Alarm { get; }

        public void ShowAlarm(float level)
        {
            if (Alarm != null) Alarm.SetColor(EmissionColor, AlarmRed * (AlarmGlow * level));
        }

        public LampPalette(KitHistory history, Material tube, Material bulb, Material alarm = null)
        {
            if (alarm != null) Alarm = Copy(alarm, Color.black);
            if (bulb != null)
            {
                Color glow = bulb.GetColor(EmissionColor);
                for (int i = 0; i < Bulbs.Length; i++) Bulbs[i] = Copy(bulb, glow * (BulbGlow * LampFlicker.Level(i)));
                Bulbs[0].SetColor(BaseColor, new Color(0.5f, 0.48f, 0.42f));
            }

            this.history = history;
            source = tube;
            if (tube == null) return;

            Tubes[0] = Copy(tube, Color.black);
            Tubes[0].SetColor(BaseColor, new Color(0.55f, 0.55f, 0.53f));
        }

        /// <summary>level: LampFlicker.LevelIndex.</summary>
        public static int BucketOf(int tint, int level) => level == 0 ? 0 : 3 * tint + level;

        public int TintOf(string areaId, KitLampKind kind = KitLampKind.Tube)
        {
            areaId = areaId ?? "";
            if (byArea.TryGetValue((areaId, kind), out int tint)) return tint;
            if (byArea.Count >= MaxTints) return 0;

            tint = byArea.Count;
            byArea.Add((areaId, kind), tint);
            Areas[tint] = areaId;
            KitLighting lighting = history.RuleOf(areaId).Lighting;
            Color linear = LinearTint(kind == KitLampKind.Bulb ? BulbKelvin : kind == KitLampKind.Projector ? ProjectorKelvin : kind == KitLampKind.Fan ? FanKelvin : kind == KitLampKind.Surgical ? SurgicalKelvin : kind == KitLampKind.Xray ? XrayKelvin : lighting.Kelvin);
            Linear[tint] = linear;
            Colors[tint] = linear.gamma;
            Intensities[tint] = kind == KitLampKind.Projector ? ProjectorPower : kind == KitLampKind.Fan ? FanPower : kind == KitLampKind.Surgical ? SurgicalPower : kind == KitLampKind.Xray ? XrayPower : lighting.Intensity;
            if (source == null || kind != KitLampKind.Tube) return tint;

            Tubes[BucketOf(tint, 1)] = Copy(source, linear * (TubeGlow * LampFlicker.Half));
            Tubes[BucketOf(tint, 2)] = Copy(source, linear * TubeGlow);
            Tubes[BucketOf(tint, LampFlicker.Dim)] = Copy(source, linear * (TubeGlow * LampFlicker.Level(LampFlicker.Dim)));
            return tint;
        }

        /// <summary>Alanın ışık rengi, LINEAR, en parlak kanalı 1.</summary>
        public static Color LinearTint(in KitLighting lighting) => LinearTint(lighting.Kelvin);

        private static Color LinearTint(int kelvin)
        {
            Color c = Color.Lerp(Color.white, Mathf.CorrelatedColorTemperatureToRGB(kelvin), TintShare);
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return new Color(c.r / max, c.g / max, c.b / max, 1f);
        }

        private static Material Copy(Material source, Color emission)
        {
            var material = new Material(source) { hideFlags = HideFlags.DontSave };
            material.SetColor(EmissionColor, emission);
            return material;
        }

        public void Destroy()
        {
            foreach (Material material in Tubes) if (material != null) Object.Destroy(material);
            if (Alarm != null) Object.Destroy(Alarm);
            foreach (Material material in Bulbs) if (material != null) Object.Destroy(material);
        }
    }
}
