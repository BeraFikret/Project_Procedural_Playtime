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
    }
}
