namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bir chunk'ın sahnedeki durumu.</summary>
    public enum ChunkViewState
    {
        /// <summary>Objeleri satır satır yerleştiriliyor.</summary>
        Building,

        /// <summary>Bütün objeleri sahnede.</summary>
        Ready,

        /// <summary>Objeleri parça parça havuza dönüyor.</summary>
        Releasing,
    }
}
