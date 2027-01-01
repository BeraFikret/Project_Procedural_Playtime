namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Ayağın lambalarının sayıları (DESIGN.md bölüm 21, "Taşıyıcı ayak"). Uzunluklar metre, oranlar yüzde.
    /// </summary>
    public sealed class SupportLampRule
    {
        public static SupportLampRule Default { get; } = new SupportLampRule();

        /// <summary>Kapı lambası açıklığın kenarından bu kadar dışarıda, platformdan bu kadar yukarıda (ortası).</summary>
        public double DoorSide { get; set; } = 1.0;
        public double DoorHeight { get; set; } = 3.5;

        /// <summary>İkiliden biri sönük olan kapıların yüzdesi.</summary>
        public int DoorHalfDarkPercent { get; set; } = 10;

        /// <summary>Rampa lambası yüzeyden bu kadar yukarıda; yol boyunca en çok RampSpacing'de bir.</summary>
        public double RampHeight { get; set; } = 3.0;
        public double RampSpacing { get; set; } = 20.0;
        public int RampLitPercent { get; set; } = 55;
        public int RampFlickerPercent { get; set; } = 5;

        public int CatwalkLitPercent { get; set; } = 60;
        public int CubePercent { get; set; } = 50;

        /// <summary>En üst kapının yukarısındaki tek lambaların dikey aralığı ve en yükseği.</summary>
        public int UpperGapMin { get; set; } = 60;
        public int UpperGapMax { get; set; } = 100;
        public int UpperLimit { get; set; } = 250;

        /// <summary>
        /// En alt kapının bu kadar altında karanlık başlar: ne lamba ne de lambanın aydınlattığı yer bunun altına iner
        /// (küp lambasının menzili CubeReach). Düşüşteki taşınma böylece görünmez.
        /// </summary>
        public double DarkBelow { get; set; } = 60.0;
        public double CubeReach { get; set; } = 10.0;
    }
}
