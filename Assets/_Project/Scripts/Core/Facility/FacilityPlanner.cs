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
    /// Tesis yerleşiminin kararı (DESIGN.md bölüm 18): kapının ROLÜ ne büyüyeceğini söyler. Sektörün içi bir ağaçtır:
    /// ana koridor → yan koridor → oda → (bazen) ikinci kapı; ana koridorda merkez, sektör içi iniş ve sektör bağlantı
    /// kapıları. Bağlantı kapısı açılınca ÇEVRE okunur (alan başına oda, doluluk, açılmamış bağlantı kapıları) ve sırayla
    /// denenir: (a) geri bağlanma, (b) çıkmaz, (c) yeni dal: komşuluk tablosundan çevre kurallarıyla seçilen alana yatay
    /// koridor, merdiven ya da kare şaft ve ucunda ihtiyaca göre boyutlanan yeni sektör. Koridor oluşurken kapılarının
    /// rolünü ve arkalarındaki boş parseli belirler; parseli olmayan kapıyı hiç koymaz. Hangi odanın (prefab ya da gri)
    /// geleceği kapı açılınca seçilir. Bütün ölçüler ve kararlar tamsayıdır (1/16 m, binde).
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
        private const int BoxTop = 120;
        private const int FloorStep = 128;
        private const int StairLength = 192;
        private const int StairNarrow = 96;
        private const int StairSquare = 192;
        private const int StairOuter = StairLength + 8;
        private const int StairTop = 60;
        private const int Rise = 64;
        private const int HubDepth = 232;
        private const int HubHalf = 148;
        private const int HubTop = 100;
        private const int LaneHalf = 48;
        private const int LaneTop = 72;
        private const int CheckpointLength = 96;
        private const int LoopReach = 640;
        private const int StubLength = 64;

        // Merdivenin ve şaftın önündeki koridor en az bu kadar; sığmazsa adımlarla uzatılarak denenir.
        private const int VerticalLead = 256;
        private const int LeadStep = 320;

        // Kat koridoru (DESIGN.md bölüm 18, "Bina kuralları"): sahanlık kapısının arkasındaki tek parça; kesiti ana
        // koridorunki (dar koridor geniş olanı beslemez). Argümanın kodu: ucunda ne var.
        private const int FloorEndsInLink = 0;
        private const int FloorEndsInSector = 1;
        private const int FloorStartsMain = 2;
        private const int MaxBranchTries = 12;
        private const int MaxReconnectTries = 10;

        // Büyük galeri (DESIGN.md bölüm 19): 6 × 5 m kapının duvarı için 12.5 m iç genişliğinde, 16 m boyunda ağız;
        // gövdeyle arası kapısız açık geçit (kontrol noktasında standart kapı).
        private const int MouthLength = 256;
        private const int MouthHalf = 104;
        private const int MouthTop = 116;
        private const int MouthDeadLength = 240;
        private const int JoinWidth = 800;
        private const int JoinHeight = 600;
        private const int GalleryAreaReach = 160 * 16;
        private const int MaxPullTries = 4;

        // Eşli şeridin uç kapısı (arg): karşısında eşinin uç kapısı olacak; halka eşi büyümeden de kurulabilir.
        private const int PairedEnd = 1;

        // Bekleyen halkanın uzak kapısı (arg): arkası eşin şerididir.
        private const int LoopFar = 2;

        // Odanın ikinci kapısından açılan yan koridorun kodu (kota sektörün planından düşmez).
        private const int ExtraStrip = 9;

        // Eşli şeritlerin uç kapıları arası (iki şerit merkezi arası 2 × StripHalfWidth, eksi iki koridor yarısı).
        private const int PairSpan = 2 * StripHalfWidth - 2 * SideHalf;
        private static readonly int[] Lateral = { 0, 128, -128, 256, -256 };
        private static readonly string[] RoleNames = CreateRoleNames();

        private readonly GrowthEngine engine;
        private readonly FacilityCatalog catalog;
        private readonly LoreGrowthRules rules;
        private readonly FacilityContext context;
        private readonly List<GridBox> pending = new List<GridBox>();
        private readonly List<GrowthWeight> weights = new List<GrowthWeight>();
        private readonly List<string> order = new List<string>();
        private readonly List<GridBox> boxes = new List<GridBox>();
        private readonly List<Socket> doors = new List<Socket>();
        private readonly List<DoorRole> roles = new List<DoorRole>();
        private readonly List<int> args = new List<int>();
        private readonly List<(int Socket, GridBox Box)> parcels = new List<(int, GridBox)>();
        private readonly List<(ulong Id, int Distance)> ends = new List<(ulong, int)>();
        private readonly List<FacilityLinkDoor> nearby = new List<FacilityLinkDoor>();
        private readonly List<(FacilityLinkDoor Door, int Distance)> candidates = new List<(FacilityLinkDoor, int)>();
        private readonly List<(GrowthSocket Target, int Distance)> legDoors = new List<(GrowthSocket, int)>();
        private readonly List<GridBox> path = new List<GridBox>();
        private readonly List<Socket> joins = new List<Socket>();
        private readonly List<GridBox> tail = new List<GridBox>();
        private readonly List<int> landingList = new List<int>();
        private readonly List<(FacilityArea Area, FacilityDirection Direction, long Weight)> choices =
            new List<(FacilityArea, FacilityDirection, long)>();

        public FacilityPlanner(GrowthEngine engine, FacilityCatalog catalog, LoreGrowthRules rules)
        {
            this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
            this.catalog = catalog ?? FacilityCatalog.Default;
            this.rules = rules;
            context = new FacilityContext(this.catalog.Areas.Count);

            // Ucu açık ayağın asılı küpleri kataloğun verisidir; biçimler şablonda kurulur.
            if (engine.Catalog.TryGet(FacilityTemplates.SupportShaft, out IGrowthTemplate legs) && legs is FacilitySupportTemplate support)
            {
                support.Use(this.catalog.Support.Open.Hanging);
            }
        }

        public FacilityCatalog Catalog => catalog;

        /// <summary>Son kararın kapı rolü, sektörü ve kısa açıklaması (HUD).</summary>
        public DoorRole LastRole { get; private set; }
        public FacilitySector LastSector { get; private set; }
        public string LastNote { get; private set; } = string.Empty;

        /// <summary>Son bağlantı kapısının okunan çevresi (HUD, testler).</summary>
        public FacilityContext LastContext => context;

        private FacilityState State => engine.Ledger.Facility;

        // Kararın çerçevesi (tesiste bütün parçalar giriş holünün kapısının çerçevesindedir).
        private GrowthFrame frame;

        /// <summary>Kapının kararı: rolüne göre parça; olmazsa yedekler (çıkmaz, kısa koridor, oda, niş); hiçbiri sığmazsa kilit.</summary>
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
            noCollapse = false;
            string reason = null;
            LedgerEntry entry = null;
            switch (role)
            {
                case DoorRole.SectorEntrance:
                    entry = sector != null
                        ? MainCorridor(socket, sequence, sector.Plan, sector, 0, ref reason)
                        : StartSector(socket, sequence, ref reason);
                    break;
                case DoorRole.FloorStart:
                    if (sector != null) entry = MainCorridor(socket, sequence, sector.Plan, sector, door.Arg, ref reason);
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
                case DoorRole.Support:
                    if (sector != null) entry = SecondDoor(socket, sequence, sector, door, parentTag, ref reason);
                    break;
                case DoorRole.Room:
                case DoorRole.RoomWithSupport:
                case DoorRole.Hub:
                    entry = RoomLike(socket, sequence, sector, door, role, parentTag, ref reason);
                    break;
                case DoorRole.Stair:
                    if (sector != null) entry = Stair(socket, sequence, sector, door, ref reason);
                    break;
                case DoorRole.FloorCorridor:
                    if (sector != null) entry = FloorCorridor(socket, sequence, sector, door, ref reason);
                    break;
                case DoorRole.SectorLink:
                    if (sector != null) entry = LinkDoor(socket, sequence, sector, parentTag, ref reason);
                    break;
                case DoorRole.LinkStair:
                    if (sector != null) entry = LinkStair(socket, sequence, sector, door, ref reason);
                    break;
                case DoorRole.Passage:
                    entry = Passage(socket, sequence, sector, door, ref reason);
                    break;
                case DoorRole.Bypass:
                    entry = Bypass(socket, sequence, sector, door, parent, ref reason);
                    break;
                case DoorRole.SupportShaft:
                    entry = SupportShaft(socket, sequence, door, ref reason);
                    break;
                case DoorRole.SupportDoor:
                    entry = SupportGallery(socket, sequence, door, ref reason);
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

        // Başlangıç sektörü (giriş holünün kapısı): başlangıç alanı, en az üç bağlantı kapısı.
        private LedgerEntry StartSector(in GrowthSocket socket, int sequence, ref string reason)
        {
            FacilityArea area = catalog.Area(catalog.StartAreaId);
            if (area == null)
            {
                reason = "başlangıç alanı yok";
                return null;
            }

            FacilitySectorPlan plan = PlanSector(socket.Id, area, string.Empty, FacilityPlacement.At(socket), 0, 3, ref reason);
            return plan == null ? null : MainCorridor(socket, sequence, plan, null, 0, ref reason, plan);
        }

        // Boy, ihtiyaç listesi ve kutu: hash(seed, soket); kutu ihtiyaca göre hesaplanır, girişin önünde yanlara
        // kaydırılarak denenir. minLinks: tıkanmama kuralının istediği en az bağlantı kapısı.
        private FacilitySectorPlan PlanSector(ulong id, FacilityArea area, string sub, in FacilityPlacement at, ulong parent, int minLinks,
            ref string reason)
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
            int links = Math.Max(size.Links, Math.Max(minLinks, rooms >= catalog.Building.TwoExitRooms ? 2 : 1));
            Measure(rooms, floors, size.HasHub, links, landing, catalog.Building.TwoExitRooms, out int length, out int half);
            int bottom = -(floors - 1) * FloorStep + Low;
            foreach (int offset in Lateral)
            {
                GridBox box = at.Map(new GridBox(0, bottom, -half + offset, length, BoxTop, half + offset));
                if (!Free(box, null, 0, 0, 0, 0, out reason)) continue;

                // Yasak komşunun kutusuna değmez (ayağın galerileri çevreyi okumadan alan seçer).
                if (TouchesForbidden(box, area))
                {
                    reason = "yasak komşuya değiyor";
                    continue;
                }

                return new FacilitySectorPlan(id, area.Id, size.Id, at.Dx, at.Dy, at.Dz, at.Turns, box, rooms, support, size.HasHub,
                    links, floors, landing, sub, parent);
            }

            reason = $"sektör kutusu sığmadı ({reason})";
            return null;
        }

        // Sektör kutusunun ihtiyaca göre boyu (ana koridor ekseni) ve yarı genişliği: ana koridordaki parçalar (iniş,
        // şeritler, merkez, yan bağlantı şeritleri) iki yana, az dolu yana sırayla konmuş gibi.
        private static void Measure(int rooms, int floors, bool hub, int links, LandingKind landing, int pairRooms,
            out int length, out int half)
        {
            int longest = 0, deepest = 64;
            for (int f = 0; f < floors; f++)
            {
                int a = MainStart, b = MainStart;
                int onFloor = rooms / floors + (f < rooms % floors ? 1 : 0);
                if (f < floors - 1 && landing != LandingKind.None)
                {
                    int halfWidth = (landing == LandingKind.SquareShaft ? StairSquare : StairNarrow) / 2 + 4;
                    Put(ref a, ref b, ref deepest, 2 * halfWidth + 8 + Slot, StairOuter);
                }

                if (onFloor > 0)
                {
                    if (onFloor < pairRooms)
                    {
                        int q = Math.Min(onFloor, 2 * SideMaxSlots - 1);
                        int slots = Math.Max(2, Math.Min(SideMaxSlots, (q + 2) / 2));
                        Put(ref a, ref b, ref deepest, 2 * StripHalfWidth, slots * Slot + EndDepth);
                    }
                    else
                    {
                        int q = (onFloor + 1) / 2;
                        int slots = Math.Max(2, Math.Min(SideMaxSlots, (q + 3) / 2));
                        Put(ref a, ref b, ref deepest, 4 * StripHalfWidth, slots * Slot);
                    }
                }

                if (f == 0 && hub) Put(ref a, ref b, ref deepest, 2 * HubHalf + 8, HubDepth);
                if (f == 0)
                {
                    for (int k = 0; k < links - 1; k++) Put(ref a, ref b, ref deepest, 2 * LaneHalf, 64);
                }

                longest = Math.Max(longest, Math.Max(a, b));
            }

            length = Math.Max(MainMin, Math.Min(MainMax, (longest + 32 + 3) / 4 * 4)) + StubLength + EndDepth;
            length = (length + 63) / 64 * 64;
            half = MainHalf + deepest;
        }

        private static void Put(ref int a, ref int b, ref int deepest, int width, int depth)
        {
            if (a <= b) a += width;
            else b += width;
            deepest = Math.Max(deepest, depth);
        }

        // ---------- Ana koridor ----------

        private LedgerEntry MainCorridor(in GrowthSocket socket, int sequence, FacilitySectorPlan plan, FacilitySector sector, int floor,
            ref string reason, FacilitySectorPlan created = null)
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

            // 1) Sektör içi iniş (veri satırından): alt katlar için ilk sıralarda.
            if (floor < plan.Floors - 1)
            {
                LandingKind kind = catalog.LandingFor(plan.AreaId, plan.Rooms, floor, out _);
                if (kind != LandingKind.None)
                {
                    int served = kind == LandingKind.SquareShaft ? plan.Floors - 1 - floor : 1;
                    PlaceLanding(p, plan, kind, served, cursor, limit);
                }
            }

            // 2) Yan koridorlar: kotalar; az odada tek koridor, yoksa uçları halkayla birleşen bir çift (sığarsa).
            if (rooms > 0)
            {
                int q = (rooms + 1) / 2;
                if (rooms < catalog.Building.TwoExitRooms || !PlaceStrips(p, plan, new[] { q, rooms - q }, cursor, limit))
                {
                    PlaceStrips(p, plan, new[] { Math.Min(rooms, 2 * SideMaxSlots - 1) }, cursor, limit);
                }
            }

            // 3) Merkez (kat 0, orta ve büyük sektör).
            if (wantsHub && !hubFirst) PlaceHub(p, plan, cursor, limit);

            // 4) Yan bağlantılar (kat 0): şeridi sektör kutusunun kenarına kadar ayrılır.
            int sideLinks = floor == 0 ? plan.Links - 1 : 0;
            for (int i = 0; i < sideLinks; i++)
            {
                PlaceSimple(p, plan, DoorRole.SectorLink, 0, 2 * LaneHalf,
                    (c, side) => new GridBox(c - LaneHalf, Low, side > 0 ? MainHalf : box.MinZ, c + LaneHalf, LaneTop, side > 0 ? box.MaxZ : -MainHalf),
                    cursor, limit);
            }

            // Yıkıntı: koridor, baypası da sığacak kadar uzar.
            boxes.Add(new GridBox(0, Low, -MainHalf, length, MainTop, MainHalf));
            noCollapse = IsBunker(sector);
            if (TryCollapse(p, area?.Id, plan.Box, plan.Id, plan.Id, socket.Id, 0, 8))
            {
                int past = doors[doors.Count - 1].X - FacilityCollapse.DoorOffset + FacilityCollapse.Half + FacilityCollapse.FromEnd;
                cursor[0] = Math.Max(cursor[0], past);
            }

            boxes.Clear();

            // Uç: kat 0'da bağlantı, değilse koridor ucu (halka ya da oda).
            int final = Math.Max(MainMin, Math.Min(length, (Math.Max(cursor[0], cursor[1]) + 32 + 3) / 4 * 4));
            pending[mainIndex] = p.Map(new GridBox(0, Low, -MainHalf, final, MainTop, MainHalf));
            bool endLink = floor == 0 && plan.Links - sideLinks > 0;
            bool isBlind = TryBlindMain(p, plan, socket, box, endLink, ref final);
            GridBox lane = new GridBox(final, Low, -LaneHalf, box.MaxX, LaneTop, LaneHalf);

            // Ana koridorun ucuna oda açılmaz: kısa koridor + oda sığsın. Yeri olmayan uca kapı hiç konmaz; koridor son
            // kapısının az ötesinde biter.
            GridBox end = new GridBox(final, Low, -EndHalf, final + StubLength + EndDepth, SideTop, EndHalf);
            if (isBlind)
            {
                // Kapı yok: koridor duvarla biter.
            }
            else if (endLink && box.MaxX - final >= 64 && Free(p.Map(lane), plan.Box, plan.Id, 0, socket.Id, 0, out _))
            {
                AddParcel(AddDoor(final, 0, SocketFacing.East, DoorRole.SectorLink, 0), p.Map(lane));
            }
            else if (Free(p.Map(end), plan.Box, plan.Id, 0, socket.Id, 0, out _))
            {
                AddParcel(AddDoor(final, 0, SocketFacing.East, DoorRole.CorridorEnd, 0), p.Map(end));
            }
            else
            {
                int last = 0;
                foreach (Socket d in doors) last = Math.Max(last, d.X);
                if (last == 0)
                {
                    reason = "ana koridora kapı sığmadı";
                    return null;
                }

                final = Math.Min(final, last + 128);
                foreach (DoorRole r in roles) if (r == DoorRole.Bypass) final = Math.Max(final, Math.Min(length, cursor[0]));
            }

            boxes.Add(new GridBox(0, Low, -MainHalf, final, MainTop, MainHalf));
            FacilityNotes notes = Notes(FacilityPieceKind.MainCorridor, plan.Id, floor);
            notes.NewSector = created;
            LastNote = $"{area?.Name} kat {floor}{(isBlind ? ", kapısız uç" : string.Empty)}";
            return Grow(socket, sequence, FacilityTemplates.WithProfile(FacilityTemplates.Main, ProfileOf(sector)), p, notes, ref reason);
        }

        // ---------- Koridor biçimleri (DESIGN.md bölüm 25) ----------

        // Koridorun kapısız ucu: olasılık, uzantının en kısası ve adım sayısı (1 m), son kapıdan sonraki en çok boş kısım.
        private const int MinOpenLinks = 3; // Dünyada bu kadar açılmamış bağlantı kapısı yokken bağlantı kapısından vazgeçilmez.
        private const int BlindPercent = 20, BlindMin = 64, BlindSteps = 7, MaxEmpty = 240;

        private static CorridorProfile ProfileOf(FacilitySector sector) => sector?.Profile ?? CorridorProfile.Plain;

        private static bool IsBunker(FacilitySector sector) => ProfileOf(sector) != CorridorProfile.Plain;

        // Uç kapısı yerine kapısız uzantı mı; öyleyse boyu (1/16 m).
        private bool WantsBlindEnd(ulong id, out int extension)
        {
            extension = BlindMin + (int)(engine.Draw(id, HashChannel.FacilityTurn, 1) % BlindSteps) * 16;
            return (int)(engine.Draw(id, HashChannel.FacilityTurn, 0) % 100) < BlindPercent;
        }

        // Ana koridor kapısız bitsin mi: uzantı sığıyor, son kapıdan en çok 15 m sonra bitiyor ve geride en az iki bağlantı
        // kapısı kalıyorsa (uçta bağlantı kapısı olacaktıysa).
        private bool TryBlindMain(in FacilityPlacement p, FacilitySectorPlan plan, in GrowthSocket socket, in GridBox box, bool endLink, ref int final)
        {
            if (!WantsBlindEnd(socket.Id, out int extension)) return false;

            int last = 0, links = 0;
            for (int i = 1; i < doors.Count; i++)
            {
                last = Math.Max(last, doors[i].X);
                if (roles[i] == DoorRole.Bypass) return false;
                if (roles[i] == DoorRole.SectorLink) links++;
            }

            int end = Math.Min(Math.Min(final + extension, last + MaxEmpty), box.MaxX) / 4 * 4;
            if (last == 0 || endLink && (links < 2 || State.OpenLinkCount < MinOpenLinks) || end < final + BlindMin) return false;
            if (!Free(p.Map(new GridBox(final, Low, -MainHalf, end, MainTop, MainHalf)), plan.Box, plan.Id, 0, socket.Id, 0, out _)) return false;

            final = end;
            return true;
        }

        private static readonly int[] CurvedTurns = { CorridorTurn.Large, CorridorTurn.Medium, CorridorTurn.Small, -1 };
        private static readonly int[] ChamferTurns = { CorridorTurn.Chamfer, CorridorTurn.Small, -1 };
        private static readonly int[] SharpTurns = { -1 };
        private static readonly int[] ShortTurns = { CorridorTurn.Small, CorridorTurn.Chamfer, CorridorTurn.Sharp };

        // Yolun dönüşlerinde denenecek iç yarıçaplar: %70 kavis, %15 pah, kalanı kapılı keskin köşe (-1).
        private int[] TurnsOf(ulong id, int draw)
        {
            int roll = (int)(engine.Draw(id, HashChannel.FacilityTurn, draw) % 100);
            return roll < 70 ? CurvedTurns : roll < 85 ? ChamferTurns : SharpTurns;
        }

        // Kapının önünde L koridor (kapıdan sonra 3-5 m, yana dönüş, toplam en çok 15 m); sığarsa boxes ve doors dolar.
        // room: ucunda kapı ve arkasında oda yeri de sığmalı.
        private bool TryShortTurn(in GrowthSocket socket, in FacilityPlacement p, ulong own, ulong allow, bool room, ref string reason)
        {
            ulong roll = engine.Draw(socket.Id, HashChannel.FacilityTurn, 2);
            int lead = 48 + (int)(roll % 3) * 16, firstSide = (roll >> 8 & 1) == 0 ? 1 : -1, tail = 48 + (int)((roll >> 16) % 3) * 16;
            int firstRadius = (roll >> 24) % 100 < 70 ? 0 : (roll >> 24) % 100 < 85 ? 1 : 2;
            for (int k = 0; k < 2 * ShortTurns.Length; k++)
            {
                int radius = ShortTurns[(firstRadius + k / 2) % ShortTurns.Length], side = k % 2 == 0 ? firstSide : -firstSide, reach = radius + SideHalf;
                int ux = lead + reach, uz = Math.Min(reach + tail, MaxEmpty - ux) / 4 * 4;
                if (!FacilityPaths.BuildTurned(ux, side * uz, side > 0 ? SocketFacing.South : SocketFacing.North, SideHalf, SideTop, 0, 0, radius, path, joins,
                        out int fx, out int fz, out SocketFacing ff)) continue;

                bool ok = true;
                foreach (GridBox b in path) if (ok && !Free(p.Map(b), null, own, allow, socket.Id, 0, out reason)) ok = false;
                GridBox end = side > 0
                    ? new GridBox(fx - EndHalf, Low, fz, fx + EndHalf, SideTop, fz + EndDepth)
                    : new GridBox(fx - EndHalf, Low, fz - EndDepth, fx + EndHalf, SideTop, fz);
                if (!ok || room && !Free(p.Map(end), null, own, allow, socket.Id, 0, out reason)) continue;

                BeginShape();
                boxes.AddRange(path);
                if (room) AddParcel(AddDoor(fx, fz, ff, DoorRole.CorridorEnd, 0), p.Map(end));
                doors.AddRange(joins);
                return true;
            }

            return false;
        }

        // Kısa koridor ve ucunda 8 × 8 m depo (aralarında kapı).
        private void BeginDepot()
        {
            BeginShape();
            boxes.Add(new GridBox(0, Low, -SideHalf, StubLength, SideTop, SideHalf));
            boxes.Add(new GridBox(StubLength, Low, -EndHalf, StubLength + EndDepth, SideTop, EndHalf));
            doors.Add(FacilityLayoutTemplate.Door(StubLength, 0, 0, SocketFacing.East));
            doors.Add(FacilityLayoutTemplate.Door(StubLength, 0, 0, SocketFacing.West));
        }

        // Kapı koridorun ucunda mı: duvarı koridorun ekseniyle aynı yöne mi bakıyor?
        private static bool IsEndDoor(GrowthPiece corridor, in GrowthSocket socket) =>
            corridor != null && ((int)corridor.Sockets[corridor.Entry.EntrySocket].Facing & 1) == ((int)socket.Facing & 1);

        private bool PlaceStrips(in FacilityPlacement p, FacilitySectorPlan plan, int[] quotas, int[] cursor, int limit)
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
                    return true;
                }
            }

            return false;
        }

        // Sektör içi iniş: merdiven doğrudan ana koridordan; indiği her kattaki kat koridorunun (yan duvarında alt ana
        // koridorun başı) yeri şimdi ayrılır. Ayrılamıyorsa iniş konmaz.
        private void PlaceLanding(in FacilityPlacement p, FacilitySectorPlan plan, LandingKind kind, int served, int[] cursor, int limit)
        {
            int halfWidth = (kind == LandingKind.SquareShaft ? StairSquare : StairNarrow) / 2 + 4;
            int flights = kind == LandingKind.SquareShaft ? 2 * served : 2;
            int width = 2 * halfWidth + 8;
            SocketFacing axis = p.MapFacing(SocketFacing.East);
            for (int pass = 0; pass < 2; pass++)
            {
                int side = SideOrder(cursor, pass);
                for (int x = cursor[Index(side)]; x + width <= limit; x += 32)
                {
                    int c = x + width / 2;
                    int mark = pending.Count;
                    GridBox stair = p.Map(SideAt(c, side, halfWidth, MainHalf, StairOuter, -flights * Rise - 8, StairTop));
                    if (!Free(stair, plan.Box, plan.Id, plan.Id, 0, 0, out _)) continue;

                    pending.Add(stair);
                    p.MapPoint(c, side * MainHalf, out int dx, out int dz);
                    bool ok = true;
                    for (int k = 1; k <= served && ok; k++)
                    {
                        var at = FacilityPlacement.At(dx, p.Dy - k * FloorStep, dz, p.MapFacing(side > 0 ? SocketFacing.South : SocketFacing.North));
                        ok = ReserveFloor(at, plan.Box, plan.Id, plan.Id, FloorStartsMain, at.UnmapFacing(axis) == SocketFacing.North ? 1 : -1, 0, out _);
                    }

                    if (!ok)
                    {
                        pending.RemoveRange(mark, pending.Count - mark);
                        continue;
                    }

                    int d = AddDoor(c, side * MainHalf, side > 0 ? SocketFacing.North : SocketFacing.South, DoorRole.Stair, (int)kind * 100 + served);
                    for (int i = mark; i < pending.Count; i++) AddParcel(d, pending[i]);
                    cursor[Index(side)] = x + width;
                    return;
                }
            }
        }

        // ---------- Kat koridoru ----------

        // Sahanlık kapısının (at) önünde kat koridoru, yanlarında oda yuvaları ve (koda göre) ucundaki parsel; sığarsa
        // hepsi pending'e sırayla eklenir: koridor, yuvalar, uç. mainSide: alt ana koridorun açıldığı yan (kod 2).
        private bool ReserveFloor(in FacilityPlacement at, GridBox? inside, ulong own, ulong allow, int code, int mainSide, int first, out int length)
        {
            FacilityBuildingRules rule = catalog.Building;
            int min = rule.FloorCorridorMinMeters * 16, steps = (rule.FloorCorridorMaxMeters * 16 - min) / 64 + 1;
            int mark = pending.Count;
            length = 0;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                length = attempt == 0 ? min + first % steps * 64 : min;
                if (attempt == 1 && first % steps == 0) break;

                GridBox body = at.Map(new GridBox(0, Low, -MainHalf, length, MainTop, MainHalf));
                if (!Free(body, inside, own, allow, 0, 0, out _)) continue;

                pending.Add(body);
                GridBox? end = null;
                if (code == FloorEndsInLink) end = at.Map(new GridBox(length, Low, -LaneHalf, length + StubLength, LaneTop, LaneHalf));
                if (code == FloorStartsMain)
                {
                    end = at.Map(mainSide > 0
                        ? new GridBox(Slot / 2 - MainHalf, Low, MainHalf, Slot / 2 + MainHalf, MainTop, MainHalf + MainMin)
                        : new GridBox(Slot / 2 - MainHalf, Low, -MainHalf - MainMin, Slot / 2 + MainHalf, MainTop, -MainHalf));
                }

                if ((!end.HasValue || Free(end.Value, inside, own, allow, 0, 0, out _)) &&
                    ReserveSlots(at, length, MainHalf, inside, own, allow, code == FloorStartsMain ? mainSide : 0) >= rule.FloorCorridorSlots)
                {
                    if (end.HasValue) pending.Add(end.Value);
                    return true;
                }

                pending.RemoveRange(mark, pending.Count - mark);
            }

            return false;
        }

        // Koridorun iki yanında boş oda yuvaları (kuralın istediği kadar), pending'e; skipSide: o yanın ilk yuvası dolu.
        private int ReserveSlots(in FacilityPlacement at, int length, int half, GridBox? inside, ulong own, ulong allow, int skipSide,
            ulong exceptA = 0, ulong exceptB = 0)
        {
            int placed = 0, wanted = catalog.Building.FloorCorridorSlots;
            for (int x = 0; x + Slot <= length && placed < wanted; x += Slot)
            {
                for (int side = 1; side >= -1 && placed < wanted; side -= 2)
                {
                    if (x == 0 && side == skipSide) continue;

                    GridBox slot = at.Map(side > 0
                        ? new GridBox(x, Low, half, x + Slot, SideTop, half + Slot)
                        : new GridBox(x, Low, -half - Slot, x + Slot, SideTop, -half));
                    if (!Free(slot, inside, own, allow, exceptA, exceptB, out _)) continue;

                    pending.Add(slot);
                    placed++;
                }
            }

            return placed;
        }

        // Oda yuvası mı (koridor ve ağız parsellerinden tabanıyla ayrılır: hiçbiri 8 × 8 m değildir)?
        private static bool IsSlot(in GridBox b) => b.MaxX - b.MinX == Slot && b.MaxZ - b.MinZ == Slot;

        // Yuvanın kapısı: değdiği koridor kutusunun duvarında, yuvanın ortasında. L köşesindeki yuva iki kutuya değebilir:
        // kapının köşeye payı olan duvar seçilir.
        private void AddSlotDoor(in FacilityPlacement p, in GridBox world)
        {
            GridBox u = p.Unmap(world);
            int cx = (u.MinX + u.MaxX) / 2, cz = (u.MinZ + u.MaxZ) / 2;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (FacilityPaths.IsTurn(boxes, i)) continue;

                GridBox b = boxes[i];
                bool alongX = cx >= b.MinX + 28 && cx <= b.MaxX - 28, alongZ = cz >= b.MinZ + 28 && cz <= b.MaxZ - 28;
                int d = -1;
                if (alongX && u.MinZ == b.MaxZ) d = AddDoor(cx, u.MinZ, SocketFacing.North, DoorRole.Room, 0);
                else if (alongX && u.MaxZ == b.MinZ) d = AddDoor(cx, u.MaxZ, SocketFacing.South, DoorRole.Room, 0);
                else if (alongZ && u.MinX == b.MaxX) d = AddDoor(u.MinX, cz, SocketFacing.East, DoorRole.Room, 0);
                else if (alongZ && u.MaxX == b.MinX) d = AddDoor(u.MaxX, cz, SocketFacing.West, DoorRole.Room, 0);
                if (d < 0) continue;

                AddParcel(d, world);
                return;
            }
        }

        // Kat koridoru: parseldeki koridor ve oda kapıları; ucunda bağlantı kapısı ya da yeni sektörün girişi, sektör içi
        // inişte yan duvarında alt ana koridorun başı.
        private LedgerEntry FloorCorridor(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, ref string reason)
        {
            if (!State.TryGetParcel(socket.Id, out GridBox[] parcel) || parcel.Length == 0)
            {
                reason = "kat koridorunun parseli yok";
                return null;
            }

            if (!engine.FitsWorld(frame, parcel[0], out reason)) return null;

            FacilityPlacement p = FacilityPlacement.At(socket);
            int code = door.Arg & 15, floor = door.Arg >> 4;
            BeginShape();
            boxes.Add(p.Unmap(parcel[0]));
            int length = boxes[0].MaxX;
            if (code == FloorEndsInSector) AddDoor(length, 0, SocketFacing.East, DoorRole.SectorEntrance, 0);
            for (int i = 1; i < parcel.Length; i++)
            {
                if (IsSlot(parcel[i]))
                {
                    AddSlotDoor(p, parcel[i]);
                }
                else if (code == FloorEndsInLink)
                {
                    AddParcel(AddDoor(length, 0, SocketFacing.East, DoorRole.SectorLink, 0), parcel[i]);
                }
                else if (code == FloorStartsMain)
                {
                    int side = p.Unmap(parcel[i]).MinZ > 0 ? 1 : -1;
                    AddParcel(AddDoor(Slot / 2, side * MainHalf, side > 0 ? SocketFacing.North : SocketFacing.South, DoorRole.FloorStart, floor), parcel[i]);
                }
            }

            pending.Clear();
            pending.AddRange(parcel);
            TryCollapse(p, sector.Area?.Id, null, sector.Id, sector.Id, socket.Id, 0, 8);
            LastNote = $"kat koridoru ({length / 16} m, {parcel.Length - 1} yer)";
            return Grow(socket, sequence, FacilityTemplates.Floor, p, Notes(FacilityPieceKind.FloorCorridor, sector.Id, floor), ref reason);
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
            bool extra = code == ExtraStrip;
            bool paired = code > 0 && !extra;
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
            noCollapse = IsBunker(sector);
            int allowed = extra ? quota : Math.Min(quota, sector.RoomsLeftOnFloor(door.Floor));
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

            int lastUsed = -1;

            // Yıkıntı odalardan önce yerini ayırır; kotanın sığacağı kadar yuva kalıyorsa.
            if (slots * Slot >= FacilityCollapse.MinLength && 2 * slots - 2 - (paired ? 1 : 0) >= allowed)
            {
                boxes.Add(body);
                if (TryCollapse(p, sector.Area?.Id, plan.Box, plan.Id, plan.Id, socket.Id, otherOwner, Slot)) lastUsed = slots - 1;
                boxes.Clear();
            }

            for (int k = 0; k < slots && placed < allowed; k++)
            {
                for (int pass = 0; pass < 2 && placed < allowed; pass++)
                {
                    int side = pass == 0 ? -partner : partner;
                    if (used[k, Index(side)]) continue;

                    int ordinal = sector.RoomsAssigned + placed;
                    int j = sector.SupportAssigned + supports;
                    bool wantSupport = !extra && j < plan.Support && ordinal >= SupportOrdinal(plan, j) && k + 1 < slots && !used[k + 1, Index(side)];
                    GridBox two = SlotBox(k, side, 2);
                    if (wantSupport && Free(p.Map(two), plan.Box, plan.Id, 0, socket.Id, otherOwner, out _))
                    {
                        int d = AddDoor(k * Slot + Slot / 2, side * SideHalf, side > 0 ? SocketFacing.North : SocketFacing.South,
                            DoorRole.RoomWithSupport, 0);
                        AddParcel(d, p.Map(two));
                        pending.Add(p.Map(two));
                        used[k, Index(side)] = used[k + 1, Index(side)] = true;
                        lastUsed = Math.Max(lastUsed, k);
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
                    lastUsed = Math.Max(lastUsed, k);
                    placed++;
                }
            }

            if (extra && placed == 0)
            {
                reason = "yan koridora oda sığmadı";
                return null;
            }

            if (!paired && TryBlindSide(p, plan, socket, otherOwner, length, lastUsed, ref body))
            {
                LastNote = "kapısız uç, ";
            }
            else if (!paired)
            {
                GridBox end = new GridBox(length, Low, -EndHalf, length + EndDepth, SideTop, EndHalf);
                if (Free(p.Map(end), plan.Box, plan.Id, 0, socket.Id, otherOwner, out _))
                {
                    AddParcel(AddDoor(length, 0, SocketFacing.East, DoorRole.CorridorEnd, 0), p.Map(end));
                }
                else
                {
                    // Ucuna bir şey sığmıyor: kapı konmaz, koridor son odasında biter (uzun boş çıkmaz olmaz).
                    if (lastUsed < 0)
                    {
                        reason = "yan koridora kapı sığmadı";
                        return null;
                    }

                    body = new GridBox(0, Low, -SideHalf, (lastUsed + 1) * Slot, SideTop, SideHalf);
                }
            }

            boxes.Add(body);
            LastNote += $"{placed} oda kapısı, {supports} destekli{(extra ? " (ikinci kapıdan)" : string.Empty)}";
            FacilityNotes sideNotes = Notes(FacilityPieceKind.SideCorridor, plan.Id, door.Floor);

            // Uçtan girildiyse ana koridordaki kapının parseli de kalkar (parça artık orada).
            sideNotes.Target = otherOwner;
            return Grow(socket, sequence, FacilityTemplates.WithProfile(FacilityTemplates.Side, ProfileOf(sector)), p, sideNotes, ref reason,
                from.HasValue && paired ? 1 : 0);
        }

        // Yan koridorun kapısız ucu: son oda yuvasından sonra uzantı ve duvar.
        private bool TryBlindSide(in FacilityPlacement p, FacilitySectorPlan plan, in GrowthSocket socket, ulong otherOwner, int length, int lastUsed, ref GridBox body)
        {
            if (lastUsed < 0 || roles.Contains(DoorRole.Bypass) || !WantsBlindEnd(socket.Id, out int extension)) return false;

            int from = (lastUsed + 1) * Slot, end = Math.Min(from + extension, lastUsed * Slot + Slot / 2 + MaxEmpty) / 4 * 4;
            if (end > length && !Free(p.Map(new GridBox(length, Low, -SideHalf, end, SideTop, SideHalf)), plan.Box, plan.Id, 0, socket.Id, otherOwner, out _)) return false;

            body = new GridBox(0, Low, -SideHalf, end, SideTop, SideHalf);
            return true;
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
                LedgerEntry entry = Connect(socket, sequence, sector, target, SideHalf, SideTop, 0, sector.Id, 0, FacilityPieceKind.Loop,
                    FacilityTemplates.Loop, door.Floor, true, ref reason);
                if (entry == null) continue;

                LastNote = "halka";
                return entry;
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

        // Bir kapıdan aynı kattaki başka bir açılmamış kapıya düz, L ya da Z koridor; uzak kapısı hedefin tam karşısındadır
        // (hedef açılınca kural a ile bağlanır). inSector: koridor sektör kutusunun içinde kalmalı.
        private LedgerEntry Connect(in GrowthSocket socket, int sequence, FacilitySector sector, in GrowthSocket target, int half, int top,
            int checkpoint, ulong allow, ulong otherSector, FacilityPieceKind kind, string template, int floor, bool inSector, ref string reason,
            bool isTurned = true)
        {
            if (target.LocalY != socket.LocalY) return null;

            FacilityPlacement p = FacilityPlacement.At(socket);
            p.UnmapPoint(target.LocalX, target.LocalZ, out int ux, out int uz);
            if ((ux & 3) != 0 || (uz & 3) != 0) return null; // 0.25 m ızgarası dışındaki hedefe (ayağın kapısı) parça kurulamaz.
            SocketFacing facing = p.UnmapFacing(target.Facing);
            GridBox? inside = inSector ? sector?.Plan.Box : null;
            int[] turns = !isTurned || uz == 0 ? SharpTurns : TurnsOf(socket.Id, 4);
            noCollapse = kind == FacilityPieceKind.Reconnect && IsBunker(sector);
            for (int attempt = 0; attempt < 3 * turns.Length; attempt++)
            {
                // Önce geniş kavis her yerde, sonra darı; en sonda kapılı keskin köşe.
                int variant = attempt % 3, radius = turns[attempt / 3];
                if (radius >= 0 && variant > 0 && facing != SocketFacing.East && facing != SocketFacing.West) continue;
                if (!FacilityPaths.BuildTurned(ux, uz, facing, half, top, checkpoint, variant, radius, path, joins, out int fx, out int fz, out SocketFacing ff))
                {
                    if (radius >= 0) continue;
                    return null;
                }

                // Z yolunun orta kolu kısa kalırsa kutu kurulamaz (iç ölçü 2 m'den az): bu biçim denenmez.
                bool ok = !TooNarrow(path);
                foreach (GridBox b in path)
                {
                    if (!ok) break;
                    if (Free(p.Map(b), inside, sector?.Id ?? 0, allow, socket.Id, target.Id, out reason)) continue;

                    ok = false;
                    break;
                }

                if (ok)
                {
                    BeginShape();
                    boxes.AddRange(path);
                    AddDoor(fx, fz, ff, DoorRole.None, 0);
                    if (kind == FacilityPieceKind.Reconnect)
                    {
                        // İç geçişler rollerden sonra gelir; baypas kapıları onlardan önce.
                        pending.Clear();
                        foreach (GridBox b in path) pending.Add(p.Map(b));
                        TryCollapse(p, sector?.Area?.Id, null, sector?.Id ?? 0, allow, socket.Id, target.Id, 8);
                    }

                    doors.AddRange(joins);
                    FacilityNotes notes = Notes(kind, sector?.Id ?? 0, floor);
                    notes.Target = target.Id;
                    notes.OtherSector = otherSector;
                    notes.Checkpoint = checkpoint > 0;
                    return Grow(socket, sequence, noCollapse ? FacilityTemplates.WithProfile(template, ProfileOf(sector)) : template, p, notes, ref reason);
                }

                // Düz ve L biçiminin tek hali vardır.
                if (radius < 0 && facing != SocketFacing.East && (facing != SocketFacing.West || uz == 0)) return null;
            }

            return null;
        }

        // ---------- Yıkıntı ve baypası ----------

        // Sığınak kesitli koridora yıkıntı gelmez (Decide her kararda sıfırlar).
        private bool noCollapse;

        private readonly List<GridBox> detour = new List<GridBox>();
        private readonly List<Socket> detourJoins = new List<Socket>();

        // Koridoru kapatan yıkıntı: yanındaki U baypasın yeri de sığıyorsa iki baypas kapısı eklenir ve yer ayrılır; sığmazsa
        // yıkıntı olmaz. boxes: koridorun kutuları; step: ortanın adımı (oda yuvalarıyla hizalı kalsın diye).
        private bool TryCollapse(in FacilityPlacement p, string areaId, GridBox? inside, ulong own, ulong allow, ulong exceptA, ulong exceptB, int step)
        {
            int percent = FacilityCollapse.PercentOf(areaId);
            if (percent == 0 || noCollapse) return false;

            p.MapPoint(0, 0, out int wx, out int wz);
            ulong hash = WorldHash.Mix64(WorldHash.Hash(engine.WorldSeed, wx, wz, HashChannel.FacilityCollapse) + unchecked((ulong)p.Dy));
            if ((int)(hash % 100) >= percent) return false;

            for (int i = 0; i < boxes.Count; i++)
            {
                GridBox b = boxes[i];
                bool alongX = b.MaxX - b.MinX >= b.MaxZ - b.MinZ;
                int from = alongX ? b.MinX : b.MinZ, to = alongX ? b.MaxX : b.MaxZ, width = alongX ? b.MaxZ - b.MinZ : b.MaxX - b.MinX;
                if (to - from < FacilityCollapse.MinLength || !FacilityCollapse.Fits(width - 8, b.MaxY - b.MinY - 12)) continue;

                int low = from + FacilityCollapse.FromEnd + FacilityCollapse.Half + 4, high = to - FacilityCollapse.FromEnd - FacilityCollapse.Half - 4;
                low = (low + step - 1) / step * step;
                int count = high < low ? 0 : (high - low) / step + 1;
                int start = count > 0 ? (int)((hash >> 8) % (ulong)count) : 0, firstSide = (hash >> 40 & 1) == 0 ? 1 : -1;
                for (int k = 0; k < count; k++)
                {
                    int c = low + (start + k) % count * step;
                    for (int s = 0; s < 2; s++) if (TryCollapseAt(p, b, alongX, c, s == 0 ? firstSide : -firstSide, inside, own, allow, exceptA, exceptB)) return true;
                }
            }

            return false;
        }

        private bool TryCollapseAt(in FacilityPlacement p, in GridBox b, bool alongX, int c, int side, GridBox? inside, ulong own, ulong allow, ulong exceptA, ulong exceptB)
        {
            int wall = alongX ? (side > 0 ? b.MaxZ : b.MinZ) : (side > 0 ? b.MaxX : b.MinX);
            foreach (Socket d in doors)
            {
                int along = alongX ? d.X : d.Z, across = alongX ? d.Z : d.X;
                if (along < (alongX ? b.MinX : b.MinZ) || along > (alongX ? b.MaxX : b.MaxZ)) continue;
                if (Math.Abs(along - c) < FacilityCollapse.DoorClear) return false;
                if (across == wall && Math.Abs(Math.Abs(along - c) - FacilityCollapse.DoorOffset) < 40) return false;
            }

            SocketFacing facing = alongX ? (side > 0 ? SocketFacing.North : SocketFacing.South) : (side > 0 ? SocketFacing.East : SocketFacing.West);
            int a = c - FacilityCollapse.DoorOffset, e = c + FacilityCollapse.DoorOffset;
            p.MapPoint(alongX ? a : wall, alongX ? wall : a, out int ax, out int az);
            p.MapPoint(alongX ? e : wall, alongX ? wall : e, out int ex, out int ez);
            FacilityPlacement q = FacilityPlacement.At(ax, p.Dy, az, p.MapFacing(facing));
            q.UnmapPoint(ex, ez, out int ux, out int uz);
            if (!FacilityPaths.Build(ux, uz, SocketFacing.East, SideHalf, SideTop, 0, 0, detour, detourJoins, out _, out _, out _)) return false;

            // Kapı, parçanın o duvara dayanan öbür kutusunun (L ve Z köşesi) yanına gelmesin.
            foreach (GridBox o in boxes)
            {
                int o0 = alongX ? o.MinX : o.MinZ, o1 = alongX ? o.MaxX : o.MaxZ, near = alongX ? (side > 0 ? o.MinZ : o.MaxZ) : (side > 0 ? o.MinX : o.MaxX);
                if (near == wall && (a + 28 > o0 && a - 28 < o1 || e + 28 > o0 && e - 28 < o1)) return false;
            }

            foreach (GridBox part in detour) if (!Free(q.Map(part), inside, own, allow, exceptA, exceptB, out _)) return false;

            int door = AddDoor(alongX ? a : wall, alongX ? wall : a, facing, DoorRole.Bypass, 0);
            AddDoor(alongX ? e : wall, alongX ? wall : e, facing, DoorRole.Bypass, 1);
            foreach (GridBox part in detour)
            {
                AddParcel(door, q.Map(part));
                pending.Add(q.Map(part));
            }

            return true;
        }

        // Baypas: açılan kapıdan yığının öbür yanındaki kapıya. Yeri koridor kurulurken ayrılmıştır.
        private LedgerEntry Bypass(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, GrowthPiece parent, ref string reason)
        {
            if (parent == null) return null;

            // İki sektörü bağlayan koridorun baypası, yeri ayrılırken olduğu gibi öbür sektörün kutusuna da girebilir.
            ulong otherSector = State.TryGetPiece(parent.Index, out FacilityPieceInfo info) ? info.OtherSector : 0;
            foreach (GrowthSocket other in parent.Sockets)
            {
                if (other.Id == socket.Id || !State.TryGetDoor(other.Id, out FacilityDoor far) || far.Role != DoorRole.Bypass) continue;
                LastNote = "yıkıntının baypası";
                return Connect(socket, sequence, sector, other, SideHalf, SideTop, 0, otherSector != 0 ? otherSector : sector?.Id ?? 0, 0, FacilityPieceKind.Loop,
                    FacilityTemplates.Loop, door.Floor, false, ref reason, false);
            }

            reason = "baypasın öbür kapısı yok";
            return null;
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

            // Gri şablon ve alanına, alt bölümüne ve rolüne uyan hazır modül binde 1000; kurallar modülü
            // ModuleWeightPerMille ile çarpar (prefab varsa çoğunlukla o gelir).
            int moduleWeight = LoreRule.PerMille;
            weights.Add(new GrowthWeight(grey, LoreRule.PerMille));
            string areaId = sector?.Area?.Id;
            string sub = sector?.Plan.SubSectionId;
            foreach (IGrowthTemplate template in engine.Catalog.Templates)
            {
                ModuleDefinition module = LoreGrowthRules.ModuleOf(template);
                if (module == null || areaId == null) continue;
                if (FacilityModules.AreaOf(module) != areaId || FacilityModules.RoleOf(module) != moduleRole) continue;

                string moduleSub = FacilityModules.SubSectionOf(module);
                if (!string.IsNullOrEmpty(moduleSub) && moduleSub != sub) continue;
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
                    LedgerEntry entry = TryRoom(socket, sequence, sector, door, template, version, parcel, kind, role, false, ref reason);
                    if (entry != null) return entry;
                }
            }

            return null;
        }

        // anywhere: sektör kutusu şartı yok (kutunun dışındaki kapılar: çıkmaz, yedek niş).
        private LedgerEntry TryRoom(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, IGrowthTemplate template,
            int version, GridBox[] parcel, FacilityPieceKind kind, DoorRole role, bool anywhere, ref string reason)
        {
            GrowthShape shape = template.GetVersion(version);
            int e = EntryOf(shape);
            if (e < 0) return null;

            Socket q = shape.Sockets[e];
            int turns = ((int)Socket.Opposite(socket.Facing) - (int)q.Facing + 4) % 4;
            SocketPiece.Rotate(q.X, q.Z, turns, out int qx, out int qz);
            int dx = socket.LocalX - qx, dy = socket.LocalY - q.Y, dz = socket.LocalZ - qz;
            // Kat koridorunun yuvaları sektör kutusunun dışındadır: sınır parselin kendisidir.
            bool outside = anywhere || parcel != null && parcel.Length > 0 && sector != null && !FacilityState.Contains(sector.Plan.Box, parcel[0]);
            GridBox? inside = outside ? null : sector?.Plan.Box;
            ulong own = sector?.Id ?? 0;
            foreach (GridBox local in shape.Boxes)
            {
                GridBox world = local.Placed(turns, dx, dy, dz);
                if (parcel != null && !InsideAny(parcel, world))
                {
                    reason = $"{template.Name}: parsele sığmadı";
                    return null;
                }

                // Kapının kendi parseli yeterlidir: geçidin iki ucu aynı yeri ayırır, öbürününki engel değildir.
                string why;
                bool free = parcel == null ? Free(world, inside, own, 0, socket.Id, 0, out why)
                    : !State.SectorOverlaps(world, own, 0) & engine.FitsWorld(frame, world, out why);
                if (!free)
                {
                    reason = $"{template.Name}: {why}";
                    return null;
                }
            }

            FacilityNotes notes = new FacilityNotes
            {
                Kind = kind, Sector = own, Floor = door.Floor,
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
                    if (parcel != null && !InsideAny(parcel, support) || !Free(support, inside, own, 0, socket.Id, 0, out _))
                    {
                        reason = $"{template.Name}: ikinci kapıya yer yok";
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

        // Odanın ikinci kapısı, aynı üç sonuç küçük ölçekte: (a) 40 m içindeki açılmamış oda ya da koridor kapısına
        // bağlan; (b) destek odası (olmazsa niş); (c) yeni yan koridor (iki oda yuvası).
        private LedgerEntry SecondDoor(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, string parentTag,
            ref string reason)
        {
            int reach = catalog.Tuning.RoomReachMeters * 16;
            ends.Clear();
            foreach (ulong id in State.RoomDoorsOf(sector.Id, door.Floor))
            {
                if (id == socket.Id || engine.Ledger.TryGetEntry(id, out _) || !engine.Ledger.TryGetExit(id, out GrowthSocket target)) continue;
                if (target.LocalY != socket.LocalY || target.CellId == socket.CellId) continue;

                int distance = Math.Abs(target.LocalX - socket.LocalX) + Math.Abs(target.LocalZ - socket.LocalZ);
                if (distance <= reach) ends.Add((id, distance));
            }

            ends.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Id.CompareTo(b.Id));
            for (int i = 0; i < ends.Count && i < 8; i++)
            {
                engine.Ledger.TryGetExit(ends[i].Id, out GrowthSocket target);
                LedgerEntry entry = Connect(socket, sequence, sector, target, SideHalf, SideTop, 0, sector.Id, 0, FacilityPieceKind.Loop,
                    FacilityTemplates.Loop, door.Floor, true, ref reason);
                if (entry == null) continue;

                LastNote = "ikinci kapı: yakındaki kapıya bağlandı";
                return entry;
            }

            bool support = (int)(engine.Draw(socket.Id, HashChannel.FacilityChoice, 7) % 1000) < catalog.Tuning.RoomLinkPerMille;
            if (!support)
            {
                var strip = new FacilityDoor(DoorRole.SideCorridor, 2 * 10000 + 2 * 10 + ExtraStrip, sector.Id, door.Floor);
                LedgerEntry entry = SideCorridor(socket, sequence, sector, strip, ref reason);
                if (entry != null) return entry;

                pending.Clear();
            }

            return RoomLike(socket, sequence, sector, door, DoorRole.Support, parentTag, ref reason);
        }

        // ---------- Sektör içi iniş ----------

        private LedgerEntry Stair(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, ref string reason)
        {
            State.TryGetParcel(socket.Id, out GridBox[] parcel);
            var kind = (LandingKind)(door.Arg / 100);
            int served = Math.Max(1, door.Arg % 100);
            int width = kind == LandingKind.SquareShaft ? StairSquare : StairNarrow;
            int flights = kind == LandingKind.SquareShaft ? 2 * served : 2;
            var landings = new List<int> { 0 };
            for (int k = 1; k <= served; k++) landings.Add(2 * k);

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

            if (!Free(world, sector.Plan.Box, sector.Id, sector.Id, socket.Id, 0, out reason)) return null;

            var notes = new FacilityNotes
            {
                Kind = FacilityPieceKind.Stair, Sector = sector.Id, Floor = door.Floor,
                Roles = new DoorRole[shape.Sockets.Count], Args = new int[shape.Sockets.Count],
            };
            for (int i = 1; i < shape.Sockets.Count; i++)
            {
                notes.Roles[i] = DoorRole.FloorCorridor;
                notes.Args[i] = FloorStartsMain | (door.Floor + i) << 4;
                AddLevel(notes, i, parcel, socket.LocalY - i * FloorStep);
            }

            LastNote = kind == LandingKind.SquareShaft ? $"kare şaft ({served + 1} kat)" : "merdiven";
            var entry = LedgerEntry.Grown(sequence, socket, template.Id, 0, p.Turns, p.Dx, p.Dy, p.Dz, 0, layout, notes.ToText());
            return engine.Prepare(entry, template, out reason) ? entry : null;
        }

        // Sahanlığın parselleri: merdivenin parselinden sonrakiler arasında o kattakiler (sırası korunur).
        private static void AddLevel(FacilityNotes notes, int socket, GridBox[] parcel, int y)
        {
            if (parcel == null) return;

            for (int i = 1; i < parcel.Length; i++)
            {
                if (parcel[i].MinY == y + Low) notes.Parcels.Add((socket, parcel[i]));
            }
        }

        // ---------- Sektör bağlantı kapısı: çevre, geri bağlanma, çıkmaz, yeni dal ----------

        private LedgerEntry LinkDoor(in GrowthSocket socket, int sequence, FacilitySector source, string parentTag, ref string reason)
        {
            FacilityTuning tuning = catalog.Tuning;
            State.ReadContext(socket.LocalX, socket.LocalY, socket.LocalZ, tuning.ContextHorizontalMeters * 16, tuning.ContextVerticalMeters * 16,
                socket.Id, context);
            int minLinks = 1;
            bool blocked = false;
            int deadEnd = 0;
            foreach (FacilityContextRule rule in catalog.ContextRules)
            {
                if (rule.Kind == FacilityContextRuleKind.OpenLinks && rule.AppliesTo(source.Area.Id) && context.OpenLinks < rule.Min)
                {
                    blocked = true;
                    minLinks = Math.Max(minLinks, rule.FactorPerMille / 1000);
                }

                if (rule.Kind == FacilityContextRuleKind.DeadEnd && rule.AppliesTo(source.Area.Id) && rule.InRange(context.DensityPerMille))
                {
                    deadEnd = rule.FactorPerMille;
                }
            }

            GrowthQuery query = new GrowthQuery(0, parentTag, socket.Type, 1, null, source.Area.Id, source.Area.Access, source.Area.Id,
                source.Area.Access, RoleNames[(int)DoorRole.SectorLink], 0, 0);
            weights.Clear();
            ApplyRules(query, socket.Id);
            State.TryGetParcel(socket.Id, out GridBox[] lane);
            FacilityPlacement p = FacilityPlacement.At(socket);
            int laneDepth = lane != null && lane.Length > 0 ? Math.Max(0, p.Unmap(lane[0]).MaxX) : 0;

            // Taşıyıcı ayak: koşullar tutarsa her şeyden önce (DESIGN.md bölüm 19); sığmazsa olağan sıra.
            LedgerEntry entry = TrySupport(socket, sequence, source, ref reason);
            if (entry != null) return entry;

            // (a) Geri bağlanma.
            pending.Clear();
            // Geri bağlanma iki açık kapıyı birden kapatır: dünyada az bağlantı kapısı kaldıysa önce yeni dal denenir.
            bool scarce = State.OpenLinkCount <= MinOpenLinks;
            entry = scarce ? null : Reconnect(socket, sequence, source, laneDepth, ref reason);
            if (entry != null) return entry;

            // (b) Çıkmaz: doluluğa göre; yakında yeterince açık bağlantı kapısı yoksa hiç.
            if (!blocked && !scarce && (int)(engine.Draw(socket.Id, HashChannel.FacilityDeadEnd, 0) % 1000) < deadEnd)
            {
                pending.Clear();
                entry = DeadEnd(socket, sequence, source, ref reason);
                if (entry != null) return entry;
            }

            // (c) Yeni dal.
            pending.Clear();
            entry = Branch(socket, sequence, source, laneDepth, minLinks, ref reason);
            if (entry != null || !scarce) return entry;

            pending.Clear();
            return Reconnect(socket, sequence, source, laneDepth, ref reason);
        }

        private LedgerEntry Reconnect(in GrowthSocket socket, int sequence, FacilitySector source, int laneDepth, ref string reason)
        {
            FacilityTuning tuning = catalog.Tuning;
            int reach = tuning.ReconnectMeters * 16, floors = tuning.ReconnectMaxFloors;
            nearby.Clear();
            State.LinksNear(socket.LocalX, socket.LocalY, socket.LocalZ, reach, floors * FloorStep, socket.Id, nearby);
            candidates.Clear();
            foreach (FacilityLinkDoor d in nearby)
            {
                if (d.Sector == source.Id || !State.TryGetSector(d.Sector, out FacilitySector other) || other.Area == null) continue;
                if (engine.Ledger.TryGetEntry(d.Id, out _)) continue;

                // Ayağın kapıları çekimde (aşağıda) denenir: büyük kapının karşısına galeri kesitinde son parça gerekir.
                if (State.TryGetDoor(d.Id, out FacilityDoor role) && role.Role == DoorRole.SupportDoor) continue;

                int dy = d.Y - socket.LocalY;
                if (dy % FloorStep != 0) continue;

                FacilityDirection actual = dy == 0 ? FacilityDirection.Side : dy < 0 ? FacilityDirection.Down : FacilityDirection.Up;
                if (catalog.AreForbidden(source.Area.Id, other.Area.Id) || !catalog.IsTransition(source.Area.Id, other.Area.Id, actual)) continue;

                candidates.Add((d, Math.Abs(d.X - socket.LocalX) + Math.Abs(d.Z - socket.LocalZ) + 2 * Math.Abs(dy)));
            }

            candidates.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Door.Id.CompareTo(b.Door.Id));
            FacilityLinkType corridor = PickType(null, false, 0, 0);
            if (corridor == null) return null;

            int half = HalfOf(corridor), top = TopOf(corridor);

            // Çekim: yakında ayak varsa önce onun açılmamış kapıları.
            LedgerEntry pulled = Pull(socket, sequence, source, half, top, laneDepth, ref reason);
            if (pulled != null) return pulled;

            for (int i = 0; i < candidates.Count && i < MaxReconnectTries; i++)
            {
                FacilityLinkDoor d = candidates[i].Door;
                State.TryGetSector(d.Sector, out FacilitySector other);
                if (!engine.Ledger.TryGetExit(d.Id, out GrowthSocket target)) continue;

                pending.Clear();
                int checkpoint = other.Area.Access != source.Area.Access ? CheckpointLength : 0;
                LedgerEntry entry = d.Y == socket.LocalY
                    ? Connect(socket, sequence, source, target, half, top, checkpoint, other.Id, other.Id, FacilityPieceKind.Reconnect,
                        FacilityTemplates.Link, 0, false, ref reason)
                    : ReconnectByStairs(socket, sequence, source, other, target, half, top, checkpoint, laneDepth, ref reason);
                if (entry == null) continue;

                LastNote = $"geri bağlandı → {other.Area.Name}{(d.Y != socket.LocalY ? " (koridor + merdiven + koridor)" : string.Empty)}";
                return entry;
            }

            return null;
        }

        // Kat farkı varsa: koridor + merdiven + koridor. Bu karar ilk koridoru kurar; ucundaki kapının (LinkStair)
        // arkasında merdiven, merdivenin öbür katındaki kapının (geçit) arkasında son koridor ayrılır; hedef kapı da
        // aynı son koridorun geçidi olur (hangisi önce açılırsa o kurar).
        private LedgerEntry ReconnectByStairs(in GrowthSocket socket, int sequence, FacilitySector source, FacilitySector other,
            in GrowthSocket target, int half, int top, int checkpoint, int laneDepth, ref string reason)
        {
            FacilityPlacement p = FacilityPlacement.At(socket);
            int dy = target.LocalY - socket.LocalY;

            // Hedef ayağın büyük kapısıysa son koridor ağzın önünde biter; ağız (galeri kesiti) son parçadır.
            bool big = IsBig(target);
            int tx = target.LocalX, tz = target.LocalZ;
            GridBox mouth = default;
            if (big) MouthOf(target, out tx, out tz, out mouth);
            int floors = Math.Abs(dy) / FloorStep;
            bool up = dy > 0;
            int flights = 2 * floors;
            int entryLanding = up ? flights : 0;
            int first = Math.Max(VerticalLead, laneDepth + 32) / 4 * 4;
            int[] turns = TurnsOf(socket.Id, 5);
            for (int attempt = 0; attempt < 9 * turns.Length; attempt++)
            {
                int step = attempt / turns.Length / 3, variant = attempt % 3, radius = turns[attempt / 3 % turns.Length];
                int lead = first + step * LeadStep;

                // Merdivenin öbür kattaki kapısı (yerel: lead, dy, 0; batıya bakar) ve son koridor.
                p.MapPoint(lead, 0, out int px, out int pz);
                var exit = FacilityPlacement.At(px, socket.LocalY + dy, pz, p.MapFacing(SocketFacing.West));
                exit.UnmapPoint(tx, tz, out int ux, out int uz);

                // Ayağın kapısı 0.25 m ızgarasında olmayabilir: o ara parça kurulamaz.
                if ((ux & 3) != 0 || (uz & 3) != 0) return null;
                if (radius >= 0 && uz == 0) continue;
                if (!FacilityPaths.BuildTurned(ux, uz, exit.UnmapFacing(target.Facing), half, top, 0, variant, radius, path, joins, out _, out _, out _)) continue;
                if (path[0].MaxX < catalog.Building.FloorCorridorMinMeters * 16) continue;

                int firstLeg = path[0].MaxX;
                pending.Clear();
                tail.Clear();
                bool ok = !TooNarrow(path);
                foreach (GridBox b in path)
                {
                    GridBox w = exit.Map(b);
                    tail.Add(w);
                    if (!Free(w, null, source.Id, other.Id, socket.Id, target.Id, out reason)) ok = false;
                }

                if (big)
                {
                    tail.Add(mouth);
                    if (!Free(mouth, null, source.Id, other.Id, socket.Id, target.Id, out reason)) ok = false;
                }

                if (!ok) continue;

                pending.AddRange(tail);
                GridBox stairBox = p.Map(StairBox(lead, StairNarrow, flights, entryLanding * Rise));
                if (!Free(stairBox, null, 0, 0, socket.Id, target.Id, out reason)) continue;

                pending.Add(stairBox);

                // Son koridorun merdiven ucu bir kat koridorudur: yanında oda yuvaları.
                int mark = pending.Count;
                if (ReserveSlots(exit, Math.Min(firstLeg, catalog.Building.FloorCorridorMaxMeters * 16), half, null, 0, 0, 0, socket.Id, target.Id) <
                    catalog.Building.FloorCorridorSlots)
                {
                    reason = "kat koridoruna oda yuvası sığmadı";
                    continue;
                }

                for (int i = mark; i < pending.Count; i++) tail.Add(pending[i]);
                if (!FacilityPaths.Build(lead, 0, SocketFacing.West, half, top, checkpoint, 0, path, joins, out _, out _, out _)) continue;

                BeginShape();
                foreach (GridBox b in path)
                {
                    if (!Free(p.Map(b), null, source.Id, 0, socket.Id, 0, out reason)) ok = false;
                }

                if (!ok) continue;

                boxes.AddRange(path);
                int end = AddDoor(lead, 0, SocketFacing.East, DoorRole.LinkStair, LinkArg(FacilityLinkKind.Stairs, floors, up, 0, true));
                doors.AddRange(joins);
                AddParcel(end, stairBox);
                foreach (GridBox w in tail) AddParcel(end, w);
                FacilityNotes notes = Notes(FacilityPieceKind.Reconnect, source.Id, 0);
                notes.Target = target.Id;
                notes.OtherSector = other.Id;
                notes.Checkpoint = checkpoint > 0;
                notes.Link = FacilityLinkKind.Stairs;
                notes.TargetRole = DoorRole.Passage;

                // Hedefin geçidinin uzak kapısı: merdivenin öbür kattaki kapısının tam karşısı.
                notes.TargetArg = FacilityPaths.Pack(px - target.LocalX, pz - target.LocalZ, p.MapFacing(SocketFacing.East), floors, !up);
                for (int k = tail.Count - 1; k >= 0; k--) notes.Parcels.Add((-1, tail[k]));
                return Grow(socket, sequence, FacilityTemplates.Link, p, notes, ref reason);
            }

            return null;
        }

        // Çıkmaz: L koridor (kapının arkasına düz çıkmaz gelmez), kısa koridor + depo ya da niş (hash ile sırayla denenir). Kilit değildir; gezilir.
        private LedgerEntry DeadEnd(in GrowthSocket socket, int sequence, FacilitySector source, ref string reason)
        {
            FacilityPlacement p = FacilityPlacement.At(socket);
            ulong own = source?.Id ?? 0;
            // Niş yalnızca yan koridordan ya da odadan açılır.
            int variants = NicheAllowed(socket) ? 3 : 2;
            int first = (int)(engine.Draw(socket.Id, HashChannel.FacilityDeadEnd, 1) % (ulong)variants);
            for (int k = 0; k < variants; k++)
            {
                int variant = (first + k) % variants;
                if (variant == 2)
                {
                    if (!engine.Catalog.TryGet(FacilityTemplates.Alcove, out IGrowthTemplate alcove)) continue;

                    var none = new FacilityDoor(DoorRole.None, 0, own, 0);
                    LedgerEntry niche = TryRoom(socket, sequence, source, none, alcove, 0, null, FacilityPieceKind.DeadEnd, DoorRole.Room, true,
                        ref reason);
                    if (niche == null) continue;

                    LastNote = "çıkmaz (niş)";
                    return niche;
                }

                bool ok = true;
                if (variant == 0)
                {
                    ok = TryShortTurn(socket, p, own, 0, false, ref reason);
                }
                else
                {
                    BeginDepot();
                    foreach (GridBox b in boxes)
                    {
                        if (!Free(p.Map(b), null, own, 0, socket.Id, 0, out reason)) ok = false;
                    }
                }

                if (!ok) continue;

                LastNote = variant == 0 ? "çıkmaz (L koridor)" : "çıkmaz (depo)";
                return Grow(socket, sequence, FacilityTemplates.Stub, p, Notes(FacilityPieceKind.DeadEnd, own, 0), ref reason);
            }

            return null;
        }

        // Yeni dal: çevreye göre alan ve yön; yatay koridor, merdiven ya da kare şaft; ucunda yeni sektör.
        private LedgerEntry Branch(in GrowthSocket socket, int sequence, FacilitySector source, int laneDepth, int minLinks, ref string reason)
        {
            FacilityArea from = source.Area;
            FacilityPlacement p = FacilityPlacement.At(socket);
            for (int k = 0; k < MaxBranchTries; k++)
            {
                FacilityArea to;
                FacilityDirection direction;
                if (k < MaxBranchTries - 4)
                {
                    if (!Select(from, IsBunker(source), socket.Id, k, out to, out direction)) break;
                }
                else
                {
                    // Son denemeler: aynı alana, aşağı ya da yukarı (referanstaki gibi).
                    to = from;
                    direction = (engine.Draw(socket.Id, HashChannel.FacilityDirection, 100 + k) & 1) == 0 ? FacilityDirection.Down : FacilityDirection.Up;
                }

                string sub = PickSubSection(to, socket.Id, k);
                bool vertical = direction != FacilityDirection.Side;
                if (!vertical)
                {
                    // Yan komşuya alan değişimi çoğunlukla merdiven ya da şaftla; aynı alanda alanın dikey oranı.
                    int chance = to != from ? 1000 - catalog.Tuning.AreaChangeSidePerMille : from.VerticalPerMille;
                    if ((int)(engine.Draw(socket.Id, HashChannel.FacilityDirection, k) % 1000) < chance)
                    {
                        vertical = true;
                        direction = (engine.Draw(socket.Id, HashChannel.FacilityDirection, 50 + k) & 1) == 0 ? FacilityDirection.Down : FacilityDirection.Up;
                    }
                }

                bool checkpoint = to.Access > from.Access;
                pending.Clear();
                LedgerEntry entry = vertical
                    ? TryVertical(socket, sequence, source, to, sub, direction == FacilityDirection.Up, p, laneDepth, checkpoint, minLinks, k, ref reason)
                    : TryHorizontal(socket, sequence, source, to, sub, p, laneDepth, checkpoint, minLinks, k, ref reason);
                if (entry != null) return entry;
            }

            return null;
        }

        // Komşuluk tablosundan ağırlıklı seçim; ağırlıkları çevre kuralları çarpar, yasak komşu yakındaysa o alan gelemez
        // (kendi alanı hariç).
        private bool Select(FacilityArea from, bool isOld, ulong id, int k, out FacilityArea to, out FacilityDirection direction)
        {
            choices.Clear();
            long total = 0;
            int own = context.Rooms(catalog.IndexOf(from.Id));
            foreach (FacilityAreaLink link in from.Neighbours)
            {
                FacilityArea b = catalog.Area(link.AreaId);
                // Referans gibi: kendi alanında devam etmeyi yakındaki yasak komşu engellemez.
                if (b == null || link.Weight <= 0 || b != from && ForbiddenNearby(b)) continue;

                int bi = catalog.IndexOf(b.Id);
                long w = link.Weight * 1000L;

                // Eski Lojistik hattının altında Gizli bölüm üç kat olasıdır (DESIGN.md bölüm 25).
                if (isOld && link.Direction == FacilityDirection.Down && b.Id == FacilityCatalog.Gizli) w *= 3;
                foreach (FacilityContextRule rule in catalog.ContextRules)
                {
                    switch (rule.Kind)
                    {
                        case FacilityContextRuleKind.OwnRooms:
                            if (rule.AppliesTo(from.Id) && rule.InRange(own)) w = w * (b == from ? rule.FactorPerMille : rule.OtherFactorPerMille) / 1000;
                            break;
                        case FacilityContextRuleKind.OtherRooms:
                            if (b != from && rule.AppliesTo(b.Id) && rule.InRange(context.Rooms(bi))) w = w * rule.FactorPerMille / 1000;
                            break;
                        case FacilityContextRuleKind.AreaAbsent:
                            if (rule.AppliesTo(b.Id) && context.Rooms(bi) == 0) w = w * rule.FactorPerMille / 1000;
                            break;
                    }
                }

                if (w <= 0) continue;

                choices.Add((b, link.Direction, w));
                total += w;
            }

            to = null;
            direction = FacilityDirection.Side;
            if (total <= 0) return false;

            long roll = (long)(engine.Draw(id, HashChannel.FacilityArea, k) % (ulong)total);
            foreach ((FacilityArea area, FacilityDirection d, long w) in choices)
            {
                if (roll < w)
                {
                    to = area;
                    direction = d;
                    return true;
                }

                roll -= w;
            }

            return false;
        }

        // Çevrede b ile yasaklı (iki yönde) bir alandan oda var mı?
        private bool ForbiddenNearby(FacilityArea b)
        {
            for (int i = 0; i < catalog.Areas.Count; i++)
            {
                if (context.Rooms(i) > 0 && catalog.AreForbidden(b.Id, catalog.Areas[i].Id)) return true;
            }

            return false;
        }

        private string PickSubSection(FacilityArea area, ulong id, int k)
        {
            if (area.SubSections.Count == 0) return string.Empty;

            int ai = catalog.IndexOf(area.Id);
            long total = 0;
            for (int i = 0; i < area.SubSections.Count; i++) total += SubWeight(area, ai, i);
            if (total <= 0) return area.SubSections[0].Id;

            long roll = (long)(engine.Draw(id, HashChannel.FacilitySubSection, k) % (ulong)total);
            for (int i = 0; i < area.SubSections.Count; i++)
            {
                long w = SubWeight(area, ai, i);
                if (roll < w) return area.SubSections[i].Id;

                roll -= w;
            }

            return area.SubSections[0].Id;
        }

        private long SubWeight(FacilityArea area, int ai, int i)
        {
            long w = Math.Max(0, area.SubSections[i].Weight) * 1000L;
            foreach (FacilityContextRule rule in catalog.ContextRules)
            {
                if (rule.Kind == FacilityContextRuleKind.SameSubSection && rule.AppliesTo(area.Id) && rule.InRange(context.SubRooms(ai, i)))
                {
                    w = w * rule.FactorPerMille / 1000;
                }
            }

            return w;
        }

        private LedgerEntry TryHorizontal(in GrowthSocket socket, int sequence, FacilitySector source, FacilityArea to, string sub,
            in FacilityPlacement p, int laneDepth, bool checkpoint, int minLinks, int k, ref string reason)
        {
            FacilityLinkType type = PickType(to.Id, false, socket.Id, k);
            if (type == null) return null;

            int half = HalfOf(type), top = TopOf(type);
            int span = (type.Max - type.Min) / 4 + 1;
            int start = type.Min + (int)(engine.Draw(socket.Id, HashChannel.FacilityLength, k) % (ulong)span) * 4;
            noCollapse = IsBunker(source);
            string template = FacilityTemplates.WithProfile(FacilityTemplates.Link, ProfileOf(source));
            LedgerEntry turned = TryTurnedLink(socket, sequence, source, to, sub, type, template, p, laneDepth, laneDepth + start * 16, checkpoint, minLinks, k, ref reason);
            if (turned != null) return turned;

            foreach (int meters in new[] { start, (type.Min + type.Max) / 2, type.Min })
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

                AddDoor(length, 0, SocketFacing.East, DoorRole.SectorEntrance, 0);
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
                FacilitySectorPlan plan = PlanSector(socket.Id, to, sub, at, source.Id, minLinks, ref reason);
                if (plan == null) continue;

                // Yeni sektörün kutusu kayda henüz girmedi: baypas ona değmesin.
                pending.Add(plan.Box);
                TryCollapse(p, source.Area.Id, null, source.Id, source.Id, socket.Id, 0, 8);
                FacilityNotes notes = Notes(FacilityPieceKind.Link, source.Id, 0);
                notes.Checkpoint = checkpoint;
                notes.Target = plan.Id;
                notes.NewSector = plan;
                notes.OtherSector = plan.Id;
                notes.Link = FacilityLinkKind.Horizontal;
                LastNote = $"{type.Name} → {to.Name}{(checkpoint ? " (kontrol noktası)" : string.Empty)}";
                return Grow(socket, sequence, template, p, notes, ref reason);
            }

            return null;
        }

        // Yatay bağlantıların bu kadarı (binde) düz yerine S ya da L olur; S'nin yana kayması (1/16 m).
        private const int TurnedLinkPerMille = 350, MinShift = 96, MaxShift = 256;
        private static readonly int[] ShiftTurns = { CorridorTurn.Large, CorridorTurn.Medium, CorridorTurn.Small };

        // S (iki kavisli dönüş, yana 6-16 m) ya da L bağlantı; seçilen sığmazsa öbürü, o da olmazsa null (düz denenir).
        private LedgerEntry TryTurnedLink(in GrowthSocket socket, int sequence, FacilitySector source, FacilityArea to, string sub, FacilityLinkType type,
            string template, in FacilityPlacement p, int laneDepth, int length, bool checkpoint, int minLinks, int k, ref string reason)
        {
            ulong roll = engine.Draw(socket.Id, HashChannel.FacilityTurn, 100 + k);
            if ((int)(roll % 1000) >= TurnedLinkPerMille) return null;

            int half = HalfOf(type), top = TopOf(type), check = checkpoint ? CheckpointLength : 0, first = Math.Max(laneDepth + 32, check > 0 ? check + 64 : 48);
            int firstSide = (roll >> 20 & 1) == 0 ? 1 : -1;
            bool shiftFirst = (roll >> 21 & 1) == 0;
            int[] corner = TurnsOf(socket.Id, 200 + k);
            for (int shape = 0; shape < 2; shape++)
            {
                bool isShift = shape == 0 == shiftFirst;
                int[] turns = isShift ? ShiftTurns : corner;
                for (int i = 0; i < 2 * turns.Length; i++)
                {
                    int radius = turns[i / 2], side = i % 2 == 0 ? firstSide : -firstSide, reach = Math.Max(0, radius) + half, ux, uz;
                    if (isShift)
                    {
                        // İki dönüş ya değer ya da arada en az 2.5 m kol kalır.
                        int least = Math.Max(MinShift, 2 * reach), steps = (MaxShift - least - 40) / 16 + 1;
                        if (least > MaxShift) continue;
                        int pick = (int)((roll >> 24) % (ulong)(1 + Math.Max(0, steps)));
                        uz = pick == 0 && least == 2 * reach ? least : least + 40 + Math.Max(0, pick - 1) * 16;
                        if (uz > MaxShift) uz = least;
                        ux = Math.Max(length, first + 2 * reach + 48);
                    }
                    else
                    {
                        int rest = Math.Max(0, length - first - 2 * reach - 48) / 2 / 4 * 4;
                        ux = first + reach + rest;
                        uz = reach + 48 + rest;
                    }

                    SocketFacing facing = isShift ? SocketFacing.West : side > 0 ? SocketFacing.South : SocketFacing.North;
                    if (radius < 0) uz = Math.Max(uz, half + 64);
                    bool ok = false;
                    int fx = 0, fz = 0;
                    SocketFacing ff = SocketFacing.East;
                    for (int variant = 0; variant < (isShift ? 3 : 1) && !ok; variant++)
                    {
                        if (!FacilityPaths.BuildTurned(ux, side * uz, facing, half, top, check, variant, radius, path, joins, out fx, out fz, out ff)) continue;

                        ok = true;
                        foreach (GridBox b in path) if (ok && !Free(p.Map(b), null, 0, source.Id, socket.Id, 0, out reason)) ok = false;
                    }

                    if (!ok) continue;

                    pending.Clear();
                    foreach (GridBox b in path) pending.Add(p.Map(b));
                    p.MapPoint(fx, fz, out int ex, out int ez);
                    FacilitySectorPlan plan = PlanSector(socket.Id, to, sub, FacilityPlacement.At(ex, socket.LocalY, ez, p.MapFacing(ff)), source.Id, minLinks, ref reason);
                    if (plan == null)
                    {
                        pending.Clear();
                        continue;
                    }

                    BeginShape();
                    boxes.AddRange(path);
                    AddDoor(fx, fz, ff, DoorRole.SectorEntrance, 0);
                    pending.Add(plan.Box);
                    TryCollapse(p, source.Area.Id, null, source.Id, source.Id, socket.Id, 0, 8);
                    doors.AddRange(joins);
                    FacilityNotes notes = Notes(FacilityPieceKind.Link, source.Id, 0);
                    notes.Checkpoint = checkpoint;
                    notes.Target = plan.Id;
                    notes.NewSector = plan;
                    notes.OtherSector = plan.Id;
                    notes.Link = FacilityLinkKind.Horizontal;
                    LastNote = $"{type.Name} ({(isShift ? "S" : "L")}) → {to.Name}{(checkpoint ? " (kontrol noktası)" : string.Empty)}";
                    return Grow(socket, sequence, template, p, notes, ref reason);
                }
            }

            pending.Clear();
            return null;
        }

        // Dikey dal: kısa koridor (gerekirse kontrol noktasıyla), ucunda merdiven ya da kare şaftın parseli; uç kattaki
        // sahanlığın önünde yeni sektörün kutusu (yukarıda ya da aşağıda, geriye doğru); ara katlarda ~%40 bağlantı kapısı.
        private LedgerEntry TryVertical(in GrowthSocket socket, int sequence, FacilitySector source, FacilityArea to, string sub, bool up,
            in FacilityPlacement p, int laneDepth, bool checkpoint, int minLinks, int k, ref string reason)
        {
            FacilityLinkType type = VerticalType(to.Id, socket.Id, k);
            FacilityLinkType corridor = PickType(to.Id, false, socket.Id, 40 + k) ?? PickType(null, false, 0, 0);
            if (type == null || corridor == null) return null;

            // Merdivenin önünde yatay türün boyunda bir koridor (referanstaki gibi: önce koridor, ucunda merdiven/şaft);
            // sığmazsa en kısa boyu, sonra kısa bir ön koridor denenir.
            int half = HalfOf(corridor), top = TopOf(corridor);
            int width = type.Kind == FacilityLinkKind.Shaft ? StairSquare : StairNarrow;
            int span = (corridor.Max - corridor.Min) / 4 + 1;
            int meters = corridor.Min + (int)(engine.Draw(socket.Id, HashChannel.FacilityLength, 60 + k) % (ulong)span) * 4;
            int floors = type.Min + (int)(engine.Draw(socket.Id, HashChannel.FacilityLength, 20 + k) % (ulong)(type.Max - type.Min + 1));
            bool deep = DeepEntry(source.Area.Id, to.Id);
            if (deep) floors = type.Max;
            // Derin girişte en çok kattan başlanır ve yer bulunana kadar birer kat azaltılır.
            int attempts = deep ? 2 + type.Max - type.Min : 3;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                int lead = attempt == 0 ? laneDepth + meters * 16 : attempt == 1 || deep ? laneDepth + corridor.Min * 16 : laneDepth + 32;
                lead = Math.Max(VerticalLead, lead) / 4 * 4;
                if (deep) floors = type.Max - Math.Max(0, attempt - 1);
                else if (attempt == 2) floors = type.Min;

                int flights = 2 * floors;
                int entryLanding = up ? flights : 0;
                int dy = up ? floors * FloorStep : -floors * FloorStep;
                pending.Clear();
                BeginShape();
                if (!FacilityPaths.Build(lead, 0, SocketFacing.West, half, top, checkpoint ? CheckpointLength : 0, 0, path, joins, out _, out _, out _))
                {
                    return null;
                }

                bool ok = true;
                foreach (GridBox b in path)
                {
                    if (!Free(p.Map(b), null, source.Id, 0, socket.Id, 0, out reason)) ok = false;
                }

                if (!ok) continue;

                foreach (GridBox b in path) pending.Add(p.Map(b));
                GridBox stairBox = p.Map(StairBox(lead, width, flights, entryLanding * Rise));
                if (!Free(stairBox, null, 0, 0, socket.Id, 0, out reason)) continue;

                pending.Add(stairBox);

                // Uç kattaki sahanlığın kat koridoru, ucunda yeni sektör (geriye, batıya doğru).
                p.MapPoint(lead, 0, out int ex, out int ez);
                SocketFacing back = p.MapFacing(SocketFacing.West);
                var landing = FacilityPlacement.At(ex, socket.LocalY + dy, ez, back);
                int size = (int)(engine.Draw(socket.Id, HashChannel.FacilityLength, 80 + k) % 64);
                int mark = pending.Count;
                if (!ReserveFloor(landing, null, 0, 0, FloorEndsInSector, 0, size, out int floorLength))
                {
                    reason = "kat koridoru sığmadı";
                    continue;
                }

                // Ara sahanlık kapıları: olasılık ve önlerinde ayrılabilen bir kat koridoru; yer yoksa kapı hiç konmaz.
                int mask = 0;
                for (int i = 1; i < floors; i++)
                {
                    if ((int)(engine.Draw(socket.Id, HashChannel.FacilityLanding, 32 * k + i) % 1000) >= catalog.Tuning.LandingDoorPerMille) continue;

                    int ly = (up ? 2 : -2) * i * Rise;
                    if (ReserveFloor(FacilityPlacement.At(ex, socket.LocalY + ly, ez, back), null, 0, 0, FloorEndsInLink, 0, size + i, out _)) mask |= 1 << i;
                }

                landing.MapPoint(floorLength, 0, out int sx, out int sz);
                FacilitySectorPlan plan = PlanSector(socket.Id, to, sub, new FacilityPlacement(landing.Turns, sx, landing.Dy, sz), source.Id, minLinks, ref reason);
                if (plan == null) continue;

                boxes.AddRange(path);
                int end = AddDoor(lead, 0, SocketFacing.East, DoorRole.LinkStair, LinkArg(type.Kind, floors, up, mask, false));
                doors.AddRange(joins);
                AddParcel(end, stairBox);
                for (int i = mark; i < pending.Count; i++) AddParcel(end, pending[i]);
                FacilityNotes notes = Notes(FacilityPieceKind.Link, source.Id, 0);
                notes.Checkpoint = checkpoint;
                notes.Target = plan.Id;
                notes.NewSector = plan;
                notes.OtherSector = plan.Id;
                notes.Link = type.Kind;
                LastNote = $"{type.Name} ({floors} kat {(up ? "yukarı" : "aşağı")}) → {to.Name}{(checkpoint ? " (kontrol noktası)" : string.Empty)}";
                return Grow(socket, sequence, FacilityTemplates.Link, p, notes, ref reason);
            }

            return null;
        }

        // Dikey bağlantının merdiveni ya da şaftı (kapının argümanından). Dalda uç kattaki kapı yeni sektörün girişi, ara
        // katlardaki kapılar bağlantı kapısı; geri bağlanmada öbür kattaki kapı son koridorun geçidi.
        private LedgerEntry LinkStair(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, ref string reason)
        {
            UnpackLink(door.Arg, out FacilityLinkKind kind, out int floors, out bool up, out int mask, out bool reconnect, out bool reverse);
            State.TryGetParcel(socket.Id, out GridBox[] parcel);
            int flights = 2 * floors;

            // Sahanlıklar yukarıdan aşağı (0 en üst); ara kat i, girişten i kat uzakta.
            landingList.Clear();
            landingList.Add(0);
            for (int i = 1; i < floors; i++)
            {
                if ((mask & (1 << i)) != 0) landingList.Add(2 * (up ? floors - i : i));
            }

            landingList.Add(flights);
            landingList.Sort();
            int width = kind == FacilityLinkKind.Shaft ? StairSquare : StairNarrow;
            string layout = FacilityStairTemplate.Write(StairLength, width, flights, landingList);
            if (!engine.Catalog.TryGet(FacilityTemplates.Stair, out IGrowthTemplate template)) return null;

            GrowthShape shape = ((ILayoutTemplate)template).Build(layout);
            int entrySocket = up ? landingList.Count - 1 : 0;
            int exitSocket = up ? 0 : landingList.Count - 1;
            int lift = landingList[entrySocket] * Rise;
            FacilityPlacement p = FacilityPlacement.At(socket);
            GridBox world = shape.Boxes[0].Placed(p.Turns, p.Dx, p.Dy + lift, p.Dz);
            if (parcel != null && parcel.Length > 0 && !FacilityState.Contains(parcel[0], world))
            {
                reason = "merdiven parsele sığmadı";
                return null;
            }

            if (!engine.FitsWorld(frame, world, out reason)) return null;

            var notes = new FacilityNotes
            {
                Kind = FacilityPieceKind.Stair, Sector = sector.Id, Floor = 0, Link = kind,
                Roles = new DoorRole[shape.Sockets.Count], Args = new int[shape.Sockets.Count],
            };
            if (reverse)
            {
                // Geçidin öbür ucundan kurulan merdiven: öbür kattaki kapısı ilk koridorun kapısının tam karşısındadır
                // (kural a ile bağlanır); rolü yok.
            }
            else if (reconnect)
            {
                // Geçidin uzak kapısı hedef kapının tam karşısı (ilk koridorun notunda hedef).
                notes.Roles[exitSocket] = DoorRole.Passage;
                if (parcel != null)
                {
                    for (int i = 1; i < parcel.Length; i++) notes.Parcels.Add((exitSocket, parcel[i]));
                }

                if (engine.Ledger.TryGetPiece(socket.CellId, out GrowthPiece corridor) && State.TryGetPiece(corridor.Index, out FacilityPieceInfo info) &&
                    engine.Ledger.TryGetExit(info.Target, out GrowthSocket target))
                {
                    notes.Args[exitSocket] = FacilityPaths.Pack(target.LocalX - socket.LocalX, target.LocalZ - socket.LocalZ, Socket.Opposite(target.Facing),
                        big: IsBig(target));
                }
            }
            else
            {
                for (int i = 0; i < shape.Sockets.Count; i++)
                {
                    if (i == entrySocket) continue;

                    notes.Roles[i] = DoorRole.FloorCorridor;
                    notes.Args[i] = i == exitSocket ? FloorEndsInSector : FloorEndsInLink;
                    AddLevel(notes, i, parcel, socket.LocalY + lift - landingList[i] * Rise);
                }
            }

            LastNote = $"{(kind == FacilityLinkKind.Shaft ? "kare şaft" : "merdiven")} ({floors} kat {(up ? "yukarı" : "aşağı")})";
            var entry = LedgerEntry.Grown(sequence, socket, template.Id, 0, p.Turns, p.Dx, p.Dy + lift, p.Dz, entrySocket, layout, notes.ToText());
            return engine.Prepare(entry, template, out reason) ? entry : null;
        }

        // Geçit: parseli tam dolduran koridor; uzak kapısı argümandaki noktada (öbür ucun kapısının tam karşısı).
        private LedgerEntry Passage(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, ref string reason)
        {
            if (!State.TryGetParcel(socket.Id, out GridBox[] parcel) || parcel.Length == 0)
            {
                reason = "geçidin parseli yok";
                return null;
            }

            FacilityPlacement p = FacilityPlacement.At(socket);
            FacilityPaths.Unpack(door.Arg, out int dx, out int dz, out SocketFacing facing, out int floors, out bool up);
            p.UnmapPoint(socket.LocalX + dx, socket.LocalZ + dz, out int fx, out int fz);
            BeginShape();

            // Ayağın kapısından başlayan geçidin girişi büyük kapıdır (ilk kutusu ağızdır).
            if (IsBig(socket)) doors[0] = FacilityLayoutTemplate.Door(0, 0, 0, SocketFacing.West, socket.Width, socket.Height);
            foreach (GridBox b in parcel)
            {
                if (IsSlot(b)) continue;

                boxes.Add(p.Unmap(b));
                if (!engine.FitsWorld(frame, b, out reason)) return null;
            }

            // Hedef ucundan: uzak kapının arkasında merdiven henüz yoksa o kapı merdiveni bu uçtan kurar.
            int far = AddDoor(fx, fz, p.UnmapFacing(facing), DoorRole.None, 0);
            if (FacilityPaths.IsBig(door.Arg))
            {
                doors[far] = FacilityLayoutTemplate.Door(fx, 0, fz, p.UnmapFacing(facing), FacilitySupportLayout.DoorWidthCentimeters,
                    FacilitySupportLayout.DoorHeightCentimeters);
            }
            if (floors > 0)
            {
                roles[far] = DoorRole.LinkStair;
                args[far] = LinkArg(FacilityLinkKind.Stairs, floors, up, 0, true, true);
            }

            foreach (GridBox b in parcel)
            {
                if (IsSlot(b)) AddSlotDoor(p, b);
            }

            joins.Clear();
            FacilityPaths.Joins(boxes, joins);
            doors.AddRange(joins);
            LastNote = "geçit (koridor + merdiven + koridorun son parçası)";
            return Grow(socket, sequence, FacilityTemplates.Link, p, Notes(FacilityPieceKind.Passage, sector?.Id ?? 0, door.Floor), ref reason);
        }

        // Merdiven boşluğunun kutusu (StairwellGrowthShape ile aynı; şekli kurmadan): giriş sahanlığı yerel orijinde.
        private static GridBox StairBox(int x, int width, int flights, int lift) =>
            new GridBox(x, -flights * Rise - 8 + lift, -(width / 2 + 4), x + StairOuter, StairTop + lift, width / 2 + 4);

        // Dikey bağlantı kapısının argümanı: tür, kat, yön, geri bağlanma, ters (geçidin ucundan), ara kat kapıları.
        private static int LinkArg(FacilityLinkKind kind, int floors, bool up, int mask, bool reconnect, bool reverse = false) =>
            (int)kind | (floors << 2) | (up ? 1 << 7 : 0) | (reconnect ? 1 << 8 : 0) | (reverse ? 1 << 30 : 0) | ((mask & 0xFFFFF) << 9);

        private static void UnpackLink(int arg, out FacilityLinkKind kind, out int floors, out bool up, out int mask, out bool reconnect,
            out bool reverse)
        {
            kind = (FacilityLinkKind)(arg & 3);
            floors = Math.Max(1, (arg >> 2) & 31);
            up = (arg & (1 << 7)) != 0;
            reconnect = (arg & (1 << 8)) != 0;
            reverse = (arg & (1 << 30)) != 0;
            mask = (arg >> 9) & 0xFFFFF;
        }

        // Derin giriş kuralı: başka alandan bu alana dikey bağlantı en çok kat iner.
        private bool DeepEntry(string from, string to)
        {
            if (from == to) return false;

            foreach (FacilityContextRule rule in catalog.ContextRules)
            {
                if (rule.Kind == FacilityContextRuleKind.DeepEntry && rule.Areas.Count > 0 && rule.AppliesTo(to)) return true;
            }

            return false;
        }

        private FacilityLinkType VerticalType(string to, ulong id, int k)
        {
            FacilityLinkType type = PickType(to, true, id, k);
            if (type == null || type.Kind == FacilityLinkKind.Shaft) return type;

            // Çevre kalabalıksa ya da hedef alan şaft istiyorsa merdiven yerine kare şaft.
            foreach (FacilityContextRule rule in catalog.ContextRules)
            {
                bool shaft = rule.Kind == FacilityContextRuleKind.ShaftWhenDense && context.DensityPerMille >= rule.Min ||
                    rule.Kind == FacilityContextRuleKind.ShaftForArea && rule.Areas.Count > 0 && rule.AppliesTo(to);
                if (!shaft) continue;

                foreach (FacilityLinkType t in catalog.LinkTypes)
                {
                    if (t.Kind == FacilityLinkKind.Shaft && t.Allows(to) && t.Weight > 0) return t;
                }
            }

            return type;
        }

        // Türlerden ağırlıklı seçim (to null: bütün alanlara açık türler; id 0: ilk uyan).
        private FacilityLinkType PickType(string to, bool vertical, ulong id, int k)
        {
            int total = 0;
            foreach (FacilityLinkType t in catalog.LinkTypes)
            {
                if (TypeFits(t, to, vertical)) total += t.Weight;
            }

            if (total <= 0) return null;

            int roll = id == 0 ? 0 : (int)(engine.Draw(id, HashChannel.FacilityLink, k) % (ulong)total);
            foreach (FacilityLinkType t in catalog.LinkTypes)
            {
                if (!TypeFits(t, to, vertical)) continue;
                if (roll < t.Weight) return t;

                roll -= t.Weight;
            }

            return null;
        }

        private static bool TypeFits(FacilityLinkType t, string to, bool vertical) =>
            t.IsVertical == vertical && !t.IsGallery && t.Weight > 0 && (to == null ? t.Areas.Count == 0 : t.Allows(to));

        private static int HalfOf(FacilityLinkType type) => (int)Math.Round((type.InnerWidthMeters + 0.5) * 8.0) / 4 * 4;

        private static int TopOf(FacilityLinkType type) => (int)Math.Round(type.InnerHeightMeters * 16.0) + 4;

        // ---------- Taşıyıcı ayak (DESIGN.md bölüm 19) ----------

        // Bağlantı kapısından ayak: alan, yük ve aralık tutarsa yaklaşma galerisi; ucundaki büyük kapının arkası ayağın
        // hacmidir (parsel). Sırayla: çap (192 → 128 m), derinlik, galeri boyu. Hiçbiri sığmazsa null (olağan dal).
        private LedgerEntry TrySupport(in GrowthSocket socket, int sequence, FacilitySector source, ref string reason)
        {
            FacilitySupportRule rule = catalog.Support;
            FacilityLinkType gallery = catalog.GalleryType;
            if (!rule.Enabled || gallery == null || !rule.AppliesTo(source.Area.Id)) return null;
            if (!engine.Catalog.TryGet(FacilityTemplates.SupportShaft, out IGrowthTemplate template) || !(template is ILayoutTemplate legs)) return null;

            // Aralık: en yakın ayak, en uzun galeri ve en büyük çapla bile 700 m'den yakınsa hiç denenmez.
            long spacing = (long)rule.SpacingMeters * 16;
            long reachable = 16L * (MaxOf(rule.ApproachMeters) + rule.Sizes[0].DiameterMeters);
            FacilitySupport near = State.NearestSupport(socket.LocalX, socket.LocalZ, false);
            if (near != null && spacing > reachable && near.DistanceSquared(socket.LocalX, socket.LocalZ) < (spacing - reachable) * (spacing - reachable))
            {
                return null;
            }

            if (State.RoomsNear(socket.LocalX, socket.LocalY, socket.LocalZ, rule.LoadHorizontalMeters * 16, rule.LoadVerticalMeters * 16) < rule.MinRooms)
            {
                return null;
            }

            int above = rule.AboveMin + (int)(engine.Draw(socket.Id, HashChannel.FacilitySupport, 0) % (ulong)(rule.AboveMax - rule.AboveMin + 1));
            int half = HalfOf(gallery), top = TopOf(gallery);
            FacilityPlacement p = FacilityPlacement.At(socket);
            // Derinlik listede hash ile seçilen yerden başlar ve yalnızca kısalır (harita turu 1: hep en derin ayak
            // tesisin üç katı boyundaydı; hedefte bir buçuk katı).
            int first = (int)(engine.Draw(socket.Id, HashChannel.FacilitySupport, 2) % (ulong)rule.BelowSteps.Count);
            foreach (FacilitySupportSize size in rule.Sizes)
            {
                for (int b = first; b < rule.BelowSteps.Count; b++)
                {
                    int below = rule.BelowSteps[b];
                    FacilitySupportLayout layout;
                    try
                    {
                        layout = new FacilitySupportLayout(size.DiameterMeters, size.Sides, size.IntervalMeters, above, below, 0,
                            rule.Open.TopExtensionMeters, rule.Open.BottomExtensionMeters);
                        legs.Build(layout.Write());
                    }
                    catch (ArgumentException exception)
                    {
                        engine.Report($"Taşıyıcı ayak kurulamadı ({size}, {above}+{below}): {exception.Message}");
                        continue;
                    }

                    foreach (int meters in rule.ApproachMeters)
                    {
                        LedgerEntry entry = TryApproach(socket, sequence, source, layout, meters * 16, half, top, spacing, p, ref reason);
                        if (entry != null) return entry;
                    }
                }
            }

            pending.Clear();
            return null;
        }

        private LedgerEntry TryApproach(in GrowthSocket socket, int sequence, FacilitySector source, FacilitySupportLayout layout, int length,
            int half, int top, long spacing, in FacilityPlacement p, ref string reason)
        {
            // Ayağın girişi galerinin ucundaki büyük kapının karşısında; merkezler arası aralık denetlenir.
            p.MapPoint(length, 0, out int ex, out int ez);
            var lp = FacilityPlacement.At(ex, socket.LocalY, ez, p.MapFacing(SocketFacing.East));
            layout.CenterOf(lp, out int cx, out int cz);
            foreach (FacilitySupport other in State.Supports)
            {
                if (other.DistanceSquared(cx, cz) < spacing * spacing)
                {
                    reason = "başka ayağa yakın";
                    return null;
                }
            }

            pending.Clear();
            BeginShape();
            boxes.Add(new GridBox(0, Low, -half, length - MouthLength, top, half));
            boxes.Add(new GridBox(length - MouthLength, Low, -MouthHalf, length, top, MouthHalf));
            int far = AddBigDoor(length, 0, SocketFacing.East, DoorRole.SupportShaft, layout.Pack());
            AddJoin(length - MouthLength, false);
            foreach (GridBox b in boxes)
            {
                if (!Free(p.Map(b), null, 0, source.Id, socket.Id, 0, out reason)) return null;

                pending.Add(p.Map(b));
            }

            // Ayağın hacmi: hiçbir sektör ve parça giremez.
            GridBox leg = lp.Map(layout.Box);
            if (!Free(leg, null, 0, 0, socket.Id, 0, out reason))
            {
                reason = $"ayak sığmadı ({reason})";
                return null;
            }

            pending.Add(leg);
            AddParcel(far, leg);

            // Kapıların önündeki ağızlar (galerinin ilk parçası) ayrılır; en az üçü boş olmalı.
            int free = 0;
            for (int k = 0; k < layout.DoorCount; k++)
            {
                if (k == layout.Entry) continue;

                GridBox mouth = LegMouth(layout, lp, k);
                if (!Free(mouth, null, 0, 0, socket.Id, 0, out _)) continue;

                pending.Add(mouth);
                AddParcel(far, mouth);
                free++;
            }

            if (free < Math.Min(3, layout.DoorCount - 1))
            {
                reason = "ayağın kapılarının önü dolu";
                return null;
            }

            FacilityNotes notes = Notes(FacilityPieceKind.Gallery, source.Id, 0);
            notes.Link = FacilityLinkKind.Gallery;
            notes.OtherSector = source.Id;
            LastNote = $"taşıyıcı ayağa galeri ({length / 16} m, {layout})";
            return Grow(socket, sequence, FacilityTemplates.Gallery, p, notes, ref reason);
        }

        // Ayağın k. kapısının önündeki ağız (kök çerçeve; lp: ayağın girişinin yerleşimi).
        private static GridBox LegMouth(FacilitySupportLayout layout, in FacilityPlacement lp, int k)
        {
            layout.DoorPoint(k, out int x, out int z);
            lp.MapPoint(x, z, out int wx, out int wz);
            var at = FacilityPlacement.At(wx, lp.Dy + layout.DoorY(k), wz, lp.MapFacing(layout.FacingOf(k)));
            return at.Map(new GridBox(0, Low, -MouthHalf, MouthLength, MouthTop, MouthHalf));
        }

        private static int MaxOf(IReadOnlyList<int> list)
        {
            int max = 0;
            foreach (int v in list) max = Math.Max(max, v);
            return max;
        }

        // Yaklaşma galerisinin büyük kapısı açıldı: ayak kurulur (hacmi parselinde). Kapıları galeriye açılır.
        private LedgerEntry SupportShaft(in GrowthSocket socket, int sequence, FacilityDoor door, ref string reason)
        {
            if (!engine.Catalog.TryGet(FacilityTemplates.SupportShaft, out IGrowthTemplate template) || !(template is ILayoutTemplate legs))
            {
                reason = "ayak şablonu yok";
                return null;
            }

            int seed = (int)(engine.Draw(socket.Id, HashChannel.FacilitySupport, 1) & 0x7FFFFFFF);
            FacilitySupportOpening open = catalog.Support.Open;
            string text = FacilitySupportLayout.Unpack(door.Arg, seed, open.TopExtensionMeters, open.BottomExtensionMeters).Write();
            FacilitySupportLayout layout;
            try
            {
                layout = ((FacilitySupportShape)legs.Build(text)).Layout;
            }
            catch (ArgumentException exception)
            {
                engine.Report($"Taşıyıcı ayak kurulamadı: {exception.Message}");
                reason = "ayak kurulamadı";
                return null;
            }

            FacilityPlacement p = FacilityPlacement.At(socket);
            if (!engine.FitsWorld(frame, p.Map(layout.Box), out reason)) return null;

            State.TryGetParcel(socket.Id, out GridBox[] parcel);
            var notes = new FacilityNotes
            {
                Kind = FacilityPieceKind.SupportShaft, Sector = door.Sector, Floor = 0, Link = FacilityLinkKind.Gallery,
                Roles = new DoorRole[layout.DoorCount], Args = new int[layout.DoorCount], OtherSector = door.Sector,
            };
            for (int k = 0; k < layout.DoorCount; k++)
            {
                if (k == layout.Entry) continue;

                notes.Roles[k] = DoorRole.SupportDoor;
                GridBox mouth = LegMouth(layout, p, k);
                if (parcel != null && InsideAny(parcel, mouth)) notes.Parcels.Add((k, mouth));
            }

            LastNote = $"taşıyıcı ayak ({layout})";
            var entry = LedgerEntry.Grown(sequence, socket, template.Id, 0, p.Turns, p.Dx, p.Dy, p.Dz, layout.Entry, text, notes.ToText());
            return engine.Prepare(entry, template, out reason) ? entry : null;
        }

        // Ayağın kapısı açıldı: büyük galeri (ağız + gövde), ucunda yeni sektör ve yanlarında 2-4 bağlantı kapısı.
        private LedgerEntry SupportGallery(in GrowthSocket socket, int sequence, FacilityDoor door, ref string reason)
        {
            FacilityLinkType type = catalog.GalleryType;
            if (type == null || !State.TryGetSector(door.Sector, out FacilitySector legSector) || legSector.Area == null) return null;

            State.TryGetSupportOfDoor(socket.Id, out FacilitySupport leg);
            bool lowest = leg != null && leg.DoorIndex(socket.Id) == leg.Layout.DoorCount - 1;
            FacilityArea area = GalleryArea(socket, legSector.Area, lowest);
            string sub = PickSubSection(area, socket.Id, 7);
            bool checkpoint = area.Access > legSector.Area.Access;
            FacilitySupportRule rule = catalog.Support;
            int half = HalfOf(type), top = TopOf(type);
            int span = (type.Max - type.Min) / 4 + 1;
            int start = type.Min + (int)(engine.Draw(socket.Id, HashChannel.FacilityGallery, 0) % (ulong)span) * 4;
            int sides = rule.FarDoorsMin + (int)(engine.Draw(socket.Id, HashChannel.FacilityGallery, 1) % (ulong)(rule.FarDoorsMax - rule.FarDoorsMin + 1));
            FacilityPlacement p = FacilityPlacement.At(socket);
            foreach (int meters in new[] { start, (type.Min + type.Max) / 2, type.Min })
            {
                int length = Math.Max(MouthLength + 256, meters * 16);
                for (int withSector = 1; withSector >= 0; withSector--)
                {
                    pending.Clear();
                    BeginGallery(socket, length, half, top, checkpoint);
                    bool ok = true;
                    foreach (GridBox b in boxes)
                    {
                        if (!Free(p.Map(b), null, 0, 0, socket.Id, 0, out reason))
                        {
                            ok = false;
                            break;
                        }

                        pending.Add(p.Map(b));
                    }

                    if (!ok) break;

                    // Yan bağlantı kapıları uca yakın, iki yana sırayla; önlerindeki şerit boşsa.
                    for (int j = 0; j < sides; j++)
                    {
                        int side = j % 2 == 0 ? 1 : -1;
                        int x = length - 128 - j / 2 * 192;
                        if (x - LaneHalf < MouthLength + 32) break;

                        GridBox lane = side > 0
                            ? new GridBox(x - LaneHalf, Low, half, x + LaneHalf, LaneTop, half + 64)
                            : new GridBox(x - LaneHalf, Low, -half - 64, x + LaneHalf, LaneTop, -half);
                        if (!Free(p.Map(lane), null, 0, 0, socket.Id, 0, out _)) continue;

                        int d = AddDoor(x, side * half, side > 0 ? SocketFacing.North : SocketFacing.South, DoorRole.SectorLink, 0);
                        AddParcel(d, p.Map(lane));
                        pending.Add(p.Map(lane));
                    }

                    FacilityNotes notes;
                    if (withSector == 1)
                    {
                        p.MapPoint(length, 0, out int ex, out int ez);
                        var at = new FacilityPlacement(p.Turns, ex, socket.LocalY, ez);
                        FacilitySectorPlan plan = PlanSector(socket.Id, area, sub, at, legSector.Id, 1, ref reason);
                        if (plan == null) continue;

                        AddDoor(length, 0, SocketFacing.East, DoorRole.SectorEntrance, 0);
                        notes = Notes(FacilityPieceKind.Gallery, plan.Id, 0);
                        notes.NewSector = plan;
                        notes.Target = plan.Id;
                        LastNote = $"büyük galeri ({length / 16} m) → {area.Name}{(checkpoint ? " (kontrol noktası)" : string.Empty)}";
                    }
                    else
                    {
                        // Sektör sığmadı: ucunda da bağlantı kapısı (ayağın sektörünün).
                        var lane = new GridBox(length, Low, -LaneHalf, length + 64, LaneTop, LaneHalf);
                        if (Free(p.Map(lane), null, 0, 0, socket.Id, 0, out _))
                        {
                            int d = AddDoor(length, 0, SocketFacing.East, DoorRole.SectorLink, 0);
                            AddParcel(d, p.Map(lane));
                        }

                        if (roles.Count < 2) continue;

                        notes = Notes(FacilityPieceKind.Gallery, legSector.Id, 0);
                        LastNote = $"büyük galeri ({length / 16} m, sektörsüz)";
                    }

                    notes.OtherSector = legSector.Id;
                    notes.Checkpoint = checkpoint;
                    notes.Link = FacilityLinkKind.Gallery;
                    AddJoin(MouthLength, checkpoint);
                    LedgerEntry entry = Grow(socket, sequence, FacilityTemplates.Gallery, p, notes, ref reason);
                    if (entry != null) return entry;
                }
            }

            pending.Clear();
            return MouthDeadEnd(socket, sequence, legSector, ref reason);
        }

        // Galerinin ağzı ve gövdesi; giriş büyük kapı (ağızla gövde arası geçit rollü kapılardan sonra eklenir: AddJoin).
        private void BeginGallery(in GrowthSocket socket, int length, int half, int top, bool checkpoint)
        {
            BeginShape();
            doors[0] = FacilityLayoutTemplate.Door(0, 0, 0, SocketFacing.West, socket.Width, socket.Height);
            boxes.Add(new GridBox(0, Low, -MouthHalf, MouthLength, top, MouthHalf));
            boxes.Add(new GridBox(MouthLength, Low, -half, length, top, half));
        }

        // Büyük kapının arkasında çıkmaz: yalnızca galerinin ağzı.
        private LedgerEntry MouthDeadEnd(in GrowthSocket socket, int sequence, FacilitySector sector, ref string reason)
        {
            FacilityPlacement p = FacilityPlacement.At(socket);
            BeginShape();
            doors[0] = FacilityLayoutTemplate.Door(0, 0, 0, SocketFacing.West, socket.Width, socket.Height);
            boxes.Add(new GridBox(0, Low, -MouthHalf, MouthDeadLength, MouthTop, MouthHalf));
            if (!Free(p.Map(boxes[0]), null, 0, 0, socket.Id, 0, out reason)) return null;

            LastNote = "çıkmaz (galeri ağzı)";
            return Grow(socket, sequence, FacilityTemplates.Gallery, p, Notes(FacilityPieceKind.DeadEnd, sector?.Id ?? 0, 0), ref reason);
        }

        // Galerinin alanı: kapının yatayda ±160 m'sindeki, kapının katında ya da üstündeki en yakın sektörün alanı; o
        // 40 m'den yukarıdaysa komşuluk tablosunun aşağı satırlarından. En alt kapıda yakında Gizli varsa onun aşağısı
        // (Eski Tesis). Hiç sektör yoksa ayağın alanı.
        private FacilityArea GalleryArea(in GrowthSocket socket, FacilityArea legArea, bool lowest)
        {
            FacilitySector best = null;
            FacilityArea deep = null;
            long bestGap = long.MaxValue, bestDistance = long.MaxValue;
            foreach (FacilitySector s in State.Sectors)
            {
                if (s.Area == null) continue;

                GridBox b = s.Plan.Box;
                long dx = (b.MinX + b.MaxX) / 2 - socket.LocalX, dz = (b.MinZ + b.MaxZ) / 2 - socket.LocalZ;
                if (Math.Abs(dx) > GalleryAreaReach || Math.Abs(dz) > GalleryAreaReach) continue;
                if (s.Area.Id == FacilityCatalog.Gizli) deep = s.Area;

                long gap = s.Plan.OriginY - socket.LocalY;
                if (gap < 0) continue;

                long distance = dx * dx + dz * dz;
                if (gap > bestGap || gap == bestGap && distance >= bestDistance) continue;

                best = s;
                bestGap = gap;
                bestDistance = distance;
            }

            if (lowest && deep != null) return DownNeighbour(deep, socket.Id) ?? deep;

            FacilityArea area = best?.Area ?? legArea;
            if (best != null && bestGap > catalog.Support.AreaGapMeters * 16) area = DownNeighbour(area, socket.Id) ?? area;
            return area;
        }

        // Sektör kutusu yasak komşusunun kutusuna değiyor mu (1 m pay)?
        private bool TouchesForbidden(in GridBox box, FacilityArea area)
        {
            foreach (FacilitySector s in State.Sectors)
            {
                if (s.Area == null || !catalog.AreForbidden(area.Id, s.Area.Id)) continue;

                GridBox b = s.Plan.Box;
                if (box.MinX <= b.MaxX + 16 && b.MinX <= box.MaxX + 16 && box.MinY <= b.MaxY + 16 && b.MinY <= box.MaxY + 16 &&
                    box.MinZ <= b.MaxZ + 16 && b.MinZ <= box.MaxZ + 16)
                {
                    return true;
                }
            }

            return false;
        }

        // Komşuluk tablosunun aşağı satırlarından ağırlıklı seçim (hash; yoksa null).
        private FacilityArea DownNeighbour(FacilityArea from, ulong id)
        {
            long total = 0;
            foreach (FacilityAreaLink link in from.Neighbours)
            {
                if (link.Direction == FacilityDirection.Down && link.Weight > 0 && catalog.Area(link.AreaId) != null) total += link.Weight;
            }

            if (total <= 0) return null;

            long roll = (long)(engine.Draw(id, HashChannel.FacilityGallery, 2) % (ulong)total);
            foreach (FacilityAreaLink link in from.Neighbours)
            {
                if (link.Direction != FacilityDirection.Down || link.Weight <= 0 || catalog.Area(link.AreaId) == null) continue;
                if (roll < link.Weight) return catalog.Area(link.AreaId);

                roll -= link.Weight;
            }

            return null;
        }

        // Çekim: yakındaki kurulmuş ayağın açılmamış kapıları, yakından uzağa. Aynı katta yol (düz, L, Z) + ağız; kat
        // farkında koridor + merdiven + koridor, son parça ağız. Uzak kapı büyük kapının tam karşısıdır (kural a).
        private LedgerEntry Pull(in GrowthSocket socket, int sequence, FacilitySector source, int half, int top, int laneDepth, ref string reason)
        {
            FacilitySupportRule rule = catalog.Support;
            if (!rule.Enabled) return null;

            FacilitySupport leg = State.NearestSupport(socket.LocalX, socket.LocalZ, true);
            if (leg == null) return null;

            long reach = (long)rule.PullMeters * 16 + leg.Layout.Apothem;
            if (leg.DistanceSquared(socket.LocalX, socket.LocalZ) > reach * reach) return null;
            if (!State.TryGetSector(leg.Sector, out FacilitySector legSector) || legSector.Area == null) return null;
            if (catalog.AreForbidden(source.Area.Id, legSector.Area.Id)) return null;

            int floors = catalog.Tuning.ReconnectMaxFloors;
            legDoors.Clear();
            for (int k = 0; k < leg.Doors.Count; k++)
            {
                ulong id = leg.Doors[k];
                if (engine.Ledger.TryGetEntry(id, out _) || !State.TryGetDoor(id, out FacilityDoor d) || d.Role != DoorRole.SupportDoor) continue;

                int dy = leg.DoorY[k] - socket.LocalY;
                if (dy % FloorStep != 0 || Math.Abs(dy) > floors * FloorStep) continue;
                if (!engine.Ledger.TryGetExit(id, out GrowthSocket target)) continue;

                legDoors.Add((target, Math.Abs(target.LocalX - socket.LocalX) + Math.Abs(target.LocalZ - socket.LocalZ) + 2 * Math.Abs(dy)));
            }

            legDoors.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Target.Id.CompareTo(b.Target.Id));
            int checkpoint = legSector.Area.Access != source.Area.Access ? CheckpointLength : 0;
            for (int i = 0; i < legDoors.Count && i < MaxPullTries; i++)
            {
                GrowthSocket target = legDoors[i].Target;
                pending.Clear();
                LedgerEntry entry = target.LocalY == socket.LocalY
                    ? ConnectToSupport(socket, sequence, source, legSector, target, half, top, checkpoint, ref reason)
                    : ReconnectByStairs(socket, sequence, source, legSector, target, half, top, checkpoint, laneDepth, ref reason);
                if (entry == null) continue;

                LastNote = $"ayağa çekildi ({(target.LocalY == socket.LocalY ? "aynı kat" : "koridor + merdiven + koridor")})";
                return entry;
            }

            pending.Clear();
            return null;
        }

        private LedgerEntry ConnectToSupport(in GrowthSocket socket, int sequence, FacilitySector source, FacilitySector legSector,
            in GrowthSocket target, int half, int top, int checkpoint, ref string reason)
        {
            FacilityPlacement p = FacilityPlacement.At(socket);
            MouthOf(target, out int vx, out int vz, out GridBox mouth);
            p.UnmapPoint(vx, vz, out int ux, out int uz);
            if ((ux & 3) != 0 || (uz & 3) != 0) return null;
            p.UnmapPoint(target.LocalX, target.LocalZ, out int bx, out int bz);
            SocketFacing facing = p.UnmapFacing(target.Facing);
            if (!Free(mouth, null, source.Id, 0, socket.Id, target.Id, out reason)) return null;

            for (int variant = 0; variant < 3; variant++)
            {
                if (!FacilityPaths.Build(ux, uz, facing, half, top, checkpoint, variant, path, joins, out int fx, out int fz, out SocketFacing ff))
                {
                    return null;
                }

                bool ok = !TooNarrow(path);
                foreach (GridBox b in path)
                {
                    if (!ok) break;
                    if (Free(p.Map(b), null, source.Id, 0, socket.Id, target.Id, out reason)) continue;

                    ok = false;
                    break;
                }

                if (ok)
                {
                    BeginShape();
                    boxes.AddRange(path);
                    boxes.Add(p.Unmap(mouth));
                    AddBigDoor(bx, bz, Socket.Opposite(facing), DoorRole.None, 0);
                    doors.AddRange(joins);
                    doors.Add(FacilityLayoutTemplate.Door(fx, 0, fz, ff));
                    doors.Add(FacilityLayoutTemplate.Door(fx, 0, fz, Socket.Opposite(ff)));
                    FacilityNotes notes = Notes(FacilityPieceKind.Reconnect, source.Id, 0);
                    notes.Target = target.Id;
                    notes.OtherSector = legSector.Id;
                    notes.Checkpoint = checkpoint > 0;
                    return Grow(socket, sequence, FacilityTemplates.Link, p, notes, ref reason);
                }

                // Düz ve L biçiminin tek hali vardır.
                if (facing != SocketFacing.East && (facing != SocketFacing.West || uz == 0)) return null;
            }

            return null;
        }

        // Büyük kapının önündeki ağız (kök çerçeve) ve ağzın dış ucu (yolun hedefi; kapıyla aynı yöne bakar).
        private static void MouthOf(in GrowthSocket target, out int x, out int z, out GridBox mouth)
        {
            FacilityPlacement tp = FacilityPlacement.At(target);
            tp.MapPoint(MouthLength, 0, out x, out z);
            mouth = tp.Map(new GridBox(0, Low, -MouthHalf, MouthLength, MouthTop, MouthHalf));
        }

        // Ağzın önüne kayan hedefte Z yolunun orta kolu çok kısa kalabilir: iç ölçü 2 m'den az kutu kurulamaz.
        private static bool TooNarrow(List<GridBox> list)
        {
            foreach (GridBox b in list)
            {
                if (b.MaxX - b.MinX < 40 || b.MaxZ - b.MinZ < 40) return true;
            }

            return false;
        }

        private static bool IsBig(in GrowthSocket socket) =>
            socket.Width == FacilitySupportLayout.DoorWidthCentimeters && socket.Height == FacilitySupportLayout.DoorHeightCentimeters;

        private int AddBigDoor(int x, int z, SocketFacing facing, DoorRole role, int arg)
        {
            doors.Add(FacilityLayoutTemplate.Door(x, 0, z, facing, FacilitySupportLayout.DoorWidthCentimeters, FacilitySupportLayout.DoorHeightCentimeters));
            roles.Add(role);
            args.Add(arg);
            return roles.Count - 1;
        }

        // Ağızla gövde arası: açık geçit ya da (kontrol noktası) standart kapı çifti.
        private void AddJoin(int x, bool checkpoint)
        {
            if (checkpoint)
            {
                doors.Add(FacilityLayoutTemplate.Door(x, 0, 0, SocketFacing.East));
                doors.Add(FacilityLayoutTemplate.Door(x, 0, 0, SocketFacing.West));
                return;
            }

            doors.Add(FacilityLayoutTemplate.Open(x, 0, 0, SocketFacing.East, JoinWidth, JoinHeight));
            doors.Add(FacilityLayoutTemplate.Open(x, 0, 0, SocketFacing.West, JoinWidth, JoinHeight));
        }

        // ---------- Yedekler ----------

        private LedgerEntry Fallback(in GrowthSocket socket, int sequence, FacilitySector sector, FacilityDoor door, GrowthPiece parent,
            ref string reason)
        {
            bool onMain = OnMain(parent);
            ulong own = sector?.Id ?? 0;
            FacilityPlacement p = FacilityPlacement.At(socket);

            // Büyük kapının arkasına standart kapılı parça gelmez: galeri ağzı (çıkmaz) ya da kilit.
            if (IsBig(socket)) return MouthDeadEnd(socket, sequence, sector, ref reason);

            // Merdivenin ve şaftın arkasına yalnızca yeri önceden ayrılmış koridor gelir; yedeği yoktur.
            if (parent != null && State.TryGetPiece(parent.Index, out FacilityPieceInfo from) && from.Kind == FacilityPieceKind.Stair) return null;

            // Bağlantı kapısı ve dikey bağlantının kapıları: önce çıkmaz (gezilir).
            if (door.Role == DoorRole.SectorLink || door.Role == DoorRole.LinkStair || door.Role == DoorRole.Passage)
            {
                LedgerEntry entry = DeadEnd(socket, sequence, sector, ref reason);
                if (entry != null) return entry;
            }

            // Ana koridora küçük oda doğrudan açılmaz: önce kısa koridor (ucu koridor ucu olur).
            if (IsEndDoor(onMain ? parent : null, socket))
            {
                // Uç kapısının arkasına düz kısa koridor gelmez: L koridor ve ucunda oda ya da kısa koridor + depo.
                bool turnFirst = (engine.Draw(socket.Id, HashChannel.FacilityTurn, 3) & 1) == 0;
                for (int k = 0; k < 2; k++)
                {
                    bool isTurn = k == 0 == turnFirst;
                    if (isTurn)
                    {
                        if (!TryShortTurn(socket, p, own, own, true, ref reason)) continue;
                    }
                    else
                    {
                        BeginDepot();
                        if (!Free(p.Map(boxes[0]), null, own, own, socket.Id, 0, out reason) || !Free(p.Map(boxes[1]), null, own, own, socket.Id, 0, out reason)) continue;
                    }

                    LastNote = isTurn ? "L koridor (yedek)" : "kısa koridor ve depo (yedek)";
                    return Grow(socket, sequence, FacilityTemplates.Stub, p, Notes(FacilityPieceKind.Stub, own, door.Floor), ref reason);
                }
            }
            else if (onMain || door.Role == DoorRole.SectorLink)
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
                    LedgerEntry entry = TryRoom(socket, sequence, sector, door, room, v, null, FacilityPieceKind.Room, DoorRole.Room, false, ref reason);
                    if (entry != null) return entry;
                }
            }

            if (NicheAllowed(socket) && engine.Catalog.TryGet(FacilityTemplates.Alcove, out IGrowthTemplate alcove))
            {
                LedgerEntry entry = TryRoom(socket, sequence, sector, door, alcove, 0, null, FacilityPieceKind.Alcove, DoorRole.Room, false, ref reason);
                if (entry != null) return entry;

                // Sektör kutusu dışında kalan kapı: kutusuz dene.
                entry = TryRoom(socket, sequence, sector, door, alcove, 0, null, FacilityPieceKind.Alcove, DoorRole.Room, true, ref reason);
                if (entry != null) return entry;
            }

            return null;
        }

        // ---------- Ortak ----------

        private bool OnMain(GrowthPiece piece) =>
            piece != null && State.TryGetPiece(piece.Index, out FacilityPieceInfo info) && info.Kind == FacilityPieceKind.MainCorridor;

        private bool NicheAllowed(in GrowthSocket socket) =>
            engine.Ledger.TryGetPiece(socket.CellId, out GrowthPiece piece) && State.TryGetPiece(piece.Index, out FacilityPieceInfo info) &&
            FacilityBuildingMetrics.IsNicheHost(info.Kind);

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
                engine.Report($"Tesis parçası kurulamadı ({templateId}): {exception.Message} [{text}]");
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

            if (State.SectorOverlaps(box, own, allow))
            {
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
