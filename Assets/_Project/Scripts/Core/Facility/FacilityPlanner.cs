using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Lore;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Tesis yerleşiminin kararı (DESIGN.md bölüm 18): kapının ROLÜ ne büyüyeceğini söyler. Sektörde ağaç: ana koridor →
    /// yan koridor → oda → (bazen) destek odası; ana koridorda merkez, iniş ve sektör bağlantıları. Koridor oluşurken
    /// kapılarının rolünü ve arkalarındaki boş parseli belirler; parseli olmayan kapıyı hiç koymaz. Hangi odanın
    /// (prefab ya da gri) geleceği kapı açılınca seçilir. Sektörün alanı, kutusu ve ihtiyaç listesi (yalnızca sayılar)
    /// sektöre ilk kapı açılınca hash(seed, soket) ile verilir. Bütün ölçüler tamsayıdır (1/16 m).
    /// </summary>
    public sealed class FacilityPlanner
    {
        // Ölçüler (1/16 m). Kutular dış sınırdır: duvar 0.25, döşeme 0.5, tavan 0.25 m.
        private const int Low = -8;
        private const int MainHalf = 44;
        private const int MainTop = 68;
        private const int MainMin = 384;
        private const int MainMax = 768;
        private const int MainStart = 32;
        private const int SideHalf = 28;
        private const int SideTop = 52;
        private const int Slot = 128;
        private const int SideMaxSlots = 4;
        private const int StripHalfWidth = SideHalf + Slot;
        private const int EndDepth = 128;
        private const int EndHalf = 64;
        private const int BoxLength = 960;
        private const int BoxHalf = 704;
        private const int BoxTop = 112;
        private const int BoxBelow = 24;
        private const int FloorStep = 128;
        private const int HallLength = 104;
        private const int HallHalf = 52;
        private const int HallTop = 52;
        private const int StairLength = 192;
        private const int StairNarrow = 96;
        private const int StairSquare = 192;
        private const int StairOuter = StairLength + 8;
        private const int StairTop = 60;
        private const int HubDepth = 232;
        private const int HubHalf = 148;
        private const int HubTop = 100;
        private const int LaneHalf = 48;
        private const int LaneTop = 72;
        private const int CheckpointLength = 96;
        private const int LoopReach = 640;
        private const int DeepFlights = 6;
        private const int StubLength = 64;

        // Eşli şeridin uç kapısı (arg): karşısında eşinin uç kapısı olacak; halka eşi büyümeden de kurulabilir.
        private const int PairedEnd = 1;

        // Bekleyen halkanın uzak kapısı (arg): arkası eşin şerididir.
        private const int LoopFar = 2;

        // Eşli şeritlerin uç kapıları arası (iki şerit merkezi arası 2 × StripHalfWidth, eksi iki koridor yarısı).
        private const int PairSpan = 2 * StripHalfWidth - 2 * SideHalf;
        private static readonly int[] Lateral = { 0, 128, -128, 256, -256 };
        private static readonly string[] RoleNames = CreateRoleNames();

        private readonly GrowthEngine engine;
        private readonly FacilityCatalog catalog;
        private readonly LoreGrowthRules rules;
        private readonly List<GridBox> pending = new List<GridBox>();
        private readonly List<GrowthWeight> weights = new List<GrowthWeight>();
        private readonly List<string> order = new List<string>();
        private readonly List<GridBox> boxes = new List<GridBox>();
        private readonly List<Socket> doors = new List<Socket>();
        private readonly List<DoorRole> roles = new List<DoorRole>();
        private readonly List<int> args = new List<int>();
        private readonly List<(int Socket, GridBox Box)> parcels = new List<(int, GridBox)>();
        private readonly List<(ulong Id, int Distance)> ends = new List<(ulong, int)>();

        public FacilityPlanner(GrowthEngine engine, FacilityCatalog catalog, LoreGrowthRules rules)
        {
            this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
            this.catalog = catalog ?? FacilityCatalog.Default;
            this.rules = rules;
        }

        public FacilityCatalog Catalog => catalog;

        /// <summary>Son kararın kapı rolü, sektörü ve kısa açıklaması (HUD).</summary>
        public DoorRole LastRole { get; private set; }
        public FacilitySector LastSector { get; private set; }
        public string LastNote { get; private set; } = string.Empty;

        private FacilityState State => engine.Ledger.Facility;

        // Kararın çerçevesi (tesiste bütün parçalar giriş holünün kapısının çerçevesindedir).
        private GrowthFrame frame;

        /// <summary>Kapının kararı: rolüne göre parça; olmazsa yedekler (kısa koridor, oda, niş); hiçbiri sığmazsa kilit.</summary>
        public LedgerEntry Decide(in GrowthSocket socket, int sequence, string parentTag)
        {
            pending.Clear();
            frame = socket.Frame;
            FacilityState state = State;
            bool known = state.TryGetDoor(socket.Id, out FacilityDoor door);
            bool fromSkeleton = !engine.Ledger.TryGetPiece(socket.CellId, out GrowthPiece parent);
            DoorRole role = known ? door.Role : fromSkeleton ? DoorRole.SectorEntrance : DoorRole.None;
            state.TryGetSector(door.Sector, out FacilitySector sector);
            LastRole = role;
            LastSector = sector;
            LastNote = string.Empty;
            engine.ClearTrace();
            string reason = null;
            LedgerEntry entry = null;
            switch (role)
            {
                case DoorRole.SectorEntrance:
                    entry = sector != null
                        ? MainCorridor(socket, sequence, sector.Plan, sector, 0, parentTag, ref reason)
                        : NewSector(socket, sequence, catalog.Area(catalog.StartAreaId), 0, parentTag, ref reason);
                    break;
                case DoorRole.DeepEntrance:
                    entry = NewSector(socket, sequence, BelowArea(sector), sector?.Id ?? 0, parentTag, ref reason);
                    break;
                case DoorRole.FloorStart:
                    if (sector != null) entry = MainCorridor(socket, sequence, sector.Plan, sector, door.Arg, parentTag, ref reason);
                    break;
                case DoorRole.SideCorridor:
                    if (sector != null) entry = SideCorridor(socket, sequence, sector, door, ref reason);
                    break;
                case DoorRole.CorridorEnd:
                    if (sector != null && door.Arg == LoopFar) entry = PartnerStrip(socket, sequence, sector, ref reason);
                    if (sector != null && entry == null) entry = Loop(socket, sequence, sector, door, ref reason);
                    // Ana koridorun ucuna oda açılmaz (yedekte kısa koridor gelir).
                    if (entry == null && !OnMain(parent)) entry = RoomLike(socket, sequence, sector, door, DoorRole.Room, parentTag, ref reason);
                    break;
                case DoorRole.Room:
                case DoorRole.RoomWithSupport:
                case DoorRole.Support:
                case DoorRole.Hub:
                    entry = RoomLike(socket, sequence, sector, door, role, parentTag, ref reason);
                    break;
                case DoorRole.Landing:
                case DoorRole.DeepLanding:
                    if (sector != null) entry = Hall(socket, sequence, sector, door, ref reason);
                    break;
                case DoorRole.Stair:
                case DoorRole.DeepStair:
                    if (sector != null) entry = Stair(socket, sequence, sector, door, ref reason);
                    break;
                case DoorRole.LowerHall:
                    if (sector != null) entry = LowerHall(socket, sequence, sector, door, ref reason);
                    break;
                case DoorRole.SectorLink:
                    if (sector != null) entry = Link(socket, sequence, sector, parentTag, ref reason);
                    break;
            }

            if (entry != null) return entry;

            pending.Clear();
            engine.SetStage(GrowthStage.Fallback);
            entry = Fallback(socket, sequence, sector, door, parent, ref reason);
            if (entry != null) return entry;

            engine.SetStage(GrowthStage.Locked);
            return LedgerEntry.Locked(sequence, socket.Id, socket.CellId, socket.Slot, reason ?? "uygun parça yok");
        }

        // ---------- Sektör ----------

        private FacilityArea BelowArea(FacilitySector sector)
        {
            if (sector?.Area == null) return null;

            foreach (FacilityAreaLink link in sector.Area.Neighbours)
            {
                FacilityArea area = catalog.Area(link.AreaId);
                if (area != null && area.OnlyBelow && !sector.Area.OnlyBelow && link.Weight > 0) return area;
            }

            return null;
        }

        private LedgerEntry NewSector(in GrowthSocket socket, int sequence, FacilityArea area, ulong parentSector, string parentTag, ref string reason)
        {
            if (area == null)
            {
                reason = "sektörün alanı yok";
                return null;
            }

            FacilityPlacement at = FacilityPlacement.At(socket);
            FacilitySectorPlan plan = PlanSector(socket.Id, area, at, parentSector, ref reason);
            if (plan == null) return null;

            return MainCorridor(socket, sequence, plan, null, 0, parentTag, ref reason, plan);
        }

        // Alan, boy, ihtiyaç listesi ve kutu: hash(seed, soket); kutu girişin önünde, yanlara kaydırılarak denenir.
        private FacilitySectorPlan PlanSector(ulong id, FacilityArea area, in FacilityPlacement at, ulong parent, ref string reason)
        {
            int totalWeight = 0;
            foreach (FacilitySizeClass s in catalog.Sizes) totalWeight += Math.Max(0, s.Weight);
            FacilitySizeClass size = catalog.Sizes[0];
            int roll = totalWeight > 0 ? (int)(engine.Draw(id, HashChannel.FacilitySize, 0) % (ulong)totalWeight) : 0;
            foreach (FacilitySizeClass s in catalog.Sizes)
            {
                if (s.Weight <= 0) continue;
                if (roll < s.Weight)
                {
                    size = s;
                    break;
                }

                roll -= s.Weight;
            }

            int rooms = size.MinRooms + (int)(engine.Draw(id, HashChannel.FacilityRooms, 0) % (ulong)(size.MaxRooms - size.MinRooms + 1));
            rooms = Math.Max(area.MinRooms, Math.Min(area.MaxRooms, rooms));
            LandingKind landing = catalog.LandingFor(area.Id, rooms, 0, out _);
            int floors = landing == LandingKind.None ? 1 : Math.Max(2, (rooms + FacilityCatalog.MaxRoomsPerFloor - 1) / FacilityCatalog.MaxRoomsPerFloor);
            if (floors == 1) rooms = Math.Min(rooms, FacilityCatalog.MaxRoomsPerFloor);
            int support = (rooms * area.SupportPerMille + 500) / 1000;
            bool deep = false;
            foreach (FacilityAreaLink link in area.Neighbours)
            {
                FacilityArea other = catalog.Area(link.AreaId);
                if (other != null && other.OnlyBelow && !area.OnlyBelow && link.Weight > 0)
                {
                    deep = (int)(engine.Draw(id, HashChannel.FacilityDeep, 0) % 1000) < area.DeepPerMille;
                }
            }

            int bottom = -(floors - 1) * FloorStep - BoxBelow;
            foreach (int offset in Lateral)
            {
                GridBox box = at.Map(new GridBox(0, bottom, -BoxHalf + offset, BoxLength, BoxTop, BoxHalf + offset));
                if (!Free(box, null, 0, 0, 0, 0, out reason)) continue;

                return new FacilitySectorPlan(id, area.Id, size.Id, at.Dx, at.Dy, at.Dz, at.Turns, box, rooms, support, size.HasHub,
                    size.Links, floors, landing, deep, parent);
            }

            reason = $"sektör kutusu sığmadı ({reason})";
            return null;
        }

        // ---------- Ana koridor ----------

        private LedgerEntry MainCorridor(in GrowthSocket socket, int sequence, FacilitySectorPlan plan, FacilitySector sector, int floor,
            string parentTag, ref string reason, FacilitySectorPlan created = null)
        {
            FacilityPlacement p = FacilityPlacement.At(socket);
            GridBox box = p.Unmap(plan.Box);
            int maxLength = Math.Min(MainMax, (box.MaxX - StubLength - EndDepth) / 4 * 4);
            int length = -1;
            for (int l = maxLength; l >= MainMin; l -= 64)
            {
                if (!Free(p.Map(new GridBox(0, Low, -MainHalf, l, MainTop, MainHalf)), plan.Box, plan.Id, 0, socket.Id, 0, out reason)) continue;

                length = l;
                break;
            }

            if (length < 0)
            {
                reason = $"ana koridor sığmadı ({reason})";
                return null;
            }

            int mainIndex = pending.Count;
            pending.Add(p.Map(new GridBox(0, Low, -MainHalf, length, MainTop, MainHalf)));
            BeginShape();
            FacilityArea area = catalog.Area(plan.AreaId);
            int rooms = plan.RoomsOnFloor(floor) - (sector?.RoomsAssignedOnFloor(floor) ?? 0);
            int[] cursor = { MainStart, MainStart };
            int limit = length - 32;

            // Sektörler birbirinin kopyası görünmesin: önce hangi yan ve merkez şeritlerden önce mi, hash(sektör, kat).
            ulong look = engine.Draw(plan.Id, HashChannel.FacilityChoice, 1000 + floor);
            sideBias = (look & 1) == 0 ? 1 : -1;
            bool hubFirst = (look & 2) != 0;
            bool wantsHub = floor == 0 && plan.Hub && !(sector?.HubBuilt ?? false);
            if (wantsHub && hubFirst) PlaceHub(p, plan, cursor, limit);

            // 1) İniş (veri satırından): alt katlar için ilk sıralarda.
            if (floor < plan.Floors - 1)
            {
                LandingKind kind = catalog.LandingFor(plan.AreaId, plan.Rooms, floor, out _);
                if (kind != LandingKind.None)
                {
                    int served = kind == LandingKind.SquareShaft ? plan.Floors - 1 - floor : 1;
                    PlaceLanding(p, plan, kind, served, false, cursor, limit);
                }
            }

            // 2) Yan koridorlar: kotalar; 8 ve daha az odalı sektörde tek koridor, yoksa yan yana bir çift.
            if (rooms > 0)
            {
                if (rooms <= 7 || plan.Rooms <= 8)
                {
                    int q = Math.Min(rooms, 2 * SideMaxSlots - 1);
                    PlaceStrips(p, plan, new[] { q }, cursor, limit);
                }
                else
                {
                    int q1 = (rooms + 1) / 2;
                    PlaceStrips(p, plan, new[] { q1, rooms - q1 }, cursor, limit);
                }
            }

            // 3) Merkez (kat 0, orta ve büyük sektör).
            if (wantsHub && !hubFirst) PlaceHub(p, plan, cursor, limit);

            // 4) Derin iniş (en alt kat).
            if (plan.Deep && floor == plan.Floors - 1) PlaceLanding(p, plan, LandingKind.Stairs, 0, true, cursor, limit);

            // 5) Yan bağlantılar (kat 0): şeridi sektör kutusunun kenarına kadar ayrılır.
            int sideLinks = floor == 0 ? plan.Links - 1 : 0;
            for (int i = 0; i < sideLinks; i++)
            {
                PlaceSimple(p, plan, DoorRole.SectorLink, 0, 2 * LaneHalf,
                    (c, side) => new GridBox(c - LaneHalf, Low, side > 0 ? MainHalf : box.MinZ, c + LaneHalf, LaneTop, side > 0 ? box.MaxZ : -MainHalf),
                    cursor, limit);
            }

            // Uç: kat 0'da bağlantı, değilse koridor ucu (halka ya da oda).
            int final = Math.Max(MainMin, Math.Min(length, (Math.Max(cursor[0], cursor[1]) + 32 + 3) / 4 * 4));
            pending[mainIndex] = p.Map(new GridBox(0, Low, -MainHalf, final, MainTop, MainHalf));
            int endDoor = AddDoor(final, 0, SocketFacing.East, DoorRole.CorridorEnd, 0);
            bool endLink = floor == 0 && plan.Links - sideLinks > 0;
            GridBox lane = new GridBox(final, Low, -LaneHalf, box.MaxX, LaneTop, LaneHalf);
            if (endLink && box.MaxX - final >= 64 && Free(p.Map(lane), plan.Box, plan.Id, 0, socket.Id, 0, out _))
            {
                roles[endDoor] = DoorRole.SectorLink;
                AddParcel(endDoor, p.Map(lane));
            }
            else
            {
                // Ana koridorun ucuna oda açılmaz: kısa koridor + oda sığsın.
                GridBox end = new GridBox(final, Low, -EndHalf, final + StubLength + EndDepth, SideTop, EndHalf);
                if (Free(p.Map(end), plan.Box, plan.Id, 0, socket.Id, 0, out _)) AddParcel(endDoor, p.Map(end));
            }

            boxes.Add(new GridBox(0, Low, -MainHalf, final, MainTop, MainHalf));
            FacilityNotes notes = Notes(FacilityPieceKind.MainCorridor, plan.Id, floor);
            notes.NewSector = created;
            LastNote = $"{area?.Name} kat {floor}";
            return Grow(socket, sequence, FacilityTemplates.Main, p, notes, ref reason);
        }

        private void PlaceStrips(in FacilityPlacement p, FacilitySectorPlan plan, int[] quotas, int[] cursor, int limit)
        {
            bool pair = quotas.Length == 2;
            int need = 0;
            foreach (int q in quotas) need = Math.Max(need, q + (pair ? 1 : 0) + 1);
            int slots = Math.Max(2, Math.Min(SideMaxSlots, (need + 1) / 2));
            int depth = slots * Slot + (pair ? 0 : EndDepth);
            int width = quotas.Length * 2 * StripHalfWidth;
            for (int pass = 0; pass < 2; pass++)
            {
                int side = SideOrder(cursor, pass);
                for (int x = cursor[Index(side)]; x + width <= limit; x += 32)
                {
                    var list = new GridBox[quotas.Length];
                    bool ok = true;
                    for (int i = 0; i < quotas.Length && ok; i++)
                    {
                        int c = x + StripHalfWidth + i * 2 * StripHalfWidth;
                        list[i] = p.Map(Side(c, side, StripHalfWidth, depth, SideTop));
                        ok = Free(list[i], plan.Box, plan.Id, 0, 0, 0, out _);
                    }

                    if (!ok) continue;

                    for (int i = 0; i < quotas.Length; i++)
                    {
                        int c = x + StripHalfWidth + i * 2 * StripHalfWidth;
                        int code = 0;
                        if (pair) code = 1 + (int)p.MapFacing(i == 0 ? SocketFacing.East : SocketFacing.West);
                        int d = AddDoor(c, side * MainHalf, side > 0 ? SocketFacing.North : SocketFacing.South, DoorRole.SideCorridor,
                            slots * 10000 + quotas[i] * 10 + code);
                        AddParcel(d, list[i]);
                        pending.Add(list[i]);
                    }

                    cursor[Index(side)] = x + width;
                    return;
                }
            }
        }

        private void PlaceLanding(in FacilityPlacement p, FacilitySectorPlan plan, LandingKind kind, int served, bool deep, int[] cursor, int limit)
        {
            int halfWidth = (kind == LandingKind.SquareShaft ? StairSquare : StairNarrow) / 2 + 4;
            int flights = deep ? DeepFlights : kind == LandingKind.SquareShaft ? 2 * served : 2;
            int width = 2 * Math.Max(HallHalf, halfWidth) + 8;
            for (int pass = 0; pass < 2; pass++)
            {
                int side = SideOrder(cursor, pass);
                for (int x = cursor[Index(side)]; x + width <= limit; x += 32)
                {
                    int c = x + width / 2;
                    GridBox hall = Side(c, side, HallHalf, HallLength, HallTop);
                    GridBox stair = SideAt(c, side, halfWidth, MainHalf + HallLength, StairOuter, -flights * 64 - 8, StairTop);
                    var list = new List<GridBox> { p.Map(hall), p.Map(stair) };
                    for (int k = 1; k <= served; k++)
                    {
                        list.Add(p.Map(new GridBox(hall.MinX, hall.MinY - k * FloorStep, hall.MinZ, hall.MaxX, hall.MaxY - k * FloorStep, hall.MaxZ)));
                    }

                    bool ok = true;
                    for (int i = 0; i < list.Count && ok; i++)
                    {
                        // Derin inişin merdiveni sektör kutusunun altına iner; kutu şartı yalnızca holde.
                        GridBox? inside = deep && i == 1 ? (GridBox?)null : plan.Box;
                        ok = Free(list[i], inside, plan.Id, plan.Id, 0, 0, out _);
                    }

                    if (!ok) continue;

                    int d = AddDoor(c, side * MainHalf, side > 0 ? SocketFacing.North : SocketFacing.South,
                        deep ? DoorRole.DeepLanding : DoorRole.Landing, deep ? flights : (int)kind * 100 + served);
                    foreach (GridBox b in list)
                    {
                        AddParcel(d, b);
                        pending.Add(b);
                    }

                    cursor[Index(side)] = x + width;
                    return;
                }
            }
        }

        private void PlaceSimple(in FacilityPlacement p, FacilitySectorPlan plan, DoorRole role, int arg, int width,
            Func<int, int, GridBox> parcel, int[] cursor, int limit)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                int side = SideOrder(cursor, pass);
                for (int x = cursor[Index(side)]; x + width <= limit; x += 32)
                {
                    int c = x + width / 2;
                    GridBox local = parcel(c, side);
                    if (local.MaxZ - local.MinZ < 64) continue;

                    GridBox world = p.Map(local);
                    bool lane = role == DoorRole.SectorLink;
                    if (!Free(world, lane ? (GridBox?)null : plan.Box, plan.Id, plan.Id, 0, 0, out _)) continue;

                    int d = AddDoor(c, side * MainHalf, side > 0 ? SocketFacing.North : SocketFacing.South, role, arg);
                    AddParcel(d, world);
                    pending.Add(world);
                    cursor[Index(side)] = x + width;
                    return;
                }
            }
        }

        // Ana koridorun yan duvarından dışarı (side +1: +Z) uzanan kutu: c merkez, halfWidth yarı genişlik.
        private static GridBox Side(int c, int side, int halfWidth, int depth, int top) =>
            SideAt(c, side, halfWidth, MainHalf, depth, Low, top);

        private static GridBox SideAt(int c, int side, int halfWidth, int from, int depth, int bottom, int top) => side > 0
            ? new GridBox(c - halfWidth, bottom, from, c + halfWidth, top, from + depth)
            : new GridBox(c - halfWidth, bottom, -from - depth, c + halfWidth, top, -from);

        private void PlaceHub(in FacilityPlacement p, FacilitySectorPlan plan, int[] cursor, int limit) =>
            PlaceSimple(p, plan, DoorRole.Hub, 0, 2 * HubHalf + 8, (c, side) => Side(c, side, HubHalf, HubDepth, HubTop), cursor, limit);

        // Eşit doluluktaki yanlardan önce denenecek olan (+1 ya da -1; sektör ve kata göre).
        private int sideBias = 1;

        private int SideOrder(int[] cursor, int pass)
        {
            int first = cursor[1] < cursor[0] ? -1 : cursor[0] < cursor[1] ? 1 : sideBias;
            return pass == 0 ? first : -first;
        }

        private static int Index(int side) => side > 0 ? 0 : 1;

        // ---------- Yan koridor ----------

        // from: verilirse şerit ana koridordaki kapısının (from) yerine kurulur ve ucundaki kapısından (eşinin halkasından)
        // girilir; aynı parça, aynı veriden (kapının arg'ı). Ana koridordaki kapı sonra kural (a) ile bağlanır.
        private LedgerEntry SideCorridor(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, ref string reason,
            ulong otherOwner = 0, GrowthSocket? from = null)
        {
            FacilityPlacement p = FacilityPlacement.At(from ?? socket);
            FacilitySectorPlan plan = sector.Plan;
            int slots = Math.Max(2, Math.Min(SideMaxSlots, door.Arg / 10000));
            int quota = door.Arg / 10 % 1000;
            int code = door.Arg % 10;
            bool paired = code > 0;
            int partner = paired && p.UnmapFacing((SocketFacing)(code - 1)) == SocketFacing.South ? -1 : 1;
            int length = slots * Slot;
            GridBox body = new GridBox(0, Low, -SideHalf, length, SideTop, SideHalf);
            if (!Free(p.Map(body), plan.Box, plan.Id, 0, socket.Id, otherOwner, out reason))
            {
                reason = $"yan koridor sığmadı ({reason})";
                return null;
            }

            pending.Add(p.Map(body));
            BeginShape();
            int allowed = Math.Min(quota, sector.RoomsLeftOnFloor(door.Floor));
            int placed = 0, supports = 0;
            var used = new bool[slots, 2];
            if (paired)
            {
                used[slots - 1, Index(partner)] = true;
                GridBox endSlot = SlotBox(slots - 1, partner, 1);
                int e = AddDoor((slots - 1) * Slot + Slot / 2, partner * SideHalf, partner > 0 ? SocketFacing.North : SocketFacing.South,
                    DoorRole.CorridorEnd, PairedEnd);
                if (Free(p.Map(endSlot), plan.Box, plan.Id, 0, socket.Id, otherOwner, out _))
                {
                    AddParcel(e, p.Map(endSlot));
                    pending.Add(p.Map(endSlot));
                }
            }

            for (int k = 0; k < slots && placed < allowed; k++)
            {
                for (int pass = 0; pass < 2 && placed < allowed; pass++)
                {
                    int side = pass == 0 ? -partner : partner;
                    if (used[k, Index(side)]) continue;

                    int ordinal = sector.RoomsAssigned + placed;
                    int j = sector.SupportAssigned + supports;
                    bool wantSupport = j < plan.Support && ordinal >= SupportOrdinal(plan, j) && k + 1 < slots && !used[k + 1, Index(side)];
                    GridBox two = SlotBox(k, side, 2);
                    if (wantSupport && Free(p.Map(two), plan.Box, plan.Id, 0, socket.Id, otherOwner, out _))
                    {
                        int d = AddDoor(k * Slot + Slot / 2, side * SideHalf, side > 0 ? SocketFacing.North : SocketFacing.South,
                            DoorRole.RoomWithSupport, 0);
                        AddParcel(d, p.Map(two));
                        pending.Add(p.Map(two));
                        used[k, Index(side)] = used[k + 1, Index(side)] = true;
                        placed++;
                        supports++;
                        continue;
                    }

                    GridBox one = SlotBox(k, side, 1);
                    if (!Free(p.Map(one), plan.Box, plan.Id, 0, socket.Id, otherOwner, out _)) continue;

                    int r = AddDoor(k * Slot + Slot / 2, side * SideHalf, side > 0 ? SocketFacing.North : SocketFacing.South, DoorRole.Room, 0);
                    AddParcel(r, p.Map(one));
                    pending.Add(p.Map(one));
                    used[k, Index(side)] = true;
                    placed++;
                }
            }

            if (!paired)
            {
                int e = AddDoor(length, 0, SocketFacing.East, DoorRole.CorridorEnd, 0);
                GridBox end = new GridBox(length, Low, -EndHalf, length + EndDepth, SideTop, EndHalf);
                if (Free(p.Map(end), plan.Box, plan.Id, 0, socket.Id, otherOwner, out _)) AddParcel(e, p.Map(end));
            }

            boxes.Add(body);
            LastNote = $"{placed} oda kapısı, {supports} destekli";
            FacilityNotes sideNotes = Notes(FacilityPieceKind.SideCorridor, plan.Id, door.Floor);

            // Uçtan girildiyse ana koridordaki kapının parseli de kalkar (parça artık orada).
            sideNotes.Target = otherOwner;
            return Grow(socket, sequence, FacilityTemplates.Side, p, sideNotes, ref reason, from.HasValue && paired ? 1 : 0);
        }

        // Yan koridorun k. yuvası (side: +Z ya da -Z; count: 1 ya da destekle 2 yuva).
        private static GridBox SlotBox(int k, int side, int count) => side > 0
            ? new GridBox(k * Slot, Low, SideHalf, (k + count) * Slot, SideTop, SideHalf + Slot)
            : new GridBox(k * Slot, Low, -SideHalf - Slot, (k + count) * Slot, SideTop, -SideHalf);

        /// <summary>Destek odalarının sırası: oda listesinin ortasına (dörtte birden dörtte üçe) eşit aralıkla.</summary>
        public static int SupportOrdinal(FacilitySectorPlan plan, int index) =>
            plan.Rooms / 4 + (2 * index + 1) * plan.Rooms / (4 * Math.Max(1, plan.Support));

        // ---------- Halka ----------

        private LedgerEntry Loop(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, ref string reason)
        {
            FacilityPlacement p = FacilityPlacement.At(socket);
            ends.Clear();
            foreach (ulong id in State.EndsOf(sector.Id, door.Floor))
            {
                if (id == socket.Id || engine.Ledger.TryGetEntry(id, out _) || !engine.Ledger.TryGetExit(id, out GrowthSocket target)) continue;
                if (target.LocalY != socket.LocalY) continue;

                int distance = Math.Abs(target.LocalX - socket.LocalX) + Math.Abs(target.LocalZ - socket.LocalZ);
                if (distance <= LoopReach) ends.Add((id, distance));
            }

            ends.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Id.CompareTo(b.Id));
            foreach ((ulong id, int _) in ends)
            {
                engine.Ledger.TryGetExit(id, out GrowthSocket target);
                p.UnmapPoint(target.LocalX, target.LocalZ, out int ux, out int uz);
                SocketFacing facing = p.UnmapFacing(target.Facing);
                BeginShape();
                if (facing == SocketFacing.West && uz == 0 && ux >= 64)
                {
                    boxes.Add(new GridBox(0, Low, -SideHalf, ux, SideTop, SideHalf));
                    AddDoor(ux, 0, SocketFacing.East, DoorRole.None, 0);
                }
                else if ((facing == SocketFacing.South && uz >= SideHalf + 64 || facing == SocketFacing.North && uz <= -SideHalf - 64) &&
                         ux >= 64)
                {
                    int s = uz > 0 ? 1 : -1;
                    boxes.Add(new GridBox(0, Low, -SideHalf, ux + SideHalf, SideTop, SideHalf));
                    boxes.Add(s > 0
                        ? new GridBox(ux - SideHalf, Low, SideHalf, ux + SideHalf, SideTop, uz)
                        : new GridBox(ux - SideHalf, Low, uz, ux + SideHalf, SideTop, -SideHalf));
                    AddDoor(ux, uz, s > 0 ? SocketFacing.North : SocketFacing.South, DoorRole.None, 0);
                    doors.Add(FacilityLayoutTemplate.Door(ux, 0, s * SideHalf, s > 0 ? SocketFacing.North : SocketFacing.South));
                    doors.Add(FacilityLayoutTemplate.Door(ux, 0, s * SideHalf, s > 0 ? SocketFacing.South : SocketFacing.North));
                }
                else
                {
                    continue;
                }

                bool ok = true;
                foreach (GridBox b in boxes)
                {
                    if (!Free(p.Map(b), sector.Plan.Box, sector.Id, 0, socket.Id, id, out reason))
                    {
                        ok = false;
                        break;
                    }
                }

                if (!ok) continue;

                LastNote = "halka";
                FacilityNotes notes = Notes(FacilityPieceKind.Loop, sector.Id, door.Floor);
                notes.Target = id;
                return Grow(socket, sequence, FacilityTemplates.Loop, p, notes, ref reason);
            }

            return door.Arg == PairedEnd ? PairedLoop(socket, sequence, sector, door, p, ref reason) : null;
        }

        // Eşi henüz büyümemiş eşli şeridin ucu: düz halka parçası eşin ayrılmış son yuvasına (orada oda yoktur) kadar
        // uzanır; ucundaki kapı, eşi büyüyünce onun uç kapısıyla tam karşı karşıya gelir (kural a ile bağlanır).
        private LedgerEntry PairedLoop(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, in FacilityPlacement p,
            ref string reason)
        {
            ulong partner = PartnerStripDoor(socket, p);
            BeginShape();
            boxes.Add(new GridBox(0, Low, -SideHalf, PairSpan, SideTop, SideHalf));
            AddDoor(PairSpan, 0, SocketFacing.East, DoorRole.CorridorEnd, LoopFar);
            if (!Free(p.Map(boxes[0]), sector.Plan.Box, sector.Id, 0, socket.Id, partner, out reason)) return null;

            LastNote = "halka (eşi bekliyor)";
            return Grow(socket, sequence, FacilityTemplates.Loop, p, Notes(FacilityPieceKind.Loop, sector.Id, door.Floor), ref reason);
        }

        // Bekleyen halkanın uzak kapısı açıldı: arkası eşin şerididir (ana koridordaki kapısı hâlâ açılmamışsa).
        private LedgerEntry PartnerStrip(in GrowthSocket socket, int sequence, FacilitySector sector, ref string reason)
        {
            if (!engine.Ledger.TryGetPiece(socket.CellId, out GrowthPiece loop)) return null;
            if (!engine.Ledger.TryGetExit(loop.Entry.SocketId, out GrowthSocket stripEnd)) return null;

            ulong partner = PartnerStripDoor(stripEnd, FacilityPlacement.At(stripEnd));
            if (partner == 0 || engine.Ledger.TryGetEntry(partner, out _) || !engine.Ledger.TryGetExit(partner, out GrowthSocket door) ||
                !State.TryGetDoor(partner, out FacilityDoor role))
            {
                return null;
            }

            LedgerEntry entry = SideCorridor(socket, sequence, sector, role, ref reason, partner, door);
            if (entry == null) return null;

            // Şeridin uç kapısı açılan kapının tam karşısında olmalı (yapı gereği; değilse büyütülmez).
            GrowthSocket[] built = new GrowthPiece(engine.Ledger.Pieces.Count, entry, engine.Catalog.TryGet(entry.TemplateId, out IGrowthTemplate t) ? t : null).Sockets;
            if (!socket.Faces(built[entry.EntrySocket]))
            {
                reason = "eş şerit hizalı değil";
                return null;
            }

            LastNote = "eş şerit (halkanın ucundan)";
            return entry;
        }

        // Eş şeridin ana koridordaki (açılmamış) kapısı: aynı ana koridorda, bu şeridin girişinden PairSpan + 2 SideHalf ötede.
        private ulong PartnerStripDoor(in GrowthSocket socket, in FacilityPlacement p)
        {
            if (!engine.Ledger.TryGetPiece(socket.CellId, out GrowthPiece strip) || strip.Parent == null) return 0;

            GrowthSocket entry = strip.Sockets[strip.Entry.EntrySocket];
            p.MapPoint(PairSpan + 2 * SideHalf, 0, out int wx, out int wz);
            int ex = entry.LocalX + (wx - p.Dx), ez = entry.LocalZ + (wz - p.Dz);
            foreach (GrowthSocket s in strip.Parent.Sockets)
            {
                if (s.LocalX == ex && s.LocalZ == ez && s.LocalY == entry.LocalY && State.TryGetDoor(s.Id, out FacilityDoor d) &&
                    d.Role == DoorRole.SideCorridor)
                {
                    return s.Id;
                }
            }

            return 0;
        }

        // ---------- Odalar (prefab ya da gri) ----------

        private LedgerEntry RoomLike(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, DoorRole role,
            string parentTag, ref string reason)
        {
            weights.Clear();
            string grey, moduleRole;
            int moduleDoors = 1;
            FacilityPieceKind kind = FacilityPieceKind.Room;
            switch (role)
            {
                case DoorRole.RoomWithSupport:
                    grey = FacilityTemplates.RoomWithSupport;
                    moduleRole = FacilityModules.RoleRoom;
                    moduleDoors = 2;
                    break;
                case DoorRole.Support:
                    grey = FacilityTemplates.Support;
                    moduleRole = FacilityModules.RoleSupport;
                    kind = FacilityPieceKind.Support;
                    break;
                case DoorRole.Hub:
                    grey = FacilityTemplates.Hub;
                    moduleRole = FacilityModules.RoleHub;
                    kind = FacilityPieceKind.Hub;
                    break;
                default:
                    grey = FacilityTemplates.Room;
                    moduleRole = FacilityModules.RoleRoom;
                    break;
            }

            // Gri şablon ve alanına/rolüne uyan hazır modül binde 1000; kurallar modülü ModuleWeightPerMille ile çarpar
            // (prefab varsa çoğunlukla o gelir).
            int moduleWeight = LoreRule.PerMille;
            weights.Add(new GrowthWeight(grey, LoreRule.PerMille));
            string areaId = sector?.Area?.Id;
            foreach (IGrowthTemplate template in engine.Catalog.Templates)
            {
                ModuleDefinition module = LoreGrowthRules.ModuleOf(template);
                if (module == null || areaId == null) continue;
                if (FacilityModules.AreaOf(module) != areaId || FacilityModules.RoleOf(module) != moduleRole) continue;
                if (DoorCount(template.GetVersion(0)) != moduleDoors) continue;
                if (sector.Modules.TryGetValue(module.Id, out int count) && count >= module.MaxPerSite) continue;

                weights.Add(new GrowthWeight(template.Id, moduleWeight));
            }

            GrowthQuery query = Query(socket, door, sector, sector?.Area, parentTag);
            ApplyRules(query, socket.Id);
            State.TryGetParcel(socket.Id, out GridBox[] parcel);
            foreach (string id in order)
            {
                if (!engine.Catalog.TryGet(id, out IGrowthTemplate template)) continue;

                int count = template.VersionCount;
                int first = (int)(engine.Draw(socket.Id, HashChannel.GrowthVersion, sequence) % (ulong)count);
                for (int k = 0; k < count; k++)
                {
                    int version = (first + k) % count;
                    LedgerEntry entry = TryRoom(socket, sequence, sector, door, template, version, parcel, kind, role, ref reason);
                    if (entry != null) return entry;
                }
            }

            return null;
        }

        private LedgerEntry TryRoom(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, IGrowthTemplate template,
            int version, GridBox[] parcel, FacilityPieceKind kind, DoorRole role, ref string reason)
        {
            GrowthShape shape = template.GetVersion(version);
            int e = EntryOf(shape);
            if (e < 0) return null;

            Socket q = shape.Sockets[e];
            int turns = ((int)Socket.Opposite(socket.Facing) - (int)q.Facing + 4) % 4;
            SocketPiece.Rotate(q.X, q.Z, turns, out int qx, out int qz);
            int dx = socket.LocalX - qx, dy = socket.LocalY - q.Y, dz = socket.LocalZ - qz;
            GridBox? inside = sector?.Plan.Box;
            foreach (GridBox local in shape.Boxes)
            {
                GridBox world = local.Placed(turns, dx, dy, dz);
                if (parcel != null && !InsideAny(parcel, world))
                {
                    reason = $"{template.Name}: parsele sığmadı";
                    return null;
                }

                if (!Free(world, inside, sector?.Id ?? 0, 0, socket.Id, 0, out string why))
                {
                    reason = $"{template.Name}: {why}";
                    return null;
                }
            }

            FacilityNotes notes = new FacilityNotes
            {
                Kind = kind, Sector = sector?.Id ?? 0, Floor = door.Floor,
                Roles = new DoorRole[shape.Sockets.Count], Args = new int[shape.Sockets.Count],
            };
            if (role == DoorRole.RoomWithSupport)
            {
                for (int i = 0; i < shape.Sockets.Count; i++)
                {
                    Socket x = shape.Sockets[i];
                    if (i == e || x.Type != SocketTypeCatalog.Door || (int)x.Facing > 3) continue;

                    SocketPiece.Rotate(x.X, x.Z, turns, out int sx, out int sz);
                    var at = FacilityPlacement.At(sx + dx, x.Y + dy, sz + dz, Socket.Rotate(x.Facing, turns));
                    GridBox support = at.Map(new GridBox(0, Low, -48, Slot, SideTop, 48));
                    if (parcel != null && !InsideAny(parcel, support) || !Free(support, inside, sector?.Id ?? 0, 0, socket.Id, 0, out _))
                    {
                        reason = $"{template.Name}: destek odasına yer yok";
                        return null;
                    }

                    notes.Roles[i] = DoorRole.Support;
                    notes.Parcels.Add((i, support));
                }
            }

            LastNote = template.Name;
            var entry = LedgerEntry.Grown(sequence, socket, template.Id, version, turns, dx, dy, dz, e, null, notes.ToText());
            return engine.Prepare(entry, template, out reason) ? entry : null;
        }

        // ---------- İniş ----------

        private LedgerEntry Hall(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, ref string reason)
        {
            if (!State.TryGetParcel(socket.Id, out GridBox[] parcel) || parcel.Length < 2)
            {
                reason = "iniş parseli yok";
                return null;
            }

            FacilityPlacement p = FacilityPlacement.At(socket);
            GridBox hall = new GridBox(0, Low, -HallHalf, HallLength, HallTop, HallHalf);
            if (!InsideAny(parcel, p.Map(hall)) || !Free(p.Map(hall), sector.Plan.Box, sector.Id, 0, socket.Id, 0, out reason)) return null;

            if (!engine.Catalog.TryGet(FacilityTemplates.Hall, out IGrowthTemplate template)) return null;

            var notes = new FacilityNotes
            {
                Kind = FacilityPieceKind.Hall, Sector = sector.Id, Floor = door.Floor,
                Roles = new[] { DoorRole.None, door.Role == DoorRole.DeepLanding ? DoorRole.DeepStair : DoorRole.Stair },
                Args = new[] { 0, door.Arg },
            };
            for (int i = 1; i < parcel.Length; i++) notes.Parcels.Add((1, parcel[i]));
            LastNote = door.Role == DoorRole.DeepLanding ? "derin iniş holü" : "iniş holü";
            var entry = LedgerEntry.Grown(sequence, socket, template.Id, 0, p.Turns, p.Dx, p.Dy, p.Dz, 0, null, notes.ToText());
            return engine.Prepare(entry, template, out reason) ? entry : null;
        }

        private LedgerEntry Stair(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, ref string reason)
        {
            State.TryGetParcel(socket.Id, out GridBox[] parcel);
            bool deep = door.Role == DoorRole.DeepStair;
            var kind = (LandingKind)(door.Arg / 100);
            int served = deep ? 1 : Math.Max(1, door.Arg % 100);
            int width = !deep && kind == LandingKind.SquareShaft ? StairSquare : StairNarrow;
            int flights = deep ? door.Arg : kind == LandingKind.SquareShaft ? 2 * served : 2;
            var landings = new List<int> { 0 };
            if (deep) landings.Add(flights);
            else for (int k = 1; k <= served; k++) landings.Add(2 * k);

            string layout = FacilityStairTemplate.Write(StairLength, width, flights, landings);
            if (!engine.Catalog.TryGet(FacilityTemplates.Stair, out IGrowthTemplate template)) return null;

            GrowthShape shape = ((ILayoutTemplate)template).Build(layout);
            FacilityPlacement p = FacilityPlacement.At(socket);
            GridBox world = p.Map(shape.Boxes[0]);
            if (parcel != null && parcel.Length > 0 && !FacilityState.Contains(parcel[0], world))
            {
                reason = "merdiven parsele sığmadı";
                return null;
            }

            if (!Free(world, deep ? (GridBox?)null : sector.Plan.Box, sector.Id, sector.Id, socket.Id, 0, out reason)) return null;

            var notes = new FacilityNotes
            {
                Kind = FacilityPieceKind.Stair, Sector = sector.Id, Floor = door.Floor,
                Roles = new DoorRole[shape.Sockets.Count], Args = new int[shape.Sockets.Count],
            };
            for (int i = 1; i < shape.Sockets.Count; i++)
            {
                notes.Roles[i] = deep ? DoorRole.DeepEntrance : DoorRole.LowerHall;
                notes.Args[i] = door.Floor + i;
                if (!deep && parcel != null && i < parcel.Length) notes.Parcels.Add((i, parcel[i]));
            }

            LastNote = deep ? "Eski Tesis'e derin iniş" : kind == LandingKind.SquareShaft ? $"kare şaft ({served + 1} kat)" : "merdiven";
            var entry = LedgerEntry.Grown(sequence, socket, template.Id, 0, p.Turns, p.Dx, p.Dy, p.Dz, 0, layout, notes.ToText());
            return engine.Prepare(entry, template, out reason) ? entry : null;
        }

        private LedgerEntry LowerHall(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, ref string reason)
        {
            if (!engine.Catalog.TryGet(FacilityTemplates.HallTurn, out IGrowthTemplate template)) return null;

            State.TryGetParcel(socket.Id, out GridBox[] parcel);
            FacilityPlacement p = FacilityPlacement.At(socket);
            SocketFacing axis = Socket.Rotate(SocketFacing.East, sector.Plan.Turns);
            for (int v = 0; v < template.VersionCount; v++)
            {
                GrowthShape shape = template.GetVersion(v);
                if (p.MapFacing(shape.Sockets[1].Facing) != axis) continue;

                GridBox world = p.Map(shape.Boxes[0]);
                if (parcel != null && !InsideAny(parcel, world)) continue;
                if (!Free(world, sector.Plan.Box, sector.Id, 0, socket.Id, 0, out reason)) continue;

                var notes = new FacilityNotes
                {
                    Kind = FacilityPieceKind.Hall, Sector = sector.Id, Floor = door.Arg,
                    Roles = new[] { DoorRole.None, DoorRole.FloorStart }, Args = new[] { 0, door.Arg },
                };
                LastNote = $"kat {door.Arg} holü";
                var entry = LedgerEntry.Grown(sequence, socket, template.Id, v, p.Turns, p.Dx, p.Dy, p.Dz, 0, null, notes.ToText());
                return engine.Prepare(entry, template, out reason) ? entry : null;
            }

            reason = reason ?? "alt kat holü sığmadı";
            return null;
        }

        // ---------- Sektör bağlantısı ----------

        private LedgerEntry Link(in GrowthSocket socket, int sequence, FacilitySector source, string parentTag, ref string reason)
        {
            FacilityArea from = source.Area;
            FacilityArea to = PickNeighbour(socket.Id, from);
            if (to == null)
            {
                reason = "komşu alan yok";
                return null;
            }

            FacilityPlacement p = FacilityPlacement.At(socket);
            State.TryGetParcel(socket.Id, out GridBox[] lane);
            int laneDepth = 0;
            if (lane != null && lane.Length > 0) laneDepth = Math.Max(0, p.Unmap(lane[0]).MaxX);
            bool checkpoint = to.Access > from.Access;

            GrowthQuery query = new GrowthQuery(0, parentTag, socket.Type, 1, null, to.Id, to.Access, from.Id, from.Access,
                RoleNames[(int)DoorRole.SectorLink], 0, 0);
            weights.Clear();
            ApplyRules(query, socket.Id);

            // Türler: iki uç da izinli olmalı; sıra ağırlıklı hash.
            var types = new List<FacilityLinkType>();
            int total = 0;
            foreach (FacilityLinkType t in catalog.LinkTypes)
            {
                if (!t.Allows(from.Id) || !t.Allows(to.Id) || t.Weight <= 0) continue;

                types.Add(t);
                total += t.Weight;
            }

            for (int k = 0; types.Count > 0; k++)
            {
                int roll = (int)(engine.Draw(socket.Id, HashChannel.FacilityLink, k) % (ulong)total);
                int pick = 0;
                while (roll >= types[pick].Weight)
                {
                    roll -= types[pick].Weight;
                    pick++;
                }

                FacilityLinkType type = types[pick];
                total -= type.Weight;
                types.RemoveAt(pick);
                LedgerEntry entry = TryLink(socket, sequence, source, to, type, p, laneDepth, checkpoint, ref reason);
                if (entry != null) return entry;
            }

            return null;
        }

        private LedgerEntry TryLink(in GrowthSocket socket, int sequence, FacilitySector source, FacilityArea to, FacilityLinkType type,
            in FacilityPlacement p, int laneDepth, bool checkpoint, ref string reason)
        {
            int half = (int)Math.Round((type.InnerWidthMeters + 0.5) * 8.0) / 4 * 4;
            int top = (int)Math.Round(type.InnerHeightMeters * 16.0) + 4;
            int span = (type.MaxLengthMeters - type.MinLengthMeters) / 4 + 1;
            int start = type.MinLengthMeters + (int)(engine.Draw(socket.Id, HashChannel.FacilityLength, 0) % (ulong)span) * 4;
            int[] lengths = { start, (type.MinLengthMeters + type.MaxLengthMeters) / 2, type.MinLengthMeters, type.MaxLengthMeters };
            foreach (int meters in lengths)
            {
                int length = laneDepth + meters * 16;
                BeginShape();
                if (checkpoint)
                {
                    boxes.Add(new GridBox(0, Low, -half, CheckpointLength, top, half));
                    boxes.Add(new GridBox(CheckpointLength, Low, -half, length, top, half));
                }
                else
                {
                    boxes.Add(new GridBox(0, Low, -half, length, top, half));
                }

                int end = AddDoor(length, 0, SocketFacing.East, DoorRole.SectorEntrance, 0);
                if (checkpoint)
                {
                    doors.Add(FacilityLayoutTemplate.Door(CheckpointLength, 0, 0, SocketFacing.East));
                    doors.Add(FacilityLayoutTemplate.Door(CheckpointLength, 0, 0, SocketFacing.West));
                }

                pending.Clear();
                bool ok = true;
                foreach (GridBox b in boxes)
                {
                    if (!Free(p.Map(b), null, 0, source.Id, socket.Id, 0, out reason))
                    {
                        ok = false;
                        break;
                    }

                    pending.Add(p.Map(b));
                }

                if (!ok) continue;

                p.MapPoint(length, 0, out int ex, out int ez);
                var at = new FacilityPlacement(p.Turns, ex, socket.LocalY, ez);
                FacilitySectorPlan plan = PlanSector(socket.Id, to, at, source.Id, ref reason);
                if (plan == null) continue;

                FacilityNotes notes = Notes(FacilityPieceKind.Link, source.Id, 0);
                notes.Checkpoint = checkpoint;
                notes.Target = plan.Id;
                notes.NewSector = plan;
                LastNote = $"{type.Name} → {to.Name}{(checkpoint ? " (kontrol noktası)" : string.Empty)}";
                return Grow(socket, sequence, FacilityTemplates.Link, p, notes, ref reason);
            }

            return null;
        }

        private FacilityArea PickNeighbour(ulong id, FacilityArea from)
        {
            int total = 0;
            foreach (FacilityAreaLink link in from.Neighbours)
            {
                FacilityArea area = catalog.Area(link.AreaId);
                if (FacilityCatalog.IsHorizontal(from, area)) total += Math.Max(0, link.Weight);
            }

            if (total <= 0) return null;

            int roll = (int)(engine.Draw(id, HashChannel.FacilityArea, 0) % (ulong)total);
            foreach (FacilityAreaLink link in from.Neighbours)
            {
                FacilityArea area = catalog.Area(link.AreaId);
                if (!FacilityCatalog.IsHorizontal(from, area) || link.Weight <= 0) continue;
                if (roll < link.Weight) return area;

                roll -= link.Weight;
            }

            return null;
        }

        // ---------- Yedekler ----------

        private LedgerEntry Fallback(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, GrowthPiece parent,
            ref string reason)
        {
            // Ana koridora küçük oda doğrudan açılmaz: önce kısa koridor (ucu koridor ucu olur).
            bool onMain = OnMain(parent);
            GridBox? inside = sector?.Plan.Box;
            ulong own = sector?.Id ?? 0;
            FacilityPlacement p = FacilityPlacement.At(socket);
            if (onMain || door.Role == DoorRole.SectorLink)
            {
                BeginShape();
                boxes.Add(new GridBox(0, Low, -SideHalf, StubLength, SideTop, SideHalf));
                int e = AddDoor(StubLength, 0, SocketFacing.East, DoorRole.CorridorEnd, 0);
                GridBox end = new GridBox(StubLength, Low, -EndHalf, StubLength + EndDepth, SideTop, EndHalf);
                if (Free(p.Map(boxes[0]), null, own, own, socket.Id, 0, out reason))
                {
                    if (Free(p.Map(end), null, own, own, socket.Id, 0, out _)) AddParcel(e, p.Map(end));
                    LastNote = "kısa koridor (yedek)";
                    return Grow(socket, sequence, FacilityTemplates.Stub, p, Notes(FacilityPieceKind.Stub, own, door.Floor), ref reason);
                }
            }
            else if (engine.Catalog.TryGet(FacilityTemplates.Room, out IGrowthTemplate room))
            {
                for (int v = 0; v < room.VersionCount; v++)
                {
                    LedgerEntry entry = TryRoom(socket, sequence, sector, door, room, v, null, FacilityPieceKind.Room, DoorRole.Room, ref reason);
                    if (entry != null) return entry;
                }
            }

            if (engine.Catalog.TryGet(FacilityTemplates.Alcove, out IGrowthTemplate alcove))
            {
                LedgerEntry entry = TryRoom(socket, sequence, sector, door, alcove, 0, null, FacilityPieceKind.Alcove, DoorRole.Room, ref reason);
                if (entry != null) return entry;

                // Sektör kutusu dışında kalan kapı: kutusuz dene.
                if (inside != null)
                {
                    entry = TryRoom(socket, sequence, null, door, alcove, 0, null, FacilityPieceKind.Alcove, DoorRole.Room, ref reason);
                    if (entry != null) return entry;
                }
            }

            return null;
        }

        // ---------- Ortak ----------

        private bool OnMain(GrowthPiece piece) =>
            piece != null && State.TryGetPiece(piece.Index, out FacilityPieceInfo info) && info.Kind == FacilityPieceKind.MainCorridor;

        private GrowthQuery Query(in GrowthSocket socket, FacilityDoor door, FacilitySector sector, FacilityArea area, string parentTag)
        {
            GrowthQuery basic = engine.QueryOf(socket, parentTag);
            FacilityArea parentArea = area;
            if (engine.Ledger.TryGetPiece(socket.CellId, out GrowthPiece piece) && State.TryGetPiece(piece.Index, out FacilityPieceInfo info) &&
                State.TryGetSector(info.Sector, out FacilitySector parentSector))
            {
                parentArea = parentSector.Area;
            }

            return new GrowthQuery(basic.DepthMeters, parentTag, socket.Type, basic.SkeletonDistance, basic.Path, area?.Id, area?.Access ?? 0,
                parentArea?.Id, parentArea?.Access ?? 0, RoleNames[Math.Max(0, Math.Min(RoleNames.Length - 1, (int)door.Role))], door.Floor,
                sector?.Plan.Rooms ?? 0);
        }

        private void ApplyRules(in GrowthQuery query, ulong socketId)
        {
            if (rules != null) rules.Apply(query, weights);
            engine.Trace(query, rules?.Applied, rules?.Relaxed);
            engine.WeightedOrder(socketId, weights, order, HashChannel.FacilityChoice);
        }

        private void BeginShape()
        {
            boxes.Clear();
            doors.Clear();
            roles.Clear();
            args.Clear();
            parcels.Clear();
            doors.Add(FacilityLayoutTemplate.Door(0, 0, 0, SocketFacing.West));
            roles.Add(DoorRole.None);
            args.Add(0);
        }

        private int AddDoor(int x, int z, SocketFacing facing, DoorRole role, int arg)
        {
            doors.Add(FacilityLayoutTemplate.Door(x, 0, z, facing));
            roles.Add(role);
            args.Add(arg);
            return roles.Count - 1;
        }

        private void AddParcel(int socket, in GridBox box) => parcels.Add((socket, box));

        private FacilityNotes Notes(FacilityPieceKind kind, ulong sector, int floor)
        {
            var notes = new FacilityNotes { Kind = kind, Sector = sector, Floor = floor, Roles = roles.ToArray(), Args = args.ToArray() };
            notes.Parcels.AddRange(parcels);
            return notes;
        }

        // Yerleşim metniyle parça: biçim kurulur, kayda yazmadan önce denetlenir.
        private LedgerEntry Grow(in GrowthSocket socket, int sequence, string templateId, in FacilityPlacement p, FacilityNotes notes, ref string reason,
            int entrySocket = 0)
        {
            if (!engine.Catalog.TryGet(templateId, out IGrowthTemplate template) || !(template is ILayoutTemplate layout))
            {
                reason = $"şablon yok: {templateId}";
                return null;
            }

            string text = FacilityLayoutTemplate.Write(boxes, doors);
            try
            {
                layout.Build(text);
            }
            catch (ArgumentException exception)
            {
                engine.Report($"Tesis parçası kurulamadı ({templateId}): {exception.Message}");
                reason = "parça kurulamadı";
                return null;
            }

            var entry = LedgerEntry.Grown(sequence, socket, templateId, 0, p.Turns, p.Dx, p.Dy, p.Dz, entrySocket, text, notes.ToText());
            return engine.Prepare(entry, template, out reason) ? entry : null;
        }

        // Kutu boş mu: sektör kutusunun içinde (inside), başka sektöre (own ve allow dışında) girmiyor, parsellere
        // (exceptA/B dışında) ve bu karardaki parsellere girmiyor, kayıttaki parçalara ve iskelete çarpmıyor.
        private bool Free(in GridBox box, GridBox? inside, ulong own, ulong allow, ulong exceptA, ulong exceptB, out string reason)
        {
            if (inside.HasValue && !FacilityState.Contains(inside.Value, box))
            {
                reason = "sektör kutusunun dışı";
                return false;
            }

            foreach (FacilitySector sector in State.Sectors)
            {
                if (sector.Id == own || sector.Id == allow || !FacilityState.Overlap(box, sector.Plan.Box)) continue;

                reason = "başka sektör";
                return false;
            }

            if (State.ParcelOverlaps(box, exceptA, exceptB))
            {
                reason = "ayrılmış parsel";
                return false;
            }

            foreach (GridBox other in pending)
            {
                if (!FacilityState.Overlap(box, other)) continue;

                reason = "ayrılmış parsel";
                return false;
            }

            return engine.FitsWorld(frame, box, out reason);
        }

        private static bool InsideAny(GridBox[] list, in GridBox box)
        {
            foreach (GridBox p in list)
            {
                if (FacilityState.Contains(p, box)) return true;
            }

            return false;
        }

        private static int EntryOf(GrowthShape shape)
        {
            for (int i = 0; i < shape.Sockets.Count; i++)
            {
                Socket q = shape.Sockets[i];
                if (q.Type == SocketTypeCatalog.Door && q.Width == 180 && q.Height == 240 && (int)q.Facing <= 3) return i;
            }

            return -1;
        }

        private static int DoorCount(GrowthShape shape)
        {
            int n = 0;
            foreach (Socket q in shape.Sockets)
            {
                if (q.Type == SocketTypeCatalog.Door && (int)q.Facing <= 3) n++;
            }

            return n;
        }

        private static string[] CreateRoleNames()
        {
            var names = new string[128];
            for (int i = 0; i < names.Length; i++) names[i] = i == 0 ? string.Empty : ((char)i).ToString();
            return names;
        }
    }
}
