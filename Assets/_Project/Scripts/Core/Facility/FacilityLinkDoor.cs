using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Açılmamış bir sektör bağlantı kapısı (kök çerçeve, 1/16 m; dış yüz ortası, eşik): geri bağlanma ve çevre okur.</summary>
    public readonly struct FacilityLinkDoor
    {
        public FacilityLinkDoor(ulong id, int x, int y, int z, SocketFacing facing, ulong sector)
        {
            Id = id;
            X = x;
            Y = y;
            Z = z;
            Facing = facing;
            Sector = sector;
        }

        public ulong Id { get; }
        public int X { get; }
        public int Y { get; }
        public int Z { get; }
        public SocketFacing Facing { get; }
        public ulong Sector { get; }
    }
}
