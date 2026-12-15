using System;
using ProjectProceduralPlaytime.Core.Coordinates;

namespace ProjectProceduralPlaytime.Core.Generation
{
    /// <summary>
    /// Bir kattan bir alttakine inen, 3x1 hücrelik düz rampa. Hücreler dünya hücre koordinatıdır.
    /// <code>
    /// giriş → [üst][orta][alt] → çıkış        iniş alanı: çıkış hücresi ve iki yanı
    /// </code>
    /// </summary>
    public readonly struct Ramp : IEquatable<Ramp>
    {
        /// <summary>Rampanın hücre cinsinden uzunluğu.</summary>
        public const int LengthInCells = 3;

        /// <summary>Üst ucun bulunduğu kat; rampa UpperLevel + 1'e iner.</summary>
        public int UpperLevel { get; }

        /// <summary>Şeridin en üstteki hücresi.</summary>
        public CellCoord TopCell { get; }

        public RampDirection Direction { get; }

        public Ramp(int upperLevel, CellCoord topCell, RampDirection direction)
        {
            LevelMath.ThrowIfNegative(upperLevel);
            UpperLevel = upperLevel;
            TopCell = topCell;
            Direction = direction;
        }

        /// <summary>İniş yönünde bir hücrelik adımın X bileşeni.</summary>
        public int StepX => Direction == RampDirection.East ? 1 : Direction == RampDirection.West ? -1 : 0;

        /// <summary>İniş yönünde bir hücrelik adımın Y (dünya Z) bileşeni.</summary>
        public int StepY => Direction == RampDirection.North ? 1 : Direction == RampDirection.South ? -1 : 0;

        /// <summary>Şeridin en alttaki hücresi.</summary>
        public CellCoord BottomCell => CellAlong(LengthInCells - 1);

        /// <summary>Üst katta rampaya buradan girilir.</summary>
        public CellCoord EntryCell => CellAlong(-1);

        /// <summary>Alt katta rampadan buraya çıkılır.</summary>
        public CellCoord ExitCell => CellAlong(LengthInCells);

        /// <summary>Üst hücreden iniş yönünde sayılan hücre; 0..2 şeridin kendisidir.</summary>
        public CellCoord CellAlong(int offset) => new CellCoord(TopCell.X + StepX * offset, TopCell.Y + StepY * offset);

        /// <summary>Hücre rampa şeridinin (zemindeki deliğin) içinde mi?</summary>
        public bool ContainsCell(CellCoord cell)
        {
            ToRampSpace(cell, out int along, out int across);
            return across == 0 && along >= 0 && along < LengthInCells;
        }

        /// <summary>Hücre alt kattaki iniş alanında mı (çıkış hücresi ve iki yanı)?</summary>
        public bool IsLandingCell(CellCoord cell)
        {
            ToRampSpace(cell, out int along, out int across);
            return along == LengthInCells && across >= -1 && across <= 1;
        }

        public bool Equals(Ramp other) =>
            UpperLevel == other.UpperLevel && TopCell == other.TopCell && Direction == other.Direction;

        public override bool Equals(object obj) => obj is Ramp other && Equals(other);

        // Sadece koleksiyonlar içindir; dünya üretiminde kullanılmaz.
        public override int GetHashCode() => unchecked((TopCell.GetHashCode() * 31 + UpperLevel) * 31 + (int)Direction);

        public static bool operator ==(Ramp left, Ramp right) => left.Equals(right);

        public static bool operator !=(Ramp left, Ramp right) => !left.Equals(right);

        public override string ToString() => $"Ramp({UpperLevel}->{UpperLevel + 1}, {TopCell}, {Direction})";

        // along: iniş yönünde uzaklık, across: ona dik uzaklık (hücre).
        private void ToRampSpace(CellCoord cell, out int along, out int across)
        {
            int dx = cell.X - TopCell.X;
            int dy = cell.Y - TopCell.Y;
            along = dx * StepX + dy * StepY;
            across = dx * StepY - dy * StepX;
        }
    }
}
