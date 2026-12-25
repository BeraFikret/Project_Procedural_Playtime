using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Kök sitenin elle yerleştirilmiş, sabit içeriği (spawn kompleksi). Seed'den bağımsızdır.
    /// <para>
    /// Gözlem odası (pencere) - kuzey odası - spawn - koridor - kök şaft; güney odası da spawn'a bağlıdır.
    /// Kök şaftın kendisi site üreticisinden gelir (<c>SiteGenerator</c>); burada yalnızca yeri ve ölçüleri durur.
    /// </para>
    /// </summary>
    public static class TestComplex
    {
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

        /// <summary>Spawn'ın güney odasının hücre kimliği (modül deneme katmanı buna kapı açar).</summary>
        public const ulong SouthRoomId = 5UL;

        private static readonly PortalLink[] links;

        /// <summary>Sabit hücrelerin bağlantıları.</summary>
        public static IReadOnlyList<PortalLink> Links => links;

        /// <summary>Kök şaftın hücre kimliği; koridorun doğu kapısı ona bağlıdır.</summary>
        public const ulong RootShaftId = 3UL;

        /// <summary>Kök şaftta spawn koridorunun kapısının kenarı (batıya bakar) ve platformu (y = 0).</summary>
        public const int RootShaftDoorEdge = ShaftWest;

        private static readonly StructureCell[] fixedCells;

        public static StructureCell Spawn { get; }
        public static StructureCell Corridor { get; }
        public static StructureCell NorthRoom { get; }
        public static StructureCell SouthRoom { get; }

        /// <summary>Yalnızca penceresi olan oda; içine girilemez.</summary>
        public static StructureCell ObservationRoom { get; }

        /// <summary>Sabit hücreler (spawn, koridor, iki yan oda, gözlem odası): kök sitenin içeriği.</summary>
        public static IReadOnlyList<StructureCell> FixedCells => fixedCells;

        /// <summary>Kök şaftın merkezi (Y = 0). Site ızgarası bunu bir site merkezi yapacak şekilde kaydırılır.</summary>
        public static Vec3 RootShaftCenter { get; }

        /// <summary>
        /// Kök şaftın ölçüleri: Ø 256 m, 64 kenar, üstü açık, derinlik WorldSettings.Default.RootShaftDepthMeters.
        /// Yalnızca yerleşim içindir; site üreticisi derinliği kendi ayarından alır.
        /// </summary>
        public static ShaftSpec RootShaftSpec { get; }

        /// <summary>Koridorun doğu kapısı ile kök şaftın batı kapısı (y = 0).</summary>
        public static PortalLink RootShaftLink { get; }

        /// <summary>Sabit hücrelerin kutusu (kök şaft hariç).</summary>
        public static Aabb Bounds { get; }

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
            var spec = new ShaftSpec(
                RootShaftId, floorY: -WorldSettings.Default.RootShaftDepthMeters * StructureUnits.PerMeter, startEdge: ShaftWest);
            PrismRoom tube = PrismRoom.CreateShaft(
                spec.Id, 0, 0, spec.Radius, spec.Sides, spec.WallCentimeters, spec.FloorY, spec.TopY - spec.FloorY, true, false);
            PrismRoom placed = AttachTo(corridor, East, ShaftWest, tube);
            RootShaftSpec = spec;
            RootShaftCenter = new Vec3(placed.CenterXMeters, 0.0, placed.CenterZMeters);

            RootShaftLink = new PortalLink(2UL, East, RootShaftId, ShaftWest, DoorState.Closed);
            links = new[]
            {
                new PortalLink(1UL, SpawnEast, 2UL, West, DoorState.Closed),
                RootShaftLink,
                new PortalLink(1UL, SpawnNorth, 4UL, South, DoorState.Open),
                new PortalLink(1UL, SpawnSouth, 5UL, North, DoorState.Closed),
                new PortalLink(4UL, East, 6UL, West),
            };
            Spawn = new StructureCell(1UL, CellKind.Room, spawn, null, links);
            Corridor = new StructureCell(2UL, CellKind.Corridor, corridor, null, links);
            NorthRoom = new StructureCell(4UL, CellKind.Room, north, null, links);
            SouthRoom = new StructureCell(5UL, CellKind.Room, south, null, links);
            ObservationRoom = new StructureCell(6UL, CellKind.Room, observation, null, links);
            fixedCells = new[] { Spawn, Corridor, NorthRoom, SouthRoom, ObservationRoom };

            Bounds = fixedCells[0].Bounds;
            foreach (StructureCell cell in fixedCells) Bounds = Aabb.Union(Bounds, cell.Bounds);
        }

        public static bool TryGetCell(ulong id, out StructureCell cell)
        {
            for (int i = 0; i < fixedCells.Length; i++)
            {
                if (fixedCells[i].Id != id) continue;

                cell = fixedCells[i];
                return true;
            }

            cell = null;
            return false;
        }

        // Odayı, verilen kenarının dış yüzü çapanın kenarına değecek şekilde yerleştirir.
        private static PrismRoom AttachTo(in PrismRoom anchor, int anchorEdge, int edge, in PrismRoom room) =>
            RoomAttach.Attach(anchor, anchorEdge, edge, room);
    }
}
