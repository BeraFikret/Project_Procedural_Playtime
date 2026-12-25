namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>Mobilya parçası: ad ve ölçüler (santimetre, tamsayı; genişlik duvar boyunca, derinlik duvardan içeri).</summary>
    public readonly struct FurniturePiece
    {
        public string Name { get; }
        public int Width { get; }
        public int Depth { get; }
        public int Height { get; }

        public FurniturePiece(string name, int width, int depth, int height)
        {
            Name = name;
            Width = width;
            Depth = depth;
            Height = height;
        }
    }
}
