namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// Bant planının bir parçası. Tamsayı, 1/16 m; X/Z bant çerçevesindedir (şaft merkezi, +X bağlantı
    /// sahanlığına doğru), Y dünyadadır. Kenar numaraları: 0 = +X, 1 = +Z, 2 = -X, 3 = -Z.
    /// </summary>
    public readonly struct InteriorPiece
    {
        public InteriorPieceKind Kind { get; }
        public int X0 { get; }
        public int X1 { get; }
        public int Z0 { get; }
        public int Z1 { get; }

        /// <summary>Ebeveyn tarafındaki yürünen yüzey (kulede taban).</summary>
        public int YStart { get; }

        /// <summary>Çocuk tarafındaki yürünen yüzey (kulede tepe); plakada YStart'a eşittir.</summary>
        public int YEnd { get; }

        /// <summary>Ebeveynden uzaklaşma yönü (kenar numarası); merdivende eğimin yönüdür.</summary>
        public int Direction { get; }

        /// <summary>Bağlandığı parça; bağlantı köprüsünde ve kulede -1.</summary>
        public int Parent { get; }

        /// <summary>Kaidenin tabanı (yalnızca Plinth).</summary>
        public int Base { get; }

        public InteriorPiece(
            InteriorPieceKind kind, int x0, int x1, int z0, int z1, int yStart, int yEnd, int direction, int parent,
            int baseY = 0)
        {
            Base = baseY;
            Kind = kind;
            X0 = x0;
            X1 = x1;
            Z0 = z0;
            Z1 = z1;
            YStart = yStart;
            YEnd = yEnd;
            Direction = direction;
            Parent = parent;
        }

        public bool IsWalkable => Kind != InteriorPieceKind.Tower && Kind != InteriorPieceKind.Plinth;
        public int SurfaceLow => YStart < YEnd ? YStart : YEnd;
        public int SurfaceHigh => YStart > YEnd ? YStart : YEnd;
        public int Rise => YEnd - YStart;

        /// <summary>En alt nokta: plakanın ve basamakların altı, kulenin tabanı.</summary>
        public int Underside => Kind == InteriorPieceKind.Tower ? YStart
            : Kind == InteriorPieceKind.Plinth ? Base
            : SurfaceLow - InteriorPlanner.SlabThickness;

        /// <summary>En üst nokta: korkuluğun üstü, kulenin tepesi, kaidenin desteklediği yüzeyin altı.</summary>
        public int Top => Kind == InteriorPieceKind.Tower ? YEnd
            : Kind == InteriorPieceKind.Plinth ? SurfaceHigh - InteriorPlanner.SlabThickness
            : SurfaceHigh + InteriorPlanner.RailUnits;

        /// <summary>Ayak izleri (gap kadar büyütülmüş) alanla çakışıyor mu? Yalnızca değmek çakışma değildir.</summary>
        public bool FootprintOverlaps(in InteriorPiece other, int gap) =>
            X0 < other.X1 + gap && other.X0 < X1 + gap && Z0 < other.Z1 + gap && other.Z0 < Z1 + gap;

        /// <summary>Kenarın üstündeki koordinat aralığı (0/2: Z, 1/3: X).</summary>
        public void GetSide(int side, out int from, out int to)
        {
            bool alongZ = side % 2 == 0;
            from = alongZ ? Z0 : X0;
            to = alongZ ? Z1 : X1;
        }

        public override string ToString() => $"{Kind} x[{X0},{X1}] z[{Z0},{Z1}] y {YStart}->{YEnd} d{Direction} p{Parent}";
    }
}
