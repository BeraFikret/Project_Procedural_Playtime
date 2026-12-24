using System;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Dev şaftın parametreleri. Kararlar tamsayıdır: uzunluklar 1/16 m birimi, kalınlıklar santimetre.
    /// Rampa en üst platformdan başlar, her katta eğimli dilimler ve bir düz platformla zemine iner.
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

        /// <summary>Köşe yarıçapı (iç çapın yarısı).</summary>
        public int Radius { get; }

        public int Sides { get; }
        public int WallCentimeters { get; }
        public int FloorY { get; }

        /// <summary>Duvarın üstü; kapaklı şaftta tavanın alt yüzü.</summary>
        public int TopY { get; }

        /// <summary>Üstü kapalı mı (kapak)? Değilse duvarın üstü açıktır.</summary>
        public bool HasCeiling { get; }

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
        public int SectionCount => SectionHeight > 0 ? LastBand(TopY, FloorY, SectionHeight) - FirstBand(TopY, SectionHeight) + 1 : 1;

        public ShaftSpec(
            ulong id, int radius = 2048, int sides = 64, int wallCentimeters = 100, int floorY = -1920, int topY = 56,
            int topLandingY = 0, int levelRise = 224, int rampWidth = 64, int rampThicknessCentimeters = 40,
            int railHeightCentimeters = 110, int railThicknessCentimeters = 15, int startEdge = 32,
            bool turnsCounterClockwise = true, bool hasCeiling = false, int sectionHeight = 0)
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
            SectionHeight = sectionHeight;
            Radius = radius;
            Sides = sides;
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
        }

        /// <summary>Bu yükseklikteki kapının bölümü (0 en üstteki); SectionHeight 0 ise 0.</summary>
        public int SectionOf(int y) => SectionHeight > 0 ? SectionOf(y, TopY, FloorY, SectionHeight) : 0;

        /// <summary>Bölümün tavan tarafı (üst bölümde duvarın üstü).</summary>
        public int SectionTop(int section) =>
            section == 0 ? TopY : Boundary(FirstBand(TopY, SectionHeight) + section, SectionHeight);

        /// <summary>Bölümün taban tarafı (alt bölümde zemin).</summary>
        public int SectionBottom(int section) => section == SectionCount - 1
            ? FloorY
            : Boundary(FirstBand(TopY, SectionHeight) + section + 1, SectionHeight);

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

        /// <summary>İnerken bir sonraki kenar.</summary>
        public int NextEdge(int edge) => (edge + (TurnsCounterClockwise ? 1 : Sides - 1)) % Sides;

        /// <summary>İniş yönünde from kenarından to kenarına kaç adım (aynı kenarsa 0).</summary>
        public int StepsBetween(int from, int to)
        {
            int forward = TurnsCounterClockwise ? to - from : from - to;
            return ((forward % Sides) + Sides) % Sides;
        }

        /// <summary>
        /// Bu kadar inişi en çok 20 derecede yapmak için gereken kenar sayısı. Rampanın en dik yeri, kısa
        /// olan iç kenarına değen üçgendir; hesap onun (aşağı yuvarlanmış) yatay boyuyla yapılır.
        /// </summary>
        public int SlopedEdgesFor(int rise)
        {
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
