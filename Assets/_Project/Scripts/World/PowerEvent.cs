using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Elektrik olayı (H; DESIGN.md bölüm 22): Begin / End / IsRunning ve Started / Ended olayları dışarıya açık tek giriş
    /// noktasıdır (ileride canavar ve ses). Sıklık oyuncunun alanından gelir; satırı olmayan alanda sayaç durur. Yalnızca
    /// görünümdür: dünyayı ve kaydı etkilemez. Dururken bellek ayırmaz.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class PowerEvent : MonoBehaviour
    {
        private const float WalkSpeed = 0.8f, SearchEvery = 0.5f;

        [SerializeField] private AtmosphereSettings settings;
        [SerializeField] private ChunkStreamer3D streamer;
        [SerializeField] private Flashlight flashlight;
        [Tooltip("Oyuncunun kamerası: küçük olay baktığı yöndeki lambada olur.")]
        [SerializeField] private Transform view;

        private LampOutage outage;
        private ulong random;

        // Geçen pay (0-1): alan değişince kalan süre yeni alanın aralığına göre ölçeklenir.
        private float progress, draw, smallProgress, smallDraw, sinceEnd = float.MaxValue, nextSearch;
        private Vector3 lastPosition;

        /// <summary>Olay başladı / bütün lambalar planlı hâline döndü.</summary>
        public event Action Started;
        public event Action Ended;

        public bool IsRunning => outage != null && outage.IsActive;

        /// <summary>Erişilebilirlik: bütün ekranı kaplayan parlaklık değişimi saniyede 3'ü geçmez.</summary>
        public bool ReduceFlicker
        {
            get => LampFlicker.IsReduced;
            set => LampFlicker.IsReduced = value;
        }

        /// <summary>Sayacın hız çarpanı (yakındaki takipçi yazar). Olayı başlatmaz; MinimumGap aynen geçerlidir.</summary>
        public float Pace { get; set; } = 1f;

        /// <summary>Sonraki olaya kalan süre (saniye); bu alanda olay yoksa -1.</summary>
        public float SecondsToNext => !IsRunning && TryGetRow(out PowerEventData.Row row)
            ? Mathf.Max((1f - progress) * Interval(row.Minutes, draw) / Pace, settings.PowerEvent.MinimumGap - sinceEnd)
            : -1f;

        public void Configure(AtmosphereSettings settings, ChunkStreamer3D streamer, Flashlight flashlight, Transform view)
        {
            this.settings = settings;
            this.streamer = streamer;
            this.flashlight = flashlight;
            this.view = view;
        }

        /// <summary>Olayı başlatır. seconds: çılgın titremenin süresi; intensity: 0-1.</summary>
        public bool Begin(float seconds, float intensity = 1f)
        {
            if (!Prepare() || outage.IsActive) return false;

            PowerEventData data = settings.PowerEvent;
            outage.Begin((uint)Next(), Time.time, Range(data.Blackout), Mathf.Max(0f, seconds), Range(data.Dark), data.Restore, intensity);
            Started?.Invoke();
            return true;
        }

        /// <summary>Olayı bitirir: lambalar tek tek geri döner, sonra Ended gelir.</summary>
        public void End()
        {
            if (IsRunning) outage.Shorten(Time.time);
        }

        private void Start()
        {
            if (settings == null || streamer == null)
            {
                Debug.LogError("PowerEvent: ayarlar ya da streamer atanmamış.", this);
                enabled = false;
                return;
            }

            LampFlicker.IsReduced = settings.PowerEvent.ReduceFlicker;
            random = (ulong)DateTime.Now.Ticks;
            draw = Unit();
            smallDraw = Unit();
        }

        private bool Prepare()
        {
            if (outage != null) return true;
            if (settings == null || streamer == null || streamer.Outage == null) return false;

            outage = streamer.Outage;
            var ids = new List<string>();
            foreach (PowerEventData.Row row in settings.PowerEvent.Rows) ids.Add(row.Area);
            outage.SetAreas(ids);
            return true;
        }

        private void Update()
        {
            if (!Prepare()) return;
            if (Debug.isDebugBuild && Input.GetKeyDown(KeyCode.H)) Begin(Range(settings.PowerEvent.Chaos));
            Advance(Time.deltaTime);
        }

        /// <summary>Sayaçlar ve aşamalar; Update çağırır (testler süreyi hızlandırır).</summary>
        internal void Advance(float deltaTime)
        {
            if (!Prepare()) return;

            PowerEventData data = settings.PowerEvent;
            if (outage.IsSmallOver(Time.time)) outage.StopSmall();
            if (outage.IsActive)
            {
                if (flashlight != null) flashlight.Level = outage.FlashlightLevel(Time.time);
                if (Time.time < outage.EndTime) return;

                outage.Stop(Time.time);
                if (flashlight != null) flashlight.Level = 1f;
                progress = 0f;
                sinceEnd = 0f;
                draw = Unit();
                Ended?.Invoke();
                return;
            }

            sinceEnd += deltaTime;
            if (!streamer.IsLampLit || !TryGetRow(out PowerEventData.Row row)) return;

            progress += deltaTime * Pace / Interval(row.Minutes, draw);
            if (progress >= 1f && sinceEnd >= data.MinimumGap)
            {
                Begin(Range(data.Chaos));
                return;
            }

            if (row.SmallEvents && !outage.HasSmall) AdvanceSmall(data, deltaTime);
        }

        private void AdvanceSmall(PowerEventData data, float deltaTime)
        {
            Vector3 position = streamer.TargetPosition, moved = position - lastPosition;
            lastPosition = position;
            smallProgress += deltaTime / Interval(data.SmallMinutes, smallDraw);
            if (smallProgress < 1f || Time.time < nextSearch || view == null) return;

            // Oyuncu lambaya doğru yürürken söner.
            Vector3 forward = view.forward;
            forward.y = 0f;
            moved.y = 0f;
            if (deltaTime <= 0f || Vector3.Dot(moved / deltaTime, forward.normalized) < WalkSpeed) return;

            nextSearch = Time.time + SearchEvery;
            if (!streamer.TryFindLamp(position, forward.normalized, data.SmallMeters.x, data.SmallMeters.y, out float phase)) return;

            outage.BeginSmall(phase, Time.time, Range(data.SmallSeconds));
            smallProgress = 0f;
            smallDraw = Unit();
        }

        private bool TryGetRow(out PowerEventData.Row row)
        {
            row = default;
            if (!streamer.TryGetLampArea(out string area)) return false;

            foreach (PowerEventData.Row candidate in settings.PowerEvent.Rows)
            {
                if (candidate.Area != area || candidate.Minutes.y <= 0f) continue;
                row = candidate;
                return true;
            }

            return false;
        }

        private static float Interval(Vector2 minutes, float t) => Mathf.Max(1f, 60f * Mathf.Lerp(minutes.x, minutes.y, t));

        private float Range(Vector2 range) => Mathf.Lerp(range.x, range.y, Unit());

        private float Unit() => (float)Core.Hashing.WorldHash.ToUnitDouble(Next());

        private ulong Next() => random = Core.Hashing.WorldHash.Mix64(random + 0x9E3779B97F4A7C15UL);

        private void OnDisable()
        {
            if (outage == null) return;

            outage.Stop(Time.time);
            outage.StopSmall();
            if (flashlight != null) flashlight.Level = 1f;
        }
    }
}
