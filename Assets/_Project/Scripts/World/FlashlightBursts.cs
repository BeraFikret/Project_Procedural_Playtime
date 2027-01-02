using System.Collections.Generic;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Fenerin elektrik olayındaki patlamaları (DESIGN.md bölüm 22): 0.4-3 sn arayla 2-7 kısa kesinti, bazen 0.5-1.5 sn
    /// neredeyse sönük. Aralıklar hep farklıdır (ritim yok); geçen sürenin her anında fener en az LitShare kadar yanmıştır.
    /// Olay başlarken bir kez kurulur, sonra bellek ayırmaz.
    /// </summary>
    internal sealed class FlashlightBursts
    {
        /// <summary>Tam yanan sürenin en küçük payı ve uzun sönüklüğün parlaklığı.</summary>
        public const float LitShare = 0.55f, Dim = 0.05f;

        private const float LongChance = 0.3f, MaxSeconds = 600f;

        // (başlangıç, bitiş, parlaklık): yalnızca kesintiler, sırayla; aralarında fener tam yanar.
        private readonly List<(float From, float To, float Level)> cuts = new List<(float, float, float)>(256);
        private uint seed;
        private int draw;

        public int Count => cuts.Count;

        public void Build(uint seed, float seconds)
        {
            this.seed = seed;
            draw = 0;
            cuts.Clear();
            seconds = Mathf.Min(seconds, MaxSeconds);
            float time = Gap(), dark = 0f;
            while (time < seconds)
            {
                int count = 2 + Mathf.Min(5, (int)(Unit() * 6f));
                for (int i = 0; i < count; i++)
                {
                    Cut(ref time, ref dark, Mathf.Lerp(0.03f, 0.15f, Unit()), 0.5f * Unit(), seconds);
                    time += Mathf.Lerp(0.03f, 0.22f, Unit());
                }

                float length = Mathf.Lerp(0.5f, 1.5f, Unit());
                if (Unit() < LongChance && dark + length <= (1f - LitShare) * time) Cut(ref time, ref dark, length, Dim, seconds);
                time += Gap();
            }
        }

        private void Cut(ref float time, ref float dark, float length, float level, float end)
        {
            length = Mathf.Min(length, end - time);

            // Payı aşacak kesinti atlanır (olayın ilk anlarında sık olur).
            if (length <= 0f || dark + length > (1f - LitShare) * (time + length)) return;

            cuts.Add((time, time + length, level));
            time += length;
            dark += length;
        }

        /// <summary>Olayın bu anındaki parlaklık (0-1).</summary>
        public float Level(float time)
        {
            int low = 0, high = cuts.Count - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (time < cuts[middle].From) high = middle - 1;
                else if (time >= cuts[middle].To) low = middle + 1;
                else return cuts[middle].Level;
            }

            return 1f;
        }

        // 0.4-3 sn; kısalar biraz daha sık.
        private float Gap() => Mathf.Lerp(0.4f, 3f, Mathf.Pow(Unit(), 1.4f));

        private float Unit() => LampFlicker.Noise(seed, ++draw);
    }
}
