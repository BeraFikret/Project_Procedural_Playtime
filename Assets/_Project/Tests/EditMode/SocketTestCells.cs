using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Soket testlerinin iki hücresi (0.25 m duvar, ızgarada). A: 8 × 6 m; doğu duvarında iki ek kapı (ilki B'ye
    /// bağlı, ikincisi boşa açılır), kuzey duvarında vent, zeminde kapak. B: 4 × 6 m, batı duvarındaki ek kapıyla
    /// A'ya bağlı.
    /// </summary>
    internal static class SocketTestCells
    {
        public const ulong IdA = 0xA000000000000001UL;
        public const ulong IdB = 0xA000000000000002UL;
        public const int FloorY = 3200;
        public const int Wall = 25;

        public static PrismRoom RoomA =>
            PrismRoom.CreateRectangle(IdA, 0, 0, 64, 48, 0, FloorY, 48, wallCentimeters: Wall)
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 1, -16, 0, 180, 240))
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 1, 24, 0, 180, 240))
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Vent, 2, 0, 8, 100, 100))
                .WithOpening(RoomOpening.InFloor(SocketTypeCatalog.Hatch, -32, 0, 100, 100));

        public static PrismRoom RoomB =>
            PrismRoom.CreateRectangle(IdB, 104, 0, 32, 48, 0, FloorY, 48, wallCentimeters: Wall)
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 3, 16, 0, 180, 240));

        public static PortalLink Link => new PortalLink(IdA, CellPortal.ExtraSlotOf(0, 0), IdB, CellPortal.ExtraSlotOf(0, 0));

        public static StructureCell CellA => new StructureCell(IdA, CellKind.Room, new[] { RoomA }, links: new[] { Link });

        public static StructureCell CellB => new StructureCell(IdB, CellKind.Room, new[] { RoomB }, links: new[] { Link });
    }
}
