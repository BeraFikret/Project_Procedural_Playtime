using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Elektrik olayının sayıları (AtmosphereSettings'te düzenlenir; DESIGN.md bölüm 22).</summary>
    [Serializable]
    public sealed class PowerEventData
    {
        [Serializable]
        public struct Row
        {
            [Tooltip("Alan kimliği; taşıyıcı ayak için \"Ayak\". Satırı olmayan alanda olay başlamaz ve lambaları etkilenmez.")]
            [SerializeField] private string area;
            [Tooltip("İki olay arası (oyun dakikası): bu aralıktan rastgele.")]
            [SerializeField] private Vector2 minutes;
            [Tooltip("Küçük olay (tek lamba söner) bu alanda olur mu?")]
            [SerializeField] private bool smallEvents;

            public string Area => area;
            public Vector2 Minutes => minutes;
            public bool SmallEvents => smallEvents;

            public Row(string area, float minMinutes, float maxMinutes, bool smallEvents)
            {
                this.area = area;
                minutes = new Vector2(minMinutes, maxMinutes);
                this.smallEvents = smallEvents;
            }
        }

        [SerializeField] private Row[] rows =
        {
            new Row(Core.Facility.FacilityCatalog.UstDuzey, 8f, 15f, false),
            new Row(Core.Facility.FacilityCatalog.Gizli, 4f, 8f, true),
            new Row(Core.Facility.FacilityCatalog.EskiTesis, 2f, 5f, true),
            new Row(LampOutage.SupportArea, 5f, 10f, false),
        };

        [Tooltip("Aşamaların süreleri (saniye): kesinti, çılgın titreme, tam karanlık; geri dönüş en çok.")]
        [SerializeField] private Vector2 blackout = new Vector2(0.1f, 0.3f);
        [SerializeField] private Vector2 chaos = new Vector2(10f, 35f);
        [SerializeField] private Vector2 dark = new Vector2(1f, 3f);
        [SerializeField] private float restore = 2f;
        [Tooltip("İki olay arası en az (saniye).")]
        [SerializeField] private float minimumGap = 60f;

        [Tooltip("Küçük olay: aralık (dakika), lambanın uzaklığı (metre), sönük kaldığı süre (saniye).")]
        [SerializeField] private Vector2 smallMinutes = new Vector2(3f, 8f);
        [SerializeField] private Vector2 smallMeters = new Vector2(15f, 30f);
        [SerializeField] private Vector2 smallSeconds = new Vector2(20f, 60f);

        [Tooltip("Titremeyi azalt (erişilebilirlik): lambalar saniyede en çok 2.5 kez, hep aynı anda değişir.")]
        [SerializeField] private bool reduceFlicker;

        public Row[] Rows => rows;
        public Vector2 Blackout => blackout;
        public Vector2 Chaos => chaos;
        public Vector2 Dark => dark;
        public float Restore => restore;
        public float MinimumGap => minimumGap;
        public Vector2 SmallMinutes => smallMinutes;
        public Vector2 SmallMeters => smallMeters;
        public Vector2 SmallSeconds => smallSeconds;
        public bool ReduceFlicker => reduceFlicker;
    }
}
