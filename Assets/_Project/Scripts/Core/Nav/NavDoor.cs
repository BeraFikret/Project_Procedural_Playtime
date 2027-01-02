namespace ProjectProceduralPlaytime.Core.Nav
{
    /// <summary>Ağdaki çözülmüş kapı: eşik düğümü, kapının kimliği ve sahibinin yeri (kapıyı bulmak için).</summary>
    public readonly struct NavDoor
    {
        public NavDoor(int node, ulong doorId, ulong cell, int slot)
        {
            Node = node;
            DoorId = doorId;
            Cell = cell;
            Slot = slot;
        }

        public int Node { get; }
        public ulong DoorId { get; }
        public ulong Cell { get; }
        public int Slot { get; }
    }
}
