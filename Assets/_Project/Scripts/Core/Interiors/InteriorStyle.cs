namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>Dolgu türünün ölçüleri (1/16 m). Bütçe, yoğunluk seviyesine (0-3) göre parça hedefidir.</summary>
    public readonly struct InteriorStyle
    {
        public int Budget1 { get; }
        public int Budget2 { get; }
        public int Budget3 { get; }
        public int StairPercent { get; }
        public int BridgeWidthMin { get; }
        public int BridgeWidthMax { get; }
        public int BridgeLengthMin { get; }
        public int BridgeLengthMax { get; }
        public int StairWidthMin { get; }
        public int StairWidthMax { get; }
        public int RiseMin { get; }
        public int RiseMax { get; }
        public int LandingMin { get; }
        public int LandingMax { get; }

        /// <summary>Korkuluk kalınlığı (santimetre); labirentte dolu parapet.</summary>
        public int RailCentimeters { get; }

        private InteriorStyle(
            int budget1, int budget2, int budget3, int stairPercent, int bridgeWidthMin, int bridgeWidthMax,
            int bridgeLengthMin, int bridgeLengthMax, int stairWidthMin, int stairWidthMax, int riseMin, int riseMax,
            int landingMin, int landingMax, int railCentimeters)
        {
            Budget1 = budget1;
            Budget2 = budget2;
            Budget3 = budget3;
            StairPercent = stairPercent;
            BridgeWidthMin = bridgeWidthMin;
            BridgeWidthMax = bridgeWidthMax;
            BridgeLengthMin = bridgeLengthMin;
            BridgeLengthMax = bridgeLengthMax;
            StairWidthMin = stairWidthMin;
            StairWidthMax = stairWidthMax;
            RiseMin = riseMin;
            RiseMax = riseMax;
            LandingMin = landingMin;
            LandingMax = landingMax;
            RailCentimeters = railCentimeters;
        }

        public int BudgetFor(int level) => level <= 0 ? 0 : level == 1 ? Budget1 : level == 2 ? Budget2 : Budget3;

        // Köprüler 2-4 m geniş, 8-40 m uzun; merdivenler 3.5-10 m yükselir.
        private static readonly InteriorStyle CatwalksStyle =
            new InteriorStyle(3, 5, 8, 45, 32, 64, 128, 640, 32, 48, 56, 160, 48, 96, 20);

        // Küçük sahanlıklar, 2.5-5 m'lik kısa merdivenler, 30 cm'lik dolu parapet.
        private static readonly InteriorStyle StairMazeStyle =
            new InteriorStyle(6, 10, 16, 75, 32, 48, 48, 160, 32, 40, 40, 80, 48, 80, 30);

        // Kule halkasından dışarı uzun köprüler ve balkonlara inen merdivenler.
        private static readonly InteriorStyle CentralCoreStyle =
            new InteriorStyle(2, 4, 6, 45, 32, 56, 96, 480, 32, 48, 56, 112, 64, 96, 25);

        public static InteriorStyle For(InteriorLayout layout) =>
            layout == InteriorLayout.StairMaze ? StairMazeStyle
            : layout == InteriorLayout.CentralCore ? CentralCoreStyle
            : CatwalksStyle;
    }
}
