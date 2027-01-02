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

        /// <summary>Sensörlü koridorda bekleyen lambanın kademesi ve parlaklığı.</summary>
        public const int Dim = 3;
        private const float DimLevel = 0.06f;

        /// <summary>Kapalıyken titreyen lamba hep tam yanar (parlaklık ölçümleri).</summary>
        public static bool IsOn { get; set; } = true;

        /// <summary>"Titremeyi azalt" adımı: parlaklıklar yalnızca bu ızgarada, hep birlikte değişir (saniyede 2.5).</summary>
        public const float ReducedStep = 0.4f;

        /// <summary>Erişilebilirlik: bütün ekranı kaplayan parlaklık değişimi saniyede 3'ü geçmez.</summary>
        public static bool IsReduced { get; set; }

        /// <summary>Azaltılmış kipte zamanı ızgaraya indirir; yoksa değiştirmez.</summary>
        public static float Quantize(float time) => IsReduced ? Mathf.Floor(time / ReducedStep + 1e-3f) * ReducedStep : time;

        /// <summary>0 (sönük), 1 (yarım) ya da 2 (tam).</summary>
        public static int LevelIndex(float phase, float time)
        {
            if (!IsOn) return 2;

            float t = Quantize(time) + phase * 97f;
            uint seed = (uint)(phase * 65535f);
            if (Noise(seed, Mathf.FloorToInt(t / Window)) > ActiveShare) return 2;

            float pick = Noise(seed + 7919u, Mathf.FloorToInt(t / Slot));
            return pick < 0.3f ? 0 : pick < 0.5f ? 1 : 2;
        }

        public static float Level(int index) => index == 0 ? 0f : index == 1 ? Half : index == Dim ? DimLevel : 1f;

        internal static float Noise(uint seed, int step)
        {
            uint h = unchecked(seed * 374761393u + (uint)step * 668265263u);
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
    }
}
