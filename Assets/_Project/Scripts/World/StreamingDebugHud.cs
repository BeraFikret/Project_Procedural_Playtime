using System.Text;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Chunk akışının sayılarını sol üstte gösterir (F3). F5, en yakın aşağı rampanın başına ışınlar;
    /// yalnızca Editor'de ve Development build'de çalışır.
    /// </summary>
    public class StreamingDebugHud : MonoBehaviour
    {
        private const float TextUpdateInterval = 0.25f;
        private const float FpsSmoothing = 0.05f;

        private static readonly Rect PanelRect = new Rect(10f, 10f, 400f, 225f);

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

            if (Debug.isDebugBuild && Input.GetKeyDown(KeyCode.F5)) TeleportToNearestRamp();

            // Metin her karede değil, saniyede ~4 kez yenilenir.
            if (visible && streamer != null && Time.unscaledTime >= nextTextTime)
            {
                nextTextTime = Time.unscaledTime + TextUpdateInterval;
                RebuildText();
            }
        }

        private void TeleportToNearestRamp()
        {
            if (streamer == null) return;

            if (streamer.TryFindNearestDownRamp(out _, out Vector3 entryPosition))
            {
                streamer.TeleportTarget(entryPosition);
                nextTextTime = 0f;
            }
            else
            {
                Debug.LogWarning("StreamingDebugHud: Yakında aşağı inen rampa yok.", this);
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
            LevelChunkCoord center = streamer.TargetChunk;
            ChunkViewPool pool = streamer.Pool;
            if (pool == null) return; // Streamer kurulamamış.

            builder.Append("   Kat: ").Append(center.Level);
            builder.Append("\nHücre: ").Append(streamer.TargetCell.X).Append(", ").Append(streamer.TargetCell.Y);
            builder.Append("   Chunk: ").Append(center.Chunk.X).Append(", ").Append(center.Chunk.Y);

            builder.Append("\nYüklü chunk: ").Append(streamer.LoadedChunkCount).Append("  (");
            for (int level = Mathf.Max(0, center.Level - 1); level <= center.Level + 1; level++)
            {
                if (level > Mathf.Max(0, center.Level - 1)) builder.Append(", ");
                builder.Append("kat ").Append(level).Append(": ").Append(streamer.CountChunksOnLevel(level));
            }

            builder.Append(")\nKurulan: ").Append(streamer.BuildingChunkCount);
            builder.Append("   Kuyruk: ").Append(streamer.QueuedChunkCount);
            builder.Append("   Sökülen: ").Append(streamer.ReleasingChunkCount);
            builder.Append("\nGameObject: ").Append(streamer.GameObjectCount);
            builder.Append("   Mesh: ").Append(pool.ActiveMeshCount);
            builder.Append("   Collider: ").Append(pool.ActiveColliderCount);
            builder.Append("\nHavuz (chunk)  Created: ").Append(pool.ViewsCreated);
            builder.Append("   Reused: ").Append(pool.ViewsReused);
            builder.Append("   Boşta: ").Append(pool.InactiveViewCount);
            builder.Append("\nYaratılan  Mesh: ").Append(pool.MeshesCreated);
            builder.Append("   Collider: ").Append(pool.CollidersCreated);
            builder.Append("\nKurulum: ").Append(streamer.LastBuildMs.ToString("F2")).Append(" ms");

            builder.Append("\nEn yakın aşağı rampa: ");
            if (streamer.TryFindNearestDownRamp(out Ramp ramp, out Vector3 entry))
            {
                builder.Append("x ").Append(Mathf.RoundToInt(entry.x)).Append(", z ").Append(Mathf.RoundToInt(entry.z));
                builder.Append("  (").Append(DirectionName(ramp.Direction)).Append(" iner)");
            }
            else
            {
                builder.Append("yok");
            }

            if (Debug.isDebugBuild) builder.Append("\nF5: rampaya ışınlan");
            content.text = builder.ToString();
        }

        private static string DirectionName(RampDirection direction)
        {
            switch (direction)
            {
                case RampDirection.North: return "kuzeye (+z)";
                case RampDirection.East: return "doğuya (+x)";
                case RampDirection.South: return "güneye (-z)";
                default: return "batıya (-x)";
            }
        }
    }
}
