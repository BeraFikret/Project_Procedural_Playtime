namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// Ucu açık şafttaki asılı küplerin kuralı (veri satırı; DESIGN.md bölüm 19, "Asılı küpler"). Küp kenarı şaft
    /// çapının SizePerMille binde biri, ±VariationPercent, GridUnits ızgarasında. Şaft SlotMeters'lık dilimlere bölünür
    /// (en üst kapının AboveMeters üstünden en alt kapının BelowMeters altına kadar); her dilimde merkezi olan en çok bir küp, olasılığı
    /// dilimin ortasındaki bandın dolgusuna bakar: catwalk'ı seyrek ya da boşsa SparseChancePercent, dolu (düzey
    /// ≥ FullLevel) ise FullChancePercent. Rampanın iç kenarına RampClearanceMeters, catwalk parçalarına (bağlantı köprüsü
    /// ve hub dahil) CatwalkClearanceMeters, birbirlerine SpacingMeters uzak. Değişmez.
    /// </summary>
    public sealed class HangingRule
    {
        public HangingRule(int sizePerMille, int variationPercent, int gridUnits, int aboveMeters, int belowMeters, int slotMeters,
            int sparseChancePercent, int fullChancePercent, int fullLevel, int rampClearanceMeters, int catwalkClearanceMeters,
            int spacingMeters, int attempts, int variants)
        {
            SizePerMille = sizePerMille;
            VariationPercent = variationPercent;
            GridUnits = gridUnits;
            AboveMeters = aboveMeters;
            BelowMeters = belowMeters;
            SlotMeters = slotMeters;
            SparseChancePercent = sparseChancePercent;
            FullChancePercent = fullChancePercent;
            FullLevel = fullLevel;
            RampClearanceMeters = rampClearanceMeters;
            CatwalkClearanceMeters = catwalkClearanceMeters;
            SpacingMeters = spacingMeters;
            Attempts = attempts;
            Variants = variants;
        }

        public int SizePerMille { get; }
        public int VariationPercent { get; }

        /// <summary>Ölçü ve konum ızgarası (1/16 m; 4 = 0.25 m).</summary>
        public int GridUnits { get; }

        public int AboveMeters { get; }

        /// <summary>
        /// En alt kapının altında küplerin inebileceği en alt nokta (metre). Sonsuz düşüşün taşınma bölgesinden görünmemeli:
        /// en çok WrapDepth - WrapStep - görüş (640 - 64 - 512 = 64 m; FacilityCatalog denetler).
        /// </summary>
        public int BelowMeters { get; }

        public int SlotMeters { get; }
        public int SparseChancePercent { get; }
        public int FullChancePercent { get; }

        /// <summary>Bu ve üstü yoğunluk düzeyindeki (0-3) bağlı bant "dolu" sayılır.</summary>
        public int FullLevel { get; }

        public int RampClearanceMeters { get; }
        public int CatwalkClearanceMeters { get; }
        public int SpacingMeters { get; }

        /// <summary>Yatay konum için deneme sayısı (sığmazsa dilim boş).</summary>
        public int Attempts { get; }

        /// <summary>Varyasyon numarası sayısı (0..Variants-1; ileride oturacak prefab'ın türü).</summary>
        public int Variants { get; }

        public bool Enabled => SizePerMille > 0 && SlotMeters > 0 && (SparseChancePercent > 0 || FullChancePercent > 0);

        /// <summary>Başlangıç verisi.</summary>
        public static HangingRule Default { get; } = new HangingRule(100, 20, 4, 60, 60, 20, 60, 25, 2, 4, 3, 12, 8, 3);

        /// <summary>Küpsüz.</summary>
        public static HangingRule None { get; } = new HangingRule(0, 0, 4, 0, 0, 28, 0, 0, 2, 4, 3, 12, 0, 1);
    }
}
