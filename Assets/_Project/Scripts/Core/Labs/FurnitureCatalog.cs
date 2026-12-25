namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Mobilya adları ve oda tipi şablonları. Yayımlanan ad değişmez (model eşlemesi adla yapılır).
    /// Şablon: arka duvar sırası, yan duvar sırası ve isteğe bağlı orta parça.
    /// </summary>
    public static class FurnitureCatalog
    {
        public const string BedSmall = "Bed_Small";
        public const string BedBunk = "Bed_Bunk";
        public const string Crib = "Crib";
        public const string DeskOffice = "Desk_Office";
        public const string ObservationDesk = "ObservationDesk";
        public const string DiningTable = "DiningTable";
        public const string Bench = "Bench";
        public const string ShelfArchive = "Shelf_Archive";
        public const string Locker = "Locker";
        public const string ExamBed = "ExamBed";
        public const string SurgeryTable = "SurgeryTable";
        public const string TankCapsule = "Tank_Capsule";
        public const string CabinetMedical = "Cabinet_Medical";
        public const string Generator = "Generator";
        public const string Crate = "Crate";
        public const string SchoolDesk = "SchoolDesk";
        public const string ToyBox = "Toy_Box";
        public const string Sink = "Sink";

        /// <summary>Bütün adlar (model eşleme tablosu için).</summary>
        public static readonly string[] AllNames =
        {
            BedSmall, BedBunk, Crib, DeskOffice, ObservationDesk, DiningTable, Bench, ShelfArchive, Locker, ExamBed,
            SurgeryTable, TankCapsule, CabinetMedical, Generator, Crate, SchoolDesk, ToyBox, Sink,
        };

        private static readonly FurniturePiece BedSmallPiece = new FurniturePiece(BedSmall, 90, 200, 50);
        private static readonly FurniturePiece BedBunkPiece = new FurniturePiece(BedBunk, 90, 200, 170);
        private static readonly FurniturePiece CribPiece = new FurniturePiece(Crib, 70, 130, 100);
        private static readonly FurniturePiece DeskPiece = new FurniturePiece(DeskOffice, 140, 70, 75);
        private static readonly FurniturePiece ObservationDeskPiece = new FurniturePiece(ObservationDesk, 240, 80, 90);
        private static readonly FurniturePiece DiningTablePiece = new FurniturePiece(DiningTable, 100, 300, 75);
        private static readonly FurniturePiece BenchPiece = new FurniturePiece(Bench, 160, 40, 45);
        private static readonly FurniturePiece ShelfPiece = new FurniturePiece(ShelfArchive, 180, 50, 220);
        private static readonly FurniturePiece LockerPiece = new FurniturePiece(Locker, 60, 50, 190);
        private static readonly FurniturePiece ExamBedPiece = new FurniturePiece(ExamBed, 80, 200, 80);
        private static readonly FurniturePiece SurgeryPiece = new FurniturePiece(SurgeryTable, 90, 210, 90);
        private static readonly FurniturePiece TankPiece = new FurniturePiece(TankCapsule, 140, 140, 240);
        private static readonly FurniturePiece CabinetPiece = new FurniturePiece(CabinetMedical, 100, 50, 180);
        private static readonly FurniturePiece GeneratorPiece = new FurniturePiece(Generator, 200, 140, 180);
        private static readonly FurniturePiece CratePiece = new FurniturePiece(Crate, 100, 100, 100);
        private static readonly FurniturePiece SchoolDeskPiece = new FurniturePiece(SchoolDesk, 70, 50, 70);
        private static readonly FurniturePiece ToyBoxPiece = new FurniturePiece(ToyBox, 80, 50, 50);
        private static readonly FurniturePiece SinkPiece = new FurniturePiece(Sink, 60, 50, 90);

        /// <summary>Arka duvar boyunca dizilecek parçalar (sırayla, yer kalana kadar tekrar).</summary>
        public static FurniturePiece[] BackRow(LabRoomKind kind)
        {
            switch (kind)
            {
                case LabRoomKind.Dormitory: return new[] { BedSmallPiece, BedBunkPiece };
                case LabRoomKind.Washroom: return new[] { SinkPiece };
                case LabRoomKind.Classroom: return new[] { ShelfPiece };
                case LabRoomKind.Playroom: return new[] { ToyBoxPiece, CribPiece };
                case LabRoomKind.Reception: return new[] { DeskPiece };
                case LabRoomKind.Office: return new[] { DeskPiece, ShelfPiece };
                case LabRoomKind.Infirmary: return new[] { ExamBedPiece, CabinetPiece };
                case LabRoomKind.TestRoom: return new[] { CabinetPiece };
                case LabRoomKind.ExamRoom: return new[] { ExamBedPiece, CabinetPiece };
                case LabRoomKind.MonitoringRoom: return new[] { ObservationDeskPiece };
                case LabRoomKind.Archive: return new[] { ShelfPiece };
                case LabRoomKind.RecordsOffice: return new[] { DeskPiece, ShelfPiece };
                case LabRoomKind.StaffQuarters: return new[] { BedSmallPiece, LockerPiece };
                case LabRoomKind.SecurityPost: return new[] { ObservationDeskPiece, LockerPiece };
                case LabRoomKind.ObservationCell: return new[] { BedSmallPiece };
                case LabRoomKind.ExperimentHall: return new[] { CabinetPiece, CratePiece };
                case LabRoomKind.OperatingRoom: return new[] { CabinetPiece };
                case LabRoomKind.TankHall: return new[] { TankPiece };
                case LabRoomKind.IsolationWard: return new[] { BedSmallPiece };
                case LabRoomKind.PowerRoom: return new[] { GeneratorPiece };
                default: return new[] { CratePiece };
            }
        }

        /// <summary>Yan duvarlar boyunca (açıklığı olmayan yanlarda) dizilecek parça; yoksa null.</summary>
        public static FurniturePiece? SideRow(LabRoomKind kind)
        {
            switch (kind)
            {
                case LabRoomKind.Dormitory: return LockerPiece;
                case LabRoomKind.Classroom: return SchoolDeskPiece;
                case LabRoomKind.DiningHall: return BenchPiece;
                case LabRoomKind.Archive: return ShelfPiece;
                case LabRoomKind.Storage: return CratePiece;
                case LabRoomKind.StaffQuarters: return LockerPiece;
                default: return null;
            }
        }

        /// <summary>Odanın ortasına tek parça (oda yeterince büyükse); yoksa null.</summary>
        public static FurniturePiece? CenterPiece(LabRoomKind kind)
        {
            switch (kind)
            {
                case LabRoomKind.DiningHall: return DiningTablePiece;
                case LabRoomKind.OperatingRoom: return SurgeryPiece;
                case LabRoomKind.ExperimentHall: return TankPiece;
                case LabRoomKind.TankHall: return TankPiece;
                case LabRoomKind.TestRoom: return SchoolDeskPiece;
                default: return null;
            }
        }
    }
}
