using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Kayıttan kurulan tesis durumu: sektörler (ihtiyaç listesi ve düşülenler), kapı rolleri, açılmamış kapıların
    /// arkasındaki boş parseller, parçaların türü ve çevreyi okumak için uzamsal ızgara (sektör kutuları, bağlantı
    /// parçaları, açılmamış bağlantı kapıları; 32 m'lik hücreler, bütün dünya taranmaz). Yalnızca WorldLedger.Apply
    /// çağırır; satırlar sırayla uygulanınca aynı durum kurulur (Write/Read sonrası aynı dünya). Parsel bir
    /// rezervasyondur: arkasında oda yoktur ve hangi oda olacağı seçilmemiştir; kapı açılınca ya da kilitlenince kalkar.
    /// Thread-safe değildir.
    /// </summary>
    public sealed class FacilityState
    {
        // Parsel ızgarasının hücresi: 16 m; çevre ızgarasının hücresi: 32 m.
        private const int GridUnits = 256;
        private const int SpaceUnits = 512;

        private sealed class Occupant
        {
            public GridBox Box;
            public FacilitySector Sector;
            public int Stamp;
        }

        private sealed class LinkEntry
        {
            public FacilityLinkDoor Door;
            public bool Closed;
            public int Stamp;
        }

        private sealed class SpaceCell
        {
            public readonly List<Occupant> Occupants = new List<Occupant>(2);
            public readonly List<LinkEntry> Links = new List<LinkEntry>(2);
        }

        private readonly FacilityCatalog catalog;
        private readonly List<FacilitySector> sectors = new List<FacilitySector>();
        private readonly Dictionary<ulong, FacilitySector> byId = new Dictionary<ulong, FacilitySector>();
        private readonly Dictionary<ulong, FacilityDoor> doors = new Dictionary<ulong, FacilityDoor>();
        private readonly Dictionary<ulong, GridBox[]> parcels = new Dictionary<ulong, GridBox[]>();
        private readonly Dictionary<long, List<ulong>> parcelGrid = new Dictionary<long, List<ulong>>();
        private readonly Dictionary<int, FacilityPieceInfo> pieces = new Dictionary<int, FacilityPieceInfo>();
        private readonly Dictionary<(ulong, int), List<ulong>> ends = new Dictionary<(ulong, int), List<ulong>>();
        private readonly Dictionary<(ulong, int), List<ulong>> roomDoors = new Dictionary<(ulong, int), List<ulong>>();
        private readonly Dictionary<long, SpaceCell> space = new Dictionary<long, SpaceCell>();
        private readonly Dictionary<ulong, LinkEntry> links = new Dictionary<ulong, LinkEntry>();
        private readonly List<(int Socket, GridBox Box)> scratch = new List<(int, GridBox)>();
        private readonly List<int> done = new List<int>();
        private readonly List<FacilitySupport> supports = new List<FacilitySupport>();
        private readonly Dictionary<ulong, FacilitySupport> supportByEntry = new Dictionary<ulong, FacilitySupport>();
        private readonly Dictionary<ulong, FacilitySupport> supportOfDoor = new Dictionary<ulong, FacilitySupport>();
        private readonly List<ulong> supportIds = new List<ulong>();
        private readonly List<int> supportYs = new List<int>();
        private int stamp;
        private int openLinks;

        public FacilityState(FacilityCatalog catalog)
        {
            this.catalog = catalog ?? FacilityCatalog.Default;
        }

        public FacilityCatalog Catalog => catalog;

        public IReadOnlyList<FacilitySector> Sectors => sectors;

        /// <summary>Taşıyıcı ayaklar (planlı ve kurulmuş), kayıttaki sırayla (DESIGN.md bölüm 19).</summary>
        public IReadOnlyList<FacilitySupport> Supports => supports;

        /// <summary>Kapı bir ayağın kapısı mı (kurulmuş ayakta)?</summary>
        public bool TryGetSupportOfDoor(ulong socketId, out FacilitySupport support) => supportOfDoor.TryGetValue(socketId, out support);

        /// <summary>Kapının arkası planlı (ya da kurulmuş) bir ayak mı (yaklaşma galerisinin uzak kapısı)?</summary>
        public bool TryGetSupportBehind(ulong socketId, out FacilitySupport support) => supportByEntry.TryGetValue(socketId, out support);

        /// <summary>Hâlâ ayrılmış parsel sayısı (ölçüm).</summary>
        public int ParcelCount => parcels.Count;

        /// <summary>
        /// Pencerede (sektörün kutu merkezi yatayda ±halfH, giriş katı dikeyde ±halfV) sektörlerin oda sayısı: açılmış ve
        /// sektör listesinde ayrılmış (planın odaları). Ayağın yükü (DESIGN.md bölüm 19).
        /// </summary>
        public int RoomsNear(int x, int y, int z, int halfH, int halfV)
        {
            int n = 0;
            foreach (FacilitySector s in sectors)
            {
                GridBox b = s.Plan.Box;
                int cx = (b.MinX + b.MaxX) / 2, cz = (b.MinZ + b.MaxZ) / 2;
                if (Math.Abs(cx - x) <= halfH && Math.Abs(cz - z) <= halfH && Math.Abs(s.Plan.OriginY - y) <= halfV) n += s.Plan.Rooms;
            }

            return n;
        }

        /// <summary>Merkezi (x, z)'ye yatayda en yakın ayak (planlı ya da kurulmuş); yoksa null.</summary>
        public FacilitySupport NearestSupport(int x, int z, bool builtOnly)
        {
            FacilitySupport best = null;
            long bestD = long.MaxValue;
            foreach (FacilitySupport s in supports)
            {
                if (builtOnly && !s.IsBuilt) continue;

                long d = s.DistanceSquared(x, z);
                if (d >= bestD) continue;

                bestD = d;
                best = s;
            }

            return best;
        }

        /// <summary>Bütün dünyada açılmamış ve bağlanmamış bağlantı kapısı sayısı (ölçüm).</summary>
        public int OpenLinkCount => openLinks;

        public bool TryGetSector(ulong id, out FacilitySector sector) => byId.TryGetValue(id, out sector);

        public bool TryGetDoor(ulong socketId, out FacilityDoor door) => doors.TryGetValue(socketId, out door);

        public bool TryGetPiece(int pieceIndex, out FacilityPieceInfo info) => pieces.TryGetValue(pieceIndex, out info);

        public bool TryGetParcel(ulong socketId, out GridBox[] boxes) => parcels.TryGetValue(socketId, out boxes);

        /// <summary>Bağlantı kapısı hâlâ açılmamış ve bağlanmamış mı?</summary>
        public bool IsOpenLink(ulong socketId) => links.TryGetValue(socketId, out LinkEntry e) && !e.Closed;

        /// <summary>Kutu, verilen iki kapı dışında bir kapının parseline (paydan fazla) giriyor mu?</summary>
        public bool ParcelOverlaps(in GridBox box, ulong exceptA, ulong exceptB)
        {
            int x1 = Cell(box.MaxX, GridUnits), z1 = Cell(box.MaxZ, GridUnits);
            for (int gx = Cell(box.MinX, GridUnits); gx <= x1; gx++)
            {
                for (int gz = Cell(box.MinZ, GridUnits); gz <= z1; gz++)
                {
                    if (!parcelGrid.TryGetValue(Key(gx, gz), out List<ulong> owners)) continue;

                    foreach (ulong owner in owners)
                    {
                        if (owner == exceptA || owner == exceptB || !parcels.TryGetValue(owner, out GridBox[] list)) continue;

                        foreach (GridBox p in list)
                        {
                            if (Overlap(box, p)) return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>Kutu own ve allow dışında bir sektörün kutusuna giriyor mu (uzamsal ızgarayla)?</summary>
        public bool SectorOverlaps(in GridBox box, ulong own, ulong allow)
        {
            stamp++;
            int x1 = Cell(box.MaxX, SpaceUnits), z1 = Cell(box.MaxZ, SpaceUnits);
            for (int gx = Cell(box.MinX, SpaceUnits); gx <= x1; gx++)
            {
                for (int gz = Cell(box.MinZ, SpaceUnits); gz <= z1; gz++)
                {
                    if (!space.TryGetValue(Key(gx, gz), out SpaceCell cell)) continue;

                    foreach (Occupant o in cell.Occupants)
                    {
                        if (o.Sector == null || o.Stamp == stamp) continue;

                        o.Stamp = stamp;
                        if (o.Sector.Id != own && o.Sector.Id != allow && Overlap(box, o.Box)) return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Noktanın çevresi (yatay ±halfH, dikey ±halfV; 1/16 m): alan başına oda, doluluk, açılmamış bağlantı kapısı
        /// (except hariç). Bellek ayırmaz.
        /// </summary>
        public void ReadContext(int x, int y, int z, int halfH, int halfV, ulong except, FacilityContext context)
        {
            context.Clear();
            var window = new GridBox(x - halfH, y - halfV, z - halfH, x + halfH, y + halfV, z + halfH);
            long volume = (long)(2 * halfH) * (2 * halfV) * (2 * halfH), occupied = 0;
            stamp++;
            int x1 = Cell(window.MaxX, SpaceUnits), z1 = Cell(window.MaxZ, SpaceUnits);
            for (int gx = Cell(window.MinX, SpaceUnits); gx <= x1; gx++)
            {
                for (int gz = Cell(window.MinZ, SpaceUnits); gz <= z1; gz++)
                {
                    if (!space.TryGetValue(Key(gx, gz), out SpaceCell cell)) continue;

                    foreach (Occupant o in cell.Occupants)
                    {
                        if (o.Stamp == stamp) continue;

                        o.Stamp = stamp;
                        long v = OverlapVolume(window, o.Box);
                        if (v <= 0) continue;

                        occupied += v;
                        if (o.Sector == null) continue;

                        context.Sectors++;
                        int area = catalog.IndexOf(o.Sector.Plan.AreaId);
                        context.AddRooms(area, SubIndex(o.Sector), o.Sector.Plan.Rooms);
                    }

                    foreach (LinkEntry e in cell.Links)
                    {
                        if (e.Closed || e.Stamp == stamp || e.Door.Id == except) continue;

                        e.Stamp = stamp;
                        FacilityLinkDoor d = e.Door;
                        if (d.X >= window.MinX && d.X <= window.MaxX && d.Z >= window.MinZ && d.Z <= window.MaxZ && d.Y >= window.MinY &&
                            d.Y <= window.MaxY)
                        {
                            context.OpenLinks++;
                        }
                    }
                }
            }

            context.DensityPerMille = volume > 0 ? (int)Math.Min(1000, occupied * 1000 / volume) : 0;
        }

        /// <summary>Noktanın çevresindeki açılmamış bağlantı kapıları (except hariç), output'a eklenir.</summary>
        public void LinksNear(int x, int y, int z, int halfH, int halfV, ulong except, List<FacilityLinkDoor> output)
        {
            stamp++;
            int x1 = Cell(x + halfH, SpaceUnits), z1 = Cell(z + halfH, SpaceUnits);
            for (int gx = Cell(x - halfH, SpaceUnits); gx <= x1; gx++)
            {
                for (int gz = Cell(z - halfH, SpaceUnits); gz <= z1; gz++)
                {
                    if (!space.TryGetValue(Key(gx, gz), out SpaceCell cell)) continue;

                    foreach (LinkEntry e in cell.Links)
                    {
                        if (e.Closed || e.Stamp == stamp || e.Door.Id == except) continue;

                        e.Stamp = stamp;
                        FacilityLinkDoor d = e.Door;
                        if (Math.Abs(d.X - x) <= halfH && Math.Abs(d.Z - z) <= halfH && Math.Abs(d.Y - y) <= halfV) output.Add(d);
                    }
                }
            }
        }

        /// <summary>Alt bölümün alan içindeki sırası (yoksa -1).</summary>
        public int SubIndex(FacilitySector sector)
        {
            FacilityArea area = sector?.Area;
            if (area == null || string.IsNullOrEmpty(sector.Plan.SubSectionId)) return -1;

            for (int i = 0; i < area.SubSections.Count; i++)
            {
                if (area.SubSections[i].Id == sector.Plan.SubSectionId) return i;
            }

            return -1;
        }

        /// <summary>Noktanın (kök çerçeve, 1/16 m) içinde olduğu sektör; yoksa null.</summary>
        public FacilitySector SectorAt(int x, int y, int z)
        {
            if (!space.TryGetValue(Key(Cell(x, SpaceUnits), Cell(z, SpaceUnits)), out SpaceCell cell)) return null;

            foreach (Occupant o in cell.Occupants)
            {
                GridBox b = o.Box;
                if (o.Sector != null && x >= b.MinX && x <= b.MaxX && y >= b.MinY && y <= b.MaxY && z >= b.MinZ && z <= b.MaxZ) return o.Sector;
            }

            return null;
        }

        /// <summary>Sektörün o katındaki koridor uçları (açılmış olanlar da listede kalır; çağıran kayda bakar).</summary>
        public IReadOnlyList<ulong> EndsOf(ulong sector, int floor) =>
            ends.TryGetValue((sector, floor), out List<ulong> list) ? list : (IReadOnlyList<ulong>)Array.Empty<ulong>();

        /// <summary>Sektörün o katındaki oda, ikinci kapı ve koridor ucu kapıları (açılmış olanlar da listede kalır).</summary>
        public IReadOnlyList<ulong> RoomDoorsOf(ulong sector, int floor) =>
            roomDoors.TryGetValue((sector, floor), out List<ulong> list) ? list : (IReadOnlyList<ulong>)Array.Empty<ulong>();

        // Eski Lojistik hattı (DESIGN.md bölüm 25): 100 m yatay, 48 m dikey çevrede Gizli ya da Eski Tesis varsa; yoksa
        // başlangıç sektöründen en az 4 kat aşağıdaysa %60. Yalnızca kendinden önceki sektörlere ve kimliğine bakar: kayıt
        // yeniden okununca aynı sonuç çıkar.
        private const int OldHorizontal = 100 * 16, OldVertical = 48 * 16, OldDepth = 4 * 128, OldDeepPercent = 60;

        private CorridorProfile ProfileFor(FacilitySectorPlan plan)
        {
            if (plan.AreaId != FacilityCatalog.Lojistik) return CorridorProfile.Plain;

            ulong hash = Hashing.WorldHash.Mix64(plan.Id ^ 0x4F4C444C494E45UL);
            bool isOld = false;
            foreach (FacilitySector s in sectors)
            {
                if (s.Plan.AreaId != FacilityCatalog.Gizli && s.Plan.AreaId != FacilityCatalog.EskiTesis) continue;

                GridBox a = plan.Box, b = s.Plan.Box;
                int dx = Math.Max(0, Math.Max(b.MinX - a.MaxX, a.MinX - b.MaxX)), dz = Math.Max(0, Math.Max(b.MinZ - a.MaxZ, a.MinZ - b.MaxZ));
                if ((long)dx * dx + (long)dz * dz <= (long)OldHorizontal * OldHorizontal && Math.Abs(s.Plan.OriginY - plan.OriginY) <= OldVertical) isOld = true;
            }

            if (!isOld && sectors.Count > 0) isOld = sectors[0].Plan.OriginY - plan.OriginY >= OldDepth && (int)(hash % 100) < OldDeepPercent;
            return !isOld ? CorridorProfile.Plain : (hash >> 32 & 1) == 0 ? CorridorProfile.Octagon : CorridorProfile.Vault;
        }

        /// <summary>Satırın tesis notunu uygular (WorldLedger.Apply çağırır). piece: büyüdüyse parça, değilse null.</summary>
        internal void Apply(LedgerEntry entry, GrowthPiece piece)
        {
            Release(entry.SocketId);
            CloseLink(entry.SocketId);
            if (entry.Outcome == GrowthOutcome.Connected)
            {
                Release(entry.OtherSocketId);
                CloseLink(entry.OtherSocketId);
            }

            if (piece == null || string.IsNullOrEmpty(entry.Notes)) return;

            FacilityNotes notes = FacilityNotes.Parse(entry.Notes);
            if ((notes.Kind == FacilityPieceKind.SideCorridor || notes.Kind == FacilityPieceKind.Loop) && notes.Target != 0) Release(notes.Target);
            if (notes.TargetRole != DoorRole.None) CloseLink(notes.Target);
            if (notes.Kind == FacilityPieceKind.Reconnect && notes.Target != 0)
            {
                Release(notes.Target);
                CloseLink(notes.Target);
            }

            if (notes.NewSector != null && !byId.ContainsKey(notes.NewSector.Id))
            {
                var created = new FacilitySector(notes.NewSector, catalog.Area(notes.NewSector.AreaId), sectors.Count);
                created.Profile = ProfileFor(created.Plan);
                sectors.Add(created);
                byId.Add(created.Id, created);
                AddOccupant(created.Plan.Box, created);
            }

            byId.TryGetValue(notes.Sector, out FacilitySector sector);
            doors.TryGetValue(entry.SocketId, out FacilityDoor opened);

            // Kurulan ayak: kapıları (yukarıdan aşağıya) kaydına yazılır.
            FacilitySupport built = null;
            if (notes.Kind == FacilityPieceKind.SupportShaft && supportByEntry.TryGetValue(entry.SocketId, out built))
            {
                supportIds.Clear();
                supportYs.Clear();
                foreach (GrowthSocket s in piece.Sockets)
                {
                    supportIds.Add(s.Id);
                    supportYs.Add(s.LocalY);
                }

                built.MarkBuilt(piece.Index, supportIds, supportYs);
            }

            for (int i = 0; i < piece.Sockets.Length; i++)
            {
                if (i == entry.EntrySocket) continue;

                DoorRole role = notes.RoleOf(i);
                if (role == DoorRole.None) continue;

                GrowthSocket socket = piece.Sockets[i];
                ulong id = socket.Id;
                ulong owner = (role == DoorRole.SectorEntrance || role == DoorRole.LinkStair) && notes.NewSector != null ? notes.NewSector.Id : notes.Sector;
                doors[id] = new FacilityDoor(role, notes.ArgOf(i), owner, notes.Floor);
                switch (role)
                {
                    case DoorRole.CorridorEnd:
                        Add(ends, (notes.Sector, notes.Floor), id);
                        Add(roomDoors, (notes.Sector, notes.Floor), id);
                        break;
                    case DoorRole.Room:
                    case DoorRole.RoomWithSupport:
                    case DoorRole.Support:
                        Add(roomDoors, (notes.Sector, notes.Floor), id);
                        break;
                    case DoorRole.SectorLink:
                        AddLink(new FacilityLinkDoor(id, socket.LocalX, socket.LocalY, socket.LocalZ, socket.Facing, owner));
                        break;
                    case DoorRole.SupportDoor:
                        // Ayağın kapısı da açılmamış bağlantı kapısı sayılır (tıkanmama, geri bağlanmada çekim).
                        AddLink(new FacilityLinkDoor(id, socket.LocalX, socket.LocalY, socket.LocalZ, socket.Facing, owner));
                        if (built != null) supportOfDoor[id] = built;
                        break;
                    case DoorRole.SupportShaft:
                        PlanSupport(id, socket, owner, notes.ArgOf(i));
                        break;
                }
            }

            // Hedef kapıya yeni rol (koridor + merdiven + koridor: hedef artık geçittir).
            if (notes.TargetRole != DoorRole.None && notes.Target != 0 && doors.TryGetValue(notes.Target, out FacilityDoor target))
            {
                doors[notes.Target] = new FacilityDoor(notes.TargetRole, notes.TargetArg, target.Sector, target.Floor);
            }

            scratch.Clear();
            scratch.AddRange(notes.Parcels);
            done.Clear();
            for (int i = 0; i < scratch.Count; i++)
            {
                int socket = scratch[i].Socket;
                ulong id;
                if (socket == -1 && notes.Target != 0) id = notes.Target;
                else if (socket >= 0 && socket < piece.Sockets.Length) id = piece.Sockets[socket].Id;
                else continue;

                if (done.Contains(socket)) continue;

                done.Add(socket);
                Release(id);
                var list = new List<GridBox>();
                for (int j = i; j < scratch.Count; j++)
                {
                    if (scratch[j].Socket == socket) list.Add(scratch[j].Box);
                }

                GridBox[] array = list.ToArray();
                parcels.Add(id, array);
                foreach (GridBox box in array) AddToGrid(id, box);
            }

            // Sektör kutusu dışındaki parçalar (bağlantılar, şaftlar, çıkmazlar, geçitler) doluluğa girer.
            bool outside = notes.Kind == FacilityPieceKind.Link || notes.Kind == FacilityPieceKind.Reconnect ||
                notes.Kind == FacilityPieceKind.DeadEnd || notes.Kind == FacilityPieceKind.Passage ||
                notes.Kind == FacilityPieceKind.SupportShaft || notes.Kind == FacilityPieceKind.Gallery ||
                notes.Kind == FacilityPieceKind.Stair && opened.Role == DoorRole.LinkStair ||
                (notes.Kind == FacilityPieceKind.FloorCorridor || notes.Kind == FacilityPieceKind.Room) && !(sector != null && FacilityState.Contains(sector.Plan.Box, piece.Shape.Boxes[0].Placed(entry.QuarterTurns, entry.OffsetX, entry.OffsetY, entry.OffsetZ)));
            if (outside)
            {
                foreach (GridBox local in piece.Shape.Boxes)
                {
                    AddOccupant(local.Placed(entry.QuarterTurns, entry.OffsetX, entry.OffsetY, entry.OffsetZ), null);
                }
            }

            if (sector != null)
            {
                switch (notes.Kind)
                {
                    case FacilityPieceKind.SideCorridor:
                        int rooms = 0, supports = 0;
                        foreach (DoorRole role in notes.Roles)
                        {
                            if (role == DoorRole.Room || role == DoorRole.RoomWithSupport) rooms++;
                            if (role == DoorRole.RoomWithSupport) supports++;
                        }

                        sector.AddRooms(notes.Floor, rooms);
                        sector.SupportAssigned += supports;
                        break;
                    case FacilityPieceKind.Hub:
                        sector.HubBuilt = true;
                        break;
                    case FacilityPieceKind.MainCorridor:
                        sector.MarkFloor(notes.Floor);
                        break;
                    case FacilityPieceKind.Loop:
                        sector.Loops++;
                        break;
                }

                Modules.ModuleDefinition module = Lore.LoreGrowthRules.ModuleOf(piece.Template);
                if (module != null)
                {
                    sector.Modules.TryGetValue(module.Id, out int n);
                    sector.Modules[module.Id] = n + 1;
                }
            }

            bool branch = notes.Kind == FacilityPieceKind.Link || notes.Kind == FacilityPieceKind.Gallery && opened.Role == DoorRole.SectorLink;
            if (branch && opened.Sector != 0 && byId.TryGetValue(opened.Sector, out FacilitySector source))
            {
                source.LinksBuilt++;
            }

            pieces[piece.Index] = new FacilityPieceInfo(notes.Kind, notes.Sector, notes.Floor, notes.Checkpoint, notes.Target,
                opened.Role, notes.Link, notes.OtherSector);
        }

        // Planlı ayak: yaklaşma galerisinin uzak kapısının arkasında (ölçüler argümanda).
        private void PlanSupport(ulong door, in GrowthSocket socket, ulong sector, int arg)
        {
            if (supportByEntry.ContainsKey(door)) return;

            FacilitySupportOpening open = catalog.Support.Open;
            FacilitySupportLayout layout = FacilitySupportLayout.Unpack(arg, 0, open.TopExtensionMeters, open.BottomExtensionMeters);
            FacilityPlacement p = FacilityPlacement.At(socket.LocalX, socket.LocalY, socket.LocalZ, socket.Facing);
            layout.CenterOf(p, out int cx, out int cz);
            var support = new FacilitySupport(supports.Count, door, sector, layout, cx, cz, p.Map(layout.Box));
            supports.Add(support);
            supportByEntry.Add(door, support);
        }

        private void Release(ulong socketId)
        {
            if (!parcels.TryGetValue(socketId, out GridBox[] list)) return;

            parcels.Remove(socketId);
            foreach (GridBox box in list)
            {
                int x1 = Cell(box.MaxX, GridUnits), z1 = Cell(box.MaxZ, GridUnits);
                for (int gx = Cell(box.MinX, GridUnits); gx <= x1; gx++)
                {
                    for (int gz = Cell(box.MinZ, GridUnits); gz <= z1; gz++)
                    {
                        if (parcelGrid.TryGetValue(Key(gx, gz), out List<ulong> owners)) owners.Remove(socketId);
                    }
                }
            }
        }

        private void AddToGrid(ulong owner, in GridBox box)
        {
            int x1 = Cell(box.MaxX, GridUnits), z1 = Cell(box.MaxZ, GridUnits);
            for (int gx = Cell(box.MinX, GridUnits); gx <= x1; gx++)
            {
                for (int gz = Cell(box.MinZ, GridUnits); gz <= z1; gz++)
                {
                    long key = Key(gx, gz);
                    if (!parcelGrid.TryGetValue(key, out List<ulong> owners))
                    {
                        owners = new List<ulong>(2);
                        parcelGrid.Add(key, owners);
                    }

                    if (!owners.Contains(owner)) owners.Add(owner);
                }
            }
        }

        private void AddOccupant(in GridBox box, FacilitySector sector)
        {
            var o = new Occupant { Box = box, Sector = sector };
            int x1 = Cell(box.MaxX, SpaceUnits), z1 = Cell(box.MaxZ, SpaceUnits);
            for (int gx = Cell(box.MinX, SpaceUnits); gx <= x1; gx++)
            {
                for (int gz = Cell(box.MinZ, SpaceUnits); gz <= z1; gz++) SpaceAt(gx, gz).Occupants.Add(o);
            }
        }

        private void AddLink(in FacilityLinkDoor door)
        {
            if (links.ContainsKey(door.Id)) return;

            var e = new LinkEntry { Door = door };
            links.Add(door.Id, e);
            SpaceAt(Cell(door.X, SpaceUnits), Cell(door.Z, SpaceUnits)).Links.Add(e);
            openLinks++;
        }

        private void CloseLink(ulong id)
        {
            if (id == 0 || !links.TryGetValue(id, out LinkEntry e) || e.Closed) return;

            e.Closed = true;
            openLinks--;
        }

        private SpaceCell SpaceAt(int gx, int gz)
        {
            long key = Key(gx, gz);
            if (!space.TryGetValue(key, out SpaceCell cell))
            {
                cell = new SpaceCell();
                space.Add(key, cell);
            }

            return cell;
        }

        private static void Add(Dictionary<(ulong, int), List<ulong>> map, (ulong, int) key, ulong id)
        {
            if (!map.TryGetValue(key, out List<ulong> list))
            {
                list = new List<ulong>(4);
                map.Add(key, list);
            }

            list.Add(id);
        }

        /// <summary>İki kutu iç içe mi (yüzeyde değmek sayılmaz)?</summary>
        public static bool Overlap(in GridBox a, in GridBox b) =>
            a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY && a.MinZ < b.MaxZ && b.MinZ < a.MaxZ;

        /// <summary>b tamamen a'nın içinde mi?</summary>
        public static bool Contains(in GridBox a, in GridBox b) =>
            b.MinX >= a.MinX && b.MaxX <= a.MaxX && b.MinY >= a.MinY && b.MaxY <= a.MaxY && b.MinZ >= a.MinZ && b.MaxZ <= a.MaxZ;

        /// <summary>İki kutunun ortak hacmi (1/16 m küp).</summary>
        public static long OverlapVolume(in GridBox a, in GridBox b)
        {
            long dx = Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX);
            long dy = Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY);
            long dz = Math.Min(a.MaxZ, b.MaxZ) - Math.Max(a.MinZ, b.MinZ);
            return dx > 0 && dy > 0 && dz > 0 ? dx * dy * dz : 0;
        }

        private static int Cell(int units, int size) => units >= 0 ? units / size : -((-units + size - 1) / size);

        private static long Key(int gx, int gz) => ((long)gx << 32) ^ (gz & 0xFFFFFFFFL);
    }
}
