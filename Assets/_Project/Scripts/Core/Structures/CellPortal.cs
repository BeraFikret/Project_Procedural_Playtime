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
        public int Slot { get; }

        /// <summary>Door, Window ya da Open.</summary>
        public EdgeState Kind { get; }

        /// <summary>Yalnızca Door için anlamlıdır.</summary>
        public ulong DoorId { get; }

        public DoorState DefaultDoorState { get; }

        /// <summary>Kapı kanadı bu hücrenin duvarında mı durur? Bağlı iki taraftan yalnızca biri sahiptir.</summary>
        public bool OwnsDoor { get; }

        public bool HasLink { get; }
        public ulong LinkedCellId { get; }

        /// <summary>Açıklığın bağlantı tanımı: tür, dünya konumu, yön, ölçü, kilit (M7).</summary>
        public Socket Socket { get; }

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
            Slot = SlotOf(roomIndex, edge);
            Socket = new Socket(doorId, SocketTypeCatalog.TypeOf(kind), 0, 0, 0, SocketFacing.Angled, 0, 0);
        }

        /// <param name="slot">Hücre içindeki numara (asıl açıklıkta SlotOf, ek açıklıkta ExtraSlotOf).</param>
        public CellPortal(
            int roomIndex, int edge, EdgeState kind, ulong doorId, DoorState defaultDoorState, bool ownsDoor,
            ulong? linkedCellId, int slot, in Socket socket)
        {
            RoomIndex = roomIndex;
            Edge = edge;
            Kind = kind;
            DoorId = doorId;
            DefaultDoorState = defaultDoorState;
            OwnsDoor = ownsDoor;
            HasLink = linkedCellId.HasValue;
            LinkedCellId = linkedCellId.GetValueOrDefault();
            Slot = slot;
            Socket = socket;
        }

        /// <summary>Ek açıklıkların numaraları bundan başlar (asıl açıklıklarla çakışmaz).</summary>
        public const int ExtraSlotBase = 1 << 20;

        /// <summary>Bir odadaki en çok ek açıklık.</summary>
        public const int MaxExtraOpenings = 1024;

        /// <summary>Odanın index. ek açıklığının portal numarası.</summary>
        public static int ExtraSlotOf(int roomIndex, int index) => ExtraSlotBase + roomIndex * MaxExtraOpenings + index;

        /// <summary>Ek açıklık mı (kenar ortasındaki asıl açıklık değil)?</summary>
        public bool IsExtraOpening() => Socket.OpeningIndex >= 0;

        /// <summary>Kilitli kapı/vent/kapak mı (açılmaz, arkası boşluk göstermez)?</summary>
        public bool IsLockedDoor() => Kind == EdgeState.Door && Socket.Lock == SocketLock.Locked;

        /// <summary>Oda indeksi ve kenardan portal numarası.</summary>
        public static int SlotOf(int roomIndex, int edge) => roomIndex * StructureUnits.MaxSides + edge;
    }
}
