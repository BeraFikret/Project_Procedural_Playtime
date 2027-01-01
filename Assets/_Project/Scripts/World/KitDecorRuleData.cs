using System;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Alanın ikinci kit satırı (KitSet'te düzenlenir): su, tutamak, havalandırma, ray, eşya ve ışıklı parçalar.</summary>
    [Serializable]
    public sealed class KitDecorRuleData
    {
        [Tooltip("Alanın kimliği (AreaAsset'teki id).")]
        [SerializeField] private string areaId;
        [Tooltip("4 m'lik bölme başına su birikintisi (yüzde).")]
        [Range(0, 100)] [SerializeField] private int puddlePercent;
        [Tooltip("Boyalı zeminin pürüzsüzlüğü (yüzde); yıpranma azaltır.")]
        [Range(0, 100)] [SerializeField] private int floorGloss;
        [Tooltip("Raylı koridorun sensörlü olma payı (yüzde).")]
        [Range(0, 100)] [SerializeField] private int sensorPercent;
        [Range(0, 100)] [SerializeField] private int handrailPercent;
        [Range(0, 100)] [SerializeField] private int ductPercent;
        [Tooltip("Lojistik kanalında ve galeride ray (yüzde).")]
        [Range(0, 100)] [SerializeField] private int trackPercent;
        [Tooltip("Bölme başına eşya kümesi (yüzde; yıpranmayla kümelenir).")]
        [Range(0, 100)] [SerializeField] private int clusterPercent;
        [Tooltip("Ağırlıklar: moloz, kablo yığını, beton, koli, palet, varil, masa, masa yığını, sandalye, yatak.")]
        [SerializeField] private int[] weights = Array.Empty<int>();
        [Tooltip("Tavan lambalarının hepsi çıplak ampul olan koridor ve odaların payı (yüzde).")]
        [Range(0, 100)] [SerializeField] private int bulbPercent;
        [SerializeField] private bool hasEmergency;
        [Tooltip("Ortalama aralık (metre); 0: yok.")]
        [Min(0)] [SerializeField] private int projectorMeters;
        [Min(0)] [SerializeField] private int fanMeters;

        public KitDecorRuleData(string areaId, KitDecorRule rule)
        {
            this.areaId = areaId;
            puddlePercent = rule.PuddlePercent;
            floorGloss = rule.FloorGloss;
            sensorPercent = rule.SensorPercent;
            handrailPercent = rule.HandrailPercent;
            ductPercent = rule.DuctPercent;
            trackPercent = rule.TrackPercent;
            clusterPercent = rule.ClusterPercent;
            weights = (int[])rule.Weights.Clone();
            bulbPercent = rule.BulbPercent;
            hasEmergency = rule.HasEmergency;
            projectorMeters = rule.ProjectorMeters;
            fanMeters = rule.FanMeters;
        }

        public string AreaId => areaId;

        /// <summary>Eski biçimdeki satıra yeni alanları başlangıç verisinden doldurur (Kit Kur).</summary>
        public void UpgradeFloorAndLamps()
        {
            KitDecorRule rule = KitDecorRule.DefaultOf(areaId);
            floorGloss = rule.FloorGloss;
            sensorPercent = rule.SensorPercent;
            bulbPercent = rule.BulbPercent;
        }

        public KitDecorRule ToRule() => new KitDecorRule
        {
            PuddlePercent = puddlePercent, FloorGloss = floorGloss, SensorPercent = sensorPercent, HandrailPercent = handrailPercent, DuctPercent = ductPercent,
            TrackPercent = trackPercent, ClusterPercent = clusterPercent, Weights = (int[])weights.Clone(), BulbPercent = bulbPercent,
            HasEmergency = hasEmergency, ProjectorMeters = projectorMeters, FanMeters = fanMeters,
        };
    }
}
