namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Şaft duvarında istenen kapı: hangi kenarda ve hangi yükseklikte (1/16 m). Rampa bu kenarda tam bu
    /// yükseklikte düz bir iniş platformu bırakır.
    /// </summary>
    public readonly struct RampPortal
    {
        public int Edge { get; }

        /// <summary>Platformun yürünen yüzeyi (1/16 m).</summary>
        public int Y { get; }

        public RampPortal(int edge, int y)
        {
            Edge = edge;
            Y = y;
        }

        public override string ToString() => $"(kenar {Edge}, y {StructureUnits.ToMeters(Y):F2})";
    }
}
