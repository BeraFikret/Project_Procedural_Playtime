using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Sites.Layers;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Nav
{
    /// <summary>
    /// Tesisin kaydını okuyup yol ağını büyütür (DESIGN.md bölüm 24). Kaydı yalnızca okur; hücre kurdurmaz, karar
    /// verdirmez. Her satır bir kez işlenir: yeni parçanın düğümleri eklenir, çözülen kapı iki tarafın kapı içi noktasını
    /// bağlar. Çözülmemiş ve kilitli kapının eşik düğümü yoktur, yani duvardır.
    /// </summary>
    public sealed class NavGraphBuilder
    {
        private const double Wall = 0.25, FrontInside = 0.7, Spacing = 6.0, MaxStep = 0.6, CollapseMargin = 0.3;
        private const int WallUnits = 4, MinDoorWidth = 90, MinDoorHeight = 200;

        private readonly WorldLedger ledger;
        private readonly Dictionary<ulong, Front> fronts = new Dictionary<ulong, Front>();
        private readonly Dictionary<int, NavDoor> doors = new Dictionary<int, NavDoor>();

        // Ağır kurulumu (taşıyıcı ayak) bekleyen parçalar ve onlara açılan kapılar.
        private readonly List<GrowthPiece> waitingPieces = new List<GrowthPiece>();
        private readonly List<LedgerEntry> waitingLinks = new List<LedgerEntry>();
        private readonly List<(double T, int Node)> chain = new List<(double, int)>();
        private readonly List<int> cellFronts = new List<int>();
        private int nextEntry;

        private readonly struct Front
        {
            public Front(int node, in Vec3 door)
            {
                Node = node;
                Door = door;
            }

            public int Node { get; }
            public Vec3 Door { get; }
        }

        public NavGraphBuilder(WorldLedger ledger)
        {
            this.ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            AddHall();
        }

        public NavGraph Graph { get; } = new NavGraph();

        /// <summary>Kaydın tamamı işlendi mi (bekleyen ayak yoksa)?</summary>
        public bool IsCurrent => nextEntry >= ledger.Entries.Count && waitingPieces.Count == 0 && waitingLinks.Count == 0;

        public int WaitingPieceCount => waitingPieces.Count;

        /// <summary>Eşik düğümünün kapısı.</summary>
        public bool TryGetDoor(int node, out NavDoor door) => doors.TryGetValue(node, out door);

        /// <summary>
        /// En çok maxEntries yeni satırı işler. Ayağın rampası hazır değilse o parça bekler (waitForHeavy: beklenmez,
        /// hemen kurulur; testler). Değişen bir şey olduysa true.
        /// </summary>
        public bool Sync(int maxEntries, bool waitForHeavy = false)
        {
            int version = Graph.Version;
            for (int i = waitingPieces.Count - 1; i >= 0; i--)
            {
                GrowthPiece piece = waitingPieces[i];
                if (!waitForHeavy && !IsReady(piece)) continue;
                waitingPieces.RemoveAt(i);
                AddPiece(piece);
            }

            for (int i = waitingLinks.Count - 1; i >= 0; i--) if (TryLink(waitingLinks[i])) waitingLinks.RemoveAt(i);
            for (int done = 0; done < maxEntries && nextEntry < ledger.Entries.Count; done++)
            {
                LedgerEntry entry = ledger.Entries[nextEntry++];
                if (entry.Outcome == GrowthOutcome.Locked) continue;
                if (entry.Outcome == GrowthOutcome.Grown && ledger.TryGetPiece(GrowthPiece.CellIdOf(entry.SocketId, 0), out GrowthPiece piece))
                {
                    if (waitForHeavy || IsReady(piece)) AddPiece(piece);
                    else waitingPieces.Add(piece);
                }

                if (!TryLink(entry)) waitingLinks.Add(entry);
            }

            return version != Graph.Version;
        }

        private static bool IsReady(GrowthPiece piece)
        {
            LedgerEntry e = piece.Entry;
            return !(piece.Shape is FacilitySupportShape) || piece.Shape.IsBuildReady(piece.CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ);
        }

        // Çözülmüş kapı: iki tarafın kapı içi noktaları eşikte buluşur. Taraflardan biri bekliyorsa false.
        private bool TryLink(LedgerEntry entry)
        {
            bool isGrown = entry.Outcome == GrowthOutcome.Grown;
            ulong other = isGrown ? EntryKey(entry.SocketId) : entry.OtherSocketId;
            bool hasA = fronts.TryGetValue(entry.SocketId, out Front a), hasB = fronts.TryGetValue(other, out Front b);
            if (!hasA || !hasB)
            {
                // Yürünmeyen açıklığın (vent, kapak) içi noktası hiç olmaz; beklenmez.
                foreach (GrowthPiece piece in waitingPieces)
                {
                    foreach (GrowthSocket s in piece.Sockets) if (s.Id == entry.SocketId || !isGrown && s.Id == entry.OtherSocketId) return false;
                }

                return true;
            }

            bool owns = isGrown || entry.SocketOwnsDoor;
            ulong cell = owns ? entry.SocketCell : entry.OtherCell;
            int node = Graph.AddNode(a.Door, NavNodeKind.Door, cell);
            doors.Add(node, new NavDoor(node, WorldLedger.DoorOf(entry), cell, owns ? entry.SocketSlot : entry.OtherSlot));
            Graph.Connect(a.Node, node);
            Graph.Connect(node, b.Node);
            return true;
        }

        // Büyüyen parçanın giriş soketi, ebeveynin kapısıyla aynı kimliği taşır: içi ayrı anahtarla saklanır.
        private static ulong EntryKey(ulong socketId) => Hashing.WorldHash.Mix64(socketId ^ 0x4E41564547495259UL);

        private void AddHall()
        {
            StructureCell hall = FacilityEntranceLayer.Hall;
            PrismRoom room = hall.Rooms[0];
            int start = Graph.NodeCount;
            int middle = Graph.AddNode(new Vec3(room.CenterXMeters, room.FloorYMeters, room.CenterZMeters), NavNodeKind.Point, hall.Id);
            foreach (CellPortal portal in hall.Portals)
            {
                if (portal.Kind != EdgeState.Door) continue;

                DoorPlacement.Get(hall, portal, out Vec3 origin, out Vec3 forward, out _, out _, out _);
                int front = Graph.AddNode(origin - forward * (DoorPlacement.Depth(hall, portal) + FrontInside - Wall), NavNodeKind.DoorFront, hall.Id);
                fronts[portal.DoorId] = new Front(front, origin);
                Graph.Connect(front, middle);
            }

            Graph.SetRange(hall.Id, start, Graph.NodeCount - start);
        }

        private void AddPiece(GrowthPiece piece)
        {
            if (piece.Shape is StairwellGrowthShape stairs) AddStairwell(piece, stairs);
            else if (piece.Shape is FacilitySupportShape support) AddSupport(piece, support);
            else AddBoxes(piece);
        }

        private static bool IsWalkable(in GrowthSocket s) =>
            s.IsWall && s.Type != SocketTypeCatalog.Window && s.Width >= MinDoorWidth && s.Height >= MinDoorHeight;

        private static Vec3 DirectionOf(SocketFacing facing)
        {
            switch (facing)
            {
                case SocketFacing.East: return new Vec3(1, 0, 0);
                case SocketFacing.West: return new Vec3(-1, 0, 0);
                case SocketFacing.North: return new Vec3(0, 0, 1);
                default: return new Vec3(0, 0, -1);
            }
        }

        private int AddFront(GrowthPiece piece, int socket, double inside)
        {
            GrowthSocket s = piece.Sockets[socket];
            var door = new Vec3(s.X, StructureUnits.ToMeters(s.Y), s.Z);
            int node = Graph.AddNode(door - DirectionOf(s.Facing) * inside, NavNodeKind.DoorFront, s.CellId);
            fronts[socket == piece.Entry.EntrySocket ? EntryKey(s.Id) : s.Id] = new Front(node, door);
            return node;
        }

        // Kutu hücreler (oda, koridor, kavşak, modül): kutu dışbükeydir, içindeki her düz çizgi duvarsızdır.
        private void AddBoxes(GrowthPiece piece)
        {
            bool isBlocked = FacilityCollapse.TryFind(ledger.Facility, piece, out ulong blockedCell, out double bx, out double bz);
            ModulePlacement module = PlacementOf(piece);
            List<(int Socket, int Node)> inner = module != null ? new List<(int, int)>() : null;
            int[] aiNodes = module != null ? new int[module.Module.AiNodes.Count] : null;
            for (int c = 0; c < piece.CellIds.Length; c++)
            {
                ulong cell = piece.CellIds[c];
                Aabb box = piece.Boxes[c];
                double floor = box.Min.Y + PrismRoom.FloorThicknessMeters;
                int start = Graph.NodeCount;
                cellFronts.Clear();
                for (int i = 0; i < piece.Sockets.Length; i++)
                {
                    GrowthSocket s = piece.Sockets[i];
                    if (s.CellId == cell && IsWalkable(s) && Math.Abs(StructureUnits.ToMeters(s.Y) - floor) <= MaxStep) cellFronts.Add(AddFront(piece, i, FrontInside));
                }

                int before = inner?.Count ?? 0;
                if (module != null) AddInnerFronts(module, c, floor, inner);
                if (!(module != null && piece.Shape is ModuleGrowthShape { Profile: not CorridorProfile.None } && AddTurn(module, c, cell, inner, before))) AddFloor(cell, box, floor, isBlocked && cell == blockedCell, bx, bz);
                if (module != null) AddModuleNodes(module, c, box, start, aiNodes);
                Graph.SetRange(cell, start, Graph.NodeCount - start);
            }

            if (module != null) LinkModule(module, inner, aiNodes);
        }

        // Birden çok kutulu prosedürel parçanın (ör. bağlantı) da iç açıklıkları modül gibidir.
        private static ModulePlacement PlacementOf(GrowthPiece piece)
        {
            if (piece.ModulePlacement != null || piece.CellIds.Length < 2 || !(piece.Shape is ModuleGrowthShape shape)) return piece.ModulePlacement;

            LedgerEntry e = piece.Entry;
            return new ModulePlacement(shape.Module, e.QuarterTurns, e.OffsetX, e.Frame.OriginY + e.OffsetY, e.OffsetZ, piece.CellIds, e.Frame.OriginX, e.Frame.OriginZ);
        }

        private void AddFloor(ulong cell, in Aabb box, double floor, bool isBlocked, double bx, double bz)
        {
            double sizeX = box.Max.X - box.Min.X, sizeZ = box.Max.Z - box.Min.Z;
            double cx = (box.Min.X + box.Max.X) * 0.5, cz = (box.Min.Z + box.Max.Z) * 0.5;
            bool alongX = sizeX >= sizeZ;
            double length = Math.Max(sizeX, sizeZ), width = Math.Min(sizeX, sizeZ);
            if (!isBlocked && (length < 2.0 * width || length < 9.0))
            {
                // Oda: ortası ve kapıların içi birbirine bağlı.
                int middle = Graph.AddNode(new Vec3(cx, floor, cz), NavNodeKind.Point, cell);
                for (int i = 0; i < cellFronts.Count; i++)
                {
                    Graph.Connect(cellFronts[i], middle);
                    for (int j = 0; j < i; j++) Graph.Connect(cellFronts[i], cellFronts[j]);
                }

                return;
            }

            // Koridor: eksen boyunca zincir. Kapıların izdüşümleri, her 6 m'de bir nokta ve yıkıntının iki yanı.
            double low = (alongX ? box.Min.X : box.Min.Z) + Wall + 0.45, high = (alongX ? box.Max.X : box.Max.Z) - Wall - 0.45;
            double blockFrom = double.NaN, blockTo = double.NaN;
            chain.Clear();
            if (isBlocked)
            {
                double at = alongX ? bx : bz, half = StructureUnits.ToMeters(FacilityCollapse.Half) + CollapseMargin;
                blockFrom = at - half;
                blockTo = at + half;
                AddChain(blockFrom);
                AddChain(blockTo);
            }

            int steps = Math.Max(1, (int)Math.Ceiling((high - low) / Spacing));
            for (int i = 0; i <= steps; i++)
            {
                double t = low + (high - low) * i / steps;
                if (!(isBlocked && t > blockFrom - 0.5 && t < blockTo + 0.5)) AddChain(t);
            }

            for (int i = 0; i < cellFronts.Count; i++)
            {
                Vec3 p = Graph.PositionOf(cellFronts[i]);
                Graph.Connect(cellFronts[i], AddChain(alongX ? p.X : p.Z));
            }

            chain.Sort((a, b) => a.T != b.T ? a.T.CompareTo(b.T) : a.Node.CompareTo(b.Node));
            for (int i = 1; i < chain.Count; i++)
            {
                if (isBlocked && chain[i - 1].T < blockFrom + 1e-6 && chain[i].T > blockTo - 1e-6) continue;
                Graph.Connect(chain[i - 1].Node, chain[i].Node);
            }

            int AddChain(double t)
            {
                foreach ((double other, int node) in chain) if (Math.Abs(other - t) < 0.05) return node;

                int added = Graph.AddNode(alongX ? new Vec3(t, floor, cz) : new Vec3(cx, floor, t), NavNodeKind.Point, cell);
                chain.Add((t, added));
                return added;
            }
        }

        // Modülün iç açıklıkları: her iki kutuda birer iç nokta; kutular bitince eşleri bağlanır.
        private void AddInnerFronts(ModulePlacement m, int box, double floor, List<(int Socket, int Node)> inner)
        {
            IReadOnlyList<Socket> sockets = m.Module.Sockets;
            for (int i = 0; i < sockets.Count; i++)
            {
                Socket s = sockets[i];
                if (m.Module.PartnerOf(i) < 0 || m.Module.BoxOf(i) != box) continue;
                if (s.Facing > SocketFacing.South || s.Type == SocketTypeCatalog.Window || s.Width < MinDoorWidth || s.Height < MinDoorHeight) continue;

                Vec3 at = InnerSocket(m, i);
                if (Math.Abs(at.Y - floor) > MaxStep) continue;

                int node = Graph.AddNode(at - DirectionOf(Socket.Rotate(s.Facing, m.QuarterTurns)) * FrontInside, NavNodeKind.DoorFront, m.CellIds[box]);
                cellFronts.Add(node);
                inner.Add((i, node));
            }
        }

        // Koridorun dönüş kutusu (iki dik tam kesit geçit): yol yayın orta çizgisinden geçer. Değilse false.
        private bool AddTurn(ModulePlacement m, int box, ulong cell, List<(int Socket, int Node)> inner, int from)
        {
            const int Steps = 6;
            if (inner.Count - from != 2 || cellFronts.Count != 2) return false;

            (int sa, int na) = inner[from];
            (int sb, int nb) = inner[from + 1];
            Socket a = m.Module.Sockets[sa], b = m.Module.Sockets[sb];
            if (a.Type != SocketTypeCatalog.Open || b.Type != SocketTypeCatalog.Open) return false;

            Vec3 da = DirectionOf(Socket.Rotate(a.Facing, m.QuarterTurns)), db = DirectionOf(Socket.Rotate(b.Facing, m.QuarterTurns));
            if (Math.Abs(Vec3.Dot(da, db)) > 0.5) return false;

            // Yayın merkezi iki açık yüzün iç köşesidir.
            Vec3 pa = InnerSocket(m, sa) - da * Wall, pb = InnerSocket(m, sb) - db * Wall;
            Vec3 center = pa + db * Vec3.Dot(pb - pa, db);
            double radius = Vec3.Dot(pb - pa, db);
            int last = na;
            for (int i = 1; i < Steps; i++)
            {
                int node = Graph.AddNode(CorridorTurn.OnArc(center, da, db, radius, i / (double)Steps), NavNodeKind.Point, cell);
                Graph.Connect(last, node);
                last = node;
            }

            Graph.Connect(last, nb);
            return true;
        }

        private static Vec3 InnerSocket(ModulePlacement m, int socket)
        {
            Socket s = m.Module.Sockets[socket];
            m.ToWorld(s.X, s.Y, s.Z, out int x, out int y, out int z);
            return new Vec3(m.OriginXMeters + StructureUnits.ToMeters(x), StructureUnits.ToMeters(y), m.OriginZMeters + StructureUnits.ToMeters(z));
        }

        // Yapay zekâ düğümü içinde durduğu kutunun en yakın düğümüne bağlanır.
        private void AddModuleNodes(ModulePlacement m, int box, in Aabb bounds, int start, int[] aiNodes)
        {
            for (int i = 0; i < aiNodes.Length; i++)
            {
                if (aiNodes[i] > 0) continue;

                Vec3 p = m.AiNodeMeters(i);
                if (p.X < bounds.Min.X + Wall || p.X > bounds.Max.X - Wall || p.Z < bounds.Min.Z + Wall || p.Z > bounds.Max.Z - Wall || p.Y < bounds.Min.Y || p.Y > bounds.Max.Y) continue;

                Graph.SetRange(m.CellIds[box], start, Graph.NodeCount - start);
                int near = Graph.Nearest(m.CellIds[box], p);
                int node = Graph.AddNode(p, NavNodeKind.Module, m.CellIds[box]);
                aiNodes[i] = node;
                if (near >= 0) Graph.Connect(node, near);
            }
        }

        private void LinkModule(ModulePlacement m, List<(int Socket, int Node)> inner, int[] aiNodes)
        {
            foreach ((int socket, int node) in inner)
            {
                int partner = m.Module.PartnerOf(socket);
                if (partner < socket) continue;
                foreach ((int other, int otherNode) in inner)
                {
                    if (other != partner) continue;

                    int middle = Graph.AddNode(InnerSocket(m, socket), NavNodeKind.Opening, m.CellIds[m.Module.BoxOf(socket)]);
                    Graph.Connect(node, middle);
                    Graph.Connect(middle, otherNode);
                }
            }

            // Modülün kendi bağlantıları aynı kutudaysa eklenir (kutular arası geçiş yalnızca açıklıktan).
            foreach (ModuleAiLink link in m.Module.AiLinks)
            {
                int a = aiNodes[link.From], b = aiNodes[link.To];
                if (a > 0 && b > 0 && Graph.CellOf(a) == Graph.CellOf(b)) Graph.Connect(a, b);
            }
        }

        // Merdiven: yol sahanlıklarda düz, kollarda basamak ekseninden (şeridin ortasından) geçer.
        private void AddStairwell(GrowthPiece piece, StairwellGrowthShape stairs)
        {
            ulong cell = piece.CellIds[0];
            int start = Graph.NodeCount, rise = Stairwell.RiseFor(stairs.Length), landings = stairs.Flights + 1;
            int lane = Stairwell.LaneWidth, near = Stairwell.LandingDepth;
            int arrived = -1;
            for (int j = 0; j < landings; j++)
            {
                bool west = j % 2 == 0;
                int edge = west ? near : stairs.Length - near, y = -j * rise;

                // Sahanlık: gelen kolun sonu, inen kolun başı ve kapının içi.
                int leaving = -1;
                if (j < stairs.Flights)
                {
                    leaving = AddStairPoint(piece, stairs, cell, edge, j % 2 == 0 ? lane / 2 : lane + lane / 2, y);
                    if (arrived >= 0) Graph.Connect(arrived, leaving);
                }

                for (int i = 0; i < piece.Sockets.Length; i++)
                {
                    if (piece.Sockets[i].Y != piece.Entry.Frame.WorldY(piece.Entry.OffsetY + y)) continue;

                    int front = AddFront(piece, i, FrontInside);
                    if (arrived >= 0) Graph.Connect(front, arrived);
                    if (leaving >= 0) Graph.Connect(front, leaving);
                }

                if (leaving < 0) break;
                arrived = AddStairPoint(piece, stairs, cell, stairs.Length - edge, j % 2 == 0 ? lane / 2 : lane + lane / 2, y - rise);
                Graph.Connect(leaving, arrived);
            }

            Graph.SetRange(cell, start, Graph.NodeCount - start);
        }

        // (a, b): merdivenin yerel çerçevesi (Stairwell), 1/16 m.
        private int AddStairPoint(GrowthPiece piece, StairwellGrowthShape stairs, ulong cell, int a, int b, int y)
        {
            LedgerEntry e = piece.Entry;
            SocketPiece.Rotate(WallUnits + a, b - stairs.Width / 2, e.QuarterTurns, out int x, out int z);
            return Graph.AddNode(new Vec3(e.Frame.WorldX(x + e.OffsetX), StructureUnits.ToMeters(e.Frame.WorldY(y + e.OffsetY)), e.Frame.WorldZ(z + e.OffsetZ)), NavNodeKind.Point, cell);
        }

        // Taşıyıcı ayak: rampanın orta çizgisi; kapılar kendi sahanlıklarına bağlanır.
        private void AddSupport(GrowthPiece piece, FacilitySupportShape support)
        {
            LedgerEntry e = piece.Entry;
            ulong cell = piece.CellIds[0];
            Shaft shaft = support.ShaftOf(cell, e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ);
            double half = StructureUnits.ToMeters(shaft.Spec.RampWidth) * 0.5;
            int start = Graph.NodeCount, last = -1;
            var ends = new (int A, int B)[shaft.Segments.Count];
            for (int i = 0; i < ends.Length; i++)
            {
                RampSegment segment = shaft.Segments[i];
                shaft.GetSegmentLine(i, half, out Vec3 a, out Vec3 b);
                int from = Graph.AddNode(new Vec3(a.X, segment.StartY, a.Z), NavNodeKind.Point, cell);
                int to = Graph.AddNode(new Vec3(b.X, segment.EndY, b.Z), NavNodeKind.Point, cell);
                if (last >= 0) Graph.Connect(last, from);
                Graph.Connect(from, to);
                ends[i] = (from, to);
                last = to;
            }

            for (int s = 0; s < piece.Sockets.Length; s++)
            {
                if (!IsWalkable(piece.Sockets[s])) continue;

                int front = AddFront(piece, s, StructureUnits.CentimetersToMeters(FacilitySupportLayout.WallCentimeters) + half);
                Vec3 p = Graph.PositionOf(front);
                int best = -1;
                double least = double.MaxValue;
                for (int i = 0; i < ends.Length; i++)
                {
                    if (!shaft.Segments[i].IsLanding || Math.Abs(shaft.Segments[i].StartY - p.Y) > 0.05) continue;

                    Vec3 d = (Graph.PositionOf(ends[i].A) + Graph.PositionOf(ends[i].B)) * 0.5 - p;
                    double squared = Vec3.Dot(d, d);
                    if (squared >= least) continue;
                    least = squared;
                    best = i;
                }

                if (best < 0) continue;
                Graph.Connect(front, ends[best].A);
                Graph.Connect(front, ends[best].B);
            }

            Graph.SetRange(cell, start, Graph.NodeCount - start);
        }
    }
}
