using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Kararı verilmiş, arkası kurulunca açılacak kapı.</summary>
    internal readonly struct PendingDoor
    {
        public PendingDoor(in CellPortal portal, ulong cellBehind, long timestamp)
        {
            Portal = portal;
            CellBehind = cellBehind;
            Timestamp = timestamp;
        }

        public CellPortal Portal { get; }
        public ulong CellBehind { get; }
        public long Timestamp { get; }
    }
}
