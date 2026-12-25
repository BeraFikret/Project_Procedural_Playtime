using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bake edilmiş mobilya yuvası: ad ve kutu [min, max) (1/16 m, pivottan).</summary>
    [Serializable]
    public struct ModuleFurnitureData
    {
        public string name;
        public Vector3Int min;
        public Vector3Int max;
    }
}
