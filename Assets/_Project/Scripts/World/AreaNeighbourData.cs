using System;
using ProjectProceduralPlaytime.Core.Facility;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>AreaAsset'te komşuluk tablosunun bir satırı (Inspector): hedef alan, yön ve ağırlık. Core karşılığı FacilityAreaLink.</summary>
    [Serializable]
    public sealed class AreaNeighbourData
    {
        public string areaId;
        [UnityEngine.Tooltip("Yan: aynı kat (merdivenle de olabilir). Aşağı / Yukarı: yalnızca o yönde merdiven ya da şaft.")]
        public FacilityDirection direction = FacilityDirection.Side;
        public int weight = 1;
    }
}
