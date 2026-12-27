namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Sektör bağlantısının türü: yatay koridor, merdiven (1-3 kat), kare şaft (4-8 kat) ya da büyük galeri (taşıyıcı
    /// ayağın kapılarından açılan 10 × 7 m'lik yatay yol; DESIGN.md bölüm 19).
    /// </summary>
    public enum FacilityLinkKind
    {
        Horizontal = 0,
        Stairs = 1,
        Shaft = 2,
        Gallery = 3,
    }
}
