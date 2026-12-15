namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bir chunk'ın sahnedeki durumu.</summary>
    public enum ChunkViewState
    {
        /// <summary>Mesh'leri ve collider'ları adım adım hazırlanıyor.</summary>
        Building,

        /// <summary>Tamamen kurulu.</summary>
        Ready,

        /// <summary>Collider'ları parça parça kapatılıyor; bitince havuza döner.</summary>
        Releasing,
    }
}
