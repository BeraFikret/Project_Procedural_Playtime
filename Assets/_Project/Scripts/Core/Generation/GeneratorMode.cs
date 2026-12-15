namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>Dünyayı üreten hat.</summary>
    public enum GeneratorMode
    {
        /// <summary>Eski hat: hücre ızgarası, katlar, rampalar ve hacimler.</summary>
        LegacyGrid = 0,

        /// <summary>Yeni hat: boş dünyada serbest yükseklikte, çokgen tabanlı odalar.</summary>
        Structures = 1,
    }
}
