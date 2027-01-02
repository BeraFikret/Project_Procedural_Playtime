using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Havuzdaki tek ışık (görevi sabittir). Gölgeli ve gölgesiz spotun biçimi ve gücü aynıdır; kademeler bu yüzden
    /// sınırda eşit parlaktır.
    /// </summary>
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

        // Işıklı parçalar (bölüm 22). Fanın ışığı duvarın arkasındadır; yakın düzlem duvarı atlar, kanatları atlamaz.
        private const float ProjectorOuter = 70f, ProjectorInner = 25f, ProjectorRange = 32f;
        private const float FanOuter = 105f, FanInner = 80f, FanRange = 12f, FanNear = 0.3f, Near = 0.1f;

        // Ameliyat lambası geniş ve kısa, röntgen panosu zayıf ve yakın.
        private const float SurgicalOuter = 125f, SurgicalInner = 70f, SurgicalRange = 6f, XrayOuter = 140f, XrayInner = 60f, XrayRange = 4f;
        private const float BulbGlowRange = 3.5f;

        private LampSource source;

        private readonly Light light;
        private readonly UniversalAdditionalLightData data;
        private float shown, scale;
        private uint layer;
        private bool isSharp = true;

        public LampLightKind Kind { get; }
        public ulong Key { get; private set; }
        public ulong CellId { get; private set; }

        /// <summary>İstenen ve şu anki pay (0-1); şu anki pay isteneni kısa sürede yakalar.</summary>
        public float Target { get; set; }
        public float Weight { get; set; }

        /// <summary>Lambanın (dilimin) bu karedeki gücü, titreme dahil.</summary>
        public float Power { get; set; }

        /// <summary>1024'lük gölge haritası mı (değilse 512)?</summary>
        public bool IsSharp
        {
            get => isSharp;
            set
            {
                if (isSharp == value) return;

                isSharp = value;
                data.additionalLightsShadowResolutionTier = value
                    ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh
                    : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            }
        }

        public LampLight(Transform parent, LampLightKind kind)
        {
            Kind = kind;
            var host = new GameObject("LampLight" + kind);
            host.transform.SetParent(parent, false);
            light = host.AddComponent<Light>();
            light.type = kind == LampLightKind.Glow ? LightType.Point : LightType.Spot;
            light.shadows = kind == LampLightKind.Shadowed ? LightShadows.Soft : LightShadows.None;
            light.shadowNearPlane = Near;
            light.shadowStrength = 1f;
            light.useColorTemperature = false;
            light.enabled = false; // Nesne hep açık kalır; bileşeni açmak nesneyi açmaktan ucuzdur.
            data = host.AddComponent<UniversalAdditionalLightData>();
            layer = uint.MaxValue;
            data.renderingLayers = layer;
            if (kind == LampLightKind.Shadowed) IsSharp = false;
        }

        public void Begin(ulong key, in LampSource source, LampPalette palette)
        {
            this.source = source;
            Key = key;
            CellId = source.CellId;
            Weight = 0f;
            shown = 0f;
            light.intensity = 0f;
            light.color = palette.Colors[source.Tint];
            scale = palette.Intensities[source.Tint] * Mathf.Pow(source.Height / ReferenceHeight, HeightPower);
            if (Kind == LampLightKind.Glow)
            {
                // Duvar lambasında parlama duvardan dik uzaklaşır; aşağı kaymaz.
                var outward = new Vector3(source.Direction.x, 0f, source.Direction.z);
                Vector3 away = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.down;
                float drop = source.Kind == KitLampKind.Tube ? GlowDrop : 0f, range = GlowRange;
                if (source.Kind == KitLampKind.Bulb) range = BulbGlowRange;
                light.transform.position = source.Position + away * (source.IsPair ? PairGlowDrop : drop);
                light.range = source.IsPair ? PairGlowRange : range;
            }
            else
            {
                light.transform.SetPositionAndRotation(source.Position, Quaternion.LookRotation(source.Direction, Mathf.Abs(source.Direction.y) > 0.99f ? Vector3.forward : Vector3.up));
                bool isProjector = source.Kind == KitLampKind.Projector, isFan = source.Kind == KitLampKind.Fan;
                bool isSurgical = source.Kind == KitLampKind.Surgical, isXray = source.Kind == KitLampKind.Xray;
                light.range = isSurgical ? SurgicalRange : isXray ? XrayRange : isProjector ? ProjectorRange : isFan ? FanRange : source.Height + ExtraRange;
                light.spotAngle = isSurgical ? SurgicalOuter : isXray ? XrayOuter : isProjector ? ProjectorOuter : isFan ? FanOuter : OuterAngle;
                light.innerSpotAngle = isSurgical ? SurgicalInner : isXray ? XrayInner : isProjector ? ProjectorInner : isFan ? FanInner : InnerAngle;
                light.shadowNearPlane = isFan ? FanNear : Near;
            }

            light.enabled = true;
        }

        /// <summary>Gölgesiz ışığın katmanı (gölgeli ışık hep bütün katmanlardadır).</summary>
        public void SetLayer(uint value)
        {
            if (Kind == LampLightKind.Shadowed || layer == value) return;

            layer = value;
            data.renderingLayers = value;
        }

        public void End()
        {
            light.enabled = false;
            if (Kind == LampLightKind.Shadowed) IsSharp = false;
        }

        public void Show(float time)
        {
            // Ampul sallanırken ışığı (ve gölgesi) da sallanır.
            if (source.Kind == KitLampKind.Bulb && Kind != LampLightKind.Glow)
            {
                Quaternion sway = KitMover.Sway(source.Phase, time);
                Vector3 hook = Vector3.up * (float)KitPlanner.BulbDrop;
                light.transform.SetPositionAndRotation(source.Position + hook - sway * hook, sway * Quaternion.LookRotation(Vector3.down, Vector3.forward));
            }

            // Devrilen projektörün ışığı da onunla döner.
            if (source.Prop != null && source.Prop.IsLive)
            {
                Vector3 way = source.Direction;
                light.transform.SetPositionAndRotation(source.Position, Quaternion.LookRotation(way, Mathf.Abs(way.y) > 0.99f ? Vector3.forward : Vector3.up));
            }

            float power = Weight * Power * scale * (Kind == LampLightKind.Glow ? GlowPower : SpotPower);
            if (Mathf.Abs(power - shown) < 1e-4f) return;

            shown = power;
            light.intensity = power;
        }
    }
}
