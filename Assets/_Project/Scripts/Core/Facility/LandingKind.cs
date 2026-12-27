namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Sektörde katlar arası iniş türü.</summary>
    public enum LandingKind
    {
        /// <summary>İniş yok: sektör tek kattır.</summary>
        None = 0,

        /// <summary>İki katı bağlayan normal merdiven (her kat çifti için bir tane).</summary>
        Stairs = 1,

        /// <summary>Bütün katlardan geçen, ortası açık kare şaft (tek tane).</summary>
        SquareShaft = 2,
    }
}
