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

        /// <summary>Şaft borusunun sabit bölüm yüksekliği: 84 m (1/16 m). Bir bölümde bir kenarda tek kapı olur.</summary>
        public const int SectionHeight = 1344;

        public ulong Id { get; }
        public ShaftVariant Variant { get; }
        public int Radius { get; }
        public int Sides { get; }
        public int FloorY { get; }

        /// <summary>Duvarın üstü; kapaklıysa tavanın alt yüzü.</summary>
        public int TopY { get; }

        public bool HasCeiling { get; }

        public ShaftShape(ulong id, ShaftVariant variant, int floorY, int topY, bool hasCeiling)
        {
            Id = id;
            Variant = variant;
            Radius = RadiusOf(variant);
            Sides = SidesOf(variant);
            FloorY = floorY;
            TopY = topY;
            HasCeiling = hasCeiling;
        }

        /// <summary>Kapı platformunun olabileceği en alçak yükseklik.</summary>
        public int MinPortalY => FloorY + FloorClearance;

        /// <summary>Kapı platformunun olabileceği en yüksek yükseklik.</summary>
        public int MaxPortalY => TopY - TopClearance;

        /// <summary>Derinlik (metre): y = 0'ın altındaki taban uzaklığı.</summary>
        public double DepthMeters => -StructureUnits.ToMeters(FloorY);

        /// <summary>Bu yükseklikteki kapının şaft bölümü; yalnızca ölçülere bağlıdır (komşu siteler de hesaplar).</summary>
        public int SectionOf(int y) => ShaftSpec.SectionOf(y, TopY, FloorY, SectionHeight);

        /// <summary>45 derecelik 8 yönden birine (0 = +X, saat yönünün tersine) bakan kenar.</summary>
        public int DoorEdge(int direction8) => direction8 * Sides / 8;

        /// <summary>Merkezden dış duvar yüzüne (kenar ortası) uzaklık, aşağı yuvarlanmış (1/16 m).</summary>
        public int OuterApothem => (int)(((long)Radius * StructureUnits.CosQ16(Sides)) >> 16) + WallUnits;

        /// <summary>Merkezden dış köşeye uzaklık, yukarı yuvarlanmış (1/16 m): çarpışma dairesi.</summary>
        public int OuterRadius => Radius + WallUnits * 2;

        public static int RadiusOf(ShaftVariant variant) =>
            variant == ShaftVariant.Spiral64 ? 512 : variant == ShaftVariant.Spiral128 ? 1024 : 2048;

        public static int SidesOf(ShaftVariant variant) =>
            variant == ShaftVariant.Spiral64 ? 16 : variant == ShaftVariant.Spiral128 ? 32 : 64;

        /// <summary>Verilen kapılarla şaftın ölçüleri; en yüksek kapı en üst platformdur.</summary>
        public ShaftSpec ToSpec(int topLandingY, int startEdge) => new ShaftSpec(
            Id, Radius, Sides, WallCentimeters, FloorY, TopY, topLandingY, startEdge: startEdge, hasCeiling: HasCeiling,
            sectionHeight: SectionHeight);

        /// <summary>Kapısız boru; dış yüz ortaları için.</summary>
        public PrismRoom BareRoom(double centerX, double centerZ) =>
            PrismRoom.CreateShaft(Id, 0, 0, Radius, Sides, WallCentimeters, FloorY, TopY - FloorY, true, HasCeiling)
                .MovedToExact(centerX, centerZ);
    }
}
