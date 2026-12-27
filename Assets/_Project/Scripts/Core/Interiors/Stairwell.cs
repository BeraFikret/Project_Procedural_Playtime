using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// İnsan ölçekli merdiven boşluğu (8-24 m, 20-120 m derin): uzun duvarlardan birinin dibinde iki şerit
    /// boyunca zikzak merdiven. Kollar aynı duvar boyunca bir ileri bir geri iner; her dönüşte uç duvarın
    /// önünde boydan boya düz sahanlık vardır. Geri kalan genişlik açık boşluktur.
    /// <para>
    /// Yerel çerçeve (1/16 m): a uzun eksen boyunca batı (giriş) duvarından, b kısa eksen boyunca güney
    /// duvarından ölçülür. Sahanlık j: y = TopY - j × Rise; çift j batı ucunda, tek j doğu ucunda. Kol k,
    /// sahanlık k'dan k+1'e iner; çift kollar duvar şeridinde (A), tek kollar yanındaki şeritte (B).
    /// Aynı uçtaki sahanlıklar ve aynı şeritteki kollar 2 × Rise arayla üst üste biner.
    /// </para>
    /// <para>
    /// Kapılar uç duvarların ortasında, sahanlık hizasındadır: giriş batıda sahanlık 0'da, kollar (koridor + oda)
    /// alttaki sahanlıklarda. Her kapı ayrı bir boru bölümündedir (kapılar arası en az 2.75 m).
    /// </para>
    /// </summary>
    public sealed class Stairwell
    {
        /// <summary>Uç sahanlıklarının derinliği: 2.5 m.</summary>
        public const int LandingDepth = 40;

        /// <summary>Merdiven şeridinin genişliği: 2 m.</summary>
        public const int LaneWidth = 32;

        /// <summary>En üst sahanlıktan tavana: 3.5 m.</summary>
        public const int TopClearance = 56;

        public const int WallCentimeters = 30;

        /// <summary>Kat yüksekliği en az 1.5 m: üst üste binen sahanlıklar arası 3 m (kapı 2.4 m sığar).</summary>
        public const int MinRise = 24;

        public const int RailCentimeters = 20;

        // Kapı boşluğu (2.4 m) + ince pay; Shaft ile aynı.
        private const int DoorClearance = 39;

        public const int West = 3;
        public const int East = 1;

        private readonly PrismRoom[] rooms;
        private readonly ConvexSolid[] solids;
        private readonly InteriorPiece[] pieces;
        private readonly InteriorOpening[] openings;
        private readonly int[] doorLandings;
        private readonly int[] portalSlots;

        public ulong Id { get; }

        /// <summary>Borunun duvar kalınlığı (cm).</summary>
        public int WallThicknessCentimeters { get; }

        /// <summary>İç uzunluk (yerel X, giriş duvarından karşı uca) ve iç genişlik (yerel Z).</summary>
        public int Length { get; }
        public int Width { get; }

        /// <summary>Giriş sahanlığının yüzeyi.</summary>
        public int TopY { get; }
        public int Rise { get; }
        public int Flights { get; }
        public int FloorY => TopY - Flights * Rise;
        public bool LanesNorth { get; }

        public IReadOnlyList<PrismRoom> Rooms => rooms;
        public IReadOnlyList<ConvexSolid> Solids => solids;
        public IReadOnlyList<InteriorPiece> Pieces => pieces;
        public IReadOnlyList<InteriorOpening> Openings => openings;

        /// <summary>Kapıların sahanlıkları (0 giriştir) ve hücredeki numaraları (bölüm × 64 + kenar).</summary>
        public IReadOnlyList<int> DoorLandings => doorLandings;
        public IReadOnlyList<int> PortalSlots => portalSlots;

        /// <summary>Yerel çerçevenin dünyadaki hali: batı-güney iç köşesi ve +a yönü.</summary>
        public double OriginX { get; }
        public double OriginZ { get; }
        public double AxisX { get; }
        public double AxisZ { get; }

        /// <summary>Uzunluğa göre kat yüksekliği: 30 derecelik kol, 0.25 m'ye aşağı yuvarlanmış.</summary>
        public static int RiseFor(int length) =>
            (length - 2 * LandingDepth) * 577 / 1000 / PrismRoom.VerticalStep * PrismRoom.VerticalStep;

        /// <summary>Ölçüler zikzağa uygun mu (iki şerit + en az 1 m boşluk, en az 1.5 m kat)?</summary>
        public static bool AreValid(int length, int width) =>
            width >= 2 * LaneWidth + 16 && length % 2 == 0 && width % 2 == 0 && RiseFor(length) >= MinRise
            && InteriorPlanner.IsSlopeAllowed(RiseFor(length), length - 2 * LandingDepth);

        /// <summary>Sahanlığın yüzeyi.</summary>
        public int LandingY(int landing) => TopY - landing * Rise;

        /// <summary>Sahanlığın uç duvarı (kapı kenarı): çift sahanlık batı, tek sahanlık doğu.</summary>
        public static int LandingEdge(int landing) => landing % 2 == 0 ? West : East;

        /// <param name="centerX">Borunun merkezi (metre), yaw yerel +X'in açısı (derece).</param>
        /// <param name="doors">Kapılı sahanlıklar; 0 (giriş) olmalı, artan sırada, aralarında en az 2.75 m.</param>
        /// <param name="wallCentimeters">Borunun duvarı; büyüme parçalarında 25 cm (0.25 m ızgarası).</param>
        public Stairwell(
            ulong id, double centerX, double centerZ, int yawDegrees, int length, int width, int topY, int flights,
            bool lanesNorth, IReadOnlyList<int> doors, int wallCentimeters = WallCentimeters)
        {
            if (!AreValid(length, width)) throw new ArgumentException($"{length}x{width}: zikzağa uygun değil.");
            if (flights < 2) throw new ArgumentOutOfRangeException(nameof(flights), flights, "En az 2 kol olmalı.");
            if (doors == null || doors.Count == 0 || doors[0] != 0) throw new ArgumentException("İlk kapı giriş (0) olmalı.", nameof(doors));

            Id = id;
            WallThicknessCentimeters = wallCentimeters;
            Length = length;
            Width = width;
            TopY = topY;
            Rise = RiseFor(length);
            Flights = flights;
            LanesNorth = lanesNorth;

            doorLandings = new int[doors.Count];
            for (int i = 0; i < doors.Count; i++)
            {
                doorLandings[i] = doors[i];
                if (doors[i] < 0 || doors[i] > flights) throw new ArgumentOutOfRangeException(nameof(doors), doors[i], "Böyle sahanlık yok.");
                if (i > 0 && LandingY(doors[i - 1]) - LandingY(doors[i]) < DoorClearance + PrismRoom.VerticalStep)
                {
                    throw new ArgumentException("Kapılar birbirine çok yakın.", nameof(doors));
                }
            }

            rooms = CreateSections(centerX, centerZ, yawDegrees, out portalSlots);

            // Yerel çerçeve en üst bölümün iç köşelerinden: köşe 0 güneybatı, 1 güneydoğu.
            var footprint = new RoomFootprint();
            footprint.Compute(rooms[0]);
            Geometry.Vec3 origin = footprint.Inner[0];
            Geometry.Vec3 along = footprint.Inner[1] - origin;
            double size = Math.Sqrt(Geometry.Vec3.Dot(along, along));
            OriginX = origin.X;
            OriginZ = origin.Z;
            AxisX = along.X / size;
            AxisZ = along.Z / size;

            var pieceList = new List<InteriorPiece>();
            var openingList = new List<InteriorOpening>();
            CreatePieces(pieceList, openingList);
            pieces = pieceList.ToArray();
            openings = openingList.ToArray();
            solids = InteriorSolids.Create(pieces, openings, OriginX, OriginZ, AxisX, AxisZ, RailCentimeters);
        }

        public StructureCell ToCell(PortalLink[] links) => new StructureCell(Id, CellKind.Stairwell, rooms, solids, links);

        /// <summary>Kapının bulunduğu bölüm (borunun o kısmı).</summary>
        public PrismRoom DoorRoom(int door) => rooms[door];

        // Her kapıya bir bölüm: sınırlar ardışık iki kapı arasında, alttakinin üst kenarının üstünde.
        private PrismRoom[] CreateSections(double centerX, double centerZ, int yawDegrees, out int[] slots)
        {
            int count = doorLandings.Length;
            var result = new PrismRoom[count];
            slots = new int[count];
            int top = TopY + TopClearance;
            for (int s = 0; s < count; s++)
            {
                int bottom = FloorY;
                if (s + 1 < count)
                {
                    int low = LandingY(doorLandings[s + 1]) + DoorClearance;
                    int high = LandingY(doorLandings[s]);
                    bottom = (low + high) / 2 / PrismRoom.VerticalStep * PrismRoom.VerticalStep;
                    if (bottom < low) bottom += PrismRoom.VerticalStep;
                }

                PrismRoom room = PrismRoom.CreateRectangleShaft(
                        Id, 0, 0, Length / 2, Width / 2, WallThicknessCentimeters, bottom, top - bottom, s + 1 == count, s == 0,
                        yawDegrees)
                    .MovedToExact(centerX, centerZ);
                int landing = doorLandings[s];
                result[s] = room.WithRaisedDoor(LandingEdge(landing), LandingY(landing) - bottom);
                slots[s] = CellPortal.SlotOf(s, LandingEdge(landing));
                top = bottom;
            }

            return result;
        }

        private void CreatePieces(List<InteriorPiece> pieceList, List<InteriorOpening> openingList)
        {
            int laneA0 = LanesNorth ? Width - LaneWidth : 0;
            int laneB0 = LanesNorth ? Width - 2 * LaneWidth : LaneWidth;
            var landingIndex = new int[Flights + 1];

            // Sahanlıklar (zemindeki son sahanlık borunun tabanıdır, plaka yok).
            for (int j = 0; j < Flights; j++)
            {
                bool westEnd = j % 2 == 0;
                int a0 = westEnd ? 0 : Length - LandingDepth;
                int y = LandingY(j);
                landingIndex[j] = pieceList.Count;
                pieceList.Add(new InteriorPiece(InteriorPieceKind.Deck, a0, a0 + LandingDepth, 0, Width, y, y,
                    westEnd ? 0 : 2, j == 0 ? -1 : pieceList.Count - 1));

                // Duvara yaslanan üç kenar açık (korkuluk yok); iç kenar yalnızca bağlanan kollar boyunca açık.
                int deck = landingIndex[j];
                openingList.Add(new InteriorOpening(deck, westEnd ? 2 : 0, 0, Width));
                openingList.Add(new InteriorOpening(deck, 1, a0, a0 + LandingDepth));
                openingList.Add(new InteriorOpening(deck, 3, a0, a0 + LandingDepth));
                int inner = westEnd ? 0 : 2;
                AddLaneOpening(openingList, deck, inner, j, laneA0, laneB0);                 // inen kol
                if (j > 0) AddLaneOpening(openingList, deck, inner, j - 1, laneA0, laneB0);  // gelen kol

                // Sahanlıktan inen kol.
                int lane0 = j % 2 == 0 ? laneA0 : laneB0;
                pieceList.Add(new InteriorPiece(InteriorPieceKind.Stair, LandingDepth, Length - LandingDepth, lane0,
                    lane0 + LaneWidth, y, y - Rise, westEnd ? 0 : 2, deck));
            }

            // Zemine yakın parçaların altı dolu: altlarında 2.5 m'den alçak boşluk kalmasın.
            int count = pieceList.Count;
            for (int i = 0; i < count; i++)
            {
                InteriorPiece piece = pieceList[i];
                if (piece.Underside >= FloorY + InteriorPlanner.Headroom) continue;

                pieceList.Add(new InteriorPiece(InteriorPieceKind.Plinth, piece.X0, piece.X1, piece.Z0, piece.Z1,
                    piece.YStart, piece.YEnd, piece.Direction, i, FloorY));
            }
        }

        // Kolun şeridi boyunca iç kenarda açıklık; kol k çiftse A şeridinde, tekse B şeridinde.
        private void AddLaneOpening(List<InteriorOpening> openingList, int deck, int side, int flight, int laneA0, int laneB0)
        {
            if (flight < 0 || flight >= Flights) return;

            int lane0 = flight % 2 == 0 ? laneA0 : laneB0;
            openingList.Add(new InteriorOpening(deck, side, lane0, lane0 + LaneWidth));
        }
    }
}
