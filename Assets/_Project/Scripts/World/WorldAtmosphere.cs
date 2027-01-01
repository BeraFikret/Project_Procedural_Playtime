using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Sis, ortam ışığı ve kamera arka planı. Sis mesafesi yükleme yarıçapından hesaplanır;
    /// böylece chunk'ların belirmesi sisin arkasında kalır. Lambalar yanarken (tesis) güneş kapalıdır; ortam ışığı ve sis
    /// rengi oyuncunun alanından gelir ve yumuşak geçer; taşıyıcı ayakta zifiri karanlıktır, oraya geçiş süreye değil
    /// konuma bağlıdır (DESIGN.md bölüm 21).
    /// </summary>
    public class WorldAtmosphere : MonoBehaviour
    {
        // Nötr gri görünüm: yön farkını yalnızca üç tonlu ortam ışığı verir.
        private static readonly Color FogColor = Gray(0.5f);
        private static readonly Color AmbientSky = Gray(0.78f);     // Yukarı bakan yüzler (zemin).
        private static readonly Color AmbientEquator = Gray(0.58f); // Yana bakan yüzler (duvar).
        private static readonly Color AmbientGround = Gray(0.36f);  // Aşağı bakan yüzler (tavan).

        // Hafif soğuk beyaz.
        private static readonly Color SunColor = new Color(0.92f, 0.96f, 1f);
        private const float SunIntensity = 0.8f;

        // Gölge kamerasının yakın düzlemi geri alınır; yoksa 60 m'lik tavan üçgenleri bu düzlemde ezilir ve
        // kapalı odaya güneş sızar.
        private const float SunShadowNearPlane = 10f;

        // Alanın ortam ışığı (LINEAR, tablodan) yönlere bu paylarla bölünür; sis, uzaktaki yüzeyin tonundadır.
        private const float SkyShare = 1f, EquatorShare = 0.8f, GroundShare = 0.6f, FogShare = 0.45f;

        private const float BlendSeconds = 2f;

        // Ayağın sisi ve arka planı hafif soğuk (LINEAR, parlaklıkla çarpılır).
        private static readonly Color SupportTint = new Color(0.8f, 1f, 1.05f);

        // Bir karede bundan uzağa giden hedef ışınlanmıştır: karanlık hemen yerine oturur.
        private const float TeleportMeters = 30f;

        [SerializeField] private WorldStreamerBase streamer;
        [Tooltip("Gökyüzü ışığı (Directional Light). Yeraltına girmesini tavan plakalarının gölgesi engeller.")]
        [SerializeField] private Light sun;
        [Tooltip("Boşsa Camera.main kullanılır.")]
        [SerializeField] private Camera targetCamera;

        private struct Look
        {
            // Hepsi LINEAR.
            public Color Sky, Equator, Ground, Fog;

            public static Look Lerp(in Look a, in Look b, float t) => new Look
            {
                Sky = Color.Lerp(a.Sky, b.Sky, t),
                Equator = Color.Lerp(a.Equator, b.Equator, t),
                Ground = Color.Lerp(a.Ground, b.Ground, t),
                Fog = Color.Lerp(a.Fog, b.Fog, t),
            };
        }

        private ChunkStreamer3D facility;
        private Camera view;
        private UniversalAdditionalCameraData viewData;
        private Look from, to, shown;
        private float blend = 1f;
        private bool isLit;
        private (int Kelvin, float Ambient) known;

        // Ayağın karanlığı (0-1): konumdan gelir; yalnızca galeriden yan odaya geçince ve uçarken hızı sınırlanır.
        private float darkness;
        private Vector3 lastTarget;

        /// <summary>Referansları koddan verir (testler ve sahne kurulum script'i için).</summary>
        public void Configure(WorldStreamerBase streamer, Light sun, Camera targetCamera)
        {
            this.streamer = streamer;
            this.sun = sun;
            this.targetCamera = targetCamera;
        }

        private void Start()
        {
            Apply();
            facility = streamer as ChunkStreamer3D;
        }

        private void LateUpdate()
        {
            if (facility == null) return;

            if (facility.IsLampLit != isLit)
            {
                if (isLit)
                {
                    isLit = false;
                    SetPostProcessing(false);
                    Apply();
                    return;
                }

                // Alan henüz bilinmiyorsa (ilk hücre kurulmadı) nötr görünüm sürer.
                if (!facility.TryGetLighting(out _, out _)) return;

                isLit = true;
                if (sun != null) sun.enabled = false;
                SetPostProcessing(true);
                ReadTarget();
                from = shown = to;
                blend = 1f;
                darkness = facility.SupportDarkness;
                lastTarget = facility.TargetPosition;
                Show();
                return;
            }

            if (!isLit) return;

            if (ReadTarget())
            {
                from = shown;
                blend = 0f;
            }

            bool changed = UpdateDarkness();
            if (blend >= 1f && !changed) return;

            // Zifiri karanlıkta alanın ışığı görünmez: geçiş beklemeden biter.
            blend = darkness >= 1f ? 1f : Mathf.Min(1f, blend + Time.deltaTime / BlendSeconds);
            shown = Look.Lerp(from, to, Mathf.SmoothStep(0f, 1f, blend));
            Show();
        }

        private bool UpdateDarkness()
        {
            float target = facility.SupportDarkness, before = darkness;
            Vector3 position = facility.TargetPosition;
            bool teleported = (position - lastTarget).sqrMagnitude > TeleportMeters * TeleportMeters;
            lastTarget = position;
            darkness = teleported ? target : Mathf.MoveTowards(darkness, target, Time.deltaTime / BlendSeconds);
            return darkness != before;
        }

        // Oyuncunun alanı değiştiyse yeni hedefi kurar. Alanı olmayan yerde (ayak, hücreler arası an) eskisi sürer.
        private bool ReadTarget()
        {
            if (!facility.TryGetLighting(out Core.Kit.KitLighting lighting, out bool isSupport) || isSupport) return false;

            (int, float) key = (lighting.Kelvin, (float)lighting.Ambient);
            if (key.Equals(known) && to.Sky.a > 0f) return false;

            known = key;
            Color ambient = LampPalette.LinearTint(lighting) * (float)lighting.Ambient;
            to = new Look { Sky = ambient * SkyShare, Equator = ambient * EquatorShare, Ground = ambient * GroundShare, Fog = ambient * FogShare };
            return true;
        }

        private void Show()
        {
            SupportLightData leg = facility.SupportLight;
            Color dark = leg != null ? SupportTint * leg.Ambient : Color.black;
            RenderSettings.ambientSkyColor = Opaque(Color.Lerp(shown.Sky, dark * SkyShare, darkness));
            RenderSettings.ambientEquatorColor = Opaque(Color.Lerp(shown.Equator, dark * EquatorShare, darkness));
            RenderSettings.ambientGroundColor = Opaque(Color.Lerp(shown.Ground, dark * GroundShare, darkness));
            Color fog = Opaque(Color.Lerp(shown.Fog, leg != null ? SupportTint * leg.Fog : Color.black, darkness));
            RenderSettings.fogColor = fog;
            if (view != null) view.backgroundColor = fog;
        }

        private static Color Opaque(Color linear)
        {
            Color c = linear.gamma;
            c.a = 1f;
            return c;
        }

        private void SetPostProcessing(bool on)
        {
            if (viewData != null) viewData.renderPostProcessing = on;
        }

        /// <summary>Ayarları etkin sahneye uygular.</summary>
        public void Apply()
        {
            if (streamer == null)
            {
                Debug.LogError("WorldAtmosphere: Streamer atanmamış.", this);
                return;
            }

            float fogEnd = streamer.FogEndMeters;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogStartDistance = streamer.FogStartMeters;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.reflectionIntensity = 0f; // Yeraltı: parlak zemin gökyüzünü yansıtmaz, yalnızca ekrandakini.
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;

            if (sun != null)
            {
                sun.enabled = true;
                sun.useColorTemperature = false;
                sun.color = SunColor;
                sun.intensity = SunIntensity;
                sun.shadows = LightShadows.Soft;
                sun.shadowNearPlane = SunShadowNearPlane;
            }

            Camera cameraToSet = targetCamera != null ? targetCamera : Camera.main;
            view = cameraToSet;
            if (cameraToSet != null)
            {
                viewData = Application.isPlaying ? cameraToSet.GetUniversalAdditionalCameraData() : null;
                cameraToSet.clearFlags = CameraClearFlags.SolidColor;
                cameraToSet.backgroundColor = FogColor;

                // Sisin bittiği yerden önce kesilmesin.
                cameraToSet.farClipPlane = Mathf.Max(cameraToSet.farClipPlane, fogEnd * 1.25f);
            }
        }

        private static Color Gray(float value) => new Color(value, value, value);
    }
}
