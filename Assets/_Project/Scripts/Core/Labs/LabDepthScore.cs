using System;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Derinlik puanı (metre): -y + min(25 × tier, 250). Bölüm kademesini ve yoğunluğu seçer. Hepsi tamsayı.
    /// Bantlar: 0-150 sığ, 150-300 sığ→orta, 300-500 orta, 500-650 orta→derin, 650+ derin.
    /// </summary>
    public static class LabDepthScore
    {
        public const int TierShiftMeters = 25;
        public const int TierShiftMaxMeters = 250;
        public const int ShallowEnd = 150;
        public const int MiddleStart = 300;
        public const int MiddleEnd = 500;
        public const int DeepStart = 650;
        public const int DensityShallowPercent = 60;
        public const int DensityDeepPercent = 85;

        /// <summary>Katın zemini (metre, yukarı pozitif) ve sitenin tier'ı için puan.</summary>
        public static int Score(int floorYMeters, int tier) =>
            -floorYMeters + Math.Min(TierShiftMeters * Math.Max(0, tier), TierShiftMaxMeters);

        /// <summary>Kademe ağırlıkları (yüzde; toplam 100): sığ, orta, derin. Karışım bantlarında doğrusal.</summary>
        public static void Weights(int score, out int shallow, out int middle, out int deep)
        {
            shallow = middle = deep = 0;
            if (score <= ShallowEnd) shallow = 100;
            else if (score < MiddleStart)
            {
                middle = (score - ShallowEnd) * 100 / (MiddleStart - ShallowEnd);
                shallow = 100 - middle;
            }
            else if (score <= MiddleEnd) middle = 100;
            else if (score < DeepStart)
            {
                deep = (score - MiddleEnd) * 100 / (DeepStart - MiddleEnd);
                middle = 100 - deep;
            }
            else deep = 100;
        }

        /// <summary>Blok yoğunluğu (yüzde): sığda %60, 650 m puanda ve altında %85.</summary>
        public static int DensityPercent(int score)
        {
            int clamped = Math.Max(0, Math.Min(DeepStart, score));
            return DensityShallowPercent + (DensityDeepPercent - DensityShallowPercent) * clamped / DeepStart;
        }

        /// <summary>Kademe: 0 sığ, 1 orta, 2 derin; roll 0-99.</summary>
        public static int PickTier(int score, int roll)
        {
            Weights(score, out int shallow, out int middle, out _);
            if (roll < shallow) return 0;
            return roll < shallow + middle ? 1 : 2;
        }
    }
}
