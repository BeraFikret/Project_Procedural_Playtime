using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Merdiven boşluğu (Stairwell, 0.25 m duvarla): giriş en üst sahanlığın batı ucunda, çıkışlar alt
    /// sahanlıklarda (çift sahanlık batı, tek sahanlık doğu ucu). Yerel çerçeve girişin dış yüz ortasıdır.
    /// </summary>
    public sealed class StairwellGrowthShape : GrowthShape
    {
        public const int WallCentimeters = 25;
        private const int WallUnits = 4;
        private const int FloorUnits = 8;
        private const int CeilingUnits = 4;

        private readonly int length;
        private readonly int width;
        private readonly int flights;
        private readonly int[] doors;
        private readonly GridBox[] boxes;
        private readonly Socket[] sockets;

        /// <summary>Boy, genişlik (1/16 m) ve kol sayısı (kare şaftta genişlik = boy).</summary>
        public int Length => length;
        public int Width => width;
        public int Flights => flights;

        /// <param name="doors">Kapılı sahanlıklar; ilki 0 (giriş).</param>
        public StairwellGrowthShape(int length, int width, int flights, IReadOnlyList<int> doors)
        {
            if (!Stairwell.AreValid(length, width)) throw new ArgumentException($"{length}x{width}: merdiven boşluğuna uygun değil.");
            if (doors == null || doors.Count < 1 || doors[0] != 0) throw new ArgumentException("İlk kapı giriş (0) olmalı.", nameof(doors));

            this.length = length;
            this.width = width;
            this.flights = flights;
            this.doors = new List<int>(doors).ToArray();
            int rise = Stairwell.RiseFor(length);
            int halfAcross = width / 2 + WallUnits;
            boxes = new[]
            {
                new GridBox(0, -flights * rise - FloorUnits, -halfAcross, length + 2 * WallUnits,
                    Stairwell.TopClearance + CeilingUnits, halfAcross),
            };
            sockets = new Socket[this.doors.Length];
            for (int k = 0; k < sockets.Length; k++)
            {
                int landing = this.doors[k];
                bool west = Stairwell.LandingEdge(landing) == Stairwell.West;
                sockets[k] = new Socket(0, SocketTypeCatalog.Door, west ? 0 : length + 2 * WallUnits, -landing * rise, 0,
                    west ? SocketFacing.West : SocketFacing.East, 180, 240);
            }

            // Kurulabildiğini baştan dene (geçersiz sürüm katalogda kalmasın). Kapıları artan sırada çift sahanlıklardaysa
            // aynı boy, genişlik ve kol için bir kez, bütün çift sahanlıklar kapılıyken denenir: kapıları bunun alt kümesi
            // olan her sürüm de kurulur (bölümler yalnızca uzar).
            if (!EvenAscending(this.doors, flights))
            {
                new Stairwell(1, 0, 0, 0, length, width, 0, flights, false, this.doors, WallCentimeters);
                return;
            }

            var key = (length, width, flights);
            lock (Proven)
            {
                if (Proven.Contains(key)) return;
            }

            var all = new int[flights / 2 + 1];
            for (int i = 0; i < all.Length; i++) all[i] = 2 * i;
            new Stairwell(1, 0, 0, 0, length, width, 0, flights, false, all, WallCentimeters);
            lock (Proven) Proven.Add(key);
        }

        // Kurulabildiği denenmiş (boy, genişlik, kol) üçlüleri.
        private static readonly HashSet<(int, int, int)> Proven = new HashSet<(int, int, int)>();

        private static bool EvenAscending(int[] doors, int flights)
        {
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] % 2 != 0 || doors[i] > flights || i > 0 && doors[i] <= doors[i - 1]) return false;
            }

            return true;
        }

        /// <summary>Yapıcı merdiven boşluğunun kurulabildiğini denedi.</summary>
        public override bool CellsProvenAtCreation => true;

        public override CellKind Kind => CellKind.Stairwell;

        public override IReadOnlyList<GridBox> Boxes => boxes;

        public override IReadOnlyList<Socket> Sockets => sockets;

        public override int CellCount => 1;

        public override int CellOf(int socket) => 0;

        public override int SlotOf(int socket) => CellPortal.SlotOf(socket, Stairwell.LandingEdge(doors[socket]));

        /// <summary>Yerleşmiş merdiven boşluğu (kolları ve sahanlıklarıyla; testler ve Build için).</summary>
        public Stairwell CreateWell(ulong cellId, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz)
        {
            SocketPiece.Rotate(length / 2 + WallUnits, 0, quarterTurns, out int cx, out int cz);
            return new Stairwell(cellId, frame.WorldX(cx + dx), frame.WorldZ(cz + dz), 90 * quarterTurns, length, width,
                frame.OriginY + dy, flights, false, doors, WallCentimeters);
        }

        public override StructureCell[] Build(
            ulong[] cellIds, in GrowthFrame frame, int quarterTurns, int dx, int dy, int dz, IReadOnlyList<PortalLink> links)
        {
            Stairwell well = CreateWell(cellIds[0], frame, quarterTurns, dx, dy, dz);
            var array = new PortalLink[links.Count];
            for (int i = 0; i < array.Length; i++) array[i] = links[i];
            return new[] { well.ToCell(array) };
        }
    }
}
