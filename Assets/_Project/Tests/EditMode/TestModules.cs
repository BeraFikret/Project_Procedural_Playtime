using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>Modül testlerinin Core verisi (Unity'deki üç gri örneğin karşılığı, 1/16 m).</summary>
    internal static class TestModules
    {
        public const string Tag = "module-test";

        // 3.5 x 3 x 7.5 m iç: dış kutu 4 x 3.75 x 8 m.
        public static ModuleDefinition Corridor => new ModuleDefinition(
            "test_corridor_straight", new[] { new GridBox(-32, -8, -64, 32, 52, 64) },
            new[] { Door(0, -64, SocketFacing.South), Door(0, 64, SocketFacing.North) }, new[] { "Door_S", "Door_N" },
            new[] { Tag }, maxPerSite: 2,
            aiNodes: new[] { new ModuleAiNode("Patrol_S", "patrol", 0, 0, -40), new ModuleAiNode("Patrol_N", "patrol", 0, 0, 40) },
            aiLinks: new[] { new ModuleAiLink(0, 1) });

        public static ModuleDefinition CornerRoom => new ModuleDefinition(
            "test_corner_room", new[] { Room },
            new[] { Door(0, -48, SocketFacing.South), new Socket(0, SocketTypeCatalog.Vent, 48, 16, 16, SocketFacing.East, 100, 100) },
            new[] { "Door_S", "Vent_E" }, new[] { Tag },
            furnitureSlots: new[] { new ModuleFurnitureSlot("Desk_Office", new GridBox(-40, 0, 22, -16, 12, 34)) });

        public static ModuleDefinition HatchRoom => new ModuleDefinition(
            "test_hatch_room", new[] { Room },
            new[] { Door(0, -48, SocketFacing.South), new Socket(0, SocketTypeCatalog.Hatch, 16, -8, 16, SocketFacing.Down, 100, 100) },
            new[] { "Door_S", "Hatch_Floor" }, new[] { Tag });

        /// <summary>İki kutulu (L değil, yan yana) modül: kutular arasında iç kapı, dışa tek kapı.</summary>
        public static ModuleDefinition TwoRooms => new ModuleDefinition(
            "test_two_rooms", new[] { Room, new GridBox(48, -8, -48, 144, 52, 48) },
            new[] { Door(0, -48, SocketFacing.South), new Socket(0, SocketTypeCatalog.Door, 48, 0, 0, SocketFacing.East, 180, 240),
                new Socket(0, SocketTypeCatalog.Door, 48, 0, 0, SocketFacing.West, 180, 240) },
            new[] { "Door_S", "Inner_A", "Inner_B" }, new[] { Tag });

        // 5.5 x 3 x 5.5 m iç.
        public static GridBox Room => new GridBox(-48, -8, -48, 48, 52, 48);

        public static ModuleCatalog Examples => new ModuleCatalog(new[] { Corridor, CornerRoom, HatchRoom });

        public static Socket Door(int x, int z, SocketFacing facing) => new Socket(0, SocketTypeCatalog.Door, x, 0, z, facing, 180, 240);
    }
}
