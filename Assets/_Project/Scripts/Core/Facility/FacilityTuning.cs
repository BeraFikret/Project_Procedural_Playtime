namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Tesis büyümesinin sayıları (veri; DESIGN.md bölüm 18): çevrenin okunduğu pencere, geri bağlanma ve odaların
    /// ikinci kapısının erişimi, ara sahanlık kapısı olasılığı, alan değişiminin yatay olma olasılığı. Değişmez.
    /// </summary>
    public sealed class FacilityTuning
    {
        public FacilityTuning(int contextHorizontalMeters = 100, int contextVerticalMeters = 48, int reconnectMeters = 120,
            int reconnectMaxFloors = 4, int roomReachMeters = 40, int landingDoorPerMille = 400, int areaChangeSidePerMille = 300,
            int roomLinkPerMille = 500)
        {
            ContextHorizontalMeters = contextHorizontalMeters;
            ContextVerticalMeters = contextVerticalMeters;
            ReconnectMeters = reconnectMeters;
            ReconnectMaxFloors = reconnectMaxFloors;
            RoomReachMeters = roomReachMeters;
            LandingDoorPerMille = landingDoorPerMille;
            AreaChangeSidePerMille = areaChangeSidePerMille;
            RoomLinkPerMille = roomLinkPerMille;
        }

        /// <summary>Çevre penceresinin yarı genişliği (yatay) ve yarı yüksekliği (dikey), metre.</summary>
        public int ContextHorizontalMeters { get; }
        public int ContextVerticalMeters { get; }

        /// <summary>Geri bağlanmanın erişimi (metre) ve en çok kat farkı (koridor + merdiven + koridor).</summary>
        public int ReconnectMeters { get; }
        public int ReconnectMaxFloors { get; }

        /// <summary>Odanın ikinci kapısının bağlanabileceği açılmamış kapıya erişim (metre).</summary>
        public int RoomReachMeters { get; }

        /// <summary>Merdivenin ve şaftın ara katındaki sahanlığın bağlantı kapısı olma olasılığı (binde).</summary>
        public int LandingDoorPerMille { get; }

        /// <summary>Alan değişiminin (tabloda "yan" olsa da) yatay koridorla olma olasılığı (binde); kalanı merdiven ya da şaft.</summary>
        public int AreaChangeSidePerMille { get; }

        /// <summary>Bağlanacak kapı yoksa odanın ikinci kapısının destek odası/niş olma olasılığı (binde); kalanı yeni yan koridor.</summary>
        public int RoomLinkPerMille { get; }

        public static FacilityTuning Default { get; } = new FacilityTuning();
    }
}
