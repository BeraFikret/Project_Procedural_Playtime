namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Site ızgarasında dört komşu yönü. Değer × 90 derece, +X'ten saat yönünün tersine (yukarıdan bakınca)
    /// açıdır; şaft duvarında kapı kenarını da bu açı belirler.
    /// </summary>
    public enum SiteDirection
    {
        East = 0,
        North = 1,
        West = 2,
        South = 3,
    }
}
