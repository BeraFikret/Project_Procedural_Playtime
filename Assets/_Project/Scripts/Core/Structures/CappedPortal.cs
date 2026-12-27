namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Görünürlüğün sınırında kalan açıklık: görünen bir hücrenin portalı, arkasındaki hücre ise portal sınırı
    /// (MaxPortalHops) ya da görüş mesafesi yüzünden çizilmiyor. Açıksa boşluk görünmesin diye kapatılır.
    /// </summary>
    public readonly struct CappedPortal
    {
        public CappedPortal(StructureCell cell, int portalIndex, ulong behindId)
        {
            Cell = cell;
            PortalIndex = portalIndex;
            BehindId = behindId;
        }

        /// <summary>Görünen taraf.</summary>
        public StructureCell Cell { get; }

        public int PortalIndex { get; }

        /// <summary>Arkadaki (çizilmeyen) hücre.</summary>
        public ulong BehindId { get; }

        public CellPortal Portal => Cell.Portals[PortalIndex];
    }
}
