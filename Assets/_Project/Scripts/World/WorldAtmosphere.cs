using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Sis, ortam ışığı ve kamera arka planı. Sis mesafesi yükleme yarıçapından hesaplanır;
    /// böylece chunk'ların belirmesi sisin arkasında kalır. Lambalar yanarken (tesis) güneş kapalıdır; ortam ışığı ve sis
    /// rengi oyuncunun alanından gelir ve yumuşak geçer (DESIGN.md bölüm 21).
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

        // Taşıyıcı ayak ve büyük kapı ağzı: lamba yok, nötr görünümün biraz koyusu (LINEAR çarpan).
        private const float SupportShare = 0.7f;
        private const float BlendSeconds = 2f;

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
        private (int Kelvin, float Ambient, bool IsSupport) known;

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
                Show();
                return;
            }

            if (!isLit) return;

            if (ReadTarget())
            {
                from = shown;
                blend = 0f;
            }

            if (blend >= 1f) return;

            blend = Mathf.Min(1f, blend + Time.deltaTime / BlendSeconds);
            shown = Look.Lerp(from, to, Mathf.SmoothStep(0f, 1f, blend));
            Show();
        }

        // Oyuncunun alanı değiştiyse yeni hedefi kurar. Alanı olmayan yerde (hücreler arası an) eskisi sürer.
        private bool ReadTarget()
        {
            if (!facility.TryGetLighting(out Core.Kit.KitLighting lighting, out bool isSupport)) return false;

            (int, float, bool) key = isSupport ? (0, 0f, true) : (lighting.Kelvin, (float)lighting.Ambient, false);
            if (key.Equals(known) && to.Sky.a > 0f) return false;

            known = key;
            if (isSupport)
            {
                to = new Look
                {
                    Sky = AmbientSky.linear * SupportShare,
                    Equator = AmbientEquator.linear * SupportShare,
                    Ground = AmbientGround.linear * SupportShare,
                    Fog = FogColor.linear * SupportShare,
                };
                return true;
            }

            Color ambient = LampPalette.LinearTint(lighting) * (float)lighting.Ambient;
            to = new Look { Sky = ambient * SkyShare, Equator = ambient * EquatorShare, Ground = ambient * GroundShare, Fog = ambient * FogShare };
            return true;
        }

        private void Show()
        {
            RenderSettings.ambientSkyColor = Opaque(shown.Sky);
            RenderSettings.ambientEquatorColor = Opaque(shown.Equator);
            RenderSettings.ambientGroundColor = Opaque(shown.Ground);
            Color fog = Opaque(shown.Fog);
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
