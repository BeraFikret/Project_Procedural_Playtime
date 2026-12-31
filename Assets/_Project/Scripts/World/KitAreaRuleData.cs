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
        [Tooltip("Lambanın renk sıcaklığı (Kelvin). 0 ise satırın ışık sayıları boştur; Kit Kur doldurur.")]
        [Range(0, 12000)] [SerializeField] private int lampKelvin;
        [Range(0f, 2f)] [SerializeField] private float lampIntensity;
        [Tooltip("Ortam ışığının parlaklığı (0-1).")]
        [Range(0f, 1f)] [SerializeField] private float ambient;
        [Tooltip("Sönük lamba yüzdesi (kırıklar hariç).")]
        [Range(0, 100)] [SerializeField] private int darkPercent;
        [Tooltip("Titreyen lamba yüzdesi (kırıklar hariç).")]
        [Range(0, 100)] [SerializeField] private int flickerPercent;

        public KitAreaRuleData(string areaId, int wear, int trayPercent, int pipePercent, KitLighting lighting)
        {
            this.areaId = areaId;
            this.wear = wear;
            this.trayPercent = trayPercent;
            this.pipePercent = pipePercent;
            SetLighting(lighting);
        }

        public bool HasLighting => lampKelvin > 0;

        /// <summary>Işık sayıları boş olan eski satırı başlangıç verisiyle doldurur; dolu satıra dokunmaz.</summary>
        public void FillLighting()
        {
            if (!HasLighting) SetLighting(KitAreaTable.Default.Get(areaId).Lighting);
        }

        private void SetLighting(in KitLighting lighting)
        {
            lampKelvin = lighting.Kelvin;
            lampIntensity = lighting.Intensity;
            ambient = lighting.Ambient;
            darkPercent = lighting.DarkPercent;
            flickerPercent = lighting.FlickerPercent;
        }

        public KitAreaRule ToRule() => new KitAreaRule(areaId, wear, trayPercent, pipePercent,
            HasLighting ? new KitLighting(lampKelvin, lampIntensity, ambient, darkPercent, flickerPercent) : KitAreaTable.Default.Get(areaId).Lighting);
    }
}
