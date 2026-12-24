namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>Plakanın bir kenarında korkuluğun açık kaldığı aralık (bağlantı noktası).</summary>
    public readonly struct InteriorOpening
    {
        public int Piece { get; }
        public int Side { get; }
        public int From { get; }
        public int To { get; }

        public InteriorOpening(int piece, int side, int from, int to)
        {
            Piece = piece;
            Side = side;
            From = from;
            To = to;
        }
    }
}
