using System.Text;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Chunk akışının sayılarını sol üstte gösterir. F3 ile açılıp kapanır.</summary>
    public class StreamingDebugHud : MonoBehaviour
    {
        private const float TextUpdateInterval = 0.25f;
        private const float FpsSmoothing = 0.05f;

        private static readonly Rect PanelRect = new Rect(10f, 10f, 360f, 190f);

        [SerializeField] private ChunkStreamer streamer;
        [SerializeField] private bool visible;

        private readonly StringBuilder builder = new StringBuilder(512);
        private readonly GUIContent content = new GUIContent();
        private GUIStyle style;
        private float smoothedDeltaTime;
        private float nextTextTime;

        /// <summary>Referansı koddan verir (sahne kurulum script'i için).</summary>
        public void Configure(ChunkStreamer streamer)
        {
            this.streamer = streamer;
        }

        private void Awake()
        {
            // GUILayout kullanılmıyor; kapatınca OnGUI'nin kare başına ek yükü azalır.
            useGUILayout = false;
        }

        private void Update()
        {
            float deltaTime = Time.unscaledDeltaTime;
            smoothedDeltaTime = smoothedDeltaTime <= 0f
                ? deltaTime
                : Mathf.Lerp(smoothedDeltaTime, deltaTime, FpsSmoothing);

            if (Input.GetKeyDown(KeyCode.F3))
            {
                visible = !visible;
                nextTextTime = 0f;
            }

            // Metin her karede değil, saniyede ~4 kez yenilenir.
            if (visible && streamer != null && Time.unscaledTime >= nextTextTime)
            {
                nextTextTime = Time.unscaledTime + TextUpdateInterval;
                RebuildText();
            }
        }

        private void OnGUI()
        {
            if (!visible || streamer == null) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14 };
                style.normal.textColor = Color.white;
            }

            GUI.Box(PanelRect, content, style);
        }

        private void RebuildText()
        {
            float fps = smoothedDeltaTime > 0f ? 1f / smoothedDeltaTime : 0f;

            builder.Clear();
            builder.Append("FPS: ").Append(Mathf.RoundToInt(fps));
            builder.Append("\nHücre: ").Append(streamer.TargetCell.X).Append(", ").Append(streamer.TargetCell.Y);
            builder.Append("   Chunk: ").Append(streamer.TargetChunk.X).Append(", ").Append(streamer.TargetChunk.Y);
            builder.Append("\nYüklü chunk: ").Append(streamer.LoadedChunkCount);
            builder.Append("   Kurulan: ").Append(streamer.BuildingChunkCount);
            builder.Append("\nKuyruk: ").Append(streamer.QueuedChunkCount);
            builder.Append("   Sökülen: ").Append(streamer.ReleasingChunkCount);
            builder.Append("\nAktif duvar: ").Append(streamer.ActiveWallCount);
            builder.Append("\nHavuz (duvar)");
            builder.Append("\n  Created: ").Append(streamer.WallsCreated);
            builder.Append("   Reused: ").Append(streamer.WallsReused);
            builder.Append("   Destroyed: ").Append(streamer.WallsDestroyed);
            builder.Append("\n  Active: ").Append(streamer.ActiveWallCount);
            builder.Append("   Inactive: ").Append(streamer.InactiveWallCount);
            builder.Append("\nKurulum: ").Append(streamer.LastBuildMs.ToString("F2")).Append(" ms");
            content.text = builder.ToString();
        }
    }
}
