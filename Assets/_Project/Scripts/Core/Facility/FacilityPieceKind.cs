namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Tesis parçasının türü (harita, HUD, ölçümler). Kayıtta tek harfle yazılır.</summary>
    public enum FacilityPieceKind
    {
        Unknown = 0,
        MainCorridor = 'A',
        SideCorridor = 'B',
        Room = 'O',
        Support = 'P',
        Hub = 'C',
        Hall = 'H',
        Stair = 'Y',
        Link = 'K',
        Loop = 'L',

        /// <summary>Kısa koridor (bağlantı ya da ana koridor kapısının yedeği).</summary>
        Stub = 'S',

        /// <summary>Niş: en küçük yedek parça.</summary>
        Alcove = 'N',

        /// <summary>Geri bağlanma: açılmamış bir bağlantı kapısına koridor (ya da koridor + merdiven + koridorun ilk parçası).</summary>
        Reconnect = 'G',

        /// <summary>Çıkmaz: kısa koridor, niş ya da depo (gezilir; kilitli kapı değildir).</summary>
        DeadEnd = 'X',

        /// <summary>Geçit: parseli dolduran koridor (koridor + merdiven + koridorun son parçası).</summary>
        Passage = 'Q',

        /// <summary>Taşıyıcı ayak: çok büyük, kapaklı, yuvarlak rampalı şaft (DESIGN.md bölüm 19).</summary>
        SupportShaft = 'T',

        /// <summary>Büyük galeri (10 × 7 m): ayağa giden ya da ayağın kapısından açılan yol.</summary>
        Gallery = 'Z',

        /// <summary>Kat koridoru: merdivenin ve şaftın sahanlık kapısından açılan tek şey (DESIGN.md bölüm 18, bina kuralları).</summary>
        FloorCorridor = 'F',
    }
}
