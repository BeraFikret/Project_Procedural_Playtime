namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// Rampanın AŞAĞI indiği yön. Sayısal değerler hash'ten seçilir; değiştirilirse dünyalar değişir.
    /// </summary>
    public enum RampDirection
    {
        /// <summary>Dünya +Z.</summary>
        North = 0,

        /// <summary>Dünya +X.</summary>
        East = 1,

        /// <summary>Dünya -Z.</summary>
        South = 2,

        /// <summary>Dünya -X.</summary>
        West = 3,
    }
}
