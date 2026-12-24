using System;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// İki hücrenin duvarındaki aynı geçit: (A, portal numarası) ile (B, portal numarası). Kapının sahibi
    /// A'dır. Numara CellPortal.Slot'tur; tek odalı hücrede kenarın kendisidir. Hiçbir yere açılmayan
    /// portalın bağlantısı yoktur.
    /// </summary>
    public readonly struct PortalLink
    {
        public ulong CellA { get; }
        public int EdgeA { get; }
        public ulong CellB { get; }
        public int EdgeB { get; }
        public DoorState DefaultDoorState { get; }

        public PortalLink(ulong cellA, int edgeA, ulong cellB, int edgeB, DoorState defaultDoorState = DoorState.Closed)
        {
            if (cellA == cellB) throw new ArgumentException("Hücre kendisine bağlanamaz.", nameof(cellB));

            CellA = cellA;
            EdgeA = edgeA;
            CellB = cellB;
            EdgeB = edgeB;
            DefaultDoorState = defaultDoorState;
        }

        public bool Touches(ulong cellId, int edge) =>
            (CellA == cellId && EdgeA == edge) || (CellB == cellId && EdgeB == edge);
    }
}
