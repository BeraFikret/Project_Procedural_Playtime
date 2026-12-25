using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Bir lab odasına adlandırılmış mobilya yuvaları yerleştirir: arka duvar sırası, dolu yan duvarlar boyunca
    /// sıra ve büyük odada orta parça. Kapı önünde tam genişlikte boş şerit kalır. Saf fonksiyon (oda, tip);
    /// bütün ölçüler tamsayı santimetre.
    /// </summary>
    public static class LabFurniturePlanner
    {
        // Kenarlar (yaw 0): 0 güney, 1 doğu, 2 kuzey, 3 batı.
        private const int North = 2;
        private const int South = 0;
        private const int East = 1;
        private const int West = 3;

        /// <summary>Duvardan boşluk, parçalar arası boşluk, kapı önü boş şerit (ön duvarda ve kapılı yan duvarda), orta parçanın çevresi (cm).</summary>
        public const int WallMargin = 15;
        public const int Gap = 30;
        public const int DoorClearance = 130;
        public const int Aisle = 80;

        /// <summary>
        /// Odaya mobilya ekler. Yuvalar <paramref name="slots"/>'a, gri kutular <paramref name="solids"/>'e (yuvanın
        /// SolidIndex'i bu listedeki sırasıdır) eklenir.
        /// </summary>
        public static void Plan(ulong cellId, in PrismRoom room, LabRoomKind kind, List<FurnitureSlot> slots, List<ConvexSolid> solids)
        {
            // Ön (kapı) kenarı: kuzey ya da güney.
            int front = room.GetEdge(North) == EdgeState.Door ? North : room.GetEdge(South) == EdgeState.Door ? South : -1;
            if (front < 0) return;

            int halfU = room.HalfWidth * 100 / StructureUnits.PerMeter;
            int depth = 2 * room.HalfDepth * 100 / StructureUnits.PerMeter;
            int roomHeight = room.Height * 100 / StructureUnits.PerMeter;
            var frame = new Frame(room, front);

            FurniturePiece? side = FurnitureCatalog.SideRow(kind);
            int usable = depth - DoorClearance;
            // Çerçevede -u duvarı: kuzey kapıda batı, güney kapıda doğu. Yan duvarda kapı (süit) varsa önü boş kalır.
            bool leftSolid = room.GetEdge(front == North ? West : East) == EdgeState.Solid;
            bool rightSolid = room.GetEdge(front == North ? East : West) == EdgeState.Solid;
            bool left = side.HasValue && leftSolid;
            bool right = side.HasValue && rightSolid;
            if (left && right && 2 * (side.Value.Depth + WallMargin) + Aisle > 2 * halfU) right = false;

            int uMin = -halfU + WallMargin + (left ? side.Value.Depth + Gap : !leftSolid ? DoorClearance : 0);
            int uMax = halfU - WallMargin - (right ? side.Value.Depth + Gap : !rightSolid ? DoorClearance : 0);

            // Arka duvar sırası: liste sırayla tekrar eder; sığmayan parça atlanır.
            FurniturePiece[] back = FurnitureCatalog.BackRow(kind);
            int backDepth = 0;
            int rowStart = slots.Count;
            int cursor = uMin;
            for (int i = 0; i < 64; i++)
            {
                FurniturePiece piece = back[i % back.Length];
                if (piece.Depth + WallMargin > usable || piece.Height >= roomHeight) continue;
                if (cursor + piece.Width > uMax)
                {
                    if (i >= back.Length) break;
                    continue;
                }

                Add(cellId, frame, piece, cursor, cursor + piece.Width, WallMargin, WallMargin + piece.Depth, 0, slots, solids);
                backDepth = System.Math.Max(backDepth, piece.Depth);
                cursor += piece.Width + Gap;
            }

            // Yan sıralar: arkasını yan duvara verir; arka sıradan sonra başlar, kapı şeridinde biter.
            int vStart = WallMargin + (backDepth > 0 ? backDepth + Gap : 0);
            if (side.HasValue)
            {
                FurniturePiece piece = side.Value;
                if (piece.Height < roomHeight)
                {
                    for (int v = vStart; v + piece.Width <= usable; v += piece.Width + Gap)
                    {
                        if (left) Add(cellId, frame, piece, -halfU + WallMargin, -halfU + WallMargin + piece.Depth, v, v + piece.Width, 1, slots, solids);
                        if (right) Add(cellId, frame, piece, halfU - WallMargin - piece.Depth, halfU - WallMargin, v, v + piece.Width, 3, slots, solids);
                    }
                }
            }

            // Orta parça: çevresinde en az bir geçit kalıyorsa.
            FurniturePiece? center = FurnitureCatalog.CenterPiece(kind);
            if (center.HasValue && center.Value.Height < roomHeight)
            {
                FurniturePiece piece = center.Value;
                int freeU0 = uMin + Aisle, freeU1 = uMax - Aisle;
                int freeV0 = vStart + Aisle - Gap, freeV1 = usable - Aisle;
                if (freeU1 - freeU0 >= piece.Width && freeV1 - freeV0 >= piece.Depth)
                {
                    int u0 = (freeU0 + freeU1 - piece.Width) / 2;
                    int v0 = (freeV0 + freeV1 - piece.Depth) / 2;
                    Add(cellId, frame, piece, u0, u0 + piece.Width, v0, v0 + piece.Depth, 0, slots, solids);
                }
            }
        }

        // u0..u1 arka duvar boyunca, v0..v1 arka duvardan içeri (cm). facing: 0 kapıya, 1 +u'ya, 3 -u'ya bakar.
        private static void Add(
            ulong cellId, in Frame frame, FurniturePiece piece, int u0, int u1, int v0, int v1, int facing,
            List<FurnitureSlot> slots, List<ConvexSolid> solids)
        {
            Vec3 a = frame.At(u0, v0), b = frame.At(u0, v1), c = frame.At(u1, v0), d = frame.At(u1, v1);
            double height = piece.Height / 100.0;
            // CreateSlab kesitleri: (a,b) başlangıç, (c,d) bitiş; ön v yönünde arka yüz dışa bakar.
            solids.Add(ConvexSolid.CreateSlab(a, b, c, d, height, false, true, true, SolidRole.Both, true));

            Vec3 middle = (a + d) * 0.5;
            int yaw = (frame.FrontYaw + facing * 90) % 360;
            slots.Add(new FurnitureSlot(piece.Name, cellId, middle, piece.Width / 100.0, piece.Depth / 100.0, height, yaw,
                solids.Count - 1));
        }

        /// <summary>Odanın ön-arka çerçevesi: u arka duvar boyunca, v arka duvardan kapıya (cm).</summary>
        private readonly struct Frame
        {
            private readonly double centerX;
            private readonly double centerZ;
            private readonly double floorY;
            private readonly int halfDepth;
            private readonly int sign;

            /// <summary>Kapı yönünün yaw'ı: kuzey (+Z) 0, güney (-Z) 180.</summary>
            public int FrontYaw { get; }

            public Frame(in PrismRoom room, int front)
            {
                centerX = room.CenterXMeters;
                centerZ = room.CenterZMeters;
                floorY = room.FloorYMeters;
                halfDepth = room.HalfDepth * 100 / StructureUnits.PerMeter;
                sign = front == North ? 1 : -1;
                FrontYaw = front == North ? 0 : 180;
            }

            // Kuzey kapıda u = +X, v = +Z; güneyde ikisi de ters (sağ el aynı kalır).
            public Vec3 At(int u, int v) => new Vec3(
                centerX + sign * u / 100.0,
                floorY,
                centerZ + sign * (v - halfDepth) / 100.0);
        }
    }
}
