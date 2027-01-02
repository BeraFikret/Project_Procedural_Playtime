using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Nav;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Görünmez takipçi (DESIGN.md bölüm 24): yol ağını, aklı, gerilimi ve izleri bir araya getirir. Yalnızca görünüm:
    /// kaydı okur, hiçbir kapıyı çözdürmez, üretim başlatmaz. Modeli, sesi, saldırısı yoktur. Hata ayıklama (yalnızca
    /// Editor/debug build): T göster/gizle, G bir izi hemen dene.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public sealed class Stalker : MonoBehaviour
    {
        // Kare başına ağa işlenen kayıt satırı; G ile elle istenen iz dışında iz denemesi yarım saniyede birdir.
        private const int EntriesPerFrame = 4;
        private const float TryEvery = 0.5f;

        [SerializeField] private StalkerSettings settings;
        [SerializeField] private ChunkStreamer3D streamer;
        [SerializeField] private NoclipController noclip;
        [SerializeField] private EndlessFall fall;
        [SerializeField] private PowerEvent power;
        [Tooltip("Oyuncunun kamerası: baktığı yön.")]
        [SerializeField] private Transform view;

        private float nextTry;
        private StalkerTraceKind[] kinds;
        private int nextKind, kindCount;

        internal NavGraphBuilder Nav { get; private set; }
        internal StalkerBrain Brain { get; private set; }
        internal StalkerTension Tension { get; private set; }
        internal StalkerTraces Traces { get; private set; }
        internal TraceClock Clock { get; private set; }

        /// <summary>Kendiliğinden bırakılan iz sayısı (G ile istenenler dahil değil).</summary>
        public int TraceCount { get; private set; }

        /// <summary>G'nin son sonucu (HUD).</summary>
        public string Message { get; private set; } = string.Empty;

        public float LastTickMs { get; private set; }

        /// <summary>Referansları koddan verir (kurulum menüsü ve testler).</summary>
        public void Configure(StalkerSettings settings, ChunkStreamer3D streamer, NoclipController noclip, EndlessFall fall, PowerEvent power, Transform view)
        {
            this.settings = settings;
            this.streamer = streamer;
            this.noclip = noclip;
            this.fall = fall;
            this.power = power;
            this.view = view;
        }

        private void Start()
        {
            if (settings == null || streamer == null || view == null)
            {
                Debug.LogError("Stalker: ayarlar, streamer ya da view atanmamış.", this);
                enabled = false;
                return;
            }

            if (Debug.isDebugBuild) gameObject.AddComponent<StalkerDebugView>().Configure(this, view.GetComponent<Camera>());
        }

        // Kitsiz yerde ve eski hatlarda (site ağacı) takipçi yoktur.
        private bool Prepare()
        {
            if (Nav != null) return true;
            if (streamer.Growth == null || streamer.Facility == null || streamer.KitViews == null || streamer.Props == null) return false;

            Nav = new NavGraphBuilder(streamer.Growth.Ledger);
            Clock = streamer.Props.Clock;
            Brain = new StalkerBrain(Nav, streamer.WorldSeed, streamer.KitViews.IsShown);
            Tension = new StalkerTension(settings, Clock, (ulong)(uint)streamer.WorldSeed);
            Traces = new StalkerTraces(streamer, Nav, Brain, Clock, streamer.WorldSeed);
            Traces.Warm();
            return true;
        }

        private void Update()
        {
            if (!Prepare()) return;

            Advance(Time.deltaTime);
            if (Debug.isDebugBuild && Input.GetKeyDown(KeyCode.G)) TryNow();
        }

        /// <summary>Takipçinin bir karelik işi; Update çağırır (testler süreyi hızlandırır).</summary>
        internal void Advance(float deltaTime)
        {
            if (!Prepare()) return;

            long start = Stopwatch.GetTimestamp();
            Nav.Sync(EntriesPerFrame);
            StalkerView now = ReadView();
            string area = null;
            int access = 0;
            if (streamer.TargetCell != null && streamer.TargetCell.Kind != CellKind.Shaft && streamer.TryGetKitState(out area, out _))
            {
                FacilityArea data = streamer.Growth.Ledger.Facility.Catalog.Area(area);
                if (data != null) access = data.Access;
            }

            if (!now.IsPaused) Tension.Tick(deltaTime, area, access, power != null && power.IsRunning);
            now.IsEvent = power != null && power.IsRunning && Tension.FollowsEvents;
            now.IsTraceDue = Tension.IsDue;
            Brain.Tick(deltaTime, now);
            Traces.Tick(now);
            if (!now.IsPaused && !Brain.IsPaused && !Brain.HasChosen && now.IsTraceDue) LeaveTrace(now);

            LastTickMs = (float)((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        private StalkerView ReadView() => new StalkerView
        {
            Position = streamer.TargetPosition,
            Forward = view.forward,
            Cell = streamer.TargetCell != null ? streamer.TargetCell.Id : 0UL,
            IsPaused = streamer.TargetCell == null || streamer.TargetCell.Kind == CellKind.Shaft || noclip != null && noclip.IsActive || fall != null && fall.IsFalling,
        };

        private void LeaveTrace(in StalkerView now)
        {
            if (nextKind >= kindCount)
            {
                if (Clock.Now < nextTry) return;
                nextTry = Clock.Now + TryEvery;
                kindCount = Tension.Pick(out kinds);
                nextKind = 0;
                if (kindCount == 0) return;
            }

            // Kare başına bir tür denenir. Sıra eskimiş olabilir (G araya girdi): son tür atlanır.
            StalkerTraceKind kind = kinds[nextKind++];
            if (kind == Tension.Last || !Tension.Allows(kind)) return;

            string reason = Traces.Try(kind, now);
            if (reason == StalkerTraces.Preparing) nextKind--;
            if (reason != null) return;

            Tension.OnTrace(kind);
            TraceCount++;
            nextKind = kindCount;
        }

        /// <summary>G: süreye ve alana bakmadan, olan ilk izi bırakır; olmazsa nedenleri Message'a yazar.</summary>
        internal bool TryNow()
        {
            if (!Prepare())
            {
                Message = "G: takipçi bu dünyada yok";
                return false;
            }

            StalkerView now = ReadView();
            string reasons = string.Empty;
            for (int i = 0; i < (int)StalkerTraceKind.None; i++)
            {
                // Her basışta başka türden başlar.
                var kind = (StalkerTraceKind)(((int)Tension.Last + 1 + i) % (int)StalkerTraceKind.None);
                string reason = Traces.Try(kind, now);
                if (reason == StalkerTraces.Preparing) reason = Traces.Try(kind, now);
                if (reason == null)
                {
                    Tension.OnTrace(kind);
                    Message = "G: " + NameOf(kind);
                    return true;
                }

                reasons += "\n  " + NameOf(kind) + ": " + reason;
            }

            Message = "G: iz olmadı" + reasons;
            return false;
        }

        internal static string NameOf(StalkerTraceKind kind)
        {
            switch (kind)
            {
                case StalkerTraceKind.Sensor: return "sensörlü lamba";
                case StalkerTraceKind.Door: return "kapı";
                case StalkerTraceKind.Lamp: return "lamba titremesi";
                case StalkerTraceKind.Prop: return "eşya";
                case StalkerTraceKind.Move: return "yer değiştirme";
                default: return "yok";
            }
        }
    }
}
