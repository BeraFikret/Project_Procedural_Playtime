namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Sektör bağlantısının türü: yatay koridor, merdiven (1-3 kat) ya da kare şaft (4-8 kat).</summary>
    public enum FacilityLinkKind
    {
        Horizontal = 0,
        Stairs = 1,
        Shaft = 2,
    }
}
