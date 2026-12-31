using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Havuzdaki bir ışık: aşağı bakan geniş spot ve tavanı aydınlatan gölgesiz, kısa menzilli point.</summary>
    internal sealed class LampLight
    {
        private const float OuterAngle = 150f, InnerAngle = 105f, ExtraRange = 4f;

        // Yere düşen aydınlık yükseklikle azalmasın: güç, 3 m'ye göre yüksekliğin kuvvetiyle büyür.
        private const float SpotPower = 9f, ReferenceHeight = 3f, HeightPower = 1.4f;
        private const float GlowPower = 0.45f, GlowRange = 2.5f;

        // Parlama lambadan biraz uzakta durur: tavanda tek nokta değil, geniş bir leke olsun.
        private const float GlowDrop = 0.45f;

        // Çiftin ortasında tüp yoktur: leke iki lambaya yayılacak kadar geniş ve zayıf.
        private const float PairGlowDrop = 1.1f, PairGlowRange = 4f;

        private readonly GameObject root;
        private readonly Light spot, glow;
        private readonly UniversalAdditionalLightData spotData, glowData;
        private float shownPower = -1f, shownShadow = -1f, scale;
        private uint cellLayer;

        public LampSource Source { get; private set; }
        public bool IsUsed { get; private set; }

        /// <summary>Son seçimde istendi mi; gölgesi istendi mi?</summary>
        public bool IsWanted { get; set; }
        public bool WantsShadow { get; set; }

        /// <summary>Görünürlük ve gölge payı (0-1), zamanla değişir.</summary>
        public float Fade { get; set; }
        public float Shadow { get; private set; }
        public bool HasShadow { get; private set; }

        public LampLight(Transform parent)
        {
            root = new GameObject("LampLight");
            root.transform.SetParent(parent, false);
            spot = Add(root, LightType.Spot, out spotData);
            spot.spotAngle = OuterAngle;
            spot.innerSpotAngle = InnerAngle;
            spot.shadowNearPlane = 0.1f;
            var child = new GameObject("Glow");
            child.transform.SetParent(root.transform, false);
            glow = Add(child, LightType.Point, out glowData);
        }

        private static Light Add(GameObject host, LightType type, out UniversalAdditionalLightData data)
        {
            Light light = host.AddComponent<Light>();
            light.type = type;
            light.shadows = LightShadows.None;
            light.useColorTemperature = false;
            light.enabled = false; // Nesne hep açık kalır; bileşeni açmak nesneyi açmaktan ucuzdur.
            data = host.AddComponent<UniversalAdditionalLightData>();
            return light;
        }

        public void Begin(in LampSource source, LampPalette palette, uint layer)
        {
            Source = source;
            IsUsed = true;
            Fade = 0f;
            Shadow = 0f;
            HasShadow = false;
            shownPower = shownShadow = -1f;
            cellLayer = layer;
            root.transform.SetPositionAndRotation(source.Position, Quaternion.LookRotation(source.Direction, Mathf.Abs(source.Direction.y) > 0.99f ? Vector3.forward : Vector3.up));
            // Duvar lambasında parlama duvardan dik uzaklaşır; aşağı kaymaz.
            var outward = new Vector3(source.Direction.x, 0f, source.Direction.z);
            Vector3 away = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.down;
            glow.transform.position = source.Position + away * (source.IsPair ? PairGlowDrop : GlowDrop);
            glow.range = source.IsPair ? PairGlowRange : GlowRange;
            spot.range = source.Height + ExtraRange;
            spot.color = glow.color = palette.Colors[source.Tint];
            scale = palette.Intensities[source.Tint] * Mathf.Pow(source.Height / ReferenceHeight, HeightPower);
            spot.shadows = LightShadows.None;
            spotData.renderingLayers = layer;
            glowData.renderingLayers = layer;
            spot.enabled = glow.enabled = true;
        }

        public void End()
        {
            IsUsed = false;
            HasShadow = false;
            spot.enabled = glow.enabled = false;
        }

        /// <summary>
        /// Gölgeli ışık her katmanı aydınlatır (duvarı gölge keser). Gölgesiz ışık yalnızca kendi hücresinin katmanını:
        /// duvardan komşu odaya sızmaz.
        /// </summary>
        public void SetShadow(float value)
        {
            Shadow = value;
            bool has = value > 0f;
            if (has != HasShadow)
            {
                HasShadow = has;
                spot.shadows = has ? LightShadows.Soft : LightShadows.None;
                spotData.renderingLayers = has ? uint.MaxValue : cellLayer;
            }

            if (has && shownShadow != value) spot.shadowStrength = shownShadow = value;
        }

        public void Show(float time)
        {
            float level = Source.Flickering > 0f ? LampFlicker.Level(LampFlicker.LevelIndex(Source.Phase, time)) : 1f;
            float power = Fade * (Source.Steady + Source.Flickering * level) * scale;
            if (Mathf.Abs(power - shownPower) < 1e-4f) return;

            shownPower = power;
            spot.intensity = power * SpotPower;
            glow.intensity = power * GlowPower;
        }
    }
}
