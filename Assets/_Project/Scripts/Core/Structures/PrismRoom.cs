using System;
using System.Collections.Generic;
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

        private static readonly RoomOpening[] NoOpenings = new RoomOpening[0];

        // Her kenar 2 bit; 64 kenar iki sayıya sığar.
        private readonly ulong lowEdges;
        private readonly ulong highEdges;

        // Kenar başına kapı eşiğinin zeminden yüksekliği. Hepsi 0 ise null'dır; asla yerinde değiştirilmez.
        private readonly int[] sills;

        // Kenar ortasındaki asıl açıklıklara ek açıklıklar (M7). Yoksa null; asla yerinde değiştirilmez.
        private readonly RoomOpening[] openings;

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
            openings = null;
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

        // Ek açıklıkları değişmiş kopya.
        private PrismRoom(in PrismRoom source, RoomOpening[] openings)
        {
            this = source;
            this.openings = openings;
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
            return Rechecked(new PrismRoom(this, units, fine));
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
            return Rechecked(edge < EdgesPerWord
                ? new PrismRoom(this, (lowEdges & ~mask) | bits, highEdges, sills)
                : new PrismRoom(this, lowEdges, (highEdges & ~mask) | bits, sills));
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
            return Rechecked(new PrismRoom(room, room.lowEdges, room.highEdges, updated));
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
            return Rechecked(new PrismRoom(room, room.lowEdges, room.highEdges, updated));
        }

        /// <summary>Kenar ortasındaki asıl açıklıklardan başka açıklıklar (duvarda birden çok, zeminde/tavanda delik).</summary>
        public IReadOnlyList<RoomOpening> ExtraOpenings => openings ?? NoOpenings;

        /// <summary>
        /// Ek açıklık. Duvarda: kenarın köşelerinden 0.5 m, asıl açıklıktan ve diğerlerinden 0.25 m uzak, tavanın
        /// altında. Zeminde/tavanda: oda dikdörtgen ve 90°'nin katı dönük, delik iç yüzden 0.25 m içeride, diğer
        /// deliklere değmiyor; yalnızca zeminli ve tavanlı odada. Duvar açıklığı zeminsiz ya da tavansız şaft bölümünde de
        /// olur (bölümün alt ve üst kesitine değmeden). Sığmazsa hata verir.
        /// </summary>
        public PrismRoom WithOpening(in RoomOpening opening, SocketTypeCatalog catalog = null)
        {
            if (!(catalog ?? SocketTypeCatalog.Default).TryGet(opening.Type, out SocketTypeDefinition type))
            {
                throw new ArgumentException($"Bilinmeyen soket türü: {opening.Type}", nameof(opening));
            }

            RoomOpening typed = opening.WithType(type);
            string problem = WhyNot(typed, type);
            if (problem != null) throw new ArgumentException($"{opening}: {problem}", nameof(opening));
            return Appended(typed);
        }

        private PrismRoom Appended(in RoomOpening opening)
        {
            int count = openings?.Length ?? 0;
            var updated = new RoomOpening[count + 1];
            if (count > 0) Array.Copy(openings, updated, count);
            updated[count] = opening;
            return new PrismRoom(this, updated);
        }

        /// <summary>Ek açıklık sığar mı (WithOpening hata vermez mi)? Neden olmadığını döner, sığıyorsa null.</summary>
        public string WhyNotOpening(in RoomOpening opening, SocketTypeCatalog catalog = null)
        {
            if (!(catalog ?? SocketTypeCatalog.Default).TryGet(opening.Type, out SocketTypeDefinition type)) return "bilinmeyen soket türü";
            return WhyNot(opening.WithType(type), type);
        }

        private string WhyNot(in RoomOpening opening, SocketTypeDefinition type)
        {
            // Zemin/tavan deliği yalnızca plakalı odada; duvar açıklığı üst üste konan şaft bölümlerinde de olur
            // (açıklık bölümün alt ve üst kesitine değmemeli).
            if (opening.IsHorizontal && (!HasFloor || !HasCeiling)) return "oda zeminsiz ya da tavansız";
            if (!opening.IsHorizontal && !HasFloor && opening.Sill <= 0) return "zeminsiz bölümde açıklık bölümün altına değiyor";
            if (!opening.IsHorizontal && !HasCeiling && (long)opening.Sill * FineScale + (long)opening.Height * CmScale >= (long)Height * FineScale)
            {
                return "tavansız bölümde açıklık bölümün üstüne değiyor";
            }

            if (type.IsHorizontal != opening.IsHorizontal) return "tür yüzeyle uyuşmuyor";
            if (opening.Width <= 0 || opening.Height <= 0) return "ölçüler pozitif olmalı";
            if ((openings?.Length ?? 0) >= CellPortal.MaxExtraOpenings) return "odada çok fazla ek açıklık";
            return opening.IsHorizontal ? CheckHole(opening) : CheckWallOpening(opening);
        }

        // Oda değişince (kenar, eşik, ölçü, ince konum) ek açıklıklar baştan denetlenir; sığmayan hata verir.
        private static PrismRoom Rechecked(in PrismRoom room)
        {
            if (room.openings == null) return room;

            var bare = new PrismRoom(room, (RoomOpening[])null);
            foreach (RoomOpening opening in room.openings)
            {
                string problem = opening.IsHorizontal ? bare.CheckHole(opening) : bare.CheckWallOpening(opening);
                if (problem != null) throw new InvalidOperationException($"Oda değişti, ek açıklık artık sığmıyor ({opening}): {problem}");
                bare = bare.Appended(opening);
            }

            return bare;
        }

        // Yatay denetimler 1/1600 m'de tamsayıdır: konum (1/16 m) × 100, ölçü (cm) × 16.
        private const int FineScale = 100;
        private const int CmScale = 16;

        private string CheckWallOpening(in RoomOpening opening)
        {
            const int CornerMargin = 8 * FineScale;  // 0.5 m
            const int Spacing = 4 * FineScale;       // 0.25 m
            if (opening.Edge < 0 || opening.Edge >= SideCount) return "böyle bir kenar yok";
            if (opening.Sill < 0 || opening.Sill * FineScale + opening.Height * CmScale > Height * FineScale)
            {
                return "açıklık duvarın yüksekliğine sığmıyor";
            }

            long half = (long)GetEdgeLength(opening.Edge) * FineScale / 2;
            SpanOf(opening, out long low, out long high);
            // Zeminden tavana kapaksız geçit (koridorun tam kesiti) köşeye dayanabilir (DESIGN.md bölüm 25).
            bool isFull = CorridorTurn.IsFullHeight(this, opening);
            if (low < -half + CornerMargin && !(isFull && low == -half) || high > half - CornerMargin && !(isFull && high == half)) return "açıklık kenarın köşelerine çok yakın";

            // Kayar kapak açıkken duvarın içinde kalmalı: köşede (dikdörtgende dış yüz duvar kadar uzar) ve öbür
            // açıklıklara karşı. Tek kapak için iki yana da pay ayrılır (kayma yönüne bağlı kalmasın).
            SlideOf(opening, out long slideLow, out long slideHigh);
            long cornerAllowance = Shape == RoomShape.Rectangle ? (long)WallCentimeters * CmScale : 0;
            if (low - slideLow < -half - cornerAllowance || high + slideHigh > half + cornerAllowance)
            {
                return "açık kapak duvarın köşesinden taşıyor";
            }

            EdgeState primary = GetEdge(opening.Edge);
            if (primary == EdgeState.Open) return "kenar tamamen açık";
            if (primary != EdgeState.Solid)
            {
                long primaryHalf = (long)Math.Round(OpeningWidth(primary) * 100.0) * CmScale / 2;

                // Asıl kapının kanatları da iki yana 0.8 m kayar; pencerenin kapağı yok.
                long primarySlide = primary == EdgeState.Door ? primaryHalf - 10 * CmScale : 0;
                SlideOf(opening, out long ownLow, out long ownHigh);
                // İkisi de açıkken kanatlar aradaki duvara yan yana girer: pay toplamdır.
                bool above = low >= 0;
                long gap = Math.Max(Spacing, primarySlide + (above ? ownLow : ownHigh));
                if (high > -primaryHalf - gap && low < primaryHalf + gap) return "kenarın asıl açıklığına değiyor (kanatların kayma payı dahil)";
            }

            foreach (RoomOpening other in ExtraOpenings)
            {
                if (other.Surface != OpeningSurface.Wall || other.Edge != opening.Edge) continue;

                SpanOf(other, out long otherLow, out long otherHigh);
                SlideOf(other, out long otherSlideLow, out long otherSlideHigh);
                bool otherBelow = otherHigh <= low;
                long gap = otherBelow
                    ? Math.Max(Spacing, slideLow + otherSlideHigh)
                    : Math.Max(Spacing, slideHigh + otherSlideLow);
                if (high > otherLow - gap && low < otherHigh + gap) return "aynı duvardaki başka bir açıklığa değiyor (kapakların kayma payı dahil)";
            }

            return null;
        }

        // Kapağın kenar boyunca düşük ve yüksek taraftaki kayma payı (1/1600 m). Çift kanat iki yana kayar; tek
        // kapak bir yana kayar ama iki yana da pay ayrılır.
        private static void SlideOf(in RoomOpening opening, out long slideLow, out long slideHigh)
        {
            long width = (long)opening.Width * CmScale;
            long post = opening.Cover == CoverStyle.SlidingPair ? 10 * CmScale : 6 * CmScale;
            long slide = opening.Cover == CoverStyle.SlidingPair ? width / 2 - post
                : opening.Cover == CoverStyle.SlidingSingle ? width - 2 * post
                : 0;
            slideLow = slide;
            slideHigh = slide;
        }

        private static void SpanOf(in RoomOpening opening, out long low, out long high)
        {
            long center = (long)opening.Offset * FineScale, half = (long)opening.Width * CmScale / 2;
            low = center - half;
            high = center + half;
        }

        private string CheckHole(in RoomOpening opening)
        {
            const int Margin = 4 * FineScale; // 0.25 m
            if (Shape != RoomShape.Rectangle || YawDegrees % 90 != 0) return "delik yalnızca eksenlere hizalı dikdörtgen odada olur";
            // İnce konum (merkez ve uzunluk 1/65536 m) denetimi değiştirmez: delik merkeze göre tamsayıdır,
            // ince yarı genişlik yalnızca büyütür (>= 0), yani tamsayı yarı genişlikle denetlemek güvenli taraftadır.
            long u = (long)opening.U * FineScale, v = (long)opening.V * FineScale;
            long w = (long)opening.Width * CmScale, d = (long)opening.Height * CmScale;

            // Kapak U boyunca (dünya X) plakanın içine kayar; açıkken odanın iç yüzünü geçmemeli.
            SlideOf(opening, out long slide, out _);
            if (Math.Abs(u) * 2 + w + 2 * Math.Max(Margin, slide) > (long)HalfWidth * FineScale * 2 ||
                Math.Abs(v) * 2 + d > ((long)HalfDepth * FineScale - Margin) * 2)
            {
                return "açık kapak odanın iç yüzünü geçiyor";
            }

            if (Math.Abs(u) * 2 + w > ((long)HalfWidth * FineScale - Margin) * 2 ||
                Math.Abs(v) * 2 + d > ((long)HalfDepth * FineScale - Margin) * 2)
            {
                return "delik odanın iç yüzüne çok yakın";
            }

            foreach (RoomOpening other in ExtraOpenings)
            {
                if (other.Surface != opening.Surface) continue;

                long ou = (long)other.U * FineScale, ov = (long)other.V * FineScale;
                SlideOf(other, out long otherSlide, out _);
                bool apartU = Math.Abs(ou - u) * 2 >= (long)other.Width * CmScale + w + 2 * Math.Max(Margin, slide + otherSlide);
                bool apartV = Math.Abs(ov - v) * 2 >= (long)other.Height * CmScale + d + 2 * Margin;
                if (!apartU && !apartV) return "aynı yüzdeki başka bir deliğe değiyor";
            }

            return null;
        }

        /// <summary>Aynı oda, başka bir merkezde.</summary>
        public PrismRoom MovedTo(int centerX, int centerZ) =>
            new PrismRoom(this, centerX, centerZ, 0, 0);

        /// <summary>Merkezi verilen noktaya en yakın 1/65536 m'ye taşınmış oda. Hizalama içindir.</summary>
        public PrismRoom MovedToExact(double centerX, double centerZ)
        {
            Split(centerX, out int x, out int fractionX);
            Split(centerZ, out int z, out int fractionZ);
            return Rechecked(new PrismRoom(this, x, z, fractionX, fractionZ));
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
            lowEdges == other.lowEdges && highEdges == other.highEdges && SameSills(sills, other.sills) &&
            SameOpenings(openings, other.openings);

        private static bool SameOpenings(RoomOpening[] a, RoomOpening[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].Surface != b[i].Surface || a[i].Type != b[i].Type || a[i].Edge != b[i].Edge || a[i].Cut != b[i].Cut ||
                    a[i].Offset != b[i].Offset || a[i].Sill != b[i].Sill || a[i].U != b[i].U || a[i].V != b[i].V ||
                    a[i].Width != b[i].Width || a[i].Height != b[i].Height || a[i].Lock != b[i].Lock)
                {
                    return false;
                }
            }

            return true;
        }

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
