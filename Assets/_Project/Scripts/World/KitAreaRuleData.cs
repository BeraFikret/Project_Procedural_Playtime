using System;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Alan tablosunun satırı (KitSet'te düzenlenir).</summary>
    [Serializable]
    public sealed class KitAreaRuleData
    {
        [Tooltip("Alanın kimliği (AreaAsset'teki id).")]
        [SerializeField] private string areaId;
        [Tooltip("Temel yıpranma: 0 yeni, 100 harabe.")]
        [Range(0, 100)] [SerializeField] private int wear;
        [Tooltip("Koridorda kablo tavası olma şansı (yüzde).")]
        [Range(0, 100)] [SerializeField] private int trayPercent;
        [Tooltip("Koridorda boru olma şansı (yüzde).")]
        [Range(0, 100)] [SerializeField] private int pipePercent;

        public KitAreaRuleData(string areaId, int wear, int trayPercent, int pipePercent)
        {
            this.areaId = areaId;
            this.wear = wear;
            this.trayPercent = trayPercent;
            this.pipePercent = pipePercent;
        }

        public KitAreaRule ToRule() => new KitAreaRule(areaId, wear, trayPercent, pipePercent);
    }
}
