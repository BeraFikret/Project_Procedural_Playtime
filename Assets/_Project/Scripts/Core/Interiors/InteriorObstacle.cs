namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// Bant planının kaçınması gereken kutu (bant çerçevesinde, 1/16 m; boşluk payı içinde): asılı küp. Parçanın ayak
    /// izi X/Z'de, alt-üst aralığı Y'de bununla kesişirse parça konmaz.
    /// </summary>
    public readonly struct InteriorObstacle
    {
        public InteriorObstacle(int x0, int x1, int z0, int z1, int y0, int y1)
        {
            X0 = x0;
            X1 = x1;
            Z0 = z0;
            Z1 = z1;
            Y0 = y0;
            Y1 = y1;
        }

        public int X0 { get; }
        public int X1 { get; }
        public int Z0 { get; }
        public int Z1 { get; }
        public int Y0 { get; }
        public int Y1 { get; }

        /// <summary>Parça bu kutuya giriyor mu (yalnızca değmek girmek değildir)?</summary>
        public bool Blocks(in InteriorPiece piece) =>
            piece.X0 < X1 && X0 < piece.X1 && piece.Z0 < Z1 && Z0 < piece.Z1 && piece.Underside < Y1 && Y0 < piece.Top;
    }
}
