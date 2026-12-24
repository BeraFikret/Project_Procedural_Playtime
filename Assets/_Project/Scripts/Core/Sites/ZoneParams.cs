using System;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Derinlik katmanına (tier) göre bölge ayarları. Şimdilik yalnızca derinlik eğilimi ve en az oda sayısı;
    /// estetik (malzeme, ışık, ses) sonraki aşamada eklenecek.
    /// </summary>
    public readonly struct ZoneParams
    {
        /// <summary>Şaft derinliğinde ve trunk yüksekliğinde "iki seçimin büyüğü" olasılığı (yüzde).</summary>
        public int DeepPercent { get; }

        /// <summary>Şaftın haritanın dibine (MaxWorldDepth) kadar inme olasılığı (yüzde).</summary>
        public int FullDepthPercent { get; }

        /// <summary>
        /// En az kaç oda kolu denenir. Asıl sayı şaftın boyundan gelir (WorldSettings.ChamberDoorSpacingMeters).
        /// </summary>
        public int MinChambers { get; }

        private ZoneParams(int deepPercent, int fullDepthPercent, int minChambers)
        {
            DeepPercent = deepPercent;
            FullDepthPercent = fullDepthPercent;
            MinChambers = minChambers;
        }

        /// <summary>
        /// Katman arttıkça şaftlar ve trunk'lar derine eğilimlidir; 3. katmandan sonra dibe inenler çıkar.
        /// Eğilim yavaş artar (tier 20'de %80, tier 22'de %30 dibe): kökten ~13 km'ye kadar derinleşme sürer.
        /// </summary>
        public static ZoneParams For(int tier)
        {
            if (tier < 0) throw new ArgumentOutOfRangeException(nameof(tier), tier, "Negatif olamaz.");

            return new ZoneParams(
                Math.Min(80, 4 * tier),
                tier < 3 ? 0 : Math.Min(30, 3 * (tier - 2) / 2),
                tier <= 2 ? 1 : 0);
        }
    }
}
