using System;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>LoreAsset'te bir katman satırı (Inspector). Core karşılığı LoreLayer.</summary>
    [Serializable]
    public sealed class LoreLayerData
    {
        public string id;
        public string name;
        public int topMeters;
        public int bottomMeters;
        public int access;
        [UnityEngine.Tooltip("Bu derinlikten aşağıda erişim 'deepAccess' olur; 0 = yok.")]
        public int deepAccessFromMeters;
        public int deepAccess;
        public float lightTop = 1f;
        public float lightBottom = 1f;
    }
}
