using System.Collections.Generic;
using System.Text;
using ProjectProceduralPlaytime.Core.Nav;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Takipçinin hata ayıklama görünümü (yalnızca Editor/debug build; Stalker ekler). T: her takipçi kendi renginde ince kapsül ve kalan yol ve
    /// sağ üstte durum kutusu. G'nin sonucu kapalıyken de birkaç saniye yazar.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StalkerDebugView : MonoBehaviour
    {
        private const float TextEvery = 0.25f, MessageSeconds = 5f, CapsuleHeight = 1.8f, CapsuleRadius = 0.3f;
        private const int Sides = 12;

        // Kutudaki adı ve çizgisi aynı renktedir.
        private static readonly string[] ColorNames = { "#FF4040", "#40C0FF", "#FFD040" };
        private static readonly Color[] Colors = { new Color(1f, 0.25f, 0.25f), new Color(0.25f, 0.75f, 1f), new Color(1f, 0.82f, 0.25f) };

        private readonly StringBuilder builder = new StringBuilder(256);
        private readonly GUIContent content = new GUIContent();
        private Stalker stalker;
        private Camera viewCamera;
        private Material material;
        private GUIStyle style;
        private string shownMessage = string.Empty;
        private float nextText, messageUntil;

        public bool IsVisible { get; private set; }

        /// <summary>Kutunun metni (testler).</summary>
        public string Text => content.text;

        public void Configure(Stalker stalker, Camera viewCamera)
        {
            this.stalker = stalker;
            this.viewCamera = viewCamera;
        }

        /// <summary>T.</summary>
        public void Toggle()
        {
            IsVisible = !IsVisible;
            nextText = 0f;
        }

        private void Awake() => useGUILayout = false;

        private void OnEnable() => RenderPipelineManager.endCameraRendering += DrawLines;

        private void OnDisable() => RenderPipelineManager.endCameraRendering -= DrawLines;

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }

        private void LateUpdate()
        {
            if (Input.GetKeyDown(KeyCode.T)) Toggle();
            if (stalker.Message != shownMessage)
            {
                shownMessage = stalker.Message;
                messageUntil = Time.unscaledTime + MessageSeconds;
                nextText = 0f;
            }

            bool hasMessage = Time.unscaledTime < messageUntil;
            if (!IsVisible && !hasMessage || Time.unscaledTime < nextText) return;

            nextText = Time.unscaledTime + TextEvery;
            builder.Clear();
            if (IsVisible) AppendState();
            if (hasMessage)
            {
                if (builder.Length > 0) builder.Append('\n');
                builder.Append(shownMessage);
            }

            content.text = builder.ToString();
        }

        private void AppendState()
        {
            StalkerPack pack = stalker.Pack;
            if (pack == null)
            {
                builder.Append("Takipçi: bu dünyada yok");
                return;
            }

            builder.Append("Takipçi sayısı: ").Append(pack.Count);
            for (int i = 0; i < StalkerPack.Most; i++)
            {
                StalkerBrain brain = pack[i];
                if (!brain.IsActive) continue;

                builder.Append("\n<color=").Append(ColorNames[i]).Append(">").Append(i + 1).Append("</color>  ");
                builder.Append(!brain.IsPlaced ? "yer bekliyor" : brain.IsPaused ? "bekliyor" : NameOf(brain.State)).Append(", ");
                if (float.IsInfinity(brain.NetDistance)) builder.Append("yol yok");
                else builder.Append(Mathf.RoundToInt(brain.NetDistance)).Append(" m");
                builder.Append(", ").Append(brain.Speed.ToString("F1")).Append(" m/sn");
            }

            builder.Append("\nOlay çarpanı: ").Append(stalker.EventPace.ToString("F2"));
            builder.Append("   Gerilim: ").Append(Mathf.RoundToInt(stalker.Tension.Value));
            builder.Append("\nOrtak iz saati: ").Append(Stalker.NameOf(stalker.Tension.Last));
            float since = stalker.Clock.Now - stalker.Clock.LastAt;
            if (!float.IsInfinity(since)) builder.Append(", ").Append(Mathf.RoundToInt(since)).Append(" sn önce");
            float gap = stalker.Tension.WantedGap;
            if (float.IsInfinity(gap)) builder.Append("\nBu alanda iz yok");
            else builder.Append("\nİstenen ara: ").Append(Mathf.RoundToInt(gap)).Append(" sn, alanda ").Append(Mathf.RoundToInt(stalker.Tension.SecondsInArea)).Append(" sn");
        }

        private static string NameOf(StalkerState state)
        {
            switch (state)
            {
                case StalkerState.Takip: return "Takip";
                case StalkerState.Onde: return "Önde";
                case StalkerState.Cekilme: return "Çekilme";
                case StalkerState.Olay: return "Olaya yaklaşıyor";
                default: return "Uzak";
            }
        }

        private void OnGUI()
        {
            if (!IsVisible && Time.unscaledTime >= messageUntil || content.text.Length == 0) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, wordWrap = true, richText = true };
                style.normal.textColor = Color.white;
            }

            const float Width = 340f;
            GUI.Box(new Rect(Screen.width - Width - 10f, 10f, Width, style.CalcHeight(content, Width)), content, style);
        }

        private void DrawLines(ScriptableRenderContext context, Camera rendered)
        {
            if (!IsVisible || rendered != viewCamera || stalker.Pack == null) return;

            if (material == null)
            {
                // Motorun kendi çizgi shader'ı; duvarın arkasından da görünür.
                material = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
                material.SetInt("_ZTest", (int)CompareFunction.Always);
                material.SetInt("_ZWrite", 0);
                material.SetInt("_Cull", (int)CullMode.Off);
            }

            material.SetPass(0);
            GL.PushMatrix();
            GL.LoadProjectionMatrix(rendered.projectionMatrix);
            GL.modelview = rendered.worldToCameraMatrix;
            GL.Begin(GL.LINES);
            for (int i = 0; i < StalkerPack.Most; i++) if (stalker.Pack[i].IsActive && stalker.Pack[i].IsPlaced) Draw(stalker.Pack[i], Colors[i]);
            GL.End();
            GL.PopMatrix();
        }

        private void Draw(StalkerBrain brain, Color color)
        {
            GL.Color(color);
            for (int i = 0; i < Sides; i++)
            {
                Vector3 a = Around(i), b = Around(i + 1), up = Vector3.up * CapsuleHeight;
                Line(brain.Position + a, brain.Position + b);
                Line(brain.Position + a + up, brain.Position + b + up);
                if (i % 3 == 0) Line(brain.Position + a, brain.Position + a + up);
            }

            IReadOnlyList<int> path = brain.Path;
            NavGraph graph = stalker.Nav.Graph;
            Vector3 last = brain.Position, lift = Vector3.up * 0.15f;
            for (int i = brain.PathIndex; i < path.Count; i++)
            {
                Vector3 next = StalkerBrain.ToVector(graph.PositionOf(path[i]));
                Line(last + lift, next + lift);
                last = next;
            }
        }

        private static Vector3 Around(int i)
        {
            float angle = 2f * Mathf.PI * i / Sides;
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * CapsuleRadius;
        }

        private static void Line(Vector3 a, Vector3 b)
        {
            GL.Vertex(a);
            GL.Vertex(b);
        }
    }
}
