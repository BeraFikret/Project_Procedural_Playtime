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

        // Bölge etiketi (DepartmentMap). Girdi: Voronoi hücresi (x, y, z) ya da katman sınırının yatay hücresi.
        LoreGroupSite = 27,
        LoreDepartmentSite = 28,
        LoreLayerEdge = 29,

        // M6a şaft içi dolgu. Girdi: şaft kimliğinin iki yarısı; bant numarası SiteRandom.Draw ile karışır.
        ShaftInterior = 22,
    }
}
