namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Oda duvarının bir kenarının durumu. Değerler 2 bitte saklanır; değiştirilmez.</summary>
    public enum EdgeState
    {
        Solid = 0,
        Door = 1,
        Window = 2,

        /// <summary>Kenarda hiç duvar yok.</summary>
        Open = 3,
    }
}
