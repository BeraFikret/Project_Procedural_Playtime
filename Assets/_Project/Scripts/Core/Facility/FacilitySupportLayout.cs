using System;
using System.Globalization;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Taşıyıcı ayağın ölçüleri (DESIGN.md bölüm 19), parça yerel çerçevesinde (1/16 m): giriş kapısı orijinde, batıya
    /// bakar; ayağın merkezi (Apothem, 0). Kapılar yukarıdan aşağıya 0..DoorCount-1; giriş Above. sıradadır. Her kapı bir
    /// öncekinden Interval aşağıda ve rampanın dönüş yönünde çeyrek tur sonradır (batı, güney, doğu, kuzey...). Kapılar
    /// 6 × 5 m'dir. Kutu: dış duvarların eksenlere hizalı kare sınırı (kenar sayısı 4'ün katı, kenarlar eksenlere bakar)
    /// ve kapak/taban payı. Ucu açık ayakta (TopExtensionMeters &gt; 0) taban ve kapak yoktur: boru en üst kapının
    /// TopExtensionMeters üstüne, en alt kapının BottomExtensionMeters altına çıplak duvar olarak uzar; kutu bütün sütundur.
    /// Yalnızca tamsayı (dış yüz CosQ16 ile aşağı yuvarlanmış). Değişmez.
    /// </summary>
    public sealed class FacilitySupportLayout
    {
        public const int WallUnits = 16;
        public const int WallCentimeters = 100;
        public const int DoorWidthCentimeters = 600;
        public const int DoorHeightCentimeters = 500;

        /// <summary>
        /// En üst kapının üstündeki boşluk (8 m) ve kapak/taban payı (1 m). Taban en alt kapının sahanlığının 1 m altındadır:
        /// altına inen rampa tek kenarlık yumuşak bir parçadır (8 m'lik kısa ve dik parça, 18°, olmaz).
        /// </summary>
        public const int TopMargin = 128;
        public const int BottomMargin = 16;
        public const int Slab = 16;

        public FacilitySupportLayout(int diameterMeters, int sides, int intervalMeters, int above, int below, int seed,
            int topExtensionMeters = 0, int bottomExtensionMeters = 0)
        {
            if (diameterMeters < 32 || diameterMeters > 1000) throw new ArgumentOutOfRangeException(nameof(diameterMeters), diameterMeters, "32-1000 m olmalı.");
            if (sides % 4 != 0 || sides < StructureUnits.MinSides || sides > StructureUnits.MaxSides)
            {
                throw new ArgumentOutOfRangeException(nameof(sides), sides, "4'ün katı, 12-64 olmalı.");
            }

            if (intervalMeters % 8 != 0 || intervalMeters < 16) throw new ArgumentOutOfRangeException(nameof(intervalMeters), intervalMeters, "8'in katı, en az 16 m olmalı.");
            if (above < 0 || below < 0 || above + below < 1) throw new ArgumentOutOfRangeException(nameof(above), above, "En az iki kapı olmalı.");
            if ((topExtensionMeters > 0) != (bottomExtensionMeters > 0) || topExtensionMeters < 0 || bottomExtensionMeters < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(topExtensionMeters), topExtensionMeters, "İki uzantı da 0 (kapaklı) ya da ikisi de pozitif olmalı.");
            }

            if (topExtensionMeters > 0 && topExtensionMeters < 16) throw new ArgumentOutOfRangeException(nameof(topExtensionMeters), topExtensionMeters, "En az 16 m olmalı.");
            if (bottomExtensionMeters > 0 && bottomExtensionMeters < 16) throw new ArgumentOutOfRangeException(nameof(bottomExtensionMeters), bottomExtensionMeters, "En az 16 m olmalı.");

            DiameterMeters = diameterMeters;
            Sides = sides;
            IntervalMeters = intervalMeters;
            Above = above;
            Below = below;
            Seed = seed;
            TopExtensionMeters = topExtensionMeters;
            BottomExtensionMeters = bottomExtensionMeters;
            if (TopY - FloorY > PrismRoom.MaxShaftHeight) throw new ArgumentOutOfRangeException(nameof(bottomExtensionMeters), bottomExtensionMeters, "Boru çok uzun (en çok 3004 m).");

            Apothem = (int)(((long)Radius * StructureUnits.CosQ16(sides)) >> 16) + WallUnits;
        }

        public int DiameterMeters { get; }
        public int Sides { get; }
        public int IntervalMeters { get; }
        public int Above { get; }
        public int Below { get; }

        /// <summary>İç dolgunun seed'i (kayıtta; ayağın kimliğinden türer).</summary>
        public int Seed { get; }

        /// <summary>Ucu açık ayakta borunun en üst kapının üstüne ve en alt kapının altına uzaması (metre); kapaklıda 0.</summary>
        public int TopExtensionMeters { get; }
        public int BottomExtensionMeters { get; }

        /// <summary>Taban ve kapak yok; rampa en alt kapının sahanlığında biter (DESIGN.md bölüm 19, "Ucu açık şaft").</summary>
        public bool IsOpen => TopExtensionMeters > 0;

        /// <summary>Köşe yarıçapı (iç çapın yarısı, 1/16 m).</summary>
        public int Radius => DiameterMeters * StructureUnits.PerMeter / 2;

        public int Interval => IntervalMeters * StructureUnits.PerMeter;

        /// <summary>Merkezden dış duvar yüzüne (kenar ortası), aşağı yuvarlanmış (1/16 m).</summary>
        public int Apothem { get; }

        public int DoorCount => Above + Below + 1;

        /// <summary>Giriş kapısının sırası.</summary>
        public int Entry => Above;

        public int DoorY(int k) => (Above - k) * Interval;

        /// <summary>Kapının dışa baktığı yön (yerel): girişten aşağı her kapı çeyrek tur sonra.</summary>
        public SocketFacing FacingOf(int k) => Socket.Rotate(SocketFacing.West, k - Above);

        /// <summary>En alt kapının eşiği (yerel).</summary>
        public int LowestDoorY => DoorY(DoorCount - 1);

        /// <summary>Şaftın tabanı ve kapağının alt yüzü (yerel); ucu açık ayakta borunun iki ucu.</summary>
        public int FloorY => IsOpen ? LowestDoorY - BottomExtensionMeters * StructureUnits.PerMeter : -Below * Interval - BottomMargin;
        public int TopY => IsOpen ? DoorY(0) + TopExtensionMeters * StructureUnits.PerMeter : Above * Interval + TopMargin;

        public GridBox Box => IsOpen
            ? new GridBox(0, FloorY, -Apothem, 2 * Apothem, TopY, Apothem)
            : new GridBox(0, FloorY - Slab, -Apothem, 2 * Apothem, TopY + Slab, Apothem);

        /// <summary>Kapının dış yüz ortası (yerel X, Z).</summary>
        public void DoorPoint(int k, out int x, out int z)
        {
            switch (FacingOf(k))
            {
                case SocketFacing.West: x = 0; z = 0; break;
                case SocketFacing.East: x = 2 * Apothem; z = 0; break;
                case SocketFacing.North: x = Apothem; z = Apothem; break;
                default: x = Apothem; z = -Apothem; break;
            }
        }

        public Socket DoorSocket(int k)
        {
            DoorPoint(k, out int x, out int z);
            return new Socket(0, SocketTypeCatalog.Door, x, DoorY(k), z, FacingOf(k), DoorWidthCentimeters, DoorHeightCentimeters);
        }

        /// <summary>Yöne bakan kenarın numarası (0 doğu, Sides/4 kuzey...; kenarlar artarken saat yönünün tersine).</summary>
        public int EdgeOf(SocketFacing facing) => (int)facing * Sides / 4;

        public string Write() => IsOpen
            ? "u=" + string.Join(",", DiameterMeters, Sides, IntervalMeters, Above, Below, Seed, TopExtensionMeters, BottomExtensionMeters)
            : "u=" + string.Join(",", DiameterMeters, Sides, IntervalMeters, Above, Below, Seed);

        public static FacilitySupportLayout Parse(string text)
        {
            if (text == null || !text.StartsWith("u=", StringComparison.Ordinal)) throw new FormatException($"Ayak yerleşimi bozuk: {text}");

            string[] f = text.Substring(2).Split(',');
            if (f.Length != 6 && f.Length != 8) throw new FormatException($"Ayak yerleşimi bozuk: {text}");

            int I(int i) => int.Parse(f[i], NumberStyles.Integer, CultureInfo.InvariantCulture);
            return f.Length == 8
                ? new FacilitySupportLayout(I(0), I(1), I(2), I(3), I(4), I(5), I(6), I(7))
                : new FacilitySupportLayout(I(0), I(1), I(2), I(3), I(4), I(5));
        }

        /// <summary>Galerinin uzak kapısının argümanı (ayağın ölçüleri; seed ayak kurulurken çekilir).</summary>
        public int Pack() => (DiameterMeters / 8) | (Sides << 6) | (IntervalMeters / 8 << 13) | (Above << 17) | (Below << 20);

        /// <summary>Uzantılar kuraldan gelir (FacilitySupportRule.Open); kurulan ayağın metnine yazılır.</summary>
        public static FacilitySupportLayout Unpack(int arg, int seed, int topExtensionMeters = 0, int bottomExtensionMeters = 0) =>
            new FacilitySupportLayout((arg & 63) * 8, (arg >> 6) & 127, ((arg >> 13) & 15) * 8, (arg >> 17) & 7, (arg >> 20) & 31, seed,
                topExtensionMeters, bottomExtensionMeters);

        /// <summary>Ayağın merkezi, kök çerçevede (girişi bu yerleşimde olan ayak için).</summary>
        public void CenterOf(in FacilityPlacement p, out int x, out int z) => p.MapPoint(Apothem, 0, out x, out z);

        public override string ToString() => $"ayak Ø{DiameterMeters}, {Above}+{Below} aralık × {IntervalMeters} m{(IsOpen ? $", açık +{TopExtensionMeters}/-{BottomExtensionMeters} m" : string.Empty)}";
    }
}
