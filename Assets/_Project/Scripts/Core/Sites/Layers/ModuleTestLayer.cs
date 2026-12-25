using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites.Layers
{
    /// <summary>
    /// Modül deneme katmanı (M7 aşama 3; WorldDefinition'a eklenince açılır): kök sitede spawn'ın güney odasının
    /// güney duvarına ek bir kapı, oradan ızgaraya oturan kısa bir bağlantı koridoru ve koridorun ucuna
    /// SocketResolver ile kütüphanedeki modüller. Modül hücreleri sıradan hücrelerdir: aynı akış, görünürlük, havuz
    /// ve bütçe. Kütüphane boşsa hiçbir şey yapmaz.
    /// </summary>
    public sealed class ModuleTestLayer : SiteLayer
    {
        public const string LayerId = "module-test";

        /// <summary>Bağlantı koridorunun hücre kimliği.</summary>
        public const ulong ConnectorId = 0x4D4F44554C450001UL;

        public const int MaxDepth = 4;
        public const int MaxPieces = 8;

        // Koridor 3 m geniş, en az 2 m uzun (iç), 3 m yüksek; duvar modüllerle aynı.
        private const int ConnectorHalfAcross = 24;
        private const double MinConnectorHalfMeters = 1.0;
        private const double WallMeters = ModuleDefinition.WallCentimeters / 100.0;
        private const int Height = 48;

        private readonly ModuleCatalog catalog;
        private readonly string tag;

        /// <param name="tag">Boş değilse yalnızca bu etiketli modüller.</param>
        public ModuleTestLayer(ModuleCatalog catalog, string tag = null)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            this.tag = tag;
        }

        public override string Id => LayerId;

        public override int Order => 50;

        public ModuleCatalog Catalog => catalog;

        protected override void Build(SiteContext context)
        {
            if (!context.Coord.IsRoot) return;

            var templates = new List<SocketTemplate>();
            var used = new List<ModuleDefinition>();
            catalog.GetTemplates(0, tag, templates, used);
            if (templates.Count == 0) return;

            int southIndex = context.Cells.FindIndex(cell => cell.Id == TestComplex.SouthRoomId);
            if (southIndex < 0) return;

            // Güney odası: güneye bakan duvarına ortada ek kapı.
            PrismRoom south = context.Cells[southIndex].Rooms[0];
            int southWall = EdgeFacing(south, 0.0, -1.0);
            south = south.WithOpening(RoomOpening.InWall(SocketTypeCatalog.Door, southWall, 0, 0, 180, 240), catalog.SocketTypes);
            var southPrint = new RoomFootprint();
            southPrint.Compute(south);
            Vec3 door = southPrint.OuterMiddle(southWall);

            // Bağlantı koridoru (yaw 90: uzunluğu dünya Z'si boyunca, ince ayarlı): kuzey yüzü odanın dış yüzüne
            // değer, güney yüzü 0.25 m ızgarasına oturur.
            double x = Math.Round(door.X * StructureUnits.PerMeter) / StructureUnits.PerMeter;
            double farZ = Math.Floor((door.Z - 2.0 * (MinConnectorHalfMeters + WallMeters)) * 4.0) / 4.0;
            double half = Math.Round(((door.Z - farZ) * 0.5 - WallMeters) * PrismRoom.FinePerMeter) / PrismRoom.FinePerMeter;
            PrismRoom connector = PrismRoom.CreateRectangle(
                    ConnectorId, 0, 0, 16, ConnectorHalfAcross, 90, 0, Height, wallCentimeters: ModuleDefinition.WallCentimeters)
                .WithExactHalfWidth(half)
                .MovedToExact(x, farZ + half + WallMeters);
            int north = EdgeFacing(connector, 0.0, 1.0);
            int far = EdgeFacing(connector, 0.0, -1.0);
            connector = connector.WithEdge(north, EdgeState.Door).WithEdge(far, EdgeState.Door);

            var probe = new StructureCell(ConnectorId, CellKind.Corridor, connector);
            Socket farSocket = probe.Portals[probe.IndexOfSlot(CellPortal.SlotOf(0, far))].Socket.WithLock(SocketLock.None, null);
            if (!farSocket.IsOnGrid) throw new InvalidOperationException($"Modül bağlantı koridorunun ucu ızgarada değil: {farSocket}");

            var fixedBox = new GridBox(
                (int)Math.Floor(probe.Bounds.Min.X * 16.0), -ModuleDefinition.FloorUnits, farSocket.Z,
                (int)Math.Ceiling(probe.Bounds.Max.X * 16.0), Height + ModuleDefinition.CeilingUnits,
                (int)Math.Ceiling(probe.Bounds.Max.Z * 16.0));
            var pieces = new[] { new SocketPiece(ConnectorId, new[] { fixedBox }, new[] { farSocket }) };
            var space = new ModuleSpace(context, IsSpawnBox, new List<Aabb> { probe.Bounds });
            SocketResolution resolution = new SocketResolver(MaxDepth, MaxPieces, catalog.SocketTypes)
                .Resolve(context.LayerHash(this), pieces, templates, space);

            // Parçaların odaları ve soket uçları (hücre, portal numarası).
            int count = resolution.Pieces.Count;
            var ends = new (ulong cell, int slot)[count][];
            ends[0] = new[] { (ConnectorId, CellPortal.SlotOf(0, far)) };
            var rooms = new PrismRoom[count][];
            var ids = new ulong[count][];
            var links = new List<PortalLink>();
            for (int p = resolution.FixedCount; p < count; p++)
            {
                SocketPiece piece = resolution.Pieces[p];
                ModuleDefinition module = used[piece.Template];
                ids[p] = CellIds(piece.Id, module.Boxes.Count);
                var placed = new Socket[module.Sockets.Count];
                var finals = new Socket[placed.Length];
                for (int i = 0; i < placed.Length; i++)
                {
                    placed[i] = ModuleDefinition.Place(
                        module.Sockets[i], 0, piece.QuarterTurns, piece.OffsetX, piece.OffsetY, piece.OffsetZ, i);
                    finals[i] = placed[i];
                }

                IReadOnlyList<int> external = module.ExternalSockets;
                for (int t = 0; t < external.Count; t++) finals[external[t]] = resolution.GetSocket(p, t);

                var openingIndex = new int[placed.Length];
                rooms[p] = module.BuildRooms(piece.Boxes, placed, ids[p], finals, catalog.SocketTypes, null, openingIndex);
                var pieceEnds = new (ulong, int)[external.Count];
                for (int t = 0; t < external.Count; t++)
                {
                    int i = external[t];
                    pieceEnds[t] = (ids[p][module.BoxOf(i)], CellPortal.ExtraSlotOf(0, Math.Max(0, openingIndex[i])));
                }

                ends[p] = pieceEnds;
                for (int i = 0; i < placed.Length; i++)
                {
                    int j = module.PartnerOf(i);
                    if (j <= i) continue;

                    links.Add(new PortalLink(
                        ids[p][module.BoxOf(i)], CellPortal.ExtraSlotOf(0, openingIndex[i]),
                        ids[p][module.BoxOf(j)], CellPortal.ExtraSlotOf(0, openingIndex[j])));
                }

                context.Modules.Add(new ModulePlacement(module, piece.QuarterTurns, piece.OffsetX, piece.OffsetY, piece.OffsetZ, ids[p]));
                foreach (GridBox box in piece.Boxes) context.Reserved.Add(space.ToReserved(box));
            }

            bool farLinked = false;
            foreach (SocketLink link in resolution.Links)
            {
                (ulong cell, int slot) a = ends[link.PieceA][link.SocketA], b = ends[link.PieceB][link.SocketB];
                links.Add(new PortalLink(a.cell, a.slot, b.cell, b.slot));
                if (link.PieceA == 0 || link.PieceB == 0) farLinked = true;
            }

            // Koridor ucu bağlanmadıysa duvar olur (boşa açılan asıl kapı olmasın).
            if (!farLinked) connector = connector.WithEdge(far, EdgeState.Solid);
            links.Add(new PortalLink(TestComplex.SouthRoomId, CellPortal.ExtraSlotOf(0, 0), ConnectorId, CellPortal.SlotOf(0, north)));

            var southLinks = new List<PortalLink>(TestComplex.Links) { links[links.Count - 1] };
            context.Cells[southIndex] = new StructureCell(TestComplex.SouthRoomId, CellKind.Room, south, null, southLinks.ToArray());
            context.Cells.Add(new StructureCell(ConnectorId, CellKind.Corridor, connector, null, links.ToArray()));
            for (int p = resolution.FixedCount; p < count; p++)
            {
                for (int b = 0; b < rooms[p].Length; b++)
                {
                    context.Cells.Add(new StructureCell(ids[p][b], CellKind.Room, new[] { rooms[p][b] }, links: links.ToArray()));
                }
            }

            context.Reserved.Add(space.ToReserved(fixedBox));
        }

        // Kutu 0 parçanın kimliği; diğerleri ondan türer.
        private static ulong[] CellIds(ulong pieceId, int boxes)
        {
            var ids = new ulong[boxes];
            for (int b = 0; b < boxes; b++) ids[b] = b == 0 ? pieceId : WorldHash.Mix64(pieceId + (ulong)b);
            return ids;
        }

        private static int EdgeFacing(in PrismRoom room, double x, double z)
        {
            var print = new RoomFootprint();
            print.Compute(room);
            for (int e = 0; e < room.SideCount; e++)
            {
                Vec3 n = print.Normals[e];
                if (n.X * x + n.Z * z > 0.999) return e;
            }

            throw new InvalidOperationException($"{room}: istenen yöne bakan kenar yok.");
        }

        // Spawn kompleksinin ayrılmış kutusu: modüller onun içinde başlar; hücreleri ayrıca denetlenir.
        private static bool IsSpawnBox(ReservedShape shape) =>
            !shape.IsCircle && shape.CenterX == SpawnLayer.SpawnBoxCenterX && shape.CenterZ == 0 &&
            shape.Bottom == SpawnLayer.SpawnBoxBottom && shape.Top == SpawnLayer.SpawnBoxTop;
    }
}
