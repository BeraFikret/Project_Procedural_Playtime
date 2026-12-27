namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Açılmamış (ya da açılmış) bir tesis kapısının rolü, argümanı, sektörü ve katı. Değişmez.</summary>
    public readonly struct FacilityDoor
    {
        public FacilityDoor(DoorRole role, int arg, ulong sector, int floor)
        {
            Role = role;
            Arg = arg;
            Sector = sector;
            Floor = floor;
        }

        public DoorRole Role { get; }
        public int Arg { get; }
        public ulong Sector { get; }
        public int Floor { get; }

        public override string ToString() => $"{Role} ({Arg}) kat {Floor}";
    }
}
