namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>Bölümler, kademeleri, koridor genişlikleri ve oda tipleri.</summary>
    public static class LabDepartmentCatalog
    {
        private static readonly LabRoomKind[][] Rooms =
        {
            new[] { LabRoomKind.Dormitory, LabRoomKind.Dormitory, LabRoomKind.Washroom, LabRoomKind.DiningHall },
            new[] { LabRoomKind.Classroom, LabRoomKind.Classroom, LabRoomKind.Playroom },
            new[] { LabRoomKind.Office, LabRoomKind.Office, LabRoomKind.Reception, LabRoomKind.Infirmary },
            new[] { LabRoomKind.TestRoom, LabRoomKind.MonitoringRoom, LabRoomKind.ExamRoom, LabRoomKind.Playroom },
            new[] { LabRoomKind.Archive, LabRoomKind.Archive, LabRoomKind.RecordsOffice },
            new[] { LabRoomKind.StaffQuarters, LabRoomKind.StaffQuarters, LabRoomKind.SecurityPost },
            new[] { LabRoomKind.ObservationCell, LabRoomKind.ObservationCell, LabRoomKind.MonitoringRoom },
            new[] { LabRoomKind.ExperimentHall, LabRoomKind.OperatingRoom, LabRoomKind.TankHall, LabRoomKind.IsolationWard },
            new[] { LabRoomKind.PowerRoom, LabRoomKind.Storage, LabRoomKind.Storage },
        };

        // Bölüm başına iki katlı salonun tipi (bölüm sırası).
        private static readonly LabRoomKind[] TallRooms =
        {
            LabRoomKind.DiningHall, LabRoomKind.Playroom, LabRoomKind.Reception, LabRoomKind.TestRoom, LabRoomKind.Archive,
            LabRoomKind.SecurityPost, LabRoomKind.MonitoringRoom, LabRoomKind.TankHall, LabRoomKind.PowerRoom,
        };

        /// <summary>İki katlı salonun tipi.</summary>
        public static LabRoomKind TallRoomOf(LabDepartment department) => TallRooms[(int)department];

        /// <summary>Bölümün kademesi: 0 sığ, 1 orta, 2 derin.</summary>
        public static int TierOf(LabDepartment department) => (int)department / 3;

        /// <summary>Kademedeki bölüm (index 0-2).</summary>
        public static LabDepartment InTier(int tier, int index) => (LabDepartment)(tier * 3 + index);

        /// <summary>Bloğun koridor genişliği (metre): yasal yüz geniş (5), geçiş 4, derin dar (3).</summary>
        public static int CorridorWidthMeters(int tier) => tier == 0 ? 5 : tier == 1 ? 4 : 3;

        /// <summary>Bölümün oda tipi listesi (ağırlık için tekrar eder).</summary>
        public static LabRoomKind[] RoomsOf(LabDepartment department) => Rooms[(int)department];

        /// <summary>Büyük salon tipleri en az bu alanı ister (m²); küçük yuvada listedeki ilk tip kullanılır.</summary>
        public static int MinArea(LabRoomKind kind) =>
            kind == LabRoomKind.ExperimentHall || kind == LabRoomKind.DiningHall || kind == LabRoomKind.TankHall ? 60 : 0;
    }
}
