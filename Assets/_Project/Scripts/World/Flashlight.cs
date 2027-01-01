using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// El feneri (F; DESIGN.md bölüm 22): kameranın ortasından değil sağ elden çıkan, desenli, gölgeli spot. Bakışı biraz
    /// geriden izler, yürürken sallanır, duvarın içine girmez. Vurduğu yerde yüzeyin renginde zayıf bir ışık sekmeyi taklit
    /// eder; huzmede toz görünür. Oyuncunun hareketine ve bakışına dokunmaz. Dururken bellek ayırmaz.
    /// </summary>
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    public sealed class Flashlight : MonoBehaviour
    {
        // 2048'lik gölge haritası, 512'lik birimle.
        private const int ShadowUnits = 16;

        private const float HandRadius = 0.06f, StepMeters = 1.6f, WalkSpeed = 5f, BounceOut = 1f;
        private const float DustBox = 9f, DustRadius = 0.004f, DustShare = 0.02f, DustFade = 1.5f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private AtmosphereSettings settings;
        [Tooltip("Oyuncunun kamerası.")]
        [SerializeField] private Transform view;
        [SerializeField] private ChunkStreamer3D streamer;
        [Tooltip("Işığın vurduğu yüzeyler (oyuncu hariç).")]
        [SerializeField] private LayerMask surfaces = ~0;

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private readonly Dictionary<Collider, Renderer> renderers = new Dictionary<Collider, Renderer>();
        private Light beam, bounce;
        private UniversalAdditionalLightData bounceData;
        private Texture2D cookie;
        private HaloBatch dustBatch;
        private Vector3[] dust;
        private Rigidbody body;
        private Quaternion aim;
        private Vector3 lastView;
        private float walked, moving, near, bounceLevel;
        private Color bounceColor = Color.gray;

        /// <summary>Açık mı? F tuşu değiştirir.</summary>
        public bool IsOn { get; private set; }

        /// <summary>Elektrik olayının payı (0-1); ışığı keser, feneri kapatmaz.</summary>
        public float Level { get; set; } = 1f;

        public Light Beam => beam;
        public Light Bounce => bounce;

        /// <summary>İzlenen kamera (görüntü testleri kendi kamerasını verir).</summary>
        public Transform View
        {
            get => view;
            set
            {
                view = value;
                Snap();
            }
        }

        public void Configure(AtmosphereSettings settings, Transform view, ChunkStreamer3D streamer, LayerMask surfaces)
        {
            this.settings = settings;
            this.view = view;
            this.streamer = streamer;
            this.surfaces = surfaces;
        }

        public void SetOn(bool on)
        {
            if (on == IsOn || (on && (settings == null || view == null))) return;

            IsOn = on;
            if (on && beam == null) Create();
            if (beam != null) beam.enabled = bounce.enabled = on;
            if (streamer != null) streamer.ReservedShadowUnits = on ? ShadowUnits : 0;
            if (on) Snap();
        }

        /// <summary>Gecikmesiz yerine oturur (açılışta ve ışınlanınca).</summary>
        public void Snap()
        {
            if (view == null) return;

            aim = view.rotation;
            lastView = view.position;
            near = settings != null ? settings.Flashlight.NearMeters : 0f;
        }

        private void Awake() => body = GetComponent<Rigidbody>();

        private void Create()
        {
            FlashlightData data = settings.Flashlight;
            beam = NewLight("Fener", LightType.Spot, out UniversalAdditionalLightData beamData);
            beam.shadows = LightShadows.Soft;
            beam.shadowNearPlane = 0.08f;
            beam.cookie = cookie = FlashlightCookie.Create();

            // Low katmanı 2048'dir (Işık Kur); yalnızca fener kullanır.
            beamData.additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
            beamData.softShadowQuality = SoftShadowQuality.High;
            bounce = NewLight("FenerSekme", LightType.Point, out bounceData);
            dustBatch = new HaloBatch(settings.HaloShader);
            dust = new Vector3[data.DustCount];
            for (int i = 0; i < dust.Length; i++)
            {
                ulong h = Core.Hashing.WorldHash.Mix64((ulong)i + 77UL);
                dust[i] = new Vector3((h & 0xFFFF) / 65536f, ((h >> 16) & 0xFFFF) / 65536f, ((h >> 32) & 0xFFFF) / 65536f) * DustBox;
            }
        }

        private static Light NewLight(string name, LightType type, out UniversalAdditionalLightData data)
        {
            var host = new GameObject(name);
            var light = host.AddComponent<Light>();
            light.type = type;
            light.shadows = LightShadows.None;
            light.useColorTemperature = false;
            light.enabled = false;
            data = host.AddComponent<UniversalAdditionalLightData>();
            data.renderingLayers = uint.MaxValue;
            return light;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F)) SetOn(!IsOn);
        }

        private void LateUpdate()
        {
            if (IsOn && view != null) Tick(Time.deltaTime, Time.time);
        }

        /// <summary>Bir karelik iş (testler bellek ayırmadığını bununla ölçer).</summary>
        public void Tick(float deltaTime, float time)
        {
            FlashlightData data = settings.Flashlight;
            Vector3 eye = view.position;
            if ((eye - lastView).sqrMagnitude > 9f) Snap();
            aim = Quaternion.Slerp(aim, view.rotation, 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.001f, data.LagSeconds)));
            lastView = eye;

            Vector3 origin = Hand(eye, data.Hand);
            Quaternion rotation = aim * Sway(data, deltaTime, time);
            Vector3 forward = rotation * Vector3.forward;
            beam.transform.SetPositionAndRotation(origin, rotation);
            beam.spotAngle = data.OuterAngle;
            beam.innerSpotAngle = data.InnerAngle;
            beam.range = data.Range;
            beam.color = data.Color;

            bool found = Cast(origin, forward, data.Range, 0f, out RaycastHit hit);
            float distance = found ? hit.distance : data.Range;
            near = Mathf.Lerp(near, distance, 1f - Mathf.Exp(-deltaTime / 0.12f));
            float ease = data.NearMeters <= 0f ? 1f : Mathf.Clamp01(near / data.NearMeters);
            float power = data.Power * Level * Mathf.Max(0.004f, ease * ease);
            beam.intensity = power;
            ShowBounce(data, found, hit, origin, power, deltaTime);
            DrawDust(data, origin, forward, distance, time);
        }

        // Elin yeri; kamera ile el arasında yüzey varsa ışık onun önünde kalır.
        private Vector3 Hand(Vector3 eye, Vector3 offset)
        {
            Vector3 wanted = view.rotation * offset;
            float length = wanted.magnitude;
            if (length < 1e-3f) return eye;

            Vector3 direction = wanted / length;
            return Cast(eye, direction, length + HandRadius, HandRadius, out RaycastHit hit) ? eye + direction * Mathf.Max(0f, Mathf.Min(length, hit.distance - 0.02f)) : eye + wanted;
        }

        private Quaternion Sway(FlashlightData data, float deltaTime, float time)
        {
            Vector3 velocity = body != null && !body.isKinematic ? body.linearVelocity : Vector3.zero;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            if (Mathf.Abs(velocity.y) > 6f) speed = 0f; // Düşerken adım atılmaz.
            moving = Mathf.Lerp(moving, Mathf.Clamp01(speed / WalkSpeed), 1f - Mathf.Exp(-deltaTime / 0.25f));
            walked += speed * deltaTime;
            float step = walked / StepMeters * Mathf.PI;
            float pitch = data.WalkSway * moving * 0.6f * Mathf.Sin(2f * step) + data.IdleSway * (Mathf.PerlinNoise(time * 0.9f, 3.1f) - 0.5f) * 2f;
            float yaw = data.WalkSway * moving * Mathf.Sin(step) + data.IdleSway * (Mathf.PerlinNoise(7.7f, time * 0.8f) - 0.5f) * 2f;
            return Quaternion.Euler(pitch, yaw, 0f);
        }

        private bool Cast(Vector3 origin, Vector3 direction, float range, float radius, out RaycastHit nearest)
        {
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, direction, hits, range, surfaces, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, direction, hits, range, surfaces, QueryTriggerInteraction.Ignore);
            nearest = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.rigidbody == body && body != null || found && hit.distance >= nearest.distance) continue;

                nearest = hit;
                found = true;
            }

            return found;
        }

        // Sekme taklidi: vurulan yerin biraz önünde, yüzeyin renginde, geniş ve zayıf; uzaklıkla azalır.
        private void ShowBounce(FlashlightData data, bool found, in RaycastHit hit, Vector3 origin, float power, float deltaTime)
        {
            float wanted = 0f;
            if (found)
            {
                Renderer surface = RendererOf(hit.collider);
                Color albedo = surface != null && surface.sharedMaterial != null && surface.sharedMaterial.HasProperty(BaseColor)
                    ? surface.sharedMaterial.GetColor(BaseColor).linear
                    : new Color(0.5f, 0.4f, 0.28f); // Kitin kutuları: kolon turuncusuyla gri arası.
                bounceColor = Color.Lerp(bounceColor, albedo * data.Color, 1f - Mathf.Exp(-deltaTime / 0.1f));

                // Gölgesizdir: yalnızca vurduğu hücreyi aydınlatır, duvarın arkasına sızmaz.
                // Kitin kutusunun çizeri yoktur: oyuncunun hücresinin katmanı.
                if (surface != null) bounceData.renderingLayers = surface.renderingLayerMask & ~1u;
                else if (streamer.TargetCell != null) bounceData.renderingLayers = streamer.LightLayerOf(streamer.TargetCell.Id);
                // Yüzeye sokuldukça güç karesiyle azalır: duvarda parlak leke olmasın.
                float gap = Mathf.Min(BounceOut, hit.distance * 0.4f);
                bounce.transform.position = hit.point + hit.normal * gap;
                wanted = data.Power * Level * data.Bounce * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(near / Mathf.Max(0.01f, data.NearMeters))) * Mathf.Max(0.05f, Vector3.Dot(hit.normal, (origin - hit.point).normalized)) / (1f + 0.04f * hit.distance * hit.distance) * (gap * gap / (BounceOut * BounceOut));
            }

            bounceLevel = Level <= 0f ? 0f : Mathf.Lerp(bounceLevel, wanted, 1f - Mathf.Exp(-deltaTime / 0.08f));
            bounce.range = data.BounceRange;
            bounce.color = bounceColor.gamma;
            bounce.intensity = bounceLevel;
        }

        private Renderer RendererOf(Collider collider)
        {
            if (renderers.TryGetValue(collider, out Renderer found)) return found;

            if (renderers.Count > 4096) renderers.Clear();
            collider.TryGetComponent(out found);
            renderers.Add(collider, found);
            return found;
        }

        // Parçacıklar dünyada durur, kutu kamerayla kayar; yalnızca huzmenin içindekiler görünür.
        private void DrawDust(FlashlightData data, Vector3 origin, Vector3 forward, float distance, float time)
        {
            dustBatch.Clear();
            if (data.DustBrightness <= 0f || Level <= 0f) return;

            Vector3 center = origin + forward * (DustBox * 0.4f);
            float cosOuter = Mathf.Cos(data.OuterAngle * 0.42f * Mathf.Deg2Rad), cosInner = Mathf.Cos(data.InnerAngle * 0.5f * Mathf.Deg2Rad);
            Color linear = data.Color.linear;
            var tint = new Vector3(linear.r, linear.g, linear.b);
            var drift = new Vector3(0.04f * time, -0.025f * time, 0.03f * time);
            for (int i = 0; i < dust.Length; i++)
            {
                Vector3 sway = new Vector3(Mathf.Sin(time * 0.31f + i), Mathf.Sin(time * 0.23f + 2f * i), Mathf.Cos(time * 0.27f + 3f * i)) * 0.12f;
                Vector3 local = dust[i] + drift + sway - center;
                local = new Vector3(Mathf.Repeat(local.x, DustBox), Mathf.Repeat(local.y, DustBox), Mathf.Repeat(local.z, DustBox)) - Vector3.one * (DustBox * 0.5f);
                float edge = Mathf.Clamp01((DustBox * 0.5f - local.magnitude) / DustFade);
                Vector3 at = center + local, way = at - origin;
                float d = way.magnitude;
                if (edge <= 0f || d < 0.3f || d > distance) continue;

                float cone = Mathf.InverseLerp(cosOuter, cosInner, Vector3.Dot(way, forward) / d);
                float light = edge * cone * cone * data.Power * Level * DustShare * data.DustBrightness / (d * d + 1f);
                if (light < 0.004f) continue;
                dustBatch.Add(at, DustRadius * (1f + (i % 3) * 0.5f), tint * light, -1.1f);
            }

            dustBatch.Draw(new Bounds(center, Vector3.one * (2f * DustBox)));
        }

        private void OnDisable() => SetOn(false);

        private void OnDestroy()
        {
            if (beam == null) return;

            dustBatch.Destroy();
            Destroy(cookie);
            Destroy(beam.gameObject);
            Destroy(bounce.gameObject);
        }
    }
}
