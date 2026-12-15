using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// GEÇİCİ oda kaynağı: geometri çekirdeğini denemek için dünyaya rastgele, birbirine bağlı olmayan
    /// odalar serper. M4b'de site sistemiyle değişecek.
    /// <para>
    /// Dünya 128 m'lik makro hücrelere bölünür. Hücreler orijine ortalıdır: (0, 0) hücresi -64..+64 m
    /// arasıdır ve içinde yalnızca spawn odası vardır. Diğer hücrelerde her oda ayrı bir çeyreğe konur
    /// ve çeyreğinden taşmaz; bu yüzden hiçbir oda başka bir odaya değemez.
    /// </para>
    /// </summary>
    public sealed class PlaceholderStructureSource : IStructureSource
    {
        public const int MacroCellMeters = 128;
        public const int MaxRoomsPerCell = 3;

        /// <summary>Odanın (duvarıyla) çeyrek kenarına bıraktığı en az boşluk; iki oda arası en az 2 m olur.</summary>
        public const int QuadrantMarginMeters = 1;

        /// <summary>Bir yapının yataydaki en büyük uzunluğu.</summary>
        public const int MaxStructureExtentMeters = MacroCellMeters / 2 - 2 * QuadrantMarginMeters;

        private const int Quadrants = 4;
        private const int MacroCell = MacroCellMeters * StructureUnits.PerMeter;
        private const int QuadrantHalf = MacroCell / 4;
        private const int MinFloorY = -200 * StructureUnits.PerMeter;
        private const int MaxFloorY = 56; // +3.5 m

        // Odanın her kararı kendi numarasını kullanır; numaralar değişirse dünya değişir.
        private enum Draw
        {
            Kind = 1,
            HalfWidth = 2,
            HalfDepth = 3,
            Chamfer = 4,
            UsesDefaultSides = 5,
            Sides = 6,
            Yaw = 7,
            FloorY = 8,
            HeightClass = 9,
            Height = 10,
            Floor = 11,
            Ceiling = 12,
            OffsetX = 13,
            OffsetZ = 14,
            FirstEdge = 100,
        }

        /// <summary>
        /// Orijindeki sabit başlangıç odası. 10 m yarıçapta 24 kenar 2.6 m'dir ve kapıya (en az 2.8 m)
        /// yetmez; bu yüzden 16 kenarlıdır (3.9 m).
        /// </summary>
        public static PrismRoom SpawnRoom { get; } =
            PrismRoom.CreateRound(1UL, 0, 0, 160, 16, 0, 0, 64)
                .WithEdge(0, EdgeState.Door).WithEdge(5, EdgeState.Door).WithEdge(10, EdgeState.Door);

        public void Query(int worldSeed, Aabb bounds, List<PrismRoom> output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            // Odalar makro hücresinden taşmadığı için yalnızca bölgenin değdiği hücrelere bakmak yeter.
            output.Clear();
            int minX = CellOf(bounds.Min.X);
            int maxX = CellOf(bounds.Max.X);
            int minZ = CellOf(bounds.Min.Z);
            int maxZ = CellOf(bounds.Max.Z);
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int count = GetRoomCount(worldSeed, x, z);
                    for (int slot = 0; slot < count; slot++)
                    {
                        PrismRoom room = GetRoom(worldSeed, x, z, slot);
                        if (room.Bounds.TouchesRegion(bounds)) output.Add(room);
                    }
                }
            }
        }

        /// <summary>Dünya koordinatının (x ya da z, metre) düştüğü makro hücre.</summary>
        public static int CellOf(double meters) =>
            checked((int)Math.Floor((meters + MacroCellMeters / 2) / MacroCellMeters));

        public static int GetRoomCount(int worldSeed, int cellX, int cellZ)
        {
            if (cellX == 0 && cellZ == 0) return 1;
            return Pick(WorldHash.Hash(worldSeed, cellX, cellZ, HashChannel.PlaceholderRoomCount), MaxRoomsPerCell + 1);
        }

        /// <param name="slot">[0, GetRoomCount) aralığında.</param>
        public static PrismRoom GetRoom(int worldSeed, int cellX, int cellZ, int slot)
        {
            if (cellX == 0 && cellZ == 0) return SpawnRoom;

            ulong cellHash = WorldHash.Hash(worldSeed, cellX, cellZ, HashChannel.PlaceholderRoom);
            ulong id = WorldHash.Mix64(unchecked(cellHash + (ulong)slot + 1UL));
            PrismRoom room = CreateShape(id);

            // Aynı hücredeki odalar farklı çeyreklere düşer.
            int quadrant = (Pick(cellHash, Quadrants) + slot) % Quadrants;
            int reach = QuadrantHalf - StructureUnits.FromMeters(QuadrantMarginMeters) - room.BoundingRadius;
            int centerX = checked(cellX * MacroCell)
                + (quadrant % 2 == 0 ? -QuadrantHalf : QuadrantHalf) + Range(id, Draw.OffsetX, -reach, reach);
            int centerZ = checked(cellZ * MacroCell)
                + (quadrant < 2 ? -QuadrantHalf : QuadrantHalf) + Range(id, Draw.OffsetZ, -reach, reach);
            room = room.MovedTo(centerX, centerZ);

            for (int edge = 0; edge < room.SideCount; edge++)
            {
                int roll = Range(id, Draw.FirstEdge + edge, 0, 99);
                EdgeState state = roll < 70 ? EdgeState.Solid
                    : roll < 84 ? EdgeState.Door
                    : roll < 95 ? EdgeState.Window
                    : EdgeState.Open;
                room = room.WithEdge(edge, state);
            }

            return room;
        }

        // Henüz yerleştirilmemiş (merkezi 0, 0) oda.
        private static PrismRoom CreateShape(ulong id)
        {
            int yaw = Range(id, Draw.Yaw, 0, 359);
            int floorY = Steps(id, Draw.FloorY, MinFloorY, MaxFloorY);
            int kind = Range(id, Draw.Kind, 0, 9);
            if (kind < 4)
            {
                return PrismRoom.CreateRectangle(
                    id, 0, 0, Range(id, Draw.HalfWidth, 32, 320), Range(id, Draw.HalfDepth, 32, 320),
                    yaw, floorY, PickHeight(id));
            }

            if (kind < 6)
            {
                int halfWidth = Range(id, Draw.HalfWidth, 48, 320);
                int halfDepth = Range(id, Draw.HalfDepth, 48, 320);
                int chamfer = Range(id, Draw.Chamfer, 16, Math.Min(halfWidth, halfDepth) / 2);
                return PrismRoom.CreateOctagon(
                    id, 0, 0, halfWidth, halfDepth, chamfer, yaw, floorY, PickHeight(id));
            }

            int sides = Range(id, Draw.UsesDefaultSides, 0, 1) == 0
                ? StructureUnits.DefaultSides
                : Range(id, Draw.Sides, StructureUnits.MinSides, StructureUnits.MaxSides);
            if (kind < 8)
            {
                return PrismRoom.CreateRound(
                    id, 0, 0, Range(id, Draw.HalfWidth, 64, 448), sides, yaw, floorY, PickHeight(id));
            }

            // Boru / kule: dar, uzun silindir (20-40 m); zemini ya da tavanı olmayabilir.
            return PrismRoom.CreateRound(
                id, 0, 0, Range(id, Draw.HalfWidth, 48, 128), sides, yaw, floorY,
                Steps(id, Draw.Height, 320, PrismRoom.MaxHeight),
                Range(id, Draw.Floor, 0, 1) == 0, Range(id, Draw.Ceiling, 0, 1) == 0);
        }

        // Alçak (2.5-3 m), normal (3.25-6 m) ya da yüksek salon (8-40 m).
        private static int PickHeight(ulong id)
        {
            int heightClass = Range(id, Draw.HeightClass, 0, 9);
            if (heightClass < 3) return Steps(id, Draw.Height, PrismRoom.MinHeight, 48);
            return heightClass < 7
                ? Steps(id, Draw.Height, 52, 96)
                : Steps(id, Draw.Height, 128, PrismRoom.MaxHeight);
        }

        // 0.25 m adımlı seçim; min ve max adımın katı olmalıdır.
        private static int Steps(ulong id, Draw draw, int min, int max) =>
            Range(id, draw, min / PrismRoom.VerticalStep, max / PrismRoom.VerticalStep) * PrismRoom.VerticalStep;

        // [min, max] aralığında deterministik seçim (iki uç dahil).
        private static int Range(ulong id, Draw draw, int min, int max) =>
            min + Pick(WorldHash.Mix64(id ^ WorldHash.Mix64((ulong)draw)), max - min + 1);

        // Yalnızca tamsayı: hash'in üst 32 biti [0, count) aralığına ölçeklenir.
        private static int Pick(ulong hash, int count) => (int)(((hash >> 32) * (ulong)count) >> 32);
    }
}
