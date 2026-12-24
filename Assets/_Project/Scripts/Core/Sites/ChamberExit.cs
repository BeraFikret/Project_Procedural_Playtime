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

        public ChamberExit(int edge, int localAngle, int apothem)
        {
            Edge = edge;
            LocalAngle = localAngle;
            Apothem = apothem;
        }
    }
}
