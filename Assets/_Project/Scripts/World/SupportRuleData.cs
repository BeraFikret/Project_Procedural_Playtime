using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// LoreAsset'te taşıyıcı ayağın kuralı (Inspector; DESIGN.md bölüm 19). Kimliği boşsa (eski asset) başlangıç kuralı
    /// kullanılır; alan listesi boşsa ayak hiç gelmez. Core karşılığı FacilitySupportRule.
    /// </summary>
    [Serializable]
    public sealed class SupportRuleData
    {
        public string id;
        [UnityEngine.Tooltip("Ayağın açılabileceği bağlantı kapısının alanları; boşsa ayak yok.")]
        public string[] areas = new string[0];
        [UnityEngine.Tooltip("Çevrede en az bu kadar oda (açılmış + sektör listesinde ayrılmış).")]
        public int minRooms = 80;
        public int loadHorizontalMeters = 300;
        public int loadVerticalMeters = 150;
        [UnityEngine.Tooltip("İki ayak arası en az yatay uzaklık (m).")]
        public int spacingMeters = 700;
        [UnityEngine.Tooltip("Denenecek boylar, sırayla.")]
        public List<SupportSizeData> sizes = new List<SupportSizeData>();
        public int aboveMin = 1;
        public int aboveMax = 4;
        [UnityEngine.Tooltip("Girişin altındaki kapı aralığı sayıları, sırayla (önce derin).")]
        public int[] belowSteps = new int[0];
        [UnityEngine.Tooltip("Bağlantı kapısından ayağa giden galerinin boyları (m), sırayla.")]
        public int[] approachMeters = new int[0];
        [UnityEngine.Tooltip("Bu uzaklıktaki bağlantı kapısı geri bağlanırken önce ayağın kapılarını dener (m).")]
        public int pullMeters = 200;
        [UnityEngine.Tooltip("Galerinin alanı üstteki sektörden; o bu kadar yukarıdaysa komşuluk tablosunun aşağı satırlarından (m).")]
        public int areaGapMeters = 40;
        public int farDoorsMin = 2;
        public int farDoorsMax = 4;
        public string description;
        [UnityEngine.Tooltip("Ucu açık şaft, sonsuz düşüş ve asılı küpler.")]
        public SupportOpeningData open = new SupportOpeningData();

        public FacilitySupportRule ToRule()
        {
            var list = new List<FacilitySupportSize>();
            foreach (SupportSizeData s in sizes) list.Add(s.ToSize());
            return new FacilitySupportRule(id, new List<string>(areas ?? new string[0]), minRooms, loadHorizontalMeters, loadVerticalMeters,
                spacingMeters, list, aboveMin, aboveMax, belowSteps ?? new int[0], approachMeters ?? new int[0], pullMeters, areaGapMeters,
                farDoorsMin, farDoorsMax, description, (open ?? new SupportOpeningData()).ToOpening());
        }

        public static SupportRuleData From(FacilitySupportRule r)
        {
            var sizes = new List<SupportSizeData>();
            foreach (FacilitySupportSize s in r.Sizes) sizes.Add(SupportSizeData.From(s));
            return new SupportRuleData
            {
                id = r.Id, areas = new List<string>(r.Areas).ToArray(), minRooms = r.MinRooms, loadHorizontalMeters = r.LoadHorizontalMeters,
                loadVerticalMeters = r.LoadVerticalMeters, spacingMeters = r.SpacingMeters, sizes = sizes, aboveMin = r.AboveMin,
                aboveMax = r.AboveMax, belowSteps = new List<int>(r.BelowSteps).ToArray(), approachMeters = new List<int>(r.ApproachMeters).ToArray(),
                pullMeters = r.PullMeters, areaGapMeters = r.AreaGapMeters, farDoorsMin = r.FarDoorsMin, farDoorsMax = r.FarDoorsMax,
                description = r.Description, open = SupportOpeningData.From(r.Open),
            };
        }
    }
}
