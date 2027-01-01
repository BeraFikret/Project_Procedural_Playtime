namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Kapının rolü: koridor (ya da parça) oluşurken belirlenir ve kapının özelliğidir; arkasındaki odanın kararı
    /// değildir (oda, kapı açılınca seçilir). Kayıtta tek harfle yazılır.
    /// </summary>
    public enum DoorRole
    {
        /// <summary>Rolsüz (hazır modülün fazla kapısı gibi): en küçük parçalar denenir.</summary>
        None = 0,

        /// <summary>Sektörün ilk ana koridoru (kat 0).</summary>
        SectorEntrance = 'M',

        /// <summary>Alt katın ana koridoru (kat numarası argümanda).</summary>
        FloorStart = 'F',

        /// <summary>Yan koridor (oda kotası argümanda).</summary>
        SideCorridor = 'S',

        Room = 'R',

        /// <summary>Destek odasına ikinci kapısı olan oda.</summary>
        RoomWithSupport = 'T',

        /// <summary>
        /// Odanın ikinci kapısı (destekli odanın yan kapısı): önce 40 m içindeki açılmamış bir oda ya da koridor
        /// kapısına bağlanır, olmazsa destek odası/niş ya da yeni yan koridor.
        /// </summary>
        Support = 'U',

        /// <summary>Koridor ucu: önce halka (40 m içinde düz, L ya da Z), olmazsa oda.</summary>
        CorridorEnd = 'E',

        Hub = 'H',

        /// <summary>İnişin önündeki hol (iniş türü argümanda).</summary>
        Landing = 'L',

        /// <summary>Holden merdivene ya da kare şafta.</summary>
        Stair = 'Y',

        /// <summary>Merdivenden alt katın holüne (kat argümanda).</summary>
        LowerHall = 'W',

        /// <summary>Merdivenin ya da şaftın sahanlık kapısı: arkasında yalnızca kat koridoru (kod ve kat argümanda, yeri parselde).</summary>
        FloorCorridor = 'B',

        /// <summary>Yıkıntının iki yanındaki kapılardan biri: hangisi açılırsa açılsın arkasındaki koridor öbürüne çıkar.</summary>
        Bypass = 'C',

        /// <summary>Sektör bağlantı kapısı: açılınca sırayla geri bağlanma, çıkmaz ya da yeni dal.</summary>
        SectorLink = 'K',

        /// <summary>Dikey bağlantının merdiveni ya da kare şaftı (tür, kat, yön ve sahanlık kapıları argümanda).</summary>
        LinkStair = 'V',

        /// <summary>Geçit: ayrılmış parseli tam dolduran koridor; uzak ucu başka bir kapının tam karşısındadır.</summary>
        Passage = 'P',

        /// <summary>Ayağa giden galerinin uzak büyük kapısı: arkası ayaktır (ölçüler argümanda, hacmi parselde).</summary>
        SupportShaft = 'A',

        /// <summary>Taşıyıcı ayağın büyük kapısı: açılınca büyük galeri (uzak ucunda bağlantı kapıları ve sektör).</summary>
        SupportDoor = 'G',
    }
}
