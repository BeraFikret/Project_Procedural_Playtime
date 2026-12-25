using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Sis, ortam ışığı ve kamera arka planı. Sis mesafesi yükleme yarıçapından hesaplanır;
    /// böylece chunk'ların belirmesi sisin arkasında kalır.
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

        [SerializeField] private WorldStreamerBase streamer;
        [Tooltip("Gökyüzü ışığı (Directional Light). Yeraltına girmesini tavan plakalarının gölgesi engeller.")]
        [SerializeField] private Light sun;
        [Tooltip("Boşsa Camera.main kullanılır.")]
        [SerializeField] private Camera targetCamera;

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
            if (cameraToSet != null)
            {
                cameraToSet.clearFlags = CameraClearFlags.SolidColor;
                cameraToSet.backgroundColor = FogColor;

                // Sisin bittiği yerden önce kesilmesin.
                cameraToSet.farClipPlane = Mathf.Max(cameraToSet.farClipPlane, fogEnd * 1.25f);
            }
        }

        private static Color Gray(float value) => new Color(value, value, value);
    }
}
