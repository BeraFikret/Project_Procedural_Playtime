using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Duvardaki bir açıklığın kenar ortasına göre aralığı ve yükseklikleri (metre); yalnızca geometri için.</summary>
    internal readonly struct WallOpeningSpan
    {
        public static readonly IComparer<WallOpeningSpan> ByLow = Comparer<WallOpeningSpan>.Create((a, b) => a.Low.CompareTo(b.Low));

        public double Low { get; }
        public double High { get; }
        public double Sill { get; }
        public double Lintel { get; }

        /// <summary>Altı yürünen döşeme mi (kapı, vent)? Değilse pencere denizliği.</summary>
        public bool IsWalkable { get; }

        public WallOpeningSpan(double low, double high, double sill, double lintel, bool isWalkable)
        {
            Low = low;
            High = high;
            Sill = sill;
            Lintel = lintel;
            IsWalkable = isWalkable;
        }
    }
}
