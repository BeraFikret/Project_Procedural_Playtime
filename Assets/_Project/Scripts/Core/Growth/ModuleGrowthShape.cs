using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Kutulardan oluşan biçim: hazır modül (prefab + bake) ya da kodda kurulan prosedürel parça. Kutu = oda;
    /// açıklıklar ModuleDefinition'ın kuralıyla (ek açıklık, soket sırasıyla). İki kutunun eş soketi iç kapıdır.
    /// </summary>
    public sealed class ModuleGrowthShape : GrowthShape
    {
        private readonly ModuleDefinition module;
        private readonly SocketTypeCatalog types;
        private readonly CellKind kind;
        private readonly Socket[] sockets;
        private readonly int[] external;
        private readonly int[] openingIndex;

        private readonly CorridorProfile profile;

        public ModuleDefinition Module => module;

        /// <summary>Koridorun kesiti; None ise kutulara katı eklenmez.</summary>
        public CorridorProfile Profile => profile;

        public ModuleGrowthShape(ModuleDefinition module, CellKind kind, SocketTypeCatalog types = null, CorridorProfile profile = CorridorProfile.None)
        {
            this.module = module ?? throw new ArgumentNullException(nameof(module));
            this.types = types ?? SocketTypeCatalog.Default;
            this.kind = kind;
            this.profile = profile;
            List<string> errors = module.Validate(this.types);
            if (errors.Count > 0) throw new ArgumentException(string.Join("\n", errors), nameof(module));

            IReadOnlyList<int> list = module.ExternalSockets;
            external = new int[list.Count];
            sockets = new Socket[list.Count];
            for (int i = 0; i < external.Length; i++)
            {
                external[i] = list[i];
                sockets[i] = module.Sockets[list[i]];
            }

            openingIndex = new int[module.Sockets.Count];
            module.BuildRooms(module.Boxes, module.Sockets, null, null, this.types, null, openingIndex);
        }

        public override CellKind Kind => kind;

        public override IReadOnlyList<GridBox> Boxes => module.Boxes;

        public override IReadOnlyList<Socket> Sockets => sockets;

        public override int CellCount => module.Boxes.Count;

        public override int CellOf(int socket) => module.BoxOf(external[socket]);

        public override int SlotOf(int socket) => CellPortal.ExtraSlotOf(0, openingIndex[external[socket]]);

        public override StructureCell[] Build(
            ulong[] cellIds, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz, IReadOnlyList<PortalLink> links)
        {
            int y = dy + frame.OriginY;
            var boxes = new GridBox[module.Boxes.Count];
            for (int b = 0; b < boxes.Length; b++) boxes[b] = module.Boxes[b].Placed(quarterTurns, dx, y, dz);

            var placed = new Socket[module.Sockets.Count];
            for (int i = 0; i < placed.Length; i++) placed[i] = ModuleDefinition.Place(module.Sockets[i], 0, quarterTurns, dx, y, dz, i);

            PrismRoom[] rooms = module.BuildRooms(boxes, placed, cellIds, null, types, null);
            var all = new List<PortalLink>(links);
            for (int i = 0; i < placed.Length; i++)
            {
                int j = module.PartnerOf(i);
                if (j <= i) continue;

                all.Add(new PortalLink(cellIds[module.BoxOf(i)], CellPortal.ExtraSlotOf(0, openingIndex[i]),
                    cellIds[module.BoxOf(j)], CellPortal.ExtraSlotOf(0, openingIndex[j])));
            }

            PortalLink[] array = all.ToArray();
            var cells = new StructureCell[rooms.Length];
            for (int b = 0; b < rooms.Length; b++)
            {
                PrismRoom room = rooms[b].MovedToExact(frame.WorldX(rooms[b].CenterX), frame.WorldZ(rooms[b].CenterZ));
                cells[b] = new StructureCell(cellIds[b], kind, room, CorridorSolids.Create(room, profile), array);
            }

            return cells;
        }
    }
}
