namespace ProjectProceduralPlaytime.Core.Hashing
{
    /// <summary>
    /// Hash'in hangi amaçla istendiği. Aynı hücre için birbirinden bağımsız sonuçlar verir.
    /// <para>
    /// DİKKAT: Buradaki sayısal değerler bir daha DEĞİŞTİRİLMEZ ve yeniden kullanılmaz,
    /// yoksa var olan tüm dünyalar değişir. Yeni amaçlar yeni sayılarla sona eklenir.
    /// </para>
    /// </summary>
    public enum HashChannel
    {
        WallNorth = 0,
        WallEast = 1,
        RampExists = 2,
        RampDirection = 3,
        RampAlong = 4,
        RampAcross = 5,
        VolumeExists = 6,
        VolumeSizeX = 7,
        VolumeSizeY = 8,
        VolumeX = 9,
        VolumeY = 10,
        VolumeSpan = 11,
        VolumeClearHeight = 12,
        PlaceholderRoomCount = 13,
        PlaceholderRoom = 14,

        // M5 site sistemi. Girdi: site hücresi (x, z) ya da kenarın sahibi olan (batı/güney) site.
        SiteParent = 15,
        SiteLinkEast = 16,
        SiteLinkNorth = 17,
        SiteShaft = 18,
        TrunkEast = 19,
        TrunkNorth = 20,

        // 21 (oda kolları) ve 23 (lab blokları) M8'de kaldırıldı; değerler yeniden kullanılmaz.

        // M8 iskelet kapıları: şaft sahanlıkları ve trunk'ın iki yanı.
        SkeletonDoors = 24,

        // M8 büyüme: kapı açılınca seçilen tür ve versiyon. Girdi: soket kimliğinin iki yarısı.
        GrowthType = 25,
        GrowthVersion = 26,

        // 27-29 (bölge etiketi, DepartmentMap) tesis yerleşiminde kaldırıldı; değerler yeniden kullanılmaz.

        // Tesis yerleşimi (bölüm 18). Girdi: sektörü ya da parçayı açan soketin kimliği.
        FacilityArea = 30,
        FacilitySize = 31,
        FacilityRooms = 32,
        FacilityLink = 33,
        FacilityLength = 34,
        FacilityChoice = 35,
        // 36 (eski derin iniş) kullanılmaz.
        FacilityDeadEnd = 37,
        FacilityDirection = 38,
        FacilitySubSection = 39,
        FacilityLanding = 40,

        /// <summary>Taşıyıcı ayak: üst kapı sayısı ve iç dolgu (DESIGN.md bölüm 19).</summary>
        FacilitySupport = 41,

        /// <summary>Büyük galeri: boy, yan bağlantı kapıları ve alan seçimi.</summary>
        FacilityGallery = 42,

        // Koridor kiti (bölüm 20). Girdi: hücre kimliği; dünyanın yerleşimini etkilemez, yalnızca görünümü.
        KitWear = 43,
        KitServices = 44,
        KitDamage = 45,
        KitLamps = 46,
        KitDetails = 47,

        /// <summary>Lambanın durumu: sönük, titreyen (Kit/KitLampStates).</summary>
        KitLampState = 48,

        /// <summary>Taşıyıcı ayağın lambaları (Kit/SupportLampPlanner). Girdi: ayağın hücre kimliği.</summary>
        SupportLamps = 49,

        // Atmosfer (bölüm 22): zemindeki su ve ikinci kit. Girdi: hücre kimliği.
        KitWater = 50,
        KitFixtures = 51,
        KitClutter = 52,
        KitDecorLamps = 53,

        /// <summary>Parçanın lamba türü ve sensörü (DESIGN.md bölüm 21-22).</summary>
        KitLampType = 54,
        KitSensor = 55,

        /// <summary>Yıkıntı, kopuklar, eşya duruşu ve oda takımları (DESIGN.md bölüm 23).</summary>
        FacilityCollapse = 56,
        KitBreach = 57,
        KitPose = 58,
        KitRoomSet = 59,

        /// <summary>Koridorun dönüş biçimi, kapısız ucu ve kesiti (DESIGN.md bölüm 25).</summary>
        FacilityTurn = 60,

        // M6a şaft içi dolgu. Girdi: şaft kimliğinin iki yarısı; bant numarası SiteRandom.Draw ile karışır.
        ShaftInterior = 22,
    }
}
