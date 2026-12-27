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

        Support = 'U',

        /// <summary>Koridor ucu: önce halka (40 m içinde düz ya da L), olmazsa oda.</summary>
        CorridorEnd = 'E',

        Hub = 'H',

        /// <summary>İnişin önündeki hol (iniş türü argümanda).</summary>
        Landing = 'L',

        /// <summary>Holden merdivene ya da kare şafta.</summary>
        Stair = 'Y',

        /// <summary>Merdivenden alt katın holüne (kat argümanda).</summary>
        LowerHall = 'W',

        /// <summary>Yeni sektöre bağlantı.</summary>
        SectorLink = 'K',

        /// <summary>Eski Tesis'e derin inişin holü.</summary>
        DeepLanding = 'D',

        /// <summary>Derin inişin merdiveni.</summary>
        DeepStair = 'Z',

        /// <summary>Derin inişin dibi: alttaki sektörün girişi.</summary>
        DeepEntrance = 'Q',
    }
}
