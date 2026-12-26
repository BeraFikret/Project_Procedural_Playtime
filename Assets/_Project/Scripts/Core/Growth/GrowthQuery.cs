namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>Kurallara sorulan: kapının derinliği, arkasından büyüdüğü parçanın etiketi ve soket türü.</summary>
    public readonly struct GrowthQuery
    {
        /// <summary>Kapının y = 0'ın altındaki derinliği (metre, aşağı yuvarlanmış; yüzeyin üstünde 0).</summary>
        public int DepthMeters { get; }

        /// <summary>Ebeveynin etiketi: iskelette "shaft", "trunk", "spawn"; parçada şablonun etiketi.</summary>
        public string ParentTag { get; }

        public string SocketType { get; }

        public GrowthQuery(int depthMeters, string parentTag, string socketType)
        {
            DepthMeters = depthMeters;
            ParentTag = parentTag;
            SocketType = socketType;
        }

        public override string ToString() => $"{DepthMeters} m, {ParentTag}, {SocketType}";
    }
}
