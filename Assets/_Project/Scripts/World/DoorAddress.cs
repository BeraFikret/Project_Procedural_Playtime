using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir kapının kimliği ve yeri: sahibi olan hücre ve hücredeki yuvası. Kapı sahnede görünmese de açılabilsin
    /// diye görünüme (DoorView) değil hücreye bağlıdır. Büyümüş parçanın hücresi kayıttan güncel haliyle okunur.
    /// </summary>
    public readonly struct DoorAddress
    {
        public DoorAddress(StructureCell owner, int slot)
        {
            Owner = owner;
            Slot = slot;
            DoorId = owner.Portals[owner.IndexOfSlot(slot)].DoorId;
        }

        /// <summary>Kapının kimliği (kayıttaki soket kimliği de budur).</summary>
        public ulong DoorId { get; }

        /// <summary>Adres alındığı andaki sahip hücre.</summary>
        public StructureCell Owner { get; }

        public int Slot { get; }

        public bool IsValid => Owner != null;

        public static DoorAddress Of(DoorView door) => new DoorAddress(door.Owner, door.Portal.Slot);

        public override string ToString() => $"kapı {DoorId:X} (hücre {Owner?.Id:X}, yuva {Slot})";
    }
}
