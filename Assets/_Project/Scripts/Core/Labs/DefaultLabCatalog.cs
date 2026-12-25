namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Varsayılan lab tablosu: M6b'deki enum/switch içeriğinin birebir verisi. Bölüm ve oda sırası, ölçüler ve
    /// adlar değişirse dünya değişir (altın özet testi korur).
    /// </summary>
    internal static class DefaultLabCatalog
    {
        public static LabCatalog Create()
        {
            // Mobilya (cm: genişlik duvar boyunca, derinlik duvardan içeri, yükseklik).
            var bedSmall = new FurniturePiece("Bed_Small", 90, 200, 50);
            var bedBunk = new FurniturePiece("Bed_Bunk", 90, 200, 170);
            var crib = new FurniturePiece("Crib", 70, 130, 100);
            var desk = new FurniturePiece("Desk_Office", 140, 70, 75);
            var observationDesk = new FurniturePiece("ObservationDesk", 240, 80, 90);
            var diningTable = new FurniturePiece("DiningTable", 100, 300, 75);
            var bench = new FurniturePiece("Bench", 160, 40, 45);
            var shelf = new FurniturePiece("Shelf_Archive", 180, 50, 220);
            var locker = new FurniturePiece("Locker", 60, 50, 190);
            var examBed = new FurniturePiece("ExamBed", 80, 200, 80);
            var surgery = new FurniturePiece("SurgeryTable", 90, 210, 90);
            var tank = new FurniturePiece("Tank_Capsule", 140, 140, 240);
            var cabinet = new FurniturePiece("Cabinet_Medical", 100, 50, 180);
            var generator = new FurniturePiece("Generator", 200, 140, 180);
            var crate = new FurniturePiece("Crate", 100, 100, 100);
            var schoolDesk = new FurniturePiece("SchoolDesk", 70, 50, 70);
            var toyBox = new FurniturePiece("Toy_Box", 80, 50, 50);
            var sink = new FurniturePiece("Sink", 60, 50, 90);
            FurniturePiece[] pieces =
            {
                bedSmall, bedBunk, crib, desk, observationDesk, diningTable, bench, shelf, locker, examBed, surgery, tank,
                cabinet, generator, crate, schoolDesk, toyBox, sink,
            };

            // Oda tipleri: arka sıra, yan sıra, orta parça, büyük salon eşiği.
            var dormitory = new LabRoomType("dormitory", "yatakhane", new[] { bedSmall, bedBunk }, locker);
            var washroom = new LabRoomType("washroom", "lavabo", new[] { sink });
            var diningHall = new LabRoomType("dining_hall", "yemekhane", new[] { crate }, bench, diningTable, 60);
            var classroom = new LabRoomType("classroom", "sınıf", new[] { shelf }, schoolDesk);
            var playroom = new LabRoomType("playroom", "oyun odası", new[] { toyBox, crib });
            var reception = new LabRoomType("reception", "resepsiyon", new[] { desk });
            var office = new LabRoomType("office", "ofis", new[] { desk, shelf });
            var infirmary = new LabRoomType("infirmary", "revir", new[] { examBed, cabinet });
            var testRoom = new LabRoomType("test_room", "test odası", new[] { cabinet }, null, schoolDesk);
            var examRoom = new LabRoomType("exam_room", "muayene", new[] { examBed, cabinet });
            var monitoring = new LabRoomType("monitoring_room", "izleme odası", new[] { observationDesk });
            var archive = new LabRoomType("archive", "arşiv", new[] { shelf }, shelf);
            var recordsOffice = new LabRoomType("records_office", "kayıt ofisi", new[] { desk, shelf });
            var staffQuarters = new LabRoomType("staff_quarters", "personel odası", new[] { bedSmall, locker }, locker);
            var securityPost = new LabRoomType("security_post", "güvenlik", new[] { observationDesk, locker });
            var observationCell = new LabRoomType("observation_cell", "gözlem hücresi", new[] { bedSmall });
            var experimentHall = new LabRoomType("experiment_hall", "deney salonu", new[] { cabinet, crate }, null, tank, 60);
            var operatingRoom = new LabRoomType("operating_room", "ameliyathane", new[] { cabinet }, null, surgery);
            var tankHall = new LabRoomType("tank_hall", "tank salonu", new[] { tank }, null, tank, 60);
            var isolation = new LabRoomType("isolation_ward", "izolasyon", new[] { bedSmall });
            var powerRoom = new LabRoomType("power_room", "güç odası", new[] { generator });
            var storage = new LabRoomType("storage", "depo", new[] { crate }, crate);

            // Bölümler: kademe içi sıra seçimde kullanılır (eski enum sırası).
            LabDepartmentType[] departments =
            {
                new LabDepartmentType("dormitory", "yatakhane", 0, new[] { dormitory, dormitory, washroom, diningHall }, diningHall),
                new LabDepartmentType("school", "okul", 0, new[] { classroom, classroom, playroom }, playroom),
                new LabDepartmentType("administration", "idare", 0, new[] { office, office, reception, infirmary }, reception),
                new LabDepartmentType("observation", "gözlem", 1, new[] { testRoom, monitoring, examRoom, playroom }, testRoom),
                new LabDepartmentType("records", "kayıt", 1, new[] { archive, archive, recordsOffice }, archive),
                new LabDepartmentType("staff", "personel", 1, new[] { staffQuarters, staffQuarters, securityPost }, securityPost),
                new LabDepartmentType("cell_block", "hücre bloğu", 2, new[] { observationCell, observationCell, monitoring }, monitoring),
                new LabDepartmentType("experiment", "deney", 2, new[] { experimentHall, operatingRoom, tankHall, isolation }, tankHall),
                new LabDepartmentType("infrastructure", "altyapı", 2, new[] { powerRoom, storage, storage }, powerRoom),
            };

            return new LabCatalog(departments, monitoring, new[] { 5, 4, 3 }, new[] { "omurga + kaburga", "halka", "ızgara" }, pieces);
        }
    }
}
