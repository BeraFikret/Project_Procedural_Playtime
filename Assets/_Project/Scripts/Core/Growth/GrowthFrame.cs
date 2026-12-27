namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Büyümenin yerel ızgarası: bir iskelet kapısının dış yüz ortasında, eşik hizasında başlar. Ondan büyüyen her
    /// parça bu çerçevenin 0.25 m ızgarasındadır (yerel tamsayı, 1/16 m). Yalnızca öteleme: eksenler dünyanınkidir.
    /// Değişmez.
    /// </summary>
    public readonly struct GrowthFrame
    {
        /// <summary>Başlangıç (metre; X ve Z double, Y tamsayı 1/16 m).</summary>
        public double OriginX { get; }
        public int OriginY { get; }
        public double OriginZ { get; }

        public GrowthFrame(double originX, int originY, double originZ)
        {
            OriginX = originX;
            OriginY = originY;
            OriginZ = originZ;
        }

        public double WorldX(int localX) => OriginX + localX / (double)Structures.StructureUnits.PerMeter;

        public int WorldY(int localY) => OriginY + localY;

        public double WorldZ(int localZ) => OriginZ + localZ / (double)Structures.StructureUnits.PerMeter;

        public override string ToString() => $"çerçeve ({OriginX:F3}, {OriginY / 16.0:F2}, {OriginZ:F3})";
    }
}
