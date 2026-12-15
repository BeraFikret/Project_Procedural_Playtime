using System;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// Duvarsız, kendi tavan yüksekliği olan bir oda boşluğu. Zemini FloorLevel'dadır ve YUKARI uzar:
    /// TopLevel..FloorLevel arasındaki katların ayak izine düşen hücrelerini kaplar.
    /// Hücreler dünya hücre koordinatıdır. Nasıl seçildiğini bilmez (bkz. VolumePlacement).
    /// </summary>
    public readonly struct VolumeSpec : IEquatable<VolumeSpec>
    {
        /// <summary>Bir hacmin kaplayabileceği en fazla kat.</summary>
        public const int MaxSupportedLevelSpan = 3;

        /// <summary>Zeminin bulunduğu kat.</summary>
        public int FloorLevel { get; }

        /// <summary>Kapladığı kat sayısı (1 = yalnızca kendi katı).</summary>
        public int LevelSpan { get; }

        /// <summary>Ayak izinin güneybatı hücresi.</summary>
        public CellCoord MinCell { get; }

        public int SizeX { get; }

        /// <summary>Ayak izinin dünya Z eksenindeki hücre sayısı.</summary>
        public int SizeY { get; }

        /// <summary>Zemin üst yüzünden tavan alt yüzüne kadar olan yükseklik (metre).</summary>
        public double ClearHeightMeters { get; }

        /// <summary>Kapladığı en üst (numarası en küçük) kat.</summary>
        public int TopLevel => FloorLevel - LevelSpan + 1;

        public VolumeSpec(
            int floorLevel, int levelSpan, CellCoord minCell, int sizeX, int sizeY, double clearHeightMeters)
        {
            if (levelSpan < 1 || levelSpan > MaxSupportedLevelSpan)
            {
                throw new ArgumentOutOfRangeException(nameof(levelSpan), levelSpan, "Desteklenen aralığın dışında.");
            }

            // İleride yüzey katı gelirse gevşetilecek kural: hiçbir hacim kat 0'ın üstüne çıkamaz.
            if (floorLevel - levelSpan + 1 < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(levelSpan), levelSpan, "Hacim kat 0'ın üstüne çıkamaz.");
            }

            if (sizeX < 1) throw new ArgumentOutOfRangeException(nameof(sizeX), sizeX, "En az 1 olmalı.");
            if (sizeY < 1) throw new ArgumentOutOfRangeException(nameof(sizeY), sizeY, "En az 1 olmalı.");
            if (!(clearHeightMeters > 0.0))
            {
                throw new ArgumentOutOfRangeException(nameof(clearHeightMeters), clearHeightMeters, "Pozitif olmalı.");
            }

            FloorLevel = floorLevel;
            LevelSpan = levelSpan;
            MinCell = minCell;
            SizeX = sizeX;
            SizeY = sizeY;
            ClearHeightMeters = clearHeightMeters;
        }

        public bool OccupiesLevel(int level) => level >= TopLevel && level <= FloorLevel;

        /// <summary>Hücre ayak izinin içinde mi? Kata bakmaz.</summary>
        public bool ContainsCell(CellCoord cell) => DistanceToCell(cell) == 0;

        /// <summary>
        /// Ayak izine ızgara uzaklığı (|dx| + |dy|): 0 = içinde, 1 = kenar komşusu.
        /// </summary>
        public int DistanceToCell(CellCoord cell)
        {
            int dx = Math.Max(0, Math.Max(MinCell.X - cell.X, cell.X - (MinCell.X + SizeX - 1)));
            int dy = Math.Max(0, Math.Max(MinCell.Y - cell.Y, cell.Y - (MinCell.Y + SizeY - 1)));
            return dx + dy;
        }

        /// <summary>Tavan plakasının üst yüzünün dünya yüksekliği: zemin + iç yükseklik + plaka kalınlığı.</summary>
        public double CeilingPlateTopY(WorldSettings settings) =>
            LevelMath.FloorYOfLevel(settings, FloorLevel) + ClearHeightMeters + settings.FloorThicknessMeters;

        /// <summary>En üst katın zemini ile hacmin tavanı arasındaki yükseklik (metre).</summary>
        public double TopOpeningMeters(WorldSettings settings) =>
            ClearHeightMeters - (LevelSpan - 1) * settings.LevelHeightMeters;

        public bool Equals(VolumeSpec other) =>
            FloorLevel == other.FloorLevel && LevelSpan == other.LevelSpan && MinCell == other.MinCell &&
            SizeX == other.SizeX && SizeY == other.SizeY && ClearHeightMeters.Equals(other.ClearHeightMeters);

        public override bool Equals(object obj) => obj is VolumeSpec other && Equals(other);

        // Sadece koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked((MinCell.GetHashCode() * 31 + FloorLevel) * 31 + LevelSpan);

        public static bool operator ==(VolumeSpec left, VolumeSpec right) => left.Equals(right);

        public static bool operator !=(VolumeSpec left, VolumeSpec right) => !left.Equals(right);

        public override string ToString() =>
            $"Volume(kat {TopLevel}..{FloorLevel}, {MinCell}, {SizeX}x{SizeY}, {ClearHeightMeters:F1} m)";
    }
}
