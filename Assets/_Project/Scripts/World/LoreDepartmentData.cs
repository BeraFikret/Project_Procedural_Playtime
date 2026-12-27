using System;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>LoreAsset'te bir departman satırı (Inspector). Core karşılığı LoreDepartment.</summary>
    [Serializable]
    public sealed class LoreDepartmentData
    {
        public string id;
        public string name;
        public string group;
        public int weight = 1;
    }
}
