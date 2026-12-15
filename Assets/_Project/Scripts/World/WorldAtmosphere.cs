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
        private const float FogEndRatio = 0.75f;
        private const float FogStartRatio = 0.3f;

        private static readonly Color FogColor = new Color(0.42f, 0.39f, 0.26f);
        private static readonly Color AmbientColor = new Color(0.50f, 0.47f, 0.33f);

        [SerializeField] private ChunkStreamer streamer;
        [Tooltip("Varsa kapatılır; kapalı mekânda güneş ışığı yoktur.")]
        [SerializeField] private Light sun;
        [Tooltip("Boşsa Camera.main kullanılır.")]
        [SerializeField] private Camera targetCamera;

        /// <summary>Referansları koddan verir (testler ve sahne kurulum script'i için).</summary>
        public void Configure(ChunkStreamer streamer, Light sun, Camera targetCamera)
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

            float fogEnd = FogEndRatio * streamer.LoadRadius * streamer.ChunkWorldSize;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogStartDistance = fogEnd * FogStartRatio;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AmbientColor;

            if (sun != null) sun.enabled = false;

            Camera cameraToSet = targetCamera != null ? targetCamera : Camera.main;
            if (cameraToSet != null)
            {
                cameraToSet.clearFlags = CameraClearFlags.SolidColor;
                cameraToSet.backgroundColor = FogColor;
            }
        }
    }
}
