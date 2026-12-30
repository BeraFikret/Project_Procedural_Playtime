using System;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Şaftın parametreleri. Kararlar tamsayıdır: uzunluklar 1/16 m birimi, kalınlıklar santimetre.
    /// Rampa en üst platformdan başlar, her katta eğimli dilimler ve bir düz platformla zemine iner.
    /// <para>
    /// Rampa "yol kenarları" boyunca gider. Çokgende yol kenarı oda kenarıdır. Dikdörtgende 8 yol kenarı
    /// vardır: çift numaralılar köşedeki kare sahanlık (hep düz), tek numaralılar duvar boyunca giden koldur
    /// (2k+1. yol kenarı k. oda kenarının yanındadır). Kapılar oda kenarındadır, yalnızca kollara açılır.
    /// </para>
    /// </summary>
    public sealed class ShaftSpec
    {
        // floor(65536 * tan(20 derece)): izin verilen en dik eğim.
        private const long MaxSlopeQ16 = 23853;

        /// <summary>
        /// Sabit bölüm sınırlarının başlangıcı (1/16 m): y = -0.5 m, sonra SectionHeight aralıkla aşağı. Kapılar
        /// 3.5 m'nin katlarındadır; sınır hep bir kapının üst kenarının (2.44 m) üstünde, sonraki adımın altında kalır.
        /// </summary>
        public const int SectionOrigin = -8;

        public ulong Id { get; }

        public ShaftForm Form { get; }

        /// <summary>Çokgende köşe yarıçapı (iç çapın yarısı); dikdörtgende kısa yarı kenar.</summary>
        public int Radius { get; }

        /// <summary>Oda kenarı sayısı (dikdörtgende 4).</summary>
        public int Sides { get; }

        /// <summary>Dikdörtgende iç yarı ölçüler (X ve Z boyunca); çokgende Radius.</summary>
        public int HalfWidth { get; }
        public int HalfDepth { get; }

        /// <summary>Bir turdaki yol kenarı sayısı: çokgende kenar sayısı, dikdörtgende 8.</summary>
        public int PathEdgeCount => Form == ShaftForm.Polygon ? Sides : 8;
        public int WallCentimeters { get; }
        public int FloorY { get; }

        /// <summary>Duvarın üstü; kapaklı şaftta tavanın alt yüzü.</summary>
        public int TopY { get; }

        /// <summary>Üstü kapalı mı (kapak)? Değilse duvarın üstü açıktır.</summary>
        public bool HasCeiling { get; }

        /// <summary>
        /// Tabanı var mı? Yoksa (ucu açık şaft, taşıyıcı ayak) boru FloorY'de tabansız biter ve rampa en alttaki
        /// portalın sahanlığında sona erer (ucu korkulukla kapanır).
        /// </summary>
        public bool HasFloor { get; }

        /// <summary>En üst iniş platformunun yüzeyi.</summary>
        public int TopLandingY { get; }

        public int LevelRise { get; }
        public int RampWidth { get; }
        public int RampThicknessCentimeters { get; }
        public int RailHeightCentimeters { get; }
        public int RailThicknessCentimeters { get; }

        /// <summary>En üst platformun yaslandığı kenar.</summary>
        public int StartEdge { get; }

        /// <summary>İnerken kenar numarası artar mı (yukarıdan bakınca saat yönünün tersi)?</summary>
        public bool TurnsCounterClockwise { get; }

        /// <summary>
        /// Sabit bölüm yüksekliği (1/16 m). 0 ise boru yalnızca bir kenar ikinci kez kapı alınca bölünür; değilse
        /// sınırlar yalnızca bu sayıya ve borunun ucu ile tabanına bağlıdır, kapılardan bağımsızdır. Böylece komşu
        /// site, şaftın odalarını bilmeden bir kapının hücredeki numarasını hesaplayabilir.
        /// </summary>
        public int SectionHeight { get; }

        /// <summary>Bölüm sayısı (SectionHeight 0 ise 1).</summary>
        public int SectionCount => SectionHeight > 0 ? SectionCountOf(TopY, FloorY, SectionHeight) : 1;

        public ShaftSpec(
            ulong id, int radius = 2048, int sides = 64, int wallCentimeters = 100, int floorY = -1920, int topY = 56,
            int topLandingY = 0, int levelRise = 224, int rampWidth = 64, int rampThicknessCentimeters = 40,
            int railHeightCentimeters = 110, int railThicknessCentimeters = 15, int startEdge = 32,
            bool turnsCounterClockwise = true, bool hasCeiling = false, int sectionHeight = 0, bool hasFloor = true)
        {
            ThrowIfNotPositive(levelRise, nameof(levelRise));
            ThrowIfNotPositive(rampWidth, nameof(rampWidth));
            ThrowIfNotPositive(rampThicknessCentimeters, nameof(rampThicknessCentimeters));
            ThrowIfNotPositive(railHeightCentimeters, nameof(railHeightCentimeters));
            ThrowIfNotPositive(railThicknessCentimeters, nameof(railThicknessCentimeters));
            if (sides < StructureUnits.MinSides || sides > StructureUnits.MaxSides)
            {
                throw new ArgumentOutOfRangeException(nameof(sides), sides, "12 ile 64 arasında olmalı.");
            }

            if (startEdge < 0 || startEdge >= sides)
            {
                throw new ArgumentOutOfRangeException(nameof(startEdge), startEdge, "Böyle bir kenar yok.");
            }

            if (rampWidth * 2 >= radius)
            {
                throw new ArgumentOutOfRangeException(nameof(rampWidth), rampWidth, "Rampa şafta sığmıyor.");
            }

            if (topLandingY <= floorY || topLandingY >= topY)
            {
                throw new ArgumentOutOfRangeException(nameof(topLandingY), topLandingY, "Zeminle duvar üstü arasında olmalı.");
            }

            if (sectionHeight < 0 || sectionHeight % PrismRoom.VerticalStep != 0 || (sectionHeight > 0 && sectionHeight < 2 * PrismRoom.MinHeight))
            {
                throw new ArgumentOutOfRangeException(nameof(sectionHeight), sectionHeight, "0 ya da 5 m'den yüksek, 0.25 m'nin katı olmalı.");
            }

            Id = id;
            Form = ShaftForm.Polygon;
            SectionHeight = sectionHeight;
            Radius = radius;
            Sides = sides;
            HalfWidth = radius;
            HalfDepth = radius;
            WallCentimeters = wallCentimeters;
            FloorY = floorY;
            TopY = topY;
            TopLandingY = topLandingY;
            LevelRise = levelRise;
            RampWidth = rampWidth;
            RampThicknessCentimeters = rampThicknessCentimeters;
            RailHeightCentimeters = railHeightCentimeters;
            RailThicknessCentimeters = railThicknessCentimeters;
            StartEdge = startEdge;
            TurnsCounterClockwise = turnsCounterClockwise;
            HasCeiling = hasCeiling;
            HasFloor = hasFloor;
        }

        // Dikdörtgen şaft: önce çokgen gibi kurulur (doğrulama), sonra biçim ve ölçüler yazılır.
        private ShaftSpec(ShaftSpec polygon, int halfWidth, int halfDepth)
        {
            Id = polygon.Id;
            Form = ShaftForm.Rectangle;
            SectionHeight = polygon.SectionHeight;
            Radius = Math.Min(halfWidth, halfDepth);
            Sides = 4;
            HalfWidth = halfWidth;
            HalfDepth = halfDepth;
            WallCentimeters = polygon.WallCentimeters;
            FloorY = polygon.FloorY;
            TopY = polygon.TopY;
            TopLandingY = polygon.TopLandingY;
            LevelRise = polygon.LevelRise;
            RampWidth = polygon.RampWidth;
            RampThicknessCentimeters = polygon.RampThicknessCentimeters;
            RailHeightCentimeters = polygon.RailHeightCentimeters;
            RailThicknessCentimeters = polygon.RailThicknessCentimeters;
            StartEdge = polygon.StartEdge;
            TurnsCounterClockwise = polygon.TurnsCounterClockwise;
            HasCeiling = polygon.HasCeiling;
            HasFloor = polygon.HasFloor;
        }

        /// <summary>
        /// Kare/dikdörtgen şaft. halfWidth X, halfDepth Z boyuncadır; startEdge bir oda kenarıdır (0 güney,
        /// 1 doğu, 2 kuzey, 3 batı). Kolun eğimli boyu (kısa iç kenar - iki köşe sahanlığı) en az 2 m olmalı.
        /// </summary>
        public static ShaftSpec CreateRectangle(
            ulong id, int halfWidth, int halfDepth, int wallCentimeters, int floorY, int topY, int topLandingY,
            int startEdge, bool hasCeiling = false, int sectionHeight = 0, int rampWidth = 64, bool turnsCounterClockwise = true)
        {
            if (startEdge < 0 || startEdge > 3) throw new ArgumentOutOfRangeException(nameof(startEdge), startEdge, "0-3 olmalı.");
            if (2 * Math.Min(halfWidth, halfDepth) - 2 * rampWidth < 32)
            {
                throw new ArgumentOutOfRangeException(nameof(halfWidth), halfWidth, "Rampa kolu en az 2 m olmalı.");
            }

            var polygon = new ShaftSpec(id, Math.Min(halfWidth, halfDepth), StructureUnits.MinSides, wallCentimeters, floorY, topY,
                topLandingY, rampWidth: rampWidth, startEdge: startEdge, turnsCounterClockwise: turnsCounterClockwise,
                hasCeiling: hasCeiling, sectionHeight: sectionHeight);
            return new ShaftSpec(polygon, halfWidth, halfDepth);
        }

        /// <summary>Kapının (oda kenarı) yanındaki yol kenarı.</summary>
        public int PathEdgeOfRoomEdge(int roomEdge) => Form == ShaftForm.Polygon ? roomEdge : 2 * roomEdge + 1;

        /// <summary>Yol kenarının yanındaki oda kenarı; dikdörtgenin köşe sahanlığında -1.</summary>
        public int RoomEdgeOfPathEdge(int pathEdge) =>
            Form == ShaftForm.Polygon ? pathEdge : pathEdge % 2 == 1 ? (pathEdge - 1) / 2 : -1;

        /// <summary>Yol kenarı hep düz mü (dikdörtgenin köşe sahanlığı)?</summary>
        public bool IsCornerPathEdge(int pathEdge) => Form == ShaftForm.Rectangle && pathEdge % 2 == 0;

        /// <summary>Bu yükseklikteki kapının bölümü (0 en üstteki); SectionHeight 0 ise 0.</summary>
        public int SectionOf(int y) => SectionHeight > 0 ? SectionOf(y, TopY, FloorY, SectionHeight) : 0;

        /// <summary>Bölümün tavan tarafı (üst bölümde duvarın üstü).</summary>
        public int SectionTop(int section) => SectionTopOf(section, TopY, SectionHeight);

        /// <summary>Bölümün taban tarafı (alt bölümde zemin).</summary>
        public int SectionBottom(int section) => SectionBottomOf(section, TopY, FloorY, SectionHeight);

        /// <summary>Sabit bölüm sayısı; yalnızca borunun ucu ve tabanına bakar (sectionHeight &gt; 0).</summary>
        public static int SectionCountOf(int topY, int floorY, int sectionHeight) =>
            LastBand(topY, floorY, sectionHeight) - FirstBand(topY, sectionHeight) + 1;

        /// <summary>Bölümün tavan tarafı (sectionHeight &gt; 0).</summary>
        public static int SectionTopOf(int section, int topY, int sectionHeight) =>
            section == 0 ? topY : Boundary(FirstBand(topY, sectionHeight) + section, sectionHeight);

        /// <summary>Bölümün taban tarafı (sectionHeight &gt; 0).</summary>
        public static int SectionBottomOf(int section, int topY, int floorY, int sectionHeight) =>
            section == SectionCountOf(topY, floorY, sectionHeight) - 1
                ? floorY
                : Boundary(FirstBand(topY, sectionHeight) + section + 1, sectionHeight);

        /// <summary>Sabit bölümlerde kapının bölümü; yalnızca borunun ucu ve tabanına bakar (komşu siteler için).</summary>
        public static int SectionOf(int y, int topY, int floorY, int sectionHeight)
        {
            int first = FirstBand(topY, sectionHeight);
            int last = LastBand(topY, floorY, sectionHeight);
            return Math.Max(0, Math.Min(last - first, BandOf(y, sectionHeight) - first));
        }

        // Bant j: (B(j+1), B(j)], B(j) = SectionOrigin - h × j. Uçtaki bölümler en az 2.5 m yüksek kalsın diye
        // ilk ve son bant, uçtan MinHeight içerideki noktanın bandıdır (yarım kalan bant komşusuna katılır).
        private static int BandOf(int y, int sectionHeight) => Coordinates.WorldMath.FloorDiv(SectionOrigin - y, sectionHeight);

        private static int Boundary(int band, int sectionHeight) => SectionOrigin - sectionHeight * band;

        private static int FirstBand(int topY, int sectionHeight) => BandOf(topY - PrismRoom.MinHeight, sectionHeight);

        private static int LastBand(int topY, int floorY, int sectionHeight) =>
            Math.Max(FirstBand(topY, sectionHeight), BandOf(floorY + PrismRoom.MinHeight, sectionHeight));

        /// <summary>İnerken bir sonraki yol kenarı.</summary>
        public int NextEdge(int edge) => (edge + (TurnsCounterClockwise ? 1 : PathEdgeCount - 1)) % PathEdgeCount;

        /// <summary>İniş yönünde from yol kenarından to yol kenarına kaç adım (aynı kenarsa 0).</summary>
        public int StepsBetween(int from, int to)
        {
            int forward = TurnsCounterClockwise ? to - from : from - to;
            return ((forward % PathEdgeCount) + PathEdgeCount) % PathEdgeCount;
        }

        /// <summary>
        /// Bu kadar inişi en çok 20 derecede yapmak için gereken kenar sayısı. Rampanın en dik yeri, kısa
        /// olan iç kenarına değen üçgendir; hesap onun (aşağı yuvarlanmış) yatay boyuyla yapılır.
        /// </summary>
        public int SlopedEdgesFor(int rise)
        {
            if (Form == ShaftForm.Rectangle)
            {
                // Kolun eğimli boyu: kısa iç kenar eksi iki köşe sahanlığı.
                long arm = 2L * Math.Min(HalfWidth, HalfDepth) - 2L * RampWidth;
                long armRun = arm * MaxSlopeQ16;
                return (int)((((long)rise << 16) + armRun - 1) / armRun);
            }

            // İç köşelerin yarıçapı genişlik / cos(pi/N) kadar kısadır.
            long cos = StructureUnits.CosQ16(Sides);
            int innerRadius = Radius - (int)((((long)RampWidth << 16) + cos - 1) / cos);
            long run = StructureUnits.PolygonEdge(innerRadius, Sides) * cos * MaxSlopeQ16;
            return (int)((((long)rise << 32) + run - 1) / run);
        }

        private static void ThrowIfNotPositive(int value, string name)
        {
            if (value <= 0) throw new ArgumentOutOfRangeException(name, value, "Pozitif olmalı.");
        }
    }
}
