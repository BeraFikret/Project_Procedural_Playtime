using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Lab bloğu: kabuk (eager; site üretiminde) + katlar (tembel; istendikçe, kilitli küçük önbellek).
    /// <para>
    /// Yerel çerçeve (metre, tamsayı): eksene hizalı, yaw 0. X dizisi: Z-hattı, sütun, Z-hattı, ..., Z-hattı.
    /// Z dizisi: güney şerit, X-hattı 0, ada 0, X-hattı 1, ..., X-hattı Nx-1, kuzey şerit. Komşu iç
    /// dikdörtgenler arasında tam 1 m (iki 0.5 m'lik duvar) vardır; böylece her ölçü tam metredir.
    /// </para>
    /// <para>
    /// Hücre kimliği: Key | (kat × 512 + yerel sıra). Merdiven çekirdekleri kat alanı 15'tedir.
    /// </para>
    /// </summary>
    public sealed class LabBlock
    {
        public const int FloorPitch = 56;      // 3.5 m
        public const int RoomHeight = 44;      // 2.75 m
        public const int WallCentimeters = 50;
        public const int PerFloor = 512;
        public const int StairFloorField = 15;
        /// <summary>Bir blokta en çok kat; önbellek hepsini tutar (sırayla gezen sorgu kendi katını düşürmesin).</summary>
        public const int MaxFloors = 12;
        public const int MaxCachedFloors = MaxFloors;

        // Merdiven çekirdeği: 8.125 m uzun (kol 1.75 m), 6 m geniş; her katta bir kapı.
        public const int StairLength = 130;
        public const int StairWidth = 96;
        public const int StairSlotMeters = 6;

        /// <summary>Giriş holü: giriş kavşağının önünde, bloğun dışında 2 m'lik parça (yerel sıra 31).</summary>
        public const int PorchMeters = 2;
        public const int PorchLocal = 31;

        /// <summary>İki katlı oda: (çift f, f + 1) kat çifti bu olasılıkla çifttir; çiftte ada odalarının bir kısmı iki katlı.</summary>
        public const int TallPairPercent = 70;
        public const int TallRoomPercent = 50;
        public const int TallRoomHeight = FloorPitch + RoomHeight;
        private const int DrawTallPair = 9000;
        private const int DrawTallRoom = 9100;

        private readonly int[] xStart;
        private readonly int[] xSize;
        private readonly int[] zStart;
        private readonly int[] zSize;
        private readonly int[] stairColumns;
        private readonly bool[] stairNorth;
        private readonly LabDepartmentType[] departments;

        private readonly object gate = new object();
        private readonly LabFloor[] floors;
        private readonly List<int> recent = new List<int>(MaxCachedFloors + 1);
        private readonly StructureCell[] stairs;

        public ulong Key { get; }
        public ulong Hash { get; }
        public int Index { get; }
        public int Tier { get; }
        public LabSkeletonKind Skeleton { get; }
        public int CorridorWidth { get; }
        public int Nx { get; }
        public int Nz { get; }
        public int FloorCount { get; }
        public int TopFloorY { get; }
        public int EntryFloor { get; }
        public int EntryLine { get; }
        public int EntryColumn { get; }
        public int EntryEdge { get; }
        public PortalLink EntryLink { get; }
        public double OriginX { get; }
        public double OriginZ { get; }
        public Aabb Bounds { get; }

        public int StairCount => stairColumns.Length;
        public int Columns => Nz - 1;
        public int Rows => 2 * Nx;

        /// <summary>Üretilmiş kat sayısı (tanılama).</summary>
        public int GeneratedFloorCount { get; private set; }

        /// <summary>Arka planda (Prefetch) üretilen kat sayısı; GeneratedFloorCount'un parçası.</summary>
        public int PrefetchedFloorCount { get; private set; }

        /// <summary>Arka planda üretimi süren kat sayısı.</summary>
        public int PendingFloorCount
        {
            get
            {
                lock (gate) return pendingFloors.Count;
            }
        }

        private readonly HashSet<int> pendingFloors = new HashSet<int>();
        private readonly HashSet<int> failedFloors = new HashSet<int>(); // arka planda hata veren katlar yeniden denenmez

        public LabBlock(
            ulong key, ulong hash, int index, int tier, LabSkeletonKind skeleton, int corridorWidth,
            int[] xSizes, int[] zSizes, int floorCount, int topFloorY, int entryFloor, int entryLine, int entryColumn,
            int entryEdge, PortalLink entryLink, double originX, double originZ, int[] stairColumns, bool[] stairNorth,
            LabDepartmentType[] departments, LabCatalog catalog)
        {
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            Key = key;
            Hash = hash;
            Index = index;
            Tier = tier;
            Skeleton = skeleton;
            CorridorWidth = corridorWidth;
            Nz = (xSizes.Length + 1) / 2;
            Nx = (zSizes.Length - 1) / 2;
            xSize = xSizes;
            zSize = zSizes;
            xStart = Starts(xSizes);
            zStart = Starts(zSizes);
            FloorCount = floorCount;
            TopFloorY = topFloorY;
            EntryFloor = entryFloor;
            EntryLine = entryLine;
            EntryColumn = entryColumn;
            EntryEdge = entryEdge;
            EntryLink = entryLink;
            OriginX = originX;
            OriginZ = originZ;
            this.stairColumns = stairColumns;
            this.stairNorth = stairNorth;
            this.departments = departments;
            floors = new LabFloor[floorCount];
            stairs = new StructureCell[stairColumns.Length];

            double top = StructureUnits.ToMeters(topFloorY) + StructureUnits.ToMeters(Stairwell.TopClearance) + 0.2;
            double bottom = StructureUnits.ToMeters(FloorY(floorCount - 1)) - PrismRoom.FloorThicknessMeters;
            GetPorchRect(out int px0, out int px1, out int pz0, out int pz1);
            Bounds = new Aabb(
                new Vec3(originX + Math.Min(-0.5, px0 - 0.5), bottom, originZ + Math.Min(-0.5, pz0 - 0.5)),
                new Vec3(originX + Math.Max(WidthMeters + 0.5, px1 + 0.5), top, originZ + Math.Max(DepthMeters + 0.5, pz1 + 0.5)));
        }

        /// <summary>İç alanın X ve Z boyu (metre; dış duvarlar hariç).</summary>
        public int WidthMeters => xStart[xStart.Length - 1] + xSize[xSize.Length - 1];
        public int DepthMeters => zStart[zStart.Length - 1] + zSize[zSize.Length - 1];

        public int FloorY(int floor) => TopFloorY - floor * FloorPitch;

        /// <summary>
        /// Holün iç uzunluğu (metre). Kuzey/güney girişte şeridin boyu kadar uzar: ikinci kol şerit odalarının
        /// yanından geçmez, bloğun yüzünden 2 m dışarıda başlar.
        /// </summary>
        public static int PorchLength(int entryEdge, int[] zSizes) =>
            entryEdge == 0 ? zSizes[0] + PorchMeters : entryEdge == 2 ? zSizes[zSizes.Length - 1] + PorchMeters : PorchMeters;

        /// <summary>Giriş holünün yerel iç dikdörtgeni (metre): giriş kenarının dışında, kavşak genişliğinde.</summary>
        public void GetPorchRect(out int x0, out int x1, out int z0, out int z1)
        {
            int jx0 = xStart[2 * EntryColumn], jz0 = zStart[1 + 2 * EntryLine], w = CorridorWidth;
            x0 = jx0;
            x1 = jx0 + w;
            z0 = jz0;
            z1 = jz0 + w;
            // Kavşağa bitişik (1 m duvar arası); şeritler kavşak sütunlarını kaplamadığı için yer boştur.
            switch (EntryEdge)
            {
                case 3:
                    x0 = jx0 - 1 - PorchMeters;
                    x1 = jx0 - 1;
                    break;
                case 1:
                    x0 = jx0 + w + 1;
                    x1 = jx0 + w + 1 + PorchMeters;
                    break;
                case 0:
                    z0 = jz0 - 1 - PorchLength(EntryEdge, zSize);
                    z1 = jz0 - 1;
                    break;
                default:
                    z0 = jz0 + w + 1;
                    z1 = jz0 + w + 1 + PorchLength(EntryEdge, zSize);
                    break;
            }
        }

        public int XStart(int index) => xStart[index];
        public int XSize(int index) => xSize[index];
        public int ZStart(int index) => zStart[index];
        public int ZSize(int index) => zSize[index];
        public int StairColumn(int stair) => stairColumns[stair];
        public bool IsStairNorth(int stair) => stairNorth[stair];

        /// <summary>Katın bölümü (3 katlık gruplar; sonraki grup aynı bölümü sürdürebilir).</summary>
        public LabDepartmentType DepartmentOf(int floor) => departments[floor];

        /// <summary>Bloğun veri tablosu (bölümler, oda tipleri, mobilya).</summary>
        public LabCatalog Catalog { get; }

        public ulong CellId(int floor, int local) => Key | (ulong)(floor * PerFloor + local);

        public ulong StairId(int stair) => CellId(StairFloorField, stair);

        /// <summary>Üst kat f ile alt kat f + 1 iki katlı oda çifti mi? (f çift, iki kat aynı bölümde)</summary>
        public bool IsTallPair(int upperFloor) =>
            upperFloor >= 0 && upperFloor % 2 == 0 && upperFloor + 1 < FloorCount &&
            departments[upperFloor] == departments[upperFloor + 1] &&
            SiteRandom.Pick(SiteRandom.Draw(Hash, DrawTallPair + upperFloor), 100) < TallPairPercent;

        /// <summary>Kat bir çiftin alt katı mı?</summary>
        public bool IsTallLower(int floor) => floor % 2 == 1 && IsTallPair(floor - 1);

        /// <summary>Oda yuvaları hangi katın çekilişinden? Çiftin alt katı üst katın yuvalarını kullanır (galeri hizası).</summary>
        public int SlotFloor(int floor) => IsTallLower(floor) ? floor - 1 : floor;

        /// <summary>Adanın öbür yarısındaki sıra (sırt sırta oda); dış şeritte -1.</summary>
        public int PartnerRow(int row) => row == 0 || row == Rows - 1 ? -1 : row % 2 == 1 ? row + 1 : row - 1;

        /// <summary>Sıranın arka kenarı: tek sırada kapı güneyde, arka kuzey (2); çift sırada tersi (0).</summary>
        public static int BackEdge(int row) => row % 2 == 1 ? 2 : 0;

        /// <summary>
        /// İki katlı odanın galerisi var mı? Ada odasıysa ve arkasındaki (öbür yarı) oda iki katlı değilse: o odanın üst
        /// kattaki karşılığı galeridir.
        /// </summary>
        public bool HasGallery(int lowerFloor, int row, int column, int slot)
        {
            int partner = PartnerRow(row);
            return partner >= 0 && IsTallRoom(lowerFloor, row, column, slot) && !IsTallRoom(lowerFloor, partner, column, slot);
        }

        /// <summary>Alt kattaki bu oda iki katlı mı? Çiftin alt katında her oda yuvası (merdiven yuvası hariç).</summary>
        public bool IsTallRoom(int lowerFloor, int row, int column, int slot) =>
            IsTallLower(lowerFloor) && !LabFloorBuilder.IsStairSlot(this, row, column, slot) &&
            SiteRandom.Pick(SiteRandom.Draw(SiteRandom.Draw(Hash, DrawTallRoom), lowerFloor * PerFloor + RoomLocal(row, column, slot)), 100) <
            TallRoomPercent; // Ayrı alt akış: oda tipi çekilişleriyle (5000 + kat × 4096 + sıra) çakışmaz.

        // Yerel sıra şeması (kat başına < 512): kavşaklar, Z parçaları, X parçaları, odalar.
        public static int JunctionLocal(int line, int column) => line * 4 + column;
        public static int ZSegmentLocal(int line, int column) => 16 + line * 4 + column;
        public static int PieceLocal(int line, int column, int slot) => 32 + (line * 3 + column) * 12 + slot;
        public static int RoomLocal(int row, int column, int slot) => 176 + (row * 3 + column) * 12 + slot;

        /// <summary>Merdivenin çekirdek kapısı bu katın hangi koridor parçasında ve hangi kenarında?</summary>
        public void GetStairDoor(int stair, int floor, out ulong pieceId, out int pieceEdge)
        {
            int line = stairNorth[stair] ? Nx - 1 : 0;
            pieceId = CellId(floor, PieceLocal(line, stairColumns[stair], 0));
            pieceEdge = stairNorth[stair] ? 2 : 0;
        }

        /// <summary>Yerel dikdörtgen (metre) için oda; dünyaya taşınmış.</summary>
        public PrismRoom CreateRoom(ulong id, int x0, int x1, int z0, int z1, int floorY, int height = RoomHeight)
        {
            PrismRoom room = PrismRoom.CreateRectangle(
                id, 0, 0, (x1 - x0) * StructureUnits.PerMeter / 2, (z1 - z0) * StructureUnits.PerMeter / 2, 0, floorY,
                height, wallCentimeters: WallCentimeters);
            return room.MovedToExact(OriginX + (x0 + x1) * 0.5, OriginZ + (z0 + z1) * 0.5);
        }

        /// <summary>Kat (önbellekten ya da şimdi üretilir).</summary>
        public LabFloor GetFloor(int floor)
        {
            lock (gate)
            {
                LabFloor cached = floors[floor];
                if (cached != null)
                {
                    Touch(floor);
                    return cached;
                }
            }

            LabFloor built = LabFloorBuilder.Build(this, floor);
            lock (gate)
            {
                if (floors[floor] != null) return floors[floor];

                floors[floor] = built;
                GeneratedFloorCount++;
                Touch(floor);
                if (recent.Count > MaxCachedFloors)
                {
                    floors[recent[0]] = null;
                    recent.RemoveAt(0);
                }

                return built;
            }
        }

        /// <summary>Kat önbellekte mi (GetFloor üretim yapmadan döner mi)?</summary>
        public bool IsFloorReady(int floor)
        {
            lock (gate) return floors[floor] != null;
        }

        /// <summary>
        /// Bölgeye (Y aralığına) değen, önbellekte olmayan katları iş parçacığı havuzunda üretir. Kat saf
        /// fonksiyondur: sonuç senkron üretimle aynıdır; ilk biten önbelleğe girer.
        /// </summary>
        public void Prefetch(Aabb region)
        {
            if (!Bounds.TouchesRegion(region)) return;

            lock (gate)
            {
                for (int f = 0; f < FloorCount; f++)
                {
                    if (floors[f] != null || failedFloors.Contains(f) || !TouchesFloor(f, region) || !pendingFloors.Add(f)) continue;

                    int floor = f;
                    Task.Run(() => PrefetchFloor(floor));
                }
            }
        }

        private void PrefetchFloor(int floor)
        {
            try
            {
                LabFloor built = LabFloorBuilder.Build(this, floor);
                lock (gate)
                {
                    if (floors[floor] != null) return;

                    floors[floor] = built;
                    GeneratedFloorCount++;
                    PrefetchedFloorCount++;
                    Touch(floor);
                }
            }
            catch (Exception)
            {
                // Hata bekleyen kümeyi kilitlemesin ve her karede yeniden zamanlanmasın: kat ilk sorguda senkron
                // üretilir (hata orada görünür).
                lock (gate) failedFloors.Add(floor);
            }
            finally
            {
                lock (gate) pendingFloors.Remove(floor);
            }
        }

        // Katın Y aralığı (iki katlı salon dahil) bölgeye değiyor mu?
        private bool TouchesFloor(int f, Aabb region)
        {
            double floorY = StructureUnits.ToMeters(FloorY(f));
            int height = IsTallLower(f) ? TallRoomHeight : RoomHeight;
            return floorY - PrismRoom.FloorThicknessMeters <= region.Max.Y &&
                   floorY + StructureUnits.ToMeters(height) + PrismRoom.CeilingThicknessMeters >= region.Min.Y;
        }

        /// <summary>Merdiven çekirdeği hücresi (ilk istekte kurulur, önbellekten düşmez).</summary>
        public StructureCell GetStair(int stair)
        {
            lock (gate)
            {
                if (stairs[stair] != null) return stairs[stair];
            }

            StructureCell built = LabFloorBuilder.BuildStair(this, stair);
            lock (gate)
            {
                if (stairs[stair] == null) stairs[stair] = built;
                return stairs[stair];
            }
        }

        public bool TryGetCell(ulong id, out StructureCell cell)
        {
            cell = null;
            if ((id & ~0xFFFFUL) != Key) return false;

            int low = (int)(id & 0xFFFFUL);
            int floor = low / PerFloor;
            int local = low % PerFloor;
            if (floor == StairFloorField)
            {
                if (local >= stairs.Length) return false;

                cell = GetStair(local);
                return true;
            }

            if (floor >= FloorCount) return false;

            cell = GetFloor(floor).AtLocal(local);
            return cell != null;
        }

        /// <summary>Bölgeye değen kat ve merdiven hücrelerini (kat sırası, sonra merdivenler) ekler.</summary>
        public void AddTouching(Aabb region, List<StructureCell> output)
        {
            if (!Bounds.TouchesRegion(region)) return;

            for (int f = 0; f < FloorCount; f++)
            {
                if (!TouchesFloor(f, region)) continue;

                IReadOnlyList<StructureCell> cells = GetFloor(f).Cells;
                for (int i = 0; i < cells.Count; i++)
                {
                    if (cells[i].Bounds.TouchesRegion(region)) output.Add(cells[i]);
                }
            }

            for (int k = 0; k < stairs.Length; k++)
            {
                StructureCell stair = GetStair(k);
                if (stair.Bounds.TouchesRegion(region)) output.Add(stair);
            }
        }

        /// <summary>Hücre bu bloğun bir odasıysa tipi.</summary>
        public bool TryDescribe(ulong id, out LabDepartmentType department, out LabRoomType kind)
        {
            department = null;
            kind = null;
            if ((id & ~0xFFFFUL) != Key) return false;

            int low = (int)(id & 0xFFFFUL);
            int floor = low / PerFloor;
            if (floor >= FloorCount) return false;

            int local = low % PerFloor;
            department = departments[floor];
            if (local < RoomLocal(0, 0, 0)) return false;

            kind = GetFloor(floor).KindAt(local);
            return kind != null;
        }

        private void Touch(int floor)
        {
            recent.Remove(floor);
            recent.Add(floor);
        }

        private static int[] Starts(int[] sizes)
        {
            var starts = new int[sizes.Length];
            int position = 0;
            for (int i = 0; i < sizes.Length; i++)
            {
                starts[i] = position;
                position += sizes[i] + 1;
            }

            return starts;
        }

        public override string ToString() =>
            $"Lab {Index} {Skeleton} {Nx}x{Nz} {WidthMeters}x{DepthMeters} m, {FloorCount} kat, koridor {CorridorWidth} m";
    }
}
