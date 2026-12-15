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
        public const int VerticalStep = 4;  // 0.25 m

        // Açıklık + iki köşe payı, birime yukarı yuvarlanmış: 2.8 m ve 3.0 m.
        private const int MinDoorEdge = 45;
        private const int MinWindowEdge = 48;

        // Duvar ve köşe gönyesi payı; gerçek dış yarıçap bundan hep küçüktür (0.3 m x kök 2 < 0.5 m).
        private const int OuterMargin = 8;

        // Her kenar 2 bit; en çok 32 kenar 64 bite sığar.
        private readonly ulong edges;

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

        public bool HasFloor { get; }
        public bool HasCeiling { get; }

        public double FloorYMeters => StructureUnits.ToMeters(FloorY);
        public double HeightMeters => StructureUnits.ToMeters(Height);

        private PrismRoom(
            ulong id, RoomShape shape, int centerX, int centerZ, int halfWidth, int halfDepth, int chamfer,
            int sideCount, int yawDegrees, int floorY, int height, bool hasFloor, bool hasCeiling, ulong edges)
        {
            if (halfWidth <= 0) throw new ArgumentOutOfRangeException(nameof(halfWidth), halfWidth, "Pozitif olmalı.");
            if (halfDepth <= 0) throw new ArgumentOutOfRangeException(nameof(halfDepth), halfDepth, "Pozitif olmalı.");
            if (yawDegrees < 0 || yawDegrees > 359)
            {
                throw new ArgumentOutOfRangeException(nameof(yawDegrees), yawDegrees, "0 ile 359 arasında olmalı.");
            }

            if (height < MinHeight || height > MaxHeight || height % VerticalStep != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "2.5-40 m, 0.25 m adımlı olmalı.");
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
            this.edges = edges;
        }

        public static PrismRoom CreateRectangle(
            ulong id, int centerX, int centerZ, int halfWidth, int halfDepth, int yawDegrees, int floorY, int height,
            bool hasFloor = true, bool hasCeiling = true) =>
            new PrismRoom(id, RoomShape.Rectangle, centerX, centerZ, halfWidth, halfDepth, 0, 4,
                yawDegrees, floorY, height, hasFloor, hasCeiling, 0UL);

        public static PrismRoom CreateRound(
            ulong id, int centerX, int centerZ, int radius, int sides, int yawDegrees, int floorY, int height,
            bool hasFloor = true, bool hasCeiling = true)
        {
            if (sides < StructureUnits.MinSides || sides > StructureUnits.MaxSides)
            {
                throw new ArgumentOutOfRangeException(nameof(sides), sides, "12 ile 32 arasında olmalı.");
            }

            return new PrismRoom(id, RoomShape.Round, centerX, centerZ, radius, radius, 0, sides,
                yawDegrees, floorY, height, hasFloor, hasCeiling, 0UL);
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
                yawDegrees, floorY, height, hasFloor, hasCeiling, 0UL);
        }

        /// <summary>Kenarın durumunu değiştirir. Kapı ya da pencere sığmıyorsa kenar Solid olur.</summary>
        public PrismRoom WithEdge(int edge, EdgeState state)
        {
            ThrowIfNotEdge(edge);
            if (!Fits(edge, state)) state = EdgeState.Solid;

            int shift = edge * 2;
            ulong updated = (edges & ~(3UL << shift)) | ((ulong)state << shift);
            return new PrismRoom(Id, Shape, CenterX, CenterZ, HalfWidth, HalfDepth, Chamfer, SideCount,
                YawDegrees, FloorY, Height, HasFloor, HasCeiling, updated);
        }

        /// <summary>Aynı oda, başka bir merkezde.</summary>
        public PrismRoom MovedTo(int centerX, int centerZ) =>
            new PrismRoom(Id, Shape, centerX, centerZ, HalfWidth, HalfDepth, Chamfer, SideCount,
                YawDegrees, FloorY, Height, HasFloor, HasCeiling, edges);

        public EdgeState GetEdge(int edge)
        {
            ThrowIfNotEdge(edge);
            return (EdgeState)((edges >> (edge * 2)) & 3UL);
        }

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
                if (Shape == RoomShape.Round) return HalfWidth + OuterMargin;
                return StructureUnits.SquareRoot((long)HalfWidth * HalfWidth + (long)HalfDepth * HalfDepth) + 1 + OuterMargin;
            }
        }

        /// <summary>Odayı duvar ve plakalarıyla içine alan kutu. Tamsayıdan gelir, biraz geniş olabilir.</summary>
        public Aabb Bounds
        {
            get
            {
                int radius = BoundingRadius;
                double top = StructureUnits.ToMeters(FloorY + Height) + (HasCeiling ? CeilingThicknessMeters : 0.0);
                return new Aabb(
                    new Vec3(
                        StructureUnits.ToMeters(CenterX - radius),
                        FloorYMeters - (HasFloor ? FloorThicknessMeters : 0.0),
                        StructureUnits.ToMeters(CenterZ - radius)),
                    new Vec3(StructureUnits.ToMeters(CenterX + radius), top, StructureUnits.ToMeters(CenterZ + radius)));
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
            edges == other.edges;

        public override bool Equals(object obj) => obj is PrismRoom other && Equals(other);

        // Sadece koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked((int)Id);

        public override string ToString() =>
            $"{Shape} N={SideCount} ({StructureUnits.ToMeters(CenterX):F2}, {FloorYMeters:F2}, " +
            $"{StructureUnits.ToMeters(CenterZ):F2}) {StructureUnits.ToMeters(HalfWidth):F2}x" +
            $"{StructureUnits.ToMeters(HalfDepth):F2} yaw {YawDegrees} h {HeightMeters:F2}";
    }
}
