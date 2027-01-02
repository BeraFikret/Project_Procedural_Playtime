namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Gerçek bina kurallarının sayıları (veri satırı; DESIGN.md bölüm 18, "Bina kuralları"): kat koridoru, çıkmaz,
    /// iki çıkış ve halka. Değişmez.
    /// </summary>
    public sealed class FacilityBuildingRules
    {
        public FacilityBuildingRules(int floorCorridorMinMeters = 16, int floorCorridorMaxMeters = 32, int floorCorridorSlots = 3,
            int deadEndMeters = 15, int twoExitRooms = 7)
        {
            FloorCorridorMinMeters = floorCorridorMinMeters;
            FloorCorridorMaxMeters = floorCorridorMaxMeters;
            FloorCorridorSlots = floorCorridorSlots;
            DeadEndMeters = deadEndMeters;
            TwoExitRooms = twoExitRooms;
        }

        /// <summary>Merdiven ve şaft kapısının arkasındaki kat koridorunun boyu (metre) ve yanındaki en az oda yuvası.</summary>
        public int FloorCorridorMinMeters { get; }
        public int FloorCorridorMaxMeters { get; }
        public int FloorCorridorSlots { get; }

        /// <summary>Ucu boş koridorun en uzun boyu (metre).</summary>
        public int DeadEndMeters { get; }

        /// <summary>Bu kadar ve daha çok odalı sektörün en az iki çıkışı olur, ana koridoru halkaya kapanır.</summary>
        public int TwoExitRooms { get; }

        public static FacilityBuildingRules Default { get; } = new FacilityBuildingRules();
    }
}
