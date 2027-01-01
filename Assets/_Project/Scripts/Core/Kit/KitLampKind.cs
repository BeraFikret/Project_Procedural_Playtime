namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Işıklı parçanın türü.</summary>
    public enum KitLampKind
    {
        /// <summary>Floresan (tavan ya da duvar).</summary>
        Tube,

        /// <summary>Sallanan çıplak ampul (floresanın yerine).</summary>
        Bulb,

        /// <summary>Döner alarm: yalnızca elektrik olayında, iki zıt yöne kırmızı.</summary>
        Alarm,

        /// <summary>Yerdeki projektör: koridor boyunca alçaktan vurur.</summary>
        Projector,

        /// <summary>Duvar fanının arkasındaki ışık: dönen kanat gölgesi düşürür.</summary>
        Fan,

        /// <summary>Ameliyat lambası: masaya inen geniş koni.</summary>
        Surgical,

        /// <summary>Röntgen panosunun zayıf soğuk ışığı.</summary>
        Xray,
    }
}
