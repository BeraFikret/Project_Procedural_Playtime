namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Işıklı parçanın türü.</summary>
    public enum KitLampKind
    {
        /// <summary>Floresan (tavan ya da duvar).</summary>
        Tube,

        /// <summary>Sallanan çıplak ampul (floresanın yerine).</summary>
        Bulb,

        /// <summary>Acil lamba: kırmızı, elektrik olayında da yanar.</summary>
        Emergency,

        /// <summary>Yerdeki projektör: koridor boyunca alçaktan vurur.</summary>
        Projector,

        /// <summary>Duvar fanının arkasındaki ışık: dönen kanat gölgesi düşürür.</summary>
        Fan,
    }
}
