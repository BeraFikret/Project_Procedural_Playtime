using System;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>LoreAsset'te bir grup satırı (Inspector). Core karşılığı LoreGroup.</summary>
    [Serializable]
    public sealed class LoreGroupData
    {
        public string id;
        public string name;
        [UnityEngine.Tooltip("Yalnızca bilgi, #RRGGBB.")]
        public string color = "#808080";
        public int weight = 1;
        [UnityEngine.Tooltip("Bulunduğu katmanların kimlikleri.")]
        public string[] layers = new string[0];
        [UnityEngine.Tooltip("Derinlik aralığı (metre). İkisi de 0 ise sınır yok.")]
        public int minDepthMeters;
        public int maxDepthMeters;
    }
}
