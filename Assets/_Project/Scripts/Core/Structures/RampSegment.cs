namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Sarmal rampanın bir duvar kenarı boyunca giden dilimi. Y'ler üst (yürünen) yüzdür.</summary>
    public readonly struct RampSegment
    {
        /// <summary>Şaftın hangi kenarına yaslanır?</summary>
        public int Edge { get; }

        public double StartY { get; }
        public double EndY { get; }

        /// <summary>Düz iniş platformu mu? Kat kapıları yalnızca bunların kenarında olabilir.</summary>
        public bool IsLanding { get; }

        public RampSegment(int edge, double startY, double endY, bool isLanding)
        {
            Edge = edge;
            StartY = startY;
            EndY = endY;
            IsLanding = isLanding;
        }
    }
}
