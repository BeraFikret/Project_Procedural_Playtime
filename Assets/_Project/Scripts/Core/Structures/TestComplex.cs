using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// GEÇİCİ, elle yerleştirilmiş test kompleksi. Seed'den bağımsızdır; M4c'de site sistemi gelince silinecek.
    /// <para>
    /// Gözlem odası (pencere) - kuzey odası - spawn - koridor - şaft; güney odası da spawn'a bağlıdır.
    /// </para>
    /// </summary>
    public static class TestComplex
    {
        /// <summary>Kompleksin kutusuna bu kadar yaklaşan rastgele odalar silinir.</summary>
        public const double ExclusionMarginMeters = 8.0;

        // Dikdörtgenin kenarları: 0 güney, 1 doğu, 2 kuzey, 3 batı.
        private const int South = 0;
        private const int East = 1;
        private const int North = 2;
        private const int West = 3;

        // Yarım adım kaydırılmış 16 kenarlı spawn odasında eksenlere bakan kenarlar.
        private const int SpawnEast = 0;
        private const int SpawnNorth = 4;
        private const int SpawnSouth = 12;

        private const int ShaftWest = 32;

        private static readonly StructureCell[] cells;

        public static StructureCell Spawn { get; }
        public static StructureCell Corridor { get; }
        public static StructureCell ShaftCell { get; }
        public static StructureCell NorthRoom { get; }
        public static StructureCell SouthRoom { get; }

        /// <summary>Yalnızca penceresi olan oda; içine girilemez.</summary>
        public static StructureCell ObservationRoom { get; }

        public static Shaft Shaft { get; }

        public static IReadOnlyList<StructureCell> Cells => cells;

        public static Aabb Bounds { get; }

        /// <summary>F5 durakları (zemin noktaları): spawn, koridor ortası, şaftın üst ve en alt platformu.</summary>
        public static IReadOnlyList<Vec3> Stops { get; }

        /// <summary>Rastgele odaların giremediği bölge.</summary>
        public static Aabb ExclusionZone { get; }

        static TestComplex()
        {
            // 10 m yarıçapta 24 kenar 2.6 m'dir ve kapıya (en az 2.8 m) yetmez; 16 kenar 3.9 m'dir.
            PrismRoom spawn = PrismRoom.CreateRound(1UL, 0, 0, 160, 16, 0, 0, 64, halfStep: true)
                .WithEdge(SpawnEast, EdgeState.Door)
                .WithEdge(SpawnNorth, EdgeState.Door)
                .WithEdge(SpawnSouth, EdgeState.Door);

            // 60 x 4 x 3 m.
            PrismRoom corridor = AttachTo(spawn, SpawnEast, West, PrismRoom.CreateRectangle(2UL, 0, 0, 480, 32, 0, 0, 48)
                .WithEdge(West, EdgeState.Door).WithEdge(East, EdgeState.Door));

            // 6 x 6 x 3 m.
            PrismRoom north = AttachTo(spawn, SpawnNorth, South, PrismRoom.CreateRectangle(4UL, 0, 0, 48, 48, 0, 0, 48)
                .WithEdge(South, EdgeState.Door).WithEdge(East, EdgeState.Window));
            PrismRoom south = AttachTo(spawn, SpawnSouth, North, PrismRoom.CreateRectangle(5UL, 0, 0, 48, 48, 0, 0, 48)
                .WithEdge(North, EdgeState.Door));
            PrismRoom observation = AttachTo(north, East, West, PrismRoom.CreateRectangle(6UL, 0, 0, 40, 40, 0, 0, 48)
                .WithEdge(West, EdgeState.Window));

            // Şaft önce orijinde kurulur, sonra batı kapısı koridorun ucuna gelecek yere konur.
            var spec = new ShaftSpec(3UL, startEdge: ShaftWest);
            PrismRoom placed = AttachTo(corridor, East, ShaftWest, new Shaft(spec, 0.0, 0.0).Room);
            Shaft = new Shaft(spec, placed.CenterXMeters, placed.CenterZMeters, 0);

            PortalLink[] links =
            {
                new PortalLink(1UL, SpawnEast, 2UL, West, DoorState.Closed),
                new PortalLink(2UL, East, 3UL, ShaftWest, DoorState.Closed),
                new PortalLink(1UL, SpawnNorth, 4UL, South, DoorState.Open),
                new PortalLink(1UL, SpawnSouth, 5UL, North, DoorState.Closed),
                new PortalLink(4UL, East, 6UL, West),
            };
            Spawn = new StructureCell(1UL, CellKind.Room, spawn, null, links);
            Corridor = new StructureCell(2UL, CellKind.Corridor, corridor, null, links);
            ShaftCell = Shaft.ToCell(links);
            NorthRoom = new StructureCell(4UL, CellKind.Room, north, null, links);
            SouthRoom = new StructureCell(5UL, CellKind.Room, south, null, links);
            ObservationRoom = new StructureCell(6UL, CellKind.Room, observation, null, links);
            cells = new[] { Spawn, Corridor, ShaftCell, NorthRoom, SouthRoom, ObservationRoom };

            Stops = new[]
            {
                new Vec3(spawn.CenterXMeters, spawn.FloorYMeters, spawn.CenterZMeters),
                new Vec3(corridor.CenterXMeters, corridor.FloorYMeters, corridor.CenterZMeters),
                Shaft.GetLandingCenter(0),
                Shaft.GetLandingCenter(8),
            };

            Bounds = cells[0].Bounds;
            foreach (StructureCell cell in cells) Bounds = Aabb.Union(Bounds, cell.Bounds);
            ExclusionZone = Bounds.Expanded(ExclusionMarginMeters);
        }

        public static bool TryGetCell(ulong id, out StructureCell cell)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i].Id != id) continue;

                cell = cells[i];
                return true;
            }

            cell = null;
            return false;
        }

        /// <summary>Bu rastgele oda kompleksin dışlama bölgesine değiyor mu?</summary>
        public static bool Excludes(in PrismRoom room) => room.Bounds.TouchesRegion(ExclusionZone);

        // Odayı, verilen kenarının dış yüzü çapanın kenarına değecek şekilde yerleştirir.
        private static PrismRoom AttachTo(in PrismRoom anchor, int anchorEdge, int edge, in PrismRoom room)
        {
            var footprint = new RoomFootprint();
            footprint.Compute(anchor);
            Vec3 target = footprint.OuterMiddle(anchorEdge);
            footprint.Compute(room);
            Vec3 offset = target - footprint.OuterMiddle(edge);
            return room.MovedToExact(room.CenterXMeters + offset.X, room.CenterZMeters + offset.Z);
        }
    }
}
