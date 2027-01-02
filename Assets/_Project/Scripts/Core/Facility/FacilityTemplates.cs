using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Tesisin gri şablonları (prefab yoksa bunlar gelir). Koridorlar, bağlantılar, halka parçası ve merdivenler ölçüsü
    /// kayıttan kurulan şablonlardır; odalar sabit sürümlüdür. Odalar varsayılan olarak TEK kapılıdır (çıkışsız);
    /// destekli oda yan duvarında ikinci kapıyla destek odasına açılır. Kapılar 1.8 × 2.4 m, duvar 0.25 m.
    /// </summary>
    public static class FacilityTemplates
    {
        public const string Main = "f_main";
        public const string Side = "f_side";
        public const string Link = "f_link";
        public const string Loop = "f_loop";
        public const string Stub = "f_stub";
        public const string Floor = "f_floor";
        public const string Stair = "f_stair";
        public const string Room = "f_room";
        public const string RoomWithSupport = "f_room_support";
        public const string Support = "f_support";
        public const string Hub = "f_hub";
        public const string Hall = "f_hall";
        public const string HallTurn = "f_hall_turn";
        public const string Alcove = "f_alcove";

        /// <summary>Büyük galeri (10 × 7 m, büyük kapılı ucunda 12 m genişliğinde ağız) ve taşıyıcı ayak (DESIGN.md bölüm 19).</summary>
        public const string Gallery = "f_gallery";
        public const string SupportShaft = "f_support_shaft";

        // Sığınak kesitli koridorlar (eski Lojistik, DESIGN.md bölüm 25): aynı biçim, başka kesit.
        private const string OctagonSuffix = "_oct", VaultSuffix = "_vault";

        /// <summary>Koridor şablonunun (Main, Side, Link) verilen kesitteki kimliği.</summary>
        public static string WithProfile(string id, CorridorProfile profile) =>
            profile == CorridorProfile.Octagon ? id + OctagonSuffix : profile == CorridorProfile.Vault ? id + VaultSuffix : id;

        public const string CorridorTag = "f_corridor";
        public const string RoomTag = "f_room";
        public const string SupportTag = "f_support";
        public const string HubTag = "f_hub";
        public const string HallTag = "f_hall";
        public const string StairTag = "f_stair";
        public const string GalleryTag = "f_gallery";
        public const string SupportShaftTag = "f_support_shaft";

        private const int Low = -8;
        private const int Top3 = 52;

        public static List<IGrowthTemplate> Create(SocketTypeCatalog types = null)
        {
            FacilityLayoutTemplate Bunker(string id, string name, CorridorProfile profile) =>
                new FacilityLayoutTemplate(WithProfile(id, profile), name, CorridorTag, CellKind.Corridor, types, profile);

            return new List<IGrowthTemplate>
            {
                new FacilityLayoutTemplate(Main, "ana koridor", CorridorTag, CellKind.Corridor, types),
                new FacilityLayoutTemplate(Side, "yan koridor", CorridorTag, CellKind.Corridor, types),
                new FacilityLayoutTemplate(Link, "sektör bağlantısı", CorridorTag, CellKind.Corridor, types),
                new FacilityLayoutTemplate(Loop, "halka koridoru", CorridorTag, CellKind.Corridor, types),
                new FacilityLayoutTemplate(Floor, "kat koridoru", CorridorTag, CellKind.Corridor, types),
                new FacilityLayoutTemplate(Stub, "kısa koridor", CorridorTag, CellKind.Corridor, types),
                new FacilityStairTemplate(Stair, "merdiven", StairTag),
                new FacilityLayoutTemplate(Gallery, "büyük galeri", GalleryTag, CellKind.Corridor, types),
                new FacilitySupportTemplate(SupportShaft, "taşıyıcı ayak", SupportShaftTag),
                Fixed(Room, "oda", RoomTag, types,
                    Shape(Box(128, 64, Top3)), Shape(Box(128, 48, Top3)), Shape(Box(96, 64, Top3))),
                Fixed(RoomWithSupport, "destekli oda", RoomTag, types,
                    Shape(Box(128, 64, Top3), D(64, 64, SocketFacing.North)), Shape(Box(128, 64, Top3), D(64, -64, SocketFacing.South))),
                Fixed(Support, "destek odası", SupportTag, types, Shape(Box(128, 48, Top3)), Shape(Box(96, 48, Top3))),
                Fixed(Hub, "merkez", HubTag, types, Shape(Box(232, 148, 100))),
                Fixed(Hall, "iniş holü", HallTag, types, Shape(Box(104, 52, Top3), D(104, 0, SocketFacing.East))),
                Fixed(HallTurn, "alt kat holü", HallTag, types,
                    Shape(Box(104, 52, Top3), D(52, 52, SocketFacing.North)), Shape(Box(104, 52, Top3), D(52, -52, SocketFacing.South))),
                Fixed(Alcove, "niş", RoomTag, types, Shape(Box(40, 32, Top3))),
                Bunker(Main, "ana koridor (sekizgen)", CorridorProfile.Octagon),
                Bunker(Main, "ana koridor (tonoz)", CorridorProfile.Vault),
                Bunker(Side, "yan koridor (sekizgen)", CorridorProfile.Octagon),
                Bunker(Side, "yan koridor (tonoz)", CorridorProfile.Vault),
                Bunker(Link, "sektör bağlantısı (sekizgen)", CorridorProfile.Octagon),
                Bunker(Link, "sektör bağlantısı (tonoz)", CorridorProfile.Vault),
            };
        }

        private static GridBox Box(int length, int halfAcross, int top) => new GridBox(0, Low, -halfAcross, length, top, halfAcross);

        private static Socket D(int x, int z, SocketFacing facing) => FacilityLayoutTemplate.Door(x, 0, z, facing);

        private static (GridBox Box, Socket[] Exits) Shape(GridBox box, params Socket[] exits) => (box, exits);

        private static GrowthTemplate Fixed(string id, string name, string tag, SocketTypeCatalog types, params (GridBox Box, Socket[] Exits)[] shapes)
        {
            var versions = new GrowthShape[shapes.Length];
            for (int v = 0; v < shapes.Length; v++)
            {
                var sockets = new List<Socket> { D(0, 0, SocketFacing.West) };
                sockets.AddRange(shapes[v].Exits);
                var module = new ModuleDefinition($"{id}_{v}", new[] { shapes[v].Box }, sockets);
                versions[v] = new ModuleGrowthShape(module, tag == HubTag || tag == RoomTag || tag == SupportTag || tag == HallTag
                    ? CellKind.Room
                    : CellKind.Corridor, types);
            }

            return new GrowthTemplate(id, name, tag, versions);
        }
    }
}
