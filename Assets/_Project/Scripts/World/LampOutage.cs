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
        private uint seed;
        private float start, blackout, chaos, dark, restore, intensity;
        private float smallPhase = -1f, smallStart, smallEnd;

        public bool IsActive { get; private set; }

        /// <summary>Küçük olay: tek bir lamba sönük.</summary>
        public bool HasSmall => smallPhase >= 0f;

        /// <summary>Yanan lambaların parlaklığı şu an her kare sorulmalı mı?</summary>
        public bool IsLive => IsActive || HasSmall;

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
            IsActive = true;
        }

        /// <summary>Karanlığı beklemeden geri dönüş aşamasına geçer.</summary>
        public void Shorten(float time)
        {
            if (!IsActive || time - start >= blackout + chaos + dark) return;

            start = time;
            blackout = chaos = dark = 0f;
        }

        public void Stop() => IsActive = false;

        public void BeginSmall(float phase, float time, float seconds)
        {
            smallPhase = phase;
            smallStart = time;
            smallEnd = time + seconds;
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

        /// <summary>Fenerin payı: çılgın aşamada kısa kesintiler, hiçbir zaman tam sönmez.</summary>
        public float FlashlightLevel(float time)
        {
            time = LampFlicker.Quantize(time);
            float t = time - start;
            if (!IsActive || t < 0f || t >= blackout + chaos) return 1f;
            if (!IsCommonCut(time) && LampFlicker.Noise(seed + 101u, Mathf.FloorToInt(time / 0.11f)) >= 0.12f * intensity) return 1f;
            return 0.18f;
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
