namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>Uç odanın ikinci koridora açılabilecek kenarı (odanın yerel açısıyla).</summary>
    public readonly struct ChamberExit
    {
        public int Edge { get; }

        /// <summary>Kenarın dışa bakan normalinin, odanın yaw'ına göre açısı (tam derece).</summary>
        public int LocalAngle { get; }

        /// <summary>Oda merkezinden kenarın dış yüzüne uzaklık, aşağı yuvarlanmış (1/16 m).</summary>
        public int Apothem { get; }

        /// <summary>
        /// Kenarın ortası, normal doğrultusundan bu kadar yana kaymıştır (1/16 m; normalin 90 derece solu
        /// pozitif). Eşit kenarlı biçimlerde 0; uzun sekizgenin pah kenarlarında (d - w) / kök 2 kadardır.
        /// </summary>
        public int Tangent { get; }

        public ChamberExit(int edge, int localAngle, int apothem, int tangent = 0)
        {
            Edge = edge;
            LocalAngle = localAngle;
            Apothem = apothem;
            Tangent = tangent;
        }
    }
}
