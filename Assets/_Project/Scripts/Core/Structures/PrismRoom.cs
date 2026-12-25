using System;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Dışbükey çokgen tabanlı, dik duvarlı oda. Yalnızca tamsayı parametre tutar (uzunluklar 1/16 m);
    /// köşeler gerektiğinde RoomFootprint ile hesaplanır. Struct olduğu için listelerde bellek ayırmaz.
    /// </summary>
    public readonly struct PrismRoom : IEquatable<PrismRoom>
    {
        /// <summary>Sıradan odaların duvar kalınlığı; odanın kendi değeri WallMeters'tır.</summary>
        public const double WallThicknessMeters = 0.3;

        public const double FloorThicknessMeters = 0.5;
        public const double CeilingThicknessMeters = 0.2;

        public const double DoorWidthMeters = 1.8;
        public const double DoorHeightMeters = 2.4;
        public const double WindowWidthMeters = 2.0;
        public const double WindowSillMeters = 1.1;
        public const double WindowHeightMeters = 1.2;
        public const double MinCornerDistanceMeters = 0.5;

        public const int MinHeight = 40;    // 2.5 m
        public const int MaxHeight = 640;   // 40 m
        public const int MaxShaftHeight = 48064; // 3004 m: 3000 m derinlik + üstü açık şaftın 3.5 m'si (yuvarlanmış)
        public const int VerticalStep = 4;  // 0.25 m

        /// <summary>Merkezin ince kaydırması bu birimdedir (köşelerin oturduğu ızgara).</summary>
        public const int FinePerMeter = 65536;

        // Açıklık + iki köşe payı, birime yukarı yuvarlanmış: 2.8 m ve 3.0 m.
        private const int MinDoorEdge = 45;
        private const int MinWindowEdge = 48;

        private const int StandardWallCentimeters = 30;
        private const int EdgesPerWord = 32;

        // Her kenar 2 bit; 64 kenar iki sayıya sığar.
        private readonly ulong lowEdges;
        private readonly ulong highEdges;

        // Kenar başına kapı eşiğinin zeminden yüksekliği. Hepsi 0 ise null'dır; asla yerinde değiştirilmez.
        private readonly int[] sills;

        // Merkezin 1/16 m'den ince payı (1/65536 m). Yalnızca iki odayı tam hizalamak içindir, karara girmez.
        private readonly int fineX;
        private readonly int fineZ;

        // Dikdörtgenin yarı uzunluğunun 1/16 m'den ince payı (1/65536 m). İki şaft arasındaki koridor
        // iki ucunda da tam hizalansın diye; karara girmez.
        private readonly int fineHalfWidth;

        public ulong Id { get; }
        public RoomShape Shape { get; }
        public int CenterX { get; }
        public int CenterZ { get; }

        /// <summary>Yuvarlak odada köşe yarıçapı.</summary>
        public int HalfWidth { get; }

        public int HalfDepth { get; }

        /// <summary>Sekizgende köşeden kesilen uzunluk; diğerlerinde 0.</summary>
        public int Chamfer { get; }

        public int SideCount { get; }

        /// <summary>Yukarıdan bakınca saat yönünün tersine dönüş (tam derece).</summary>
        public int YawDegrees { get; }

        public int FloorY { get; }

        /// <summary>Zemin üstünden tavan altına net yükseklik.</summary>
        public int Height { get; }

        public int WallCentimeters { get; }

        /// <summary>
        /// Yuvarlak odada köşeler yarım adım kaydırılır: 0. kenar tam +X'e, N 4'ün katıysa çeyrek
        /// turdaki kenarlar da tam eksenlere bakar.
        /// </summary>
        public bool HalfStep { get; }

        public bool HasFloor { get; }
        public bool HasCeiling { get; }

        public double FloorYMeters => StructureUnits.ToMeters(FloorY);
        public double HeightMeters => StructureUnits.ToMeters(Height);
        public double WallMeters => StructureUnits.CentimetersToMeters(WallCentimeters);
        public double CenterXMeters => StructureUnits.ToMeters(CenterX) + fineX / (double)FinePerMeter;
        public double CenterZMeters => StructureUnits.ToMeters(CenterZ) + fineZ / (double)FinePerMeter;

        /// <summary>Yarı genişlik, ince payıyla (metre). Köşeler bununla hesaplanır.</summary>
        public double HalfWidthMeters => StructureUnits.ToMeters(HalfWidth) + fineHalfWidth / (double)FinePerMeter;

        private PrismRoom(
            ulong id, RoomShape shape, int centerX, int centerZ, int halfWidth, int halfDepth, int chamfer,
            int sideCount, int yawDegrees, int floorY, int height, bool hasFloor, bool hasCeiling,
            int wallCentimeters = StandardWallCentimeters, bool halfStep = false, int maxHeight = MaxHeight)
        {
            if (halfWidth <= 0) throw new ArgumentOutOfRangeException(nameof(halfWidth), halfWidth, "Pozitif olmalı.");
            if (halfDepth <= 0) throw new ArgumentOutOfRangeException(nameof(halfDepth), halfDepth, "Pozitif olmalı.");
            if (yawDegrees < 0 || yawDegrees > 359)
            {
                throw new ArgumentOutOfRangeException(nameof(yawDegrees), yawDegrees, "0 ile 359 arasında olmalı.");
            }

            if (height < MinHeight || height > maxHeight || height % VerticalStep != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "En az 2.5 m, en çok 40 m (şaftta 364 m), 0.25 m adımlı olmalı.");
            }

            if (floorY % VerticalStep != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(floorY), floorY, "0.25 m adımlı olmalı.");
            }

            Id = id;
            Shape = shape;
            CenterX = centerX;
            CenterZ = centerZ;
            HalfWidth = halfWidth;
            HalfDepth = halfDepth;
            Chamfer = chamfer;
            SideCount = sideCount;
            YawDegrees = yawDegrees;
            FloorY = floorY;
            Height = height;
            HasFloor = hasFloor;
            HasCeiling = hasCeiling;
            WallCentimeters = wallCentimeters;
            HalfStep = halfStep;
            lowEdges = 0UL;
            highEdges = 0UL;
            sills = null;
            fineX = 0;
            fineZ = 0;
            fineHalfWidth = 0;
        }

        // Yarı uzunluğu ince ayarlanmış kopya.
        private PrismRoom(in PrismRoom source, int halfWidth, int fineHalfWidth)
        {
            this = source;
            HalfWidth = halfWidth;
            this.fineHalfWidth = fineHalfWidth;
        }

        // Kenarları değişmiş kopya.
        private PrismRoom(in PrismRoom source, ulong lowEdges, ulong highEdges, int[] sills)
        {
            this = source;
            this.lowEdges = lowEdges;
            this.highEdges = highEdges;
            this.sills = sills;
        }

        // Yeri değişmiş kopya.
        private PrismRoom(in PrismRoom source, int centerX, int centerZ, int fineX, int fineZ)
        {
            this = source;
            CenterX = centerX;
            CenterZ = centerZ;
            this.fineX = fineX;
            this.fineZ = fineZ;
        }

        /// <param name="wallCentimeters">Duvar kalınlığı; lab blokları 50 cm kullanır (komşu iç alanlar tam 1 m arayla).</param>
        public static PrismRoom CreateRectangle(
            ulong id, int centerX, int centerZ, int halfWidth, int halfDepth, int yawDegrees, int floorY, int height,
            bool hasFloor = true, bool hasCeiling = true, int wallCentimeters = StandardWallCentimeters) =>
            new PrismRoom(id, RoomShape.Rectangle, centerX, centerZ, halfWidth, halfDepth, 0, 4,
                yawDegrees, floorY, height, hasFloor, hasCeiling, wallCentimeters);

        public static PrismRoom CreateRound(
            ulong id, int centerX, int centerZ, int radius, int sides, int yawDegrees, int floorY, int height,
            bool hasFloor = true, bool hasCeiling = true, bool halfStep = false)
        {
            if (sides < StructureUnits.MinSides || sides > StructureUnits.MaxRoomSides)
            {
                throw new ArgumentOutOfRangeException(nameof(sides), sides, "12 ile 32 arasında olmalı.");
            }

            return new PrismRoom(id, RoomShape.Round, centerX, centerZ, radius, radius, 0, sides,
                yawDegrees, floorY, height, hasFloor, hasCeiling, StandardWallCentimeters, halfStep);
        }

        /// <summary>
        /// Dev şaft: çok kenarlı, kalın duvarlı boru; varsayılanı zeminli ve üstü açık. Kenarlar eksenlere
        /// hizalıdır. Üst üste konan şaft bölümleri zeminsiz ya da tavansız olabilir.
        /// </summary>
        public static PrismRoom CreateShaft(
            ulong id, int centerX, int centerZ, int radius, int sides, int wallCentimeters, int floorY, int height,
            bool hasFloor = true, bool hasCeiling = false)
        {
            if (sides < StructureUnits.MinSides || sides > StructureUnits.MaxSides)
            {
                throw new ArgumentOutOfRangeException(nameof(sides), sides, "12 ile 64 arasında olmalı.");
            }

            if (wallCentimeters <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(wallCentimeters), wallCentimeters, "Pozitif olmalı.");
            }

            return new PrismRoom(id, RoomShape.Round, centerX, centerZ, radius, radius, 0, sides,
                0, floorY, height, hasFloor, hasCeiling, wallCentimeters, true, MaxShaftHeight);
        }

        /// <summary>
        /// Kare/dikdörtgen şaft: kalın duvarlı boru (yaw 0 iken 0 güney, 1 doğu, 2 kuzey, 3 batı); yüksekliği şaft sınırına kadar.
        /// </summary>
        public static PrismRoom CreateRectangleShaft(
            ulong id, int centerX, int centerZ, int halfWidth, int halfDepth, int wallCentimeters, int floorY, int height,
            bool hasFloor = true, bool hasCeiling = false, int yawDegrees = 0)
        {
            if (wallCentimeters <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(wallCentimeters), wallCentimeters, "Pozitif olmalı.");
            }

            return new PrismRoom(id, RoomShape.Rectangle, centerX, centerZ, halfWidth, halfDepth, 0, 4,
                yawDegrees, floorY, height, hasFloor, hasCeiling, wallCentimeters, false, MaxShaftHeight);
        }

        /// <summary>
        /// Dikdörtgenin yarı uzunluğu (X ekseni boyunca), en yakın 1/65536 m'ye oturtulmuş. Kenar kararları
        /// aşağı yuvarlanmış tamsayı uzunlukla verilir; ince pay yalnızca köşeleri kaydırır.
        /// </summary>
        public PrismRoom WithExactHalfWidth(double meters)
        {
            if (Shape != RoomShape.Rectangle)
            {
                throw new InvalidOperationException("Yalnızca dikdörtgenin uzunluğu ince ayarlanır.");
            }

            Split(meters, out int units, out int fine);
            if (units <= 0) throw new ArgumentOutOfRangeException(nameof(meters), meters, "Pozitif olmalı.");
            return new PrismRoom(this, units, fine);
        }

        public static PrismRoom CreateOctagon(
            ulong id, int centerX, int centerZ, int halfWidth, int halfDepth, int chamfer, int yawDegrees,
            int floorY, int height, bool hasFloor = true, bool hasCeiling = true)
        {
            if (chamfer <= 0 || chamfer >= Math.Min(halfWidth, halfDepth))
            {
                throw new ArgumentOutOfRangeException(nameof(chamfer), chamfer, "0 ile kısa yarı kenar arasında olmalı.");
            }

            return new PrismRoom(id, RoomShape.Octagon, centerX, centerZ, halfWidth, halfDepth, chamfer, 8,
                yawDegrees, floorY, height, hasFloor, hasCeiling);
        }

        /// <summary>Kenarın durumunu değiştirir. Kapı ya da pencere sığmıyorsa kenar Solid olur.</summary>
        public PrismRoom WithEdge(int edge, EdgeState state)
        {
            ThrowIfNotEdge(edge);
            if (!Fits(edge, state)) state = EdgeState.Solid;

            int shift = edge % EdgesPerWord * 2;
            ulong mask = 3UL << shift;
            ulong bits = (ulong)state << shift;
            return edge < EdgesPerWord
                ? new PrismRoom(this, (lowEdges & ~mask) | bits, highEdges, sills)
                : new PrismRoom(this, lowEdges, (highEdges & ~mask) | bits, sills);
        }

        /// <summary>Eşiği zeminden yukarıda olan kapı (ör. şaftta iniş platformunun hizasında).</summary>
        public PrismRoom WithRaisedDoor(int edge, int sill)
        {
            ThrowIfNotEdge(edge);
            if (sill < 0 || StructureUnits.ToMeters(sill) + DoorHeightMeters >= HeightMeters)
            {
                throw new ArgumentOutOfRangeException(nameof(sill), sill, "Kapı duvarın içinde kalmalı.");
            }

            PrismRoom room = WithEdge(edge, EdgeState.Door);
            var updated = new int[SideCount];
            if (sills != null) Array.Copy(sills, updated, SideCount);
            updated[edge] = sill;
            return new PrismRoom(room, room.lowEdges, room.highEdges, updated);
        }

        /// <summary>
        /// Eşiği zeminden yukarıda olan pencere (ör. iki katlı odada üst kattaki galeriye bakan). Pencere alt
        /// kenarı zemin + sill + pencere eşiğidir.
        /// </summary>
        public PrismRoom WithRaisedWindow(int edge, int sill)
        {
            ThrowIfNotEdge(edge);
            if (sill < 0 || StructureUnits.ToMeters(sill) + WindowSillMeters + WindowHeightMeters >= HeightMeters)
            {
                throw new ArgumentOutOfRangeException(nameof(sill), sill, "Pencere duvarın içinde kalmalı.");
            }

            PrismRoom room = WithEdge(edge, EdgeState.Window);
            var updated = new int[SideCount];
            if (sills != null) Array.Copy(sills, updated, SideCount);
            updated[edge] = sill;
            return new PrismRoom(room, room.lowEdges, room.highEdges, updated);
        }

        /// <summary>Aynı oda, başka bir merkezde.</summary>
        public PrismRoom MovedTo(int centerX, int centerZ) =>
            new PrismRoom(this, centerX, centerZ, 0, 0);

        /// <summary>Merkezi verilen noktaya en yakın 1/65536 m'ye taşınmış oda. Hizalama içindir.</summary>
        public PrismRoom MovedToExact(double centerX, double centerZ)
        {
            Split(centerX, out int x, out int fractionX);
            Split(centerZ, out int z, out int fractionZ);
            return new PrismRoom(this, x, z, fractionX, fractionZ);
        }

        private static void Split(double meters, out int units, out int fine)
        {
            const int FinePerUnit = FinePerMeter / StructureUnits.PerMeter;
            int total = checked((int)Math.Round(meters * FinePerMeter));
            units = Coordinates.WorldMath.FloorDiv(total, FinePerUnit);
            fine = Coordinates.WorldMath.FloorMod(total, FinePerUnit);
        }

        public EdgeState GetEdge(int edge)
        {
            ThrowIfNotEdge(edge);
            return (EdgeState)(((edge < EdgesPerWord ? lowEdges : highEdges) >> (edge % EdgesPerWord * 2)) & 3UL);
        }

        /// <summary>Kapı ya da pencerenin alt ve üst kenarı, dünya Y'si (metre).</summary>
        public void GetOpeningHeights(int edge, out double sill, out double lintel)
        {
            bool isWindow = GetEdge(edge) == EdgeState.Window;
            double raised = sills != null ? StructureUnits.ToMeters(sills[edge]) : 0.0;
            sill = FloorYMeters + raised + (isWindow ? WindowSillMeters : 0.0);
            lintel = sill + (isWindow ? WindowHeightMeters : DoorHeightMeters);
        }

        public static double OpeningWidth(EdgeState state) =>
            state == EdgeState.Window ? WindowWidthMeters : DoorWidthMeters;

        /// <summary>İç kenarın uzunluğu (birim, aşağı yuvarlanmış).</summary>
        public int GetEdgeLength(int edge)
        {
            ThrowIfNotEdge(edge);
            switch (Shape)
            {
                case RoomShape.Round:
                    return StructureUnits.PolygonEdge(HalfWidth, SideCount);
                case RoomShape.Octagon:
                    if (edge % 2 == 1) return StructureUnits.SquareRoot(2L * Chamfer * Chamfer);
                    return 2 * ((edge % 4 == 0 ? HalfWidth : HalfDepth) - Chamfer);
                default:
                    return 2 * (edge % 2 == 0 ? HalfWidth : HalfDepth);
            }
        }

        /// <summary>Merkezden dış duvarın en uzak köşesine kadar, yukarı yuvarlanmış uzaklık (birim).</summary>
        public int BoundingRadius
        {
            get
            {
                // Duvar x 1.5, yukarı yuvarlanmış: köşe gönyesi en çok x kök 2 uzar.
                int margin = (WallCentimeters * StructureUnits.PerMeter * 3 / 2 + 99) / 100;
                if (Shape == RoomShape.Round) return HalfWidth + margin;
                long halfWidth = HalfWidth + (fineHalfWidth > 0 ? 1 : 0);
                return StructureUnits.SquareRoot(halfWidth * halfWidth + (long)HalfDepth * HalfDepth) + 1 + margin;
            }
        }

        /// <summary>Odayı duvar ve plakalarıyla içine alan kutu. Tamsayıdan gelir, biraz geniş olabilir.</summary>
        public Aabb Bounds
        {
            get
            {
                double radius = StructureUnits.ToMeters(BoundingRadius);
                double top = StructureUnits.ToMeters(FloorY + Height) + (HasCeiling ? CeilingThicknessMeters : 0.0);
                return new Aabb(
                    new Vec3(
                        CenterXMeters - radius,
                        FloorYMeters - (HasFloor ? FloorThicknessMeters : 0.0),
                        CenterZMeters - radius),
                    new Vec3(CenterXMeters + radius, top, CenterZMeters + radius));
            }
        }

        private bool Fits(int edge, EdgeState state)
        {
            if (state == EdgeState.Door) return GetEdgeLength(edge) >= MinDoorEdge;
            if (state == EdgeState.Window) return GetEdgeLength(edge) >= MinWindowEdge;
            return true;
        }

        private void ThrowIfNotEdge(int edge)
        {
            if (edge < 0 || edge >= SideCount)
            {
                throw new ArgumentOutOfRangeException(nameof(edge), edge, "Böyle bir kenar yok.");
            }
        }

        public bool Equals(PrismRoom other) =>
            Id == other.Id && Shape == other.Shape && CenterX == other.CenterX && CenterZ == other.CenterZ &&
            HalfWidth == other.HalfWidth && HalfDepth == other.HalfDepth && Chamfer == other.Chamfer &&
            SideCount == other.SideCount && YawDegrees == other.YawDegrees && FloorY == other.FloorY &&
            Height == other.Height && HasFloor == other.HasFloor && HasCeiling == other.HasCeiling &&
            WallCentimeters == other.WallCentimeters && HalfStep == other.HalfStep &&
            fineX == other.fineX && fineZ == other.fineZ && fineHalfWidth == other.fineHalfWidth &&
            lowEdges == other.lowEdges && highEdges == other.highEdges && SameSills(sills, other.sills);

        private static bool SameSills(int[] a, int[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }

            return true;
        }

        public override bool Equals(object obj) => obj is PrismRoom other && Equals(other);

        // Sadece koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked((int)Id);

        public override string ToString() =>
            $"{Shape} N={SideCount} ({CenterXMeters:F2}, {FloorYMeters:F2}, " +
            $"{CenterZMeters:F2}) {StructureUnits.ToMeters(HalfWidth):F2}x" +
            $"{StructureUnits.ToMeters(HalfDepth):F2} yaw {YawDegrees} h {HeightMeters:F2}";
    }
}
