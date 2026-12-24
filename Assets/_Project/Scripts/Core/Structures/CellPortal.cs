namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Hücrenin duvarındaki kapı, pencere ya da tamamen açık kenar. Bağlıysa arkasında başka bir hücre
    /// vardır. Bağlı iki kapı tek bir kapıdır: ikisi de aynı DoorId'yi taşır.
    /// </summary>
    public readonly struct CellPortal
    {
        /// <summary>Odanın hücre içindeki sırası.</summary>
        public int RoomIndex { get; }

        public int Edge { get; }

        /// <summary>
        /// Hücre içindeki tekil numara: odaIndeksi × 64 + kenar. Tek odalı hücrede kenarın kendisidir.
        /// PortalLink ve DoorId bunu kullanır.
        /// </summary>
        public int Slot => SlotOf(RoomIndex, Edge);

        /// <summary>Door, Window ya da Open.</summary>
        public EdgeState Kind { get; }

        /// <summary>Yalnızca Door için anlamlıdır.</summary>
        public ulong DoorId { get; }

        public DoorState DefaultDoorState { get; }

        /// <summary>Kapı kanadı bu hücrenin duvarında mı durur? Bağlı iki taraftan yalnızca biri sahiptir.</summary>
        public bool OwnsDoor { get; }

        public bool HasLink { get; }
        public ulong LinkedCellId { get; }

        public CellPortal(
            int roomIndex, int edge, EdgeState kind, ulong doorId, DoorState defaultDoorState, bool ownsDoor,
            ulong? linkedCellId)
        {
            RoomIndex = roomIndex;
            Edge = edge;
            Kind = kind;
            DoorId = doorId;
            DefaultDoorState = defaultDoorState;
            OwnsDoor = ownsDoor;
            HasLink = linkedCellId.HasValue;
            LinkedCellId = linkedCellId.GetValueOrDefault();
        }

        /// <summary>Oda indeksi ve kenardan portal numarası.</summary>
        public static int SlotOf(int roomIndex, int edge) => roomIndex * StructureUnits.MaxSides + edge;
    }
}
