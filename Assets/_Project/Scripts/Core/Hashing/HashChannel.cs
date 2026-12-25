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
        SiteChambers = 21,

        // M6a şaft içi dolgu. Girdi: şaft kimliğinin iki yarısı; bant numarası SiteRandom.Draw ile karışır.
        ShaftInterior = 22,

        // M6b lab blokları (site başına; bölüm numarası SiteRandom.Draw ile karışır).
        LabBlocks = 23,
    }
}
