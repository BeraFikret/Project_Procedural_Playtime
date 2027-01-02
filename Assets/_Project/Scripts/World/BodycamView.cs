using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Gövde kamerası görünümü (J; DESIGN.md bölüm 22): balıkgözü, vignette, kumlanma, renk kayması, güçlü bloom, sınırlı
    /// göz alışması ve hafif sallanma. Sallanma yalnızca çizim sırasında kameraya eklenir ve hemen geri alınır: bakış,
    /// nişan ve kapı ışını etkilenmez. Yansımayı da yalnızca görünürde su varken açar. Dururken bellek ayırmaz.
    /// </summary>
    [DefaultExecutionOrder(210)]
    [DisallowMultipleComponent]
    public sealed class BodycamView : MonoBehaviour
    {
        private const float ReadEvery = 0.1f, StepMeters = 1.6f, WalkSpeed = 5f;
        private const float SwayDegrees = 0.35f, RollDegrees = 0.3f, SwayMeters = 0.012f;

        [SerializeField] private AtmosphereSettings settings;
        [SerializeField] private Camera view;
        [SerializeField] private ChunkStreamer3D streamer;

        private Volume look, reflection;
        private ColorAdjustments exposure;
        private FilmGrain grain;
        private LuminanceProbe probe;
        private Rigidbody body;
        private float nextRead, walked, moving;
        private Vector3 angles, offset;

        // Çizim sırasında değişen kameranın eski yeri.
        private Vector3 savedPosition;
        private Quaternion savedRotation;
        private bool isSwayed;

        public bool IsOn { get; private set; }

        /// <summary>Şu anki göz alışması (EV).</summary>
        public float Exposure { get; private set; }

        /// <summary>Ölçülen ortalama parlaklık (LINEAR; ölçüm yoksa eksi).</summary>
        public float Luminance => probe != null ? probe.Average : -1f;

        /// <summary>Görünümün uygulandığı kamera (görüntü testleri kendi kamerasını verir).</summary>
        public Camera View
        {
            get => view;
            set => view = value;
        }

        public void Configure(AtmosphereSettings settings, Camera view, ChunkStreamer3D streamer)
        {
            this.settings = settings;
            this.view = view;
            this.streamer = streamer;
        }

        public void SetOn(bool on)
        {
            IsOn = on;
            if (look != null) look.weight = on ? 1f : 0f;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (settings == null || view == null || streamer == null)
            {
                Debug.LogError("BodycamView: ayarlar, kamera ya da streamer atanmamış.", this);
                enabled = false;
                return;
            }

            CreateVolumes(settings.Bodycam);
            SetOn(settings.Bodycam.OnAtStart);
        }

        private void CreateVolumes(BodycamData data)
        {
            look = NewVolume("GovdeKamerasi", 10f);
            VolumeProfile profile = look.profile;
            var lens = profile.Add<LensDistortion>();
            lens.intensity.Override(data.Fisheye);
            lens.scale.Override(1f + 0.12f * data.Fisheye);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(data.Vignette);
            vignette.smoothness.Override(0.45f);
            var shift = profile.Add<ChromaticAberration>();
            shift.intensity.Override(data.ColorShift);
            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(data.Bloom);
            grain = profile.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium1);
            grain.response.Override(0.75f);
            grain.intensity.Override(data.Grain);
            exposure = profile.Add<ColorAdjustments>();
            exposure.postExposure.Override(0f);
#if URP_SCREEN_SPACE_REFLECTION
            reflection = NewVolume("YansimaKapali", 20f);
            reflection.profile.Add<ScreenSpaceReflectionVolumeSettings>().mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled);
#endif
        }

        private Volume NewVolume(string name, float priority)
        {
            var host = new GameObject(name);
            host.transform.SetParent(streamer.transform, false);
            var volume = host.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = priority;
            volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            return volume;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            Restore();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.J)) SetOn(!IsOn);
        }

        private void LateUpdate()
        {
            // Su ya da parlak zemin yoksa yansıma hesaplanmaz.
            if (reflection != null) reflection.weight = streamer.HasReflection ? 0f : 1f;
            if (!IsOn) return;

            Adapt(Time.deltaTime);
            Walk(Time.deltaTime);
        }

        private void Adapt(float deltaTime)
        {
            BodycamData data = settings.Bodycam;
            float target = TargetExposure(data, Luminance);

            // Süre, farkın ~%95'inin kapandığı andır.
            float seconds = (target > Exposure ? data.ToDark : data.ToBright) / 3f;
            Exposure = Mathf.Lerp(Exposure, target, 1f - Mathf.Exp(-deltaTime / seconds));
            exposure.postExposure.value = Exposure;
            float dark = data.Brighten > 0f ? Mathf.Clamp01(Exposure / data.Brighten) : 0f;
            grain.intensity.value = Mathf.Clamp01(data.Grain + data.GrainInDark * dark);
        }

        /// <summary>Ölçülen parlaklığın istediği pozlama (EV), sınırlar içinde.</summary>
        internal static float TargetExposure(BodycamData data, float luminance) => luminance < 0f
            ? 0f
            : Mathf.Clamp(0.5f * Mathf.Log(data.Middle / Mathf.Max(luminance, 1e-4f), 2f), -data.Darken, data.Brighten);

        // Gövdeye takılı kamera: adımla küçük, gecikmeli sallanma.
        private void Walk(float deltaTime)
        {
            BodycamData data = settings.Bodycam;
            Vector3 velocity = body != null && !body.isKinematic ? body.linearVelocity : Vector3.zero;
            float speed = Mathf.Abs(velocity.y) > 6f ? 0f : new Vector2(velocity.x, velocity.z).magnitude;
            moving = Mathf.Lerp(moving, Mathf.Clamp01(speed / WalkSpeed), 1f - Mathf.Exp(-deltaTime / 0.3f));
            walked += speed * deltaTime;
            float step = walked / StepMeters * Mathf.PI, amount = data.Sway * moving;
            var wantedAngles = new Vector3(Mathf.Sin(2f * step) * SwayDegrees, Mathf.Sin(step) * SwayDegrees, Mathf.Sin(step) * RollDegrees) * amount;
            var wantedOffset = new Vector3(Mathf.Sin(step) * SwayMeters, Mathf.Cos(2f * step) * SwayMeters, 0f) * amount;
            float follow = 1f - Mathf.Exp(-deltaTime / data.SwayLag);
            angles = Vector3.Lerp(angles, wantedAngles, follow);
            offset = Vector3.Lerp(offset, wantedOffset, follow);
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || !IsOn) return;

            if (streamer.IsLampLit && Time.time >= nextRead)
            {
                nextRead = Time.time + ReadEvery;
                probe ??= new LuminanceProbe();
                probe.Request();
                camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(probe);
            }

            if (angles == Vector3.zero || isSwayed) return;

            Transform t = camera.transform;
            savedPosition = t.localPosition;
            savedRotation = t.localRotation;
            isSwayed = true;
            t.localPosition = savedPosition + savedRotation * offset;
            t.localRotation = savedRotation * Quaternion.Euler(angles);
        }

        private void AfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view) Restore();
        }

        private void Restore()
        {
            if (!isSwayed) return;

            isSwayed = false;
            if (view != null) view.transform.SetLocalPositionAndRotation(savedPosition, savedRotation);
        }

        private void OnDestroy()
        {
            probe?.Destroy();
            DestroyVolume(look);
            DestroyVolume(reflection);
        }

        private static void DestroyVolume(Volume volume)
        {
            if (volume == null) return;
            CoreUtils.Destroy(volume.profile);
            Destroy(volume.gameObject);
        }
    }
}
