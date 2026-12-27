using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Kayıttan kurulan tesis durumu: sektörler (ihtiyaç listesi ve düşülenler), kapı rolleri, açılmamış kapıların
    /// arkasındaki boş parseller ve parçaların türü. Yalnızca WorldLedger.Apply çağırır; satırlar sırayla uygulanınca
    /// aynı durum kurulur (Write/Read sonrası aynı dünya). Parsel bir rezervasyondur: arkasında oda yoktur ve hangi oda
    /// olacağı seçilmemiştir; kapı açılınca ya da kilitlenince kalkar. Thread-safe değildir.
    /// </summary>
    public sealed class FacilityState
    {
        // Parsel ızgarasının hücresi: 16 m.
        private const int GridUnits = 256;

        private readonly FacilityCatalog catalog;
        private readonly List<FacilitySector> sectors = new List<FacilitySector>();
        private readonly Dictionary<ulong, FacilitySector> byId = new Dictionary<ulong, FacilitySector>();
        private readonly Dictionary<ulong, FacilityDoor> doors = new Dictionary<ulong, FacilityDoor>();
        private readonly Dictionary<ulong, GridBox[]> parcels = new Dictionary<ulong, GridBox[]>();
        private readonly Dictionary<long, List<ulong>> parcelGrid = new Dictionary<long, List<ulong>>();
        private readonly Dictionary<int, FacilityPieceInfo> pieces = new Dictionary<int, FacilityPieceInfo>();
        private readonly Dictionary<(ulong, int), List<ulong>> ends = new Dictionary<(ulong, int), List<ulong>>();
        private readonly List<(int Socket, GridBox Box)> scratch = new List<(int, GridBox)>();

        public FacilityState(FacilityCatalog catalog)
        {
            this.catalog = catalog ?? FacilityCatalog.Default;
        }

        public FacilityCatalog Catalog => catalog;

        public IReadOnlyList<FacilitySector> Sectors => sectors;

        /// <summary>Hâlâ ayrılmış parsel sayısı (ölçüm).</summary>
        public int ParcelCount => parcels.Count;

        public bool TryGetSector(ulong id, out FacilitySector sector) => byId.TryGetValue(id, out sector);

        public bool TryGetDoor(ulong socketId, out FacilityDoor door) => doors.TryGetValue(socketId, out door);

        public bool TryGetPiece(int pieceIndex, out FacilityPieceInfo info) => pieces.TryGetValue(pieceIndex, out info);

        public bool TryGetParcel(ulong socketId, out GridBox[] boxes) => parcels.TryGetValue(socketId, out boxes);

        /// <summary>Kutu, verilen iki kapı dışında bir kapının parseline (paydan fazla) giriyor mu?</summary>
        public bool ParcelOverlaps(in GridBox box, ulong exceptA, ulong exceptB)
        {
            int x1 = Cell(box.MaxX), z1 = Cell(box.MaxZ);
            for (int gx = Cell(box.MinX); gx <= x1; gx++)
            {
                for (int gz = Cell(box.MinZ); gz <= z1; gz++)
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

        /// <summary>
        /// Kutu sektör kurallarına uyuyor mu: inside verilmişse tamamen onun kutusunda; inside ve allow dışında hiçbir
        /// sektörün kutusuna girmiyor.
        /// </summary>
        public bool SectorConflict(in GridBox box, FacilitySector inside, FacilitySector allow, out string reason)
        {
            if (inside != null && !Contains(inside.Plan.Box, box))
            {
                reason = "sektör kutusunun dışı";
                return true;
            }

            foreach (FacilitySector sector in sectors)
            {
                if (sector == inside || sector == allow) continue;
                if (!Overlap(box, sector.Plan.Box)) continue;

                reason = "başka sektör";
                return true;
            }

            reason = null;
            return false;
        }

        /// <summary>Noktanın (kök çerçeve, 1/16 m) içinde olduğu sektör; yoksa null.</summary>
        public FacilitySector SectorAt(int x, int y, int z)
        {
            foreach (FacilitySector sector in sectors)
            {
                GridBox b = sector.Plan.Box;
                if (x >= b.MinX && x <= b.MaxX && y >= b.MinY && y <= b.MaxY && z >= b.MinZ && z <= b.MaxZ) return sector;
            }

            return null;
        }

        /// <summary>Sektörün o katındaki koridor uçları (açılmış olanlar da listede kalır; çağıran kayda bakar).</summary>
        public IReadOnlyList<ulong> EndsOf(ulong sector, int floor) =>
            ends.TryGetValue((sector, floor), out List<ulong> list) ? list : (IReadOnlyList<ulong>)Array.Empty<ulong>();

        /// <summary>Satırın tesis notunu uygular (WorldLedger.Apply çağırır). piece: büyüdüyse parça, değilse null.</summary>
        internal void Apply(LedgerEntry entry, GrowthPiece piece)
        {
            Release(entry.SocketId);
            if (entry.Outcome == GrowthOutcome.Connected) Release(entry.OtherSocketId);
            if (piece == null || string.IsNullOrEmpty(entry.Notes)) return;

            FacilityNotes notes = FacilityNotes.Parse(entry.Notes);
            if (notes.Kind == FacilityPieceKind.SideCorridor && notes.Target != 0) Release(notes.Target);
            if (notes.NewSector != null && !byId.ContainsKey(notes.NewSector.Id))
            {
                var created = new FacilitySector(notes.NewSector, catalog.Area(notes.NewSector.AreaId), sectors.Count);
                sectors.Add(created);
                byId.Add(created.Id, created);
            }

            byId.TryGetValue(notes.Sector, out FacilitySector sector);
            doors.TryGetValue(entry.SocketId, out FacilityDoor opened);
            for (int i = 0; i < piece.Sockets.Length; i++)
            {
                if (i == entry.EntrySocket) continue;

                DoorRole role = notes.RoleOf(i);
                if (role == DoorRole.None) continue;

                ulong id = piece.Sockets[i].Id;
                ulong owner = role == DoorRole.SectorEntrance && notes.Target != 0 ? notes.Target : notes.Sector;
                doors[id] = new FacilityDoor(role, notes.ArgOf(i), owner, notes.Floor);
                if (role == DoorRole.CorridorEnd) Add(ends, (notes.Sector, notes.Floor), id);
            }

            scratch.Clear();
            scratch.AddRange(notes.Parcels);
            for (int i = 0; i < scratch.Count; i++)
            {
                int socket = scratch[i].Socket;
                if (socket < 0 || socket >= piece.Sockets.Length) continue;

                ulong id = piece.Sockets[socket].Id;
                if (parcels.ContainsKey(id)) continue;

                var list = new List<GridBox>();
                for (int j = i; j < scratch.Count; j++)
                {
                    if (scratch[j].Socket == socket) list.Add(scratch[j].Box);
                }

                GridBox[] array = list.ToArray();
                parcels.Add(id, array);
                foreach (GridBox box in array) AddToGrid(id, box);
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

            if (notes.Kind == FacilityPieceKind.Link && opened.Sector != 0 && byId.TryGetValue(opened.Sector, out FacilitySector source))
            {
                source.LinksBuilt++;
            }

            pieces[piece.Index] = new FacilityPieceInfo(notes.Kind, notes.Sector, notes.Floor, notes.Checkpoint, notes.Target,
                opened.Role);
        }

        private void Release(ulong socketId)
        {
            if (!parcels.TryGetValue(socketId, out GridBox[] list)) return;

            parcels.Remove(socketId);
            foreach (GridBox box in list)
            {
                int x1 = Cell(box.MaxX), z1 = Cell(box.MaxZ);
                for (int gx = Cell(box.MinX); gx <= x1; gx++)
                {
                    for (int gz = Cell(box.MinZ); gz <= z1; gz++)
                    {
                        if (parcelGrid.TryGetValue(Key(gx, gz), out List<ulong> owners)) owners.Remove(socketId);
                    }
                }
            }
        }

        private void AddToGrid(ulong owner, in GridBox box)
        {
            int x1 = Cell(box.MaxX), z1 = Cell(box.MaxZ);
            for (int gx = Cell(box.MinX); gx <= x1; gx++)
            {
                for (int gz = Cell(box.MinZ); gz <= z1; gz++)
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

        private static int Cell(int units) => units >= 0 ? units / GridUnits : -((-units + GridUnits - 1) / GridUnits);

        private static long Key(int gx, int gz) => ((long)gx << 32) ^ (gz & 0xFFFFFFFFL);
    }
}
