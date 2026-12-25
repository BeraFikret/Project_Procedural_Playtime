using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bake edilmiş yapay zekâ düğümü: ad, tür, konum (1/16 m, pivottan).</summary>
    [Serializable]
    public struct ModuleAiNodeData
    {
        public string name;
        public string kind;
        public Vector3Int position;
    }
}
