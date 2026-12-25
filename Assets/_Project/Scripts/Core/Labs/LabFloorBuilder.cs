using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Bir lab katını üretir: saf fonksiyon (blok kabuğu, kat). Kavşaklar ve koridor parçaları açık (Open)
    /// kenarlarla birleşir; her oda kapısıyla önündeki koridor parçasına açılır. Kenar başına tek açıklık:
    /// bu yüzden X-hattı, sütundaki oda yuvalarıyla aynı sınırlarda parçalara bölünür.
    /// </summary>
    public static class LabFloorBuilder
    {
        // Kenarlar (yaw 0): 0 güney, 1 doğu, 2 kuzey, 3 batı.
        private const int South = 0;
        private const int East = 1;
        private const int North = 2;
        private const int West = 3;

        private const int MinSlotMeters = 3;
        private const int MaxSlotMeters = 8;
        private const int SuitePercent = 15;

        private const int DrawSlots = 1000;
        private const int DrawSuite = 3000;
        private const int DrawKind = 5000;

        /// <summary>Sütunun bu kattaki oda yuvaları (yerel metre, [başlangıç, bitiş)).</summary>
        public static void GetSlots(LabBlock block, int floor, int column, List<int> starts, List<int> ends)
        {
            starts.Clear();
            ends.Clear();
            int position = block.XStart(2 * column + 1);
            int remaining = block.XSize(2 * column + 1);
            bool stairColumn = false;
            for (int k = 0; k < block.StairCount; k++) stairColumn |= block.StairColumn(k) == column;

            // Çiftin alt katı üst katın yuvalarını kullanır: galeri ile iki katlı oda aynı genişlikte.
            ulong hash = SiteRandom.Draw(block.Hash, DrawSlots + block.SlotFloor(floor) * 8 + column);
            int index = 0;
            while (remaining > 0)
            {
                int width = index == 0 && stairColumn
                    ? LabBlock.StairSlotMeters
                    : MinSlotMeters + SiteRandom.Pick(hash, index, MaxSlotMeters - MinSlotMeters + 1);
                if (width > remaining || remaining - width - 1 < MinSlotMeters) width = remaining;

                starts.Add(position);
                ends.Add(position + width);
                position += width + 1;
                remaining -= width + 1;
                index++;
            }
        }

        public static LabFloor Build(LabBlock block, int floor)
        {
            int floorY = block.FloorY(floor);
            var byLocal = new StructureCell[LabBlock.PerFloor];
            var kinds = new LabRoomKind[LabBlock.PerFloor];
            var links = new List<PortalLink>[LabBlock.PerFloor];
            var rooms = new PrismRoom[LabBlock.PerFloor];
            var cellKinds = new CellKind[LabBlock.PerFloor];
            var present = new bool[LabBlock.PerFloor];
            var solids = new List<ConvexSolid>[LabBlock.PerFloor];
            var furniture = new List<FurnitureSlot>();
            bool upperOfPair = block.IsTallPair(floor);
            bool lowerOfPair = block.IsTallLower(floor);
            int columns = block.Columns;
            var slotStarts = new List<int>[columns];
            var slotEnds = new List<int>[columns];
            for (int c = 0; c < columns; c++)
            {
                slotStarts[c] = new List<int>();
                slotEnds[c] = new List<int>();
                GetSlots(block, floor, c, slotStarts[c], slotEnds[c]);
            }

            // Kavşaklar ve Z-parçaları.
            for (int line = 0; line < block.Nx; line++)
            {
                for (int j = 0; j < block.Nz; j++)
                {
                    int local = LabBlock.JunctionLocal(line, j);
                    PrismRoom room = Rect(block, floor, local, 2 * j, 1 + 2 * line, floorY);
                    if (j < block.Nz - 1) room = room.WithEdge(East, EdgeState.Open);
                    if (j > 0) room = room.WithEdge(West, EdgeState.Open);
                    if (line < block.Nx - 1) room = room.WithEdge(North, EdgeState.Open);
                    if (line > 0) room = room.WithEdge(South, EdgeState.Open);
                    if (floor == block.EntryFloor && line == block.EntryLine && j == block.EntryColumn)
                    {
                        // Giriş holü: kavşağa açık kenarla, L koridoruna kapıyla bağlı.
                        int entry = block.EntryEdge, back = (entry + 2) % 4;
                        room = room.WithEdge(entry, EdgeState.Open);
                        block.GetPorchRect(out int px0, out int px1, out int pz0, out int pz1);
                        PrismRoom porch = block.CreateRoom(block.CellId(floor, LabBlock.PorchLocal), px0, px1, pz0, pz1, floorY)
                            .WithEdge(entry, EdgeState.Door).WithEdge(back, EdgeState.Open);
                        Put(rooms, cellKinds, present, LabBlock.PorchLocal, porch, CellKind.LabCorridor);
                        Link(block, floor, links, local, entry, LabBlock.PorchLocal, back);
                        Add(links, LabBlock.PorchLocal, block.EntryLink);
                    }

                    Put(rooms, cellKinds, present, local, room, CellKind.Junction);
                    if (line == block.Nx - 1) continue;

                    int segment = LabBlock.ZSegmentLocal(line, j);
                    PrismRoom zRoom = Rect(block, floor, segment, 2 * j, 2 + 2 * line, floorY)
                        .WithEdge(South, EdgeState.Open).WithEdge(North, EdgeState.Open);
                    Put(rooms, cellKinds, present, segment, zRoom, CellKind.LabCorridor);
                    Link(block, floor, links, local, North, segment, South);
                    Link(block, floor, links, segment, North, LabBlock.JunctionLocal(line + 1, j), South);
                }
            }

            // X-hattı parçaları: sütunun yuvalarıyla aynı sınırlarda.
            for (int line = 0; line < block.Nx; line++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int count = slotStarts[c].Count;
                    for (int s = 0; s < count; s++)
                    {
                        int local = LabBlock.PieceLocal(line, c, s);
                        PrismRoom room = block.CreateRoom(block.CellId(floor, local), slotStarts[c][s], slotEnds[c][s],
                                block.ZStart(1 + 2 * line), block.ZStart(1 + 2 * line) + block.ZSize(1 + 2 * line), floorY)
                            .WithEdge(West, EdgeState.Open).WithEdge(East, EdgeState.Open)
                            .WithEdge(North, EdgeState.Door).WithEdge(South, EdgeState.Door);
                        Put(rooms, cellKinds, present, local, room, CellKind.LabCorridor);
                        int left = s == 0 ? LabBlock.JunctionLocal(line, c) : LabBlock.PieceLocal(line, c, s - 1);
                        Link(block, floor, links, left, East, local, West);
                        if (s == count - 1) Link(block, floor, links, local, East, LabBlock.JunctionLocal(line, c + 1), West);
                    }
                }
            }

            // Odalar: çift sıra hattın altında (kapı kuzeyde), tek sıra hattın üstünde (kapı güneyde).
            LabDepartment department = block.DepartmentOf(floor);
            LabRoomKind[] kindList = LabDepartmentCatalog.RoomsOf(department);
            for (int row = 0; row < block.Rows; row++)
            {
                RowRange(block, row, out int z0, out int z1);
                int line = row % 2 == 0 ? row / 2 : (row - 1) / 2;
                int doorEdge = row % 2 == 0 ? North : South;
                int pieceEdge = row % 2 == 0 ? South : North;
                for (int c = 0; c < columns; c++)
                {
                    int count = slotStarts[c].Count;
                    for (int s = 0; s < count; s++)
                    {
                        if (IsStairSlot(block, row, c, s)) continue;

                        int local = LabBlock.RoomLocal(row, c, s);
                        int pieceLocal = LabBlock.PieceLocal(line, c, s);
                        if (upperOfPair && block.IsTallRoom(floor + 1, row, c, s))
                        {
                            // Alttaki iki katlı odanın üst yarısı: oda yok, koridorun o kapısı duvar.
                            rooms[pieceLocal] = rooms[pieceLocal].WithEdge(pieceEdge, EdgeState.Solid);
                            continue;
                        }

                        bool tall = lowerOfPair && block.IsTallRoom(floor, row, c, s);
                        int partner = block.PartnerRow(row);
                        bool gallery = upperOfPair && partner >= 0 && block.HasGallery(floor + 1, partner, c, s);
                        int back = LabBlock.BackEdge(row);
                        PrismRoom room = block.CreateRoom(block.CellId(floor, local), slotStarts[c][s], slotEnds[c][s], z0, z1, floorY,
                                tall ? LabBlock.TallRoomHeight : LabBlock.RoomHeight)
                            .WithEdge(doorEdge, EdgeState.Door);
                        if (tall && block.HasGallery(floor, row, c, s))
                        {
                            // Arka duvarda üst kattaki galeriye bakan pencere.
                            room = room.WithRaisedWindow(back, LabBlock.FloorPitch);
                            Add(links, local, GalleryLink(block, floor - 1, row, c, s));
                        }
                        else if (gallery)
                        {
                            room = room.WithEdge(back, EdgeState.Window);
                            Add(links, local, GalleryLink(block, floor, partner, c, s));
                        }

                        Put(rooms, cellKinds, present, local, room, CellKind.Lab);
                        Link(block, floor, links, pieceLocal, pieceEdge, local, doorEdge);

                        ulong h = SiteRandom.Draw(block.Hash, DrawKind + floor * 4096 + local);
                        LabRoomKind kind = kindList[SiteRandom.Pick(h, kindList.Length)];
                        int area = (slotEnds[c][s] - slotStarts[c][s]) * (z1 - z0);
                        kinds[local] = tall ? LabDepartmentCatalog.TallRoomOf(department)
                            : gallery ? LabRoomKind.MonitoringRoom
                            : area >= LabDepartmentCatalog.MinArea(kind) ? kind : kindList[0];
                    }

                    // Süit: aynı sıradaki iki komşu oda ortak yan kenardan kapıyla.
                    for (int s = 0; s + 1 < count; s++)
                    {
                        int a = LabBlock.RoomLocal(row, c, s);
                        int b = LabBlock.RoomLocal(row, c, s + 1);
                        if (!present[a] || !present[b]) continue;

                        ulong h = SiteRandom.Draw(block.Hash, DrawSuite + floor * 4096 + a);
                        if (SiteRandom.Pick(h, 100) >= SuitePercent) continue;

                        rooms[a] = rooms[a].WithEdge(East, EdgeState.Door);
                        rooms[b] = rooms[b].WithEdge(West, EdgeState.Door);
                        Link(block, floor, links, a, East, b, West);
                    }
                }
            }

            // Merdiven çekirdeklerine kapılar.
            for (int k = 0; k < block.StairCount; k++)
            {
                block.GetStairDoor(k, floor, out ulong pieceId, out int pieceEdge);
                Add(links, (int)(pieceId & 0x1FFUL), StairLink(block, k, floor));
            }

            // Mobilya: süit kapıları belli olduktan sonra (yan duvar dolu mu?).
            var pieces = new List<ConvexSolid>();
            for (int local = LabBlock.RoomLocal(0, 0, 0); local < LabBlock.PerFloor; local++)
            {
                if (!present[local] || cellKinds[local] != CellKind.Lab) continue;

                pieces.Clear();
                LabFurniturePlanner.Plan(block.CellId(floor, local), rooms[local], kinds[local], furniture, pieces);
                if (pieces.Count > 0) solids[local] = new List<ConvexSolid>(pieces);
            }

            for (int local = 0; local < LabBlock.PerFloor; local++)
            {
                if (!present[local]) continue;

                PortalLink[] cellLinks = links[local] == null ? null : links[local].ToArray();
                ConvexSolid[] cellSolids = solids[local] == null ? null : solids[local].ToArray();
                byLocal[local] = new StructureCell(block.CellId(floor, local), cellKinds[local], rooms[local], cellSolids, cellLinks);
            }

            return new LabFloor(floor, department, byLocal, kinds, furniture.ToArray());
        }

        /// <summary>Merdiven çekirdeği hücresi: her katta bir kapı (sahanlık 2 × kat).</summary>
        public static StructureCell BuildStair(LabBlock block, int stair)
        {
            var stairLinks = new PortalLink[block.FloorCount];
            for (int f = 0; f < block.FloorCount; f++) stairLinks[f] = StairLink(block, stair, f);

            Stairwell well = CreateStairwell(block, stair);
            return new StructureCell(well.Id, CellKind.StairCore, ToArray(well.Rooms), ToArray(well.Solids), stairLinks);
        }

        /// <summary>Merdiven çekirdeğinin zikzak merdiveni (yerel çerçevesiyle).</summary>
        public static Stairwell CreateStairwell(LabBlock block, int stair)
        {
            int flights = 2 * (block.FloorCount - 1);
            var doors = new int[block.FloorCount];
            for (int f = 0; f < block.FloorCount; f++) doors[f] = 2 * f;

            // Kuzey şeritte batı kenarı güneye (koridora) bakar: yerel +X = +Z, yaw 90. Güney şeritte yaw 270.
            bool north = block.IsStairNorth(stair);
            int yaw = north ? 90 : 270;
            block.GetStairDoor(stair, 0, out ulong pieceId, out int pieceEdge);
            PrismRoom piece = PieceRoom(block, stair);
            PrismRoom template = PrismRoom.CreateRectangle(block.StairId(stair), 0, 0, LabBlock.StairLength / 2,
                LabBlock.StairWidth / 2, yaw, block.TopFloorY, SiteGenerator.CorridorHeight);
            PrismRoom placed = RoomAttach.Attach(piece, pieceEdge, Stairwell.West, template);
            ulong h = SiteRandom.Draw(block.Hash, 7000 + stair);
            return new Stairwell(block.StairId(stair), placed.CenterXMeters, placed.CenterZMeters, yaw,
                LabBlock.StairLength, LabBlock.StairWidth, block.TopFloorY, flights, SiteRandom.Pick(h, 2) == 1, doors);
        }

        // Merdivenin baktığı koridor parçası (kat 0; konumu her katta aynı).
        private static PrismRoom PieceRoom(LabBlock block, int stair)
        {
            int line = block.IsStairNorth(stair) ? block.Nx - 1 : 0;
            int column = block.StairColumn(stair);
            int x0 = block.XStart(2 * column + 1);
            return block.CreateRoom(block.StairId(stair), x0, x0 + LabBlock.StairSlotMeters,
                block.ZStart(1 + 2 * line), block.ZStart(1 + 2 * line) + block.ZSize(1 + 2 * line), block.TopFloorY);
        }

        // Galeri (üst kat, adanın öbür yarısı) ile iki katlı oda (alt kat); ikisi de arka kenarlarından.
        private static PortalLink GalleryLink(LabBlock block, int upperFloor, int tallRow, int column, int slot)
        {
            int galleryRow = block.PartnerRow(tallRow);
            ulong galleryId = block.CellId(upperFloor, LabBlock.RoomLocal(galleryRow, column, slot));
            ulong tallId = block.CellId(upperFloor + 1, LabBlock.RoomLocal(tallRow, column, slot));
            int galleryEdge = LabBlock.BackEdge(galleryRow);
            return new PortalLink(galleryId, galleryEdge, tallId, LabBlock.BackEdge(tallRow),
                DoorId.DefaultState(DoorId.Create(galleryId, galleryEdge)));
        }

        private static PortalLink StairLink(LabBlock block, int stair, int floor)
        {
            block.GetStairDoor(stair, floor, out ulong pieceId, out int pieceEdge);
            return new PortalLink(pieceId, pieceEdge, block.StairId(stair), CellPortal.SlotOf(floor, Stairwell.West),
                DoorId.DefaultState(DoorId.Create(pieceId, pieceEdge)));
        }

        /// <summary>Sıranın Z aralığı (yerel metre).</summary>
        public static void RowRange(LabBlock block, int row, out int z0, out int z1)
        {
            int last = block.Rows - 1;
            if (row == 0 || row == last)
            {
                int index = row == 0 ? 0 : 2 * block.Nx;
                z0 = block.ZStart(index);
                z1 = z0 + block.ZSize(index);
                return;
            }

            // Ada: güney kısmı (tek sıra) hattının üstünde, kuzey kısmı (çift sıra) bir sonraki hattın altında.
            int island = row % 2 == 1 ? row + 1 : row;
            int start = block.ZStart(island);
            int depth = block.ZSize(island);
            int south = (depth - 1) / 2;
            if (row % 2 == 1)
            {
                z0 = start;
                z1 = start + south;
            }
            else
            {
                z0 = start + south + 1;
                z1 = start + depth;
            }
        }

        public static bool IsStairSlot(LabBlock block, int row, int column, int slot)
        {
            if (slot != 0) return false;

            for (int k = 0; k < block.StairCount; k++)
            {
                int stairRow = block.IsStairNorth(k) ? block.Rows - 1 : 0;
                if (stairRow == row && block.StairColumn(k) == column) return true;
            }

            return false;
        }

        private static PrismRoom Rect(LabBlock block, int floor, int local, int xIndex, int zIndex, int floorY) =>
            block.CreateRoom(block.CellId(floor, local), block.XStart(xIndex), block.XStart(xIndex) + block.XSize(xIndex),
                block.ZStart(zIndex), block.ZStart(zIndex) + block.ZSize(zIndex), floorY);

        private static void Put(PrismRoom[] rooms, CellKind[] kinds, bool[] present, int local, PrismRoom room, CellKind kind)
        {
            rooms[local] = room;
            kinds[local] = kind;
            present[local] = true;
        }

        private static void Link(LabBlock block, int floor, List<PortalLink>[] links, int a, int edgeA, int b, int edgeB)
        {
            ulong idA = block.CellId(floor, a);
            var link = new PortalLink(idA, edgeA, block.CellId(floor, b), edgeB, DoorId.DefaultState(DoorId.Create(idA, edgeA)));
            Add(links, a, link);
            Add(links, b, link);
        }

        private static void Add(List<PortalLink>[] links, int local, PortalLink link)
        {
            if (links[local] == null) links[local] = new List<PortalLink>(4);
            links[local].Add(link);
        }

        private static T[] ToArray<T>(IReadOnlyList<T> list)
        {
            var array = new T[list.Count];
            for (int i = 0; i < array.Length; i++) array[i] = list[i];
            return array;
        }
    }
}
