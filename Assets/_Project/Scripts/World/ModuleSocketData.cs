using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bake edilmiş soket: dış yüzde konum (1/16 m, pivottan), yön (SocketFacing), ölçü (cm), etiketler.</summary>
    [Serializable]
    public struct ModuleSocketData
    {
        public string name;
        public string type;
        public Vector3Int position;
        public int facing;
        public int widthCm;
        public int heightCm;
        public string[] tags;
    }
}
