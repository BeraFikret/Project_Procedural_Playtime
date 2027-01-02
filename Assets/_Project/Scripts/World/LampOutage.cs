using System.Collections.Generic;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Elektrik olayının lambalara etkisi (DESIGN.md bölüm 22). Lambanın o anki parlaklığı yalnızca zamana, olayın
    /// tohumuna ve lambanın fazına bağlıdır; tüp, ışık ve hale aynı yerden sorar, hep aynı cevabı alır. Aşamalar: kesinti,
    /// çılgın titreme, tam karanlık, tek tek geri dönüş.
    /// </summary>
    internal sealed class LampOutage
    {
        /// <summary>Taşıyıcı ayağın satırı (alanı yoktur).</summary>
        public const string SupportArea = "Ayak";

        private const float LampSlot = 0.07f, CutSlot = 0.22f, CutShare = 0.14f, DeadShare = 0.3f;
        private const float SmallFlicker = 0.5f;

        private readonly HashSet<string> areas = new HashSet<string>();
        private readonly FlashlightBursts bursts = new FlashlightBursts();
        private uint seed;
        private float start, blackout, chaos, dark, restore, intensity;
        private float smallPhase = -1f, smallStart, smallEnd;

        public bool IsActive { get; private set; }

        /// <summary>Küçük olay: tek bir lamba sönük.</summary>
        public bool HasSmall => smallPhase >= 0f;

        /// <summary>Yanan lambaların parlaklığı şu an her kare sorulmalı mı?</summary>
        public bool IsLive => IsActive || HasSmall || HasShiver(Time.time) || IsAlarmOn(Time.time);

        /// <summary>Olayın sonu (oyun zamanı); reduced kipte bir adım daha sürer.</summary>
        public float EndTime => start + blackout + chaos + dark + restore + (LampFlicker.IsReduced ? LampFlicker.ReducedStep : 0f);

        /// <summary>Olaydan etkilenen alanlar; listede olmayan hiç etkilenmez.</summary>
        public void SetAreas(IEnumerable<string> ids)
        {
            areas.Clear();
            foreach (string id in ids) areas.Add(id);
        }

        public bool Affects(string areaId) => areaId != null && areas.Contains(areaId);

        public void Begin(uint seed, float time, float blackout, float chaos, float dark, float restore, float intensity)
        {
            this.seed = seed;
            start = time;
            this.blackout = blackout;
            this.chaos = chaos;
            this.dark = dark;
            this.restore = restore;
            this.intensity = Mathf.Clamp01(intensity);
            bursts.Build(seed + 101u, chaos);
            if (!IsAlarmOn(time)) alarmFrom = time;
            alarmStop = float.PositiveInfinity;
            IsActive = true;
            shiverEnd = float.NegativeInfinity;
        }

        /// <summary>Karanlığı beklemeden geri dönüş aşamasına geçer.</summary>
        public void Shorten(float time)
        {
            if (!IsActive || time - start >= blackout + chaos + dark) return;

            start = time;
            blackout = chaos = dark = 0f;
        }

        /// <summary>Olay biter; alarmlar AlarmSlowSeconds içinde durup söner.</summary>
        public void Stop(float time)
        {
            if (IsActive) alarmStop = time;
            IsActive = false;
        }

        /// <summary>Alarm: 1.6 sn'de bir tur; olay bitince bu kadar sürede durup söner.</summary>
        public const float AlarmTurnSeconds = 1.6f, AlarmSlowSeconds = 1.5f;
        private const float AlarmFadeIn = 0.25f;
        private float alarmFrom, alarmStop = float.NegativeInfinity;

        public bool IsAlarmOn(float time) => time < alarmStop + AlarmSlowSeconds;

        public float AlarmLevel(float time)
        {
            if (!IsAlarmOn(time)) return 0f;
            float on = Mathf.Clamp01((time - alarmFrom) / AlarmFadeIn);
            return time <= alarmStop ? on : on * (1f - (time - alarmStop) / AlarmSlowSeconds);
        }

        /// <summary>Olayın başından beri dönülen açı (derece).</summary>
        public float AlarmDegrees(float time)
        {
            float running = Mathf.Max(0f, Mathf.Min(time, alarmStop) - alarmFrom), slowing = Mathf.Clamp(time - alarmStop, 0f, AlarmSlowSeconds);
            return (running + slowing - slowing * slowing / (2f * AlarmSlowSeconds)) * (360f / AlarmTurnSeconds) % 360f;
        }

        public void BeginSmall(float phase, float time, float seconds)
        {
            smallPhase = phase;
            smallStart = time;
            smallEnd = time + seconds;
        }

        // Takipçinin yakınındaki en çok 3 lamba (DESIGN.md bölüm 24).
        private readonly float[] shiver = new float[StalkerTraces.MaxLamps];
        private int shiverCount;
        private float shiverEnd = float.NegativeInfinity;

        /// <summary>Takipçinin izi: birkaç lamba kısaca titriyor.</summary>
        public bool HasShiver(float time) => time < shiverEnd;

        /// <summary>Fazları verilen lambalar seconds boyunca titrer; elektrik olayı başlarsa hemen biter.</summary>
        public void BeginShiver(float[] phases, int count, float time, float seconds)
        {
            shiverCount = Mathf.Min(count, shiver.Length);
            for (int i = 0; i < shiverCount; i++) shiver[i] = phases[i];
            shiverEnd = time + seconds;
        }

        private bool IsShivering(float phase)
        {
            for (int i = 0; i < shiverCount; i++) if (shiver[i] == phase) return true;
            return false;
        }

        public void StopSmall() => smallPhase = -1f;

        public bool IsSmallOver(float time) => HasSmall && time >= smallEnd;

        /// <summary>0 (sönük), 1 (yarım) ya da 2 (tam). steady: planda hiç kesilmeyen lamba.</summary>
        public int Index(string areaId, bool steady, float phase, float time)
        {
            time = LampFlicker.Quantize(time);
            int planned = steady ? 2 : LampFlicker.LevelIndex(phase, time);
            if (phase == smallPhase && time >= smallStart)
            {
                if (time < smallStart + SmallFlicker) return LampFlicker.IsReduced ? 0 : Pick(7u, phase, time, 1f);
                if (time < smallEnd) return 0;
            }

            if (HasShiver(time) && IsShivering(phase)) return Mathf.Min(planned, LampFlicker.IsReduced ? 1 : Pick(11u, phase, time, 1f));
            if (!IsActive || !Affects(areaId)) return planned;

            float t = time - start;
            if (t < 0f) return planned;
            if (t < blackout) return 0;
            t -= blackout;
            if (t < chaos)
            {
                if (LampFlicker.Noise(seed, Mathf.RoundToInt(phase * 65535f)) < DeadShare * intensity || IsCommonCut(time)) return 0;
                return Pick(seed, phase, time, intensity);
            }

            t -= chaos;
            if (t < dark) return 0;
            t -= dark;
            return t < restore * LampFlicker.Noise(seed + 31u, Mathf.RoundToInt(phase * 65535f)) ? 0 : planned;
        }

        public float Level(string areaId, bool steady, float phase, float time) => LampFlicker.Level(Index(areaId, steady, phase, time));

        /// <summary>Fenerin payı: çılgın aşamada düzensiz patlamalar (FlashlightBursts); öbür aşamalarda tam yanar.</summary>
        public float FlashlightLevel(float time)
        {
            time = LampFlicker.Quantize(time);
            float t = time - start;
            return IsActive && t >= blackout && t < blackout + chaos ? Mathf.Lerp(1f, bursts.Level(t - blackout), intensity) : 1f;
        }

        // Bazen bütün lambalar birden düşer.
        private bool IsCommonCut(float time) => LampFlicker.Noise(seed + 977u, Mathf.FloorToInt(time / CutSlot)) < CutShare * intensity;

        private static int Pick(uint seed, float phase, float time, float intensity)
        {
            float pick = LampFlicker.Noise(seed + (uint)(phase * 65535f) + 1u, Mathf.FloorToInt((time + phase * 13f) / LampSlot));
            return pick < 0.45f * intensity ? 0 : pick < 0.7f * intensity ? 1 : 2;
        }
    }
}
