using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Titreyen lambanın parlaklığı: düzensiz, kısa kesintiler. Yalnızca zamana ve lambanın fazına bağlıdır.</summary>
    internal static class LampFlicker
    {
        // Süre pencerelere bölünür; pencerelerin bir kısmında lamba kısa aralıklarla kesilir.
        private const float Window = 1.7f, Slot = 0.06f, ActiveShare = 0.4f;

        /// <summary>Ara parlaklık.</summary>
        public const float Half = 0.35f;

        /// <summary>Kapalıyken titreyen lamba hep tam yanar (parlaklık ölçümleri).</summary>
        public static bool IsOn { get; set; } = true;

        /// <summary>0 (sönük), 1 (yarım) ya da 2 (tam).</summary>
        public static int LevelIndex(float phase, float time)
        {
            if (!IsOn) return 2;

            float t = time + phase * 97f;
            uint seed = (uint)(phase * 65535f);
            if (Noise(seed, Mathf.FloorToInt(t / Window)) > ActiveShare) return 2;

            float pick = Noise(seed + 7919u, Mathf.FloorToInt(t / Slot));
            return pick < 0.3f ? 0 : pick < 0.5f ? 1 : 2;
        }

        public static float Level(int index) => index == 0 ? 0f : index == 1 ? Half : 1f;

        private static float Noise(uint seed, int step)
        {
            uint h = unchecked(seed * 374761393u + (uint)step * 668265263u);
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
    }
}
