namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// Bir bandın planlanması için gereken her şey; ShaftInterior şaft kurulurken tüm bantlar için hesaplar
    /// (ucuz). Plan yalnızca buna bağlıdır, bu yüzden bantlar birbirinden ve üretim sırasından bağımsızdır.
    /// </summary>
    public readonly struct InteriorBandSpec
    {
        public int Band { get; }
        public InteriorLayout Layout { get; }
        public ulong Hash { get; }

        /// <summary>Bu banttaki parça hedefi; 0 ise bant boştur (kulesi olabilir).</summary>
        public int Budget { get; }

        /// <summary>Bant sınırları (dünya Y, 1/16 m); yürünen yüzeyler sınırlardan en az BandClearance uzaktadır.</summary>
        public int Bottom { get; }
        public int Top { get; }

        /// <summary>Bağlantı sahanlığının rampa dilimi numarası; -1 ise bantta yürünen parça yoktur.</summary>
        public int ConnectorSegment { get; }
        public int LandingY { get; }

        /// <summary>Bağlantı köprüsünün sahanlığa girdiği uç (bant çerçevesinde X); denetimler bununla yapılır.</summary>
        public int LandingX { get; }

        /// <summary>
        /// Rampanın iç kenarının gerçek X'i (double, 1/16 m). Bağlantı köprüsünün katısı burada biter: sahanlıkla
        /// üst üste binen eş düzlemli yüz kalmaz. Yalnızca geometri; kararlara girmez.
        /// </summary>
        public double LandingEdge { get; }

        /// <summary>Çokgende parçalar Radius dairesinin içindedir; dikdörtgende |X| ≤ HalfX, |Z| ≤ HalfZ.</summary>
        public bool IsRound { get; }
        public int Radius { get; }
        public int HalfX { get; }
        public int HalfZ { get; }

        /// <summary>Kule yarı kenarı (0: kule yok) ve bu banttaki dilimin Y aralığı.</summary>
        public int TowerHalf { get; }
        public int TowerBottom { get; }
        public int TowerTop { get; }

        /// <summary>Bant çerçevesinin dünyadaki hali: merkez (metre) ve +X ekseninin yönü (birim vektör).</summary>
        public double CenterX { get; }
        public double CenterZ { get; }
        public double AxisX { get; }
        public double AxisZ { get; }

        // Özellik değil alan + yöntem: motorun altın özeti (EngineGoldenTests) public özellikleri okur; bunlar eski
        // şaftların çıktısını değiştirmez, özete de girmemeli.
        private readonly int level;
        private readonly int axisCosQ16;
        private readonly int axisSinQ16;

        /// <summary>Yoğunluk düzeyi (0-3; 0 kasıtlı boş bölge).</summary>
        public int GetLevel() => level;

        /// <summary>Bant çerçevesinin tamsayı ekseni (65536 × cos, sin; asılı küplerin çerçeveye çevrilmesi için).</summary>
        public int GetAxisCosQ16() => axisCosQ16;
        public int GetAxisSinQ16() => axisSinQ16;

        /// <summary>Kaçınılacak kutular (asılı küpler, boşluk payıyla); null ise yok.</summary>
        public InteriorObstacle[] Obstacles { get; }

        public InteriorBandSpec(
            int band, InteriorLayout layout, ulong hash, int budget, int bottom, int top, int connectorSegment, int landingY,
            int landingX, double landingEdge, bool isRound, int radius, int halfX, int halfZ, int towerHalf, int towerBottom, int towerTop,
            double centerX, double centerZ, double axisX, double axisZ, int level = 0, int axisCosQ16 = 65536, int axisSinQ16 = 0,
            InteriorObstacle[] obstacles = null)
        {
            Band = band;
            Layout = layout;
            Hash = hash;
            Budget = budget;
            Bottom = bottom;
            Top = top;
            ConnectorSegment = connectorSegment;
            LandingY = landingY;
            LandingX = landingX;
            LandingEdge = landingEdge;
            IsRound = isRound;
            Radius = radius;
            HalfX = halfX;
            HalfZ = halfZ;
            TowerHalf = towerHalf;
            TowerBottom = towerBottom;
            TowerTop = towerTop;
            CenterX = centerX;
            CenterZ = centerZ;
            AxisX = axisX;
            AxisZ = axisZ;
            this.level = level;
            this.axisCosQ16 = axisCosQ16;
            this.axisSinQ16 = axisSinQ16;
            Obstacles = obstacles;
        }

        /// <summary>Aynı bant, verilen engellerle.</summary>
        public InteriorBandSpec WithObstacles(InteriorObstacle[] obstacles) => new InteriorBandSpec(
            Band, Layout, Hash, Budget, Bottom, Top, ConnectorSegment, LandingY, LandingX, LandingEdge, IsRound, Radius, HalfX, HalfZ,
            TowerHalf, TowerBottom, TowerTop, CenterX, CenterZ, AxisX, AxisZ, level, axisCosQ16, axisSinQ16, obstacles);

        public bool HasConnector => ConnectorSegment >= 0;
        public bool HasContent => ConnectorSegment >= 0 || TowerHalf > 0;
    }
}
