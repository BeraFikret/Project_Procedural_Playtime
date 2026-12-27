using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Bir sitenin şaftının kapılardan önce bilinen ölçüleri (1/16 m). Komşu siteler trunk yüksekliğini
    /// buna bakarak seçer; bu yüzden ucuz ve kapılardan bağımsızdır.
    /// </summary>
    public readonly struct ShaftShape
    {
        /// <summary>Wall: 1.0 m, 1/16 m'de.</summary>
        public const int WallUnits = 16;

        public const int WallCentimeters = 100;

        /// <summary>Platform tabandan en az 1 m yukarıdadır (rampa son kısa parçayla zemine iner).</summary>
        public const int FloorClearance = 16;

        /// <summary>Platform duvar üstünün ya da kapağın en az 3.5 m altındadır.</summary>
        public const int TopClearance = 56;

        /// <summary>
        /// Şaft borusunun sabit bölüm yüksekliği: 28 m (1/16 m). Bir bölümde bir kenarda tek kapı olur; M8'de orta
        /// şaftta ~14 m'de bir sahanlık kapısı olduğu için 84 m'den indi.
        /// </summary>
        public const int SectionHeight = 448;

        public ulong Id { get; }
        public ShaftForm Form { get; }
        public ShaftSize Size { get; }

        /// <summary>Çokgende köşe yarıçapı; dikdörtgende kısa yarı kenar (1/16 m).</summary>
        public int Radius { get; }

        /// <summary>Çokgende kenar sayısı; dikdörtgende 4.</summary>
        public int Sides { get; }

        /// <summary>Dikdörtgenin iç yarı ölçüleri (X ve Z); çokgende Radius.</summary>
        public int HalfWidth { get; }
        public int HalfDepth { get; }

        public int FloorY { get; }

        /// <summary>Duvarın üstü; kapaklıysa tavanın alt yüzü.</summary>
        public int TopY { get; }

        public bool HasCeiling { get; }

        private ShaftShape(
            ulong id, ShaftForm form, ShaftSize size, int radius, int sides, int halfWidth, int halfDepth, int floorY,
            int topY, bool hasCeiling)
        {
            Id = id;
            Form = form;
            Size = size;
            Radius = radius;
            Sides = sides;
            HalfWidth = halfWidth;
            HalfDepth = halfDepth;
            FloorY = floorY;
            TopY = topY;
            HasCeiling = hasCeiling;
        }

        /// <summary>Düzgün çokgen şaft; radius köşe yarıçapıdır (1/16 m).</summary>
        public static ShaftShape Polygon(ulong id, ShaftSize size, int radius, int sides, int floorY, int topY, bool hasCeiling) =>
            new ShaftShape(id, ShaftForm.Polygon, size, radius, sides, radius, radius, floorY, topY, hasCeiling);

        /// <summary>Kare/dikdörtgen şaft; yarı ölçüler X (halfWidth) ve Z (halfDepth) boyuncadır (1/16 m).</summary>
        public static ShaftShape Rectangle(
            ulong id, ShaftSize size, int halfWidth, int halfDepth, int floorY, int topY, bool hasCeiling) =>
            new ShaftShape(id, ShaftForm.Rectangle, size, System.Math.Min(halfWidth, halfDepth), 4, halfWidth, halfDepth,
                floorY, topY, hasCeiling);

        /// <summary>İç çap (çokgen) ya da iç ölçüler (dikdörtgen), metre; HUD ve tanılama için.</summary>
        public string DescribeSize() => Form == ShaftForm.Polygon
            ? $"Ø{StructureUnits.ToMeters(2 * Radius):0.#}"
            : $"{StructureUnits.ToMeters(2 * HalfWidth):0.#}x{StructureUnits.ToMeters(2 * HalfDepth):0.#}";

        /// <summary>Kapı platformunun olabileceği en alçak yükseklik.</summary>
        public int MinPortalY => FloorY + FloorClearance;

        /// <summary>Kapı platformunun olabileceği en yüksek yükseklik.</summary>
        public int MaxPortalY => TopY - TopClearance;

        /// <summary>Derinlik (metre): y = 0'ın altındaki taban uzaklığı.</summary>
        public double DepthMeters => -StructureUnits.ToMeters(FloorY);

        /// <summary>Bu yükseklikteki kapının şaft bölümü; yalnızca ölçülere bağlıdır (komşu siteler de hesaplar).</summary>
        public int SectionOf(int y) => ShaftSpec.SectionOf(y, TopY, FloorY, SectionHeight);

        /// <summary>Şaftın sabit bölümleri (ShaftSpec ile aynı sınırlar).</summary>
        public int SectionCount => ShaftSpec.SectionCountOf(TopY, FloorY, SectionHeight);
        public int SectionTop(int section) => ShaftSpec.SectionTopOf(section, TopY, SectionHeight);
        public int SectionBottom(int section) => ShaftSpec.SectionBottomOf(section, TopY, FloorY, SectionHeight);

        /// <summary>
        /// 45 derecelik 8 yönden birine (0 = +X, saat yönünün tersine) bakan kenar. Dikdörtgende yalnızca çift
        /// yönlerin (+X, +Z, -X, -Z) kenarı vardır; tek yönde -1.
        /// </summary>
        public int DoorEdge(int direction8)
        {
            if (Form == ShaftForm.Polygon) return direction8 * Sides / 8;
            return direction8 % 2 == 0 ? (direction8 / 2 + 1) % 4 : -1;
        }

        /// <summary>Bu yönde kapı açılabilir mi (dikdörtgende köşegen yönler olmaz)?</summary>
        public bool HasDirection(int direction8) => Form == ShaftForm.Polygon || direction8 % 2 == 0;

        /// <summary>Merkezden dış duvar yüzüne (kenar ortası) uzaklık, aşağı yuvarlanmış (1/16 m). Çokgende.</summary>
        public int OuterApothem => OuterApothemToward(0);

        /// <summary>Verilen yöndeki kenarın dış yüzüne uzaklık (1/16 m); dikdörtgende yalnızca çift yönler.</summary>
        public int OuterApothemToward(int direction8)
        {
            if (Form == ShaftForm.Polygon) return (int)(((long)Radius * StructureUnits.CosQ16(Sides)) >> 16) + WallUnits;
            return (direction8 / 2 % 2 == 0 ? HalfWidth : HalfDepth) + WallUnits;
        }

        /// <summary>Merkezden dış köşeye uzaklık, yukarı yuvarlanmış (1/16 m): çokgenin çarpışma dairesi.</summary>
        public int OuterRadius => Radius + WallUnits * 2;

        /// <summary>Sitenin ayrılmış şekilleri arasında şaftın kendisi.</summary>
        public ReservedShape Reservation(int bottom, int top) => Form == ShaftForm.Polygon
            ? ReservedShape.Circle(0, 0, OuterRadius, bottom, top)
            : ReservedShape.Box(0, 0, HalfWidth + WallUnits, HalfDepth + WallUnits, 0, bottom, top);

        /// <summary>Verilen kapılarla şaftın ölçüleri; en yüksek kapı en üst platformdur.</summary>
        public ShaftSpec ToSpec(int topLandingY, int startEdge) => Form == ShaftForm.Polygon
            ? new ShaftSpec(Id, Radius, Sides, WallCentimeters, FloorY, TopY, topLandingY, startEdge: startEdge,
                hasCeiling: HasCeiling, sectionHeight: SectionHeight)
            : ShaftSpec.CreateRectangle(Id, HalfWidth, HalfDepth, WallCentimeters, FloorY, TopY, topLandingY, startEdge,
                HasCeiling, SectionHeight);

        /// <summary>Kapısız boru; dış yüz ortaları için.</summary>
        public PrismRoom BareRoom(double centerX, double centerZ) => (Form == ShaftForm.Polygon
                ? PrismRoom.CreateShaft(Id, 0, 0, Radius, Sides, WallCentimeters, FloorY, TopY - FloorY, true, HasCeiling)
                : PrismRoom.CreateRectangleShaft(
                    Id, 0, 0, HalfWidth, HalfDepth, WallCentimeters, FloorY, TopY - FloorY, true, HasCeiling))
            .MovedToExact(centerX, centerZ);
    }
}
