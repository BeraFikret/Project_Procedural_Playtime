using System;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>AreaAsset'te bir komşu alan ve ağırlığı (Inspector). Core karşılığı FacilityAreaLink.</summary>
    [Serializable]
    public sealed class AreaNeighbourData
    {
        public string areaId;
        public int weight = 1;
    }
}
