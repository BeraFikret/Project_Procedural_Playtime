using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Test katmanı (Core'a dokunmaz): kök sitenin 200 m yukarısında iki oda. A (8 × 6 m): doğu duvarında iki ek
    /// kapı (ilki B'ye bağlı, ikincisi boşa açılır, kilitli), kuzey duvarında kilitli vent, zeminde kilitli kapak.
    /// B (4 × 6 m): batı duvarındaki ek kapıyla A'ya bağlı.
    /// </summary>
    internal sealed class SocketTestLayer : SiteLayer
    {
        public const ulong IdA = 0xA000000000000001UL;
        public const ulong IdB = 0xA000000000000002UL;
        public const int FloorY = 3200;

        public override string Id => "test-sockets";

        public override int Order => 60;

        protected override void Build(SiteContext context)
        {
            if (!context.Coord.Equals(SiteCoord.Root)) return;

            PrismRoom a = PrismRoom.CreateRectangle(IdA, 0, 0, 64, 48, 0, FloorY, 48, wallCentimeters: 25)
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 1, -16, 0, 180, 240))
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 1, 24, 0, 180, 240))
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Vent, 2, 0, 8, 100, 100))
                .WithOpening(RoomOpening.InFloor(SocketTypeCatalog.Hatch, -32, 0, 100, 100));
            PrismRoom b = PrismRoom.CreateRectangle(IdB, 104, 0, 32, 48, 0, FloorY, 48, wallCentimeters: 25)
                .WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, 3, 16, 0, 180, 240));
            var link = new PortalLink(IdA, CellPortal.ExtraSlotOf(0, 0), IdB, CellPortal.ExtraSlotOf(0, 0));
            context.Cells.Add(new StructureCell(IdA, CellKind.Room, new[] { a }, links: new[] { link }));
            context.Cells.Add(new StructureCell(IdB, CellKind.Room, new[] { b }, links: new[] { link }));
        }
    }
}
