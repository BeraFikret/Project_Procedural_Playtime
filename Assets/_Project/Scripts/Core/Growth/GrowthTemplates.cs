using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Başlangıç prosedürel seti (düz gri kutular, 1/16 m): düz koridor (8-24 m), köşe, T kavşak, küçük/orta/büyük
    /// oda, merdiven boşluğu; en küçükler: kısa koridor ve niş. Giriş her zaman yerel (0, 0, 0)'da batıya bakar;
    /// her parçanın (niş ve kısa koridor dışında) en az 2 çıkışı vardır. Kapılar 1.8 × 2.4 m, duvar 0.25 m.
    /// </summary>
    public static class GrowthTemplates
    {
        public const string Corridor = "corridor";
        public const string Corner = "corner";
        public const string Junction = "junction";
        public const string SmallRoom = "small_room";
        public const string MediumRoom = "medium_room";
        public const string LargeRoom = "large_room";
        public const string Stairwell = "stairwell";
        public const string ShortCorridor = "short_corridor";
        public const string Alcove = "alcove";

        public const string CorridorTag = "corridor";
        public const string JunctionTag = "junction";
        public const string RoomTag = "room";
        public const string StairwellTag = "stairwell";
        public const string ModuleTag = "module";

        /// <summary>Hiçbir tür sığmazsa sırayla denenen en küçük parçalar; sonuncusu en küçüğüdür.</summary>
        public static IReadOnlyList<string> Fallbacks { get; } = new[] { SmallRoom, ShortCorridor, Alcove };

        // İç yükseklik 3 m: kutu -0.5 .. 3.25 m.
        private const int Low = -8;
        private const int Top3 = 52;
        private const int Top4 = 68;
        private const int Top6 = 100;

        public static List<IGrowthTemplate> CreateProcedural(SocketTypeCatalog types = null)
        {
            var list = new List<IGrowthTemplate>
            {
                Template(Corridor, "düz koridor", CorridorTag, CellKind.Corridor, types,
                    Shape(Box(128, 32, Top3), D(128, 0, E), D(64, 32, N)),
                    Shape(Box(256, 32, Top3), D(256, 0, E), D(128, -32, S)),
                    Shape(Box(384, 32, Top3), D(384, 0, E), D(128, 32, N), D(256, -32, S))),
                Template(Corner, "köşe", JunctionTag, CellKind.Junction, types,
                    Shape(Box(96, 48, Top3), D(48, 48, N)),
                    Shape(Box(96, 48, Top3), D(48, -48, S))),
                Template(Junction, "T kavşak", JunctionTag, CellKind.Junction, types,
                    Shape(Box(96, 48, Top3), D(48, 48, N), D(48, -48, S)),
                    Shape(Box(96, 48, Top3), D(48, 48, N), D(96, 0, E)),
                    Shape(Box(96, 48, Top3), D(48, -48, S), D(96, 0, E))),
                Template(SmallRoom, "küçük oda", RoomTag, CellKind.Room, types,
                    Shape(Box(128, 64, Top3), D(128, 0, E), D(64, 64, N)),
                    Shape(Box(128, 64, Top3), D(128, 0, E), D(64, -64, S)),
                    Shape(Box(128, 64, Top3), D(64, 64, N), D(64, -64, S))),
                Template(MediumRoom, "orta oda", RoomTag, CellKind.Room, types,
                    Shape(Box(192, 96, Top4), D(192, 0, E), D(96, 96, N), D(96, -96, S)),
                    Shape(Box(192, 96, Top4), D(48, 96, N), D(192, 48, E)),
                    Shape(Box(192, 96, Top4), D(144, -96, S), D(192, -48, E))),
                Template(LargeRoom, "büyük oda", RoomTag, CellKind.Room, types,
                    Shape(Box(288, 112, Top6), D(288, 0, E), D(144, 112, N), D(144, -112, S)),
                    Shape(Box(288, 112, Top6), D(288, 48, E), D(288, -48, E), D(96, 112, N)),
                    Shape(Box(288, 112, Top6), D(96, 112, N), D(192, 112, N), D(144, -112, S))),
                new GrowthTemplate(Stairwell, "merdiven boşluğu", StairwellTag, new GrowthShape[]
                {
                    new StairwellGrowthShape(192, 112, 2, new[] { 0, 1, 2 }),
                    new StairwellGrowthShape(192, 112, 4, new[] { 0, 3, 4 }),
                    new StairwellGrowthShape(192, 112, 6, new[] { 0, 4, 5, 6 }),
                }),
                Template(ShortCorridor, "kısa koridor", CorridorTag, CellKind.Corridor, types,
                    Shape(Box(64, 32, Top3), D(64, 0, E))),
                Template(Alcove, "niş", RoomTag, CellKind.Room, types,
                    Shape(Box(40, 32, Top3))),
            };
            return list;
        }

        private const SocketFacing E = SocketFacing.East;
        private const SocketFacing N = SocketFacing.North;
        private const SocketFacing S = SocketFacing.South;

        private static GridBox Box(int length, int halfAcross, int top) => new GridBox(0, Low, -halfAcross, length, top, halfAcross);

        private static Socket D(int x, int z, SocketFacing facing) => new Socket(0, SocketTypeCatalog.Door, x, 0, z, facing, 180, 240);

        private static (GridBox Box, Socket[] Exits) Shape(GridBox box, params Socket[] exits) => (box, exits);

        private static GrowthTemplate Template(
            string id, string name, string tag, CellKind kind, SocketTypeCatalog types, params (GridBox Box, Socket[] Exits)[] shapes)
        {
            var versions = new GrowthShape[shapes.Length];
            for (int v = 0; v < shapes.Length; v++)
            {
                var sockets = new List<Socket> { D(0, 0, SocketFacing.West) };
                sockets.AddRange(shapes[v].Exits);
                var module = new ModuleDefinition($"{id}_{v}", new[] { shapes[v].Box }, sockets);
                versions[v] = new ModuleGrowthShape(module, kind, types);
            }

            return new GrowthTemplate(id, name, tag, versions);
        }
    }
}
