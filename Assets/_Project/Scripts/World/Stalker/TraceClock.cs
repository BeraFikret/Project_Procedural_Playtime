using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Takipçinin izleri ile "az önce biri geçti" olaylarının (KitPropEvents) ortak saati: biri olunca öbürü de bekler.
    /// </summary>
    internal sealed class TraceClock
    {
        private float offset;

        public float Now => Time.time + offset;

        /// <summary>Son iz ya da olay; hiç olmadıysa eksi sonsuz.</summary>
        public float LastAt { get; private set; } = float.NegativeInfinity;

        /// <summary>Oyuncunun alanındaki en kısa ara (takipçi yazar; iz olmayan alanda 0).</summary>
        public float MinimumGap { get; set; }

        public bool IsFree => Now - LastAt >= MinimumGap;

        public void Mark() => LastAt = Now;

        /// <summary>Saati ileri alır (hızlandırılmış testler).</summary>
        public void Skip(float seconds) => offset += seconds;
    }
}
