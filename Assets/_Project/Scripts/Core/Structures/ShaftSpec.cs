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

        public ShaftSpec(
            ulong id, int radius = 2048, int sides = 64, int wallCentimeters = 100, int floorY = -1920, int topY = 56,
            int topLandingY = 0, int levelRise = 224, int rampWidth = 64, int rampThicknessCentimeters = 40,
            int railHeightCentimeters = 110, int railThicknessCentimeters = 15, int startEdge = 32,
            bool turnsCounterClockwise = true, bool hasCeiling = false)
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

            Id = id;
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
