namespace ProjectProceduralPlaytime.Core.Streaming
{
    /// <summary>Hücrenin akıştaki kademesi.</summary>
    public enum CellTier
    {
        /// <summary>Görünmüyor ve hazırlanmıyor; kuruluysa bekleme süresi dolunca boşaltılır.</summary>
        Hidden = 0,

        /// <summary>Kapalı kapının arkasında: mesh ve collider hazır ama kapalı.</summary>
        Prepared = 1,

        /// <summary>Çiziliyor ve collider'ı açık.</summary>
        Rendered = 2,
    }
}
