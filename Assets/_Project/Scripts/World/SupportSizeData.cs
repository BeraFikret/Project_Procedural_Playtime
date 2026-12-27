using System;
using ProjectProceduralPlaytime.Core.Facility;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>LoreAsset'te taşıyıcı ayağın bir boyu (Inspector). Core karşılığı FacilitySupportSize.</summary>
    [Serializable]
    public sealed class SupportSizeData
    {
        [UnityEngine.Tooltip("İç çap (m, 8'in katı).")]
        public int diameterMeters = 192;
        [UnityEngine.Tooltip("Kenar sayısı (4'ün katı: kapılar dört ana yöne bakar).")]
        public int sides = 48;
        [UnityEngine.Tooltip("İki kapı arası dikey aralık (m, 8'in katı).")]
        public int intervalMeters = 32;

        public FacilitySupportSize ToSize() => new FacilitySupportSize(diameterMeters, sides, intervalMeters);

        public static SupportSizeData From(FacilitySupportSize s) =>
            new SupportSizeData { diameterMeters = s.DiameterMeters, sides = s.Sides, intervalMeters = s.IntervalMeters };
    }
}
