using System;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Derinlik eğrisinin noktası: spawn'ın altında metre ve ağırlık (0 = o derinlikte çıkmaz).</summary>
    [Serializable]
    public struct ModuleDepthKey
    {
        public int depthMeters;
        public int weight;

        public ModuleDepthKey(int depthMeters, int weight)
        {
            this.depthMeters = depthMeters;
            this.weight = weight;
        }
    }
}
