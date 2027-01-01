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
            public string area;
            [Tooltip("İki olay arası (oyun dakikası): bu aralıktan rastgele.")]
            public Vector2 minutes;
            [Tooltip("Küçük olay (tek lamba söner) bu alanda olur mu?")]
            public bool smallEvents;
        }

        public Row[] rows =
        {
            new Row { area = Core.Facility.FacilityCatalog.UstDuzey, minutes = new Vector2(8f, 15f) },
            new Row { area = Core.Facility.FacilityCatalog.Gizli, minutes = new Vector2(4f, 8f), smallEvents = true },
            new Row { area = Core.Facility.FacilityCatalog.EskiTesis, minutes = new Vector2(2f, 5f), smallEvents = true },
            new Row { area = LampOutage.SupportArea, minutes = new Vector2(5f, 10f) },
        };

        [Tooltip("Aşamaların süreleri (saniye): kesinti, çılgın titreme, tam karanlık; geri dönüş en çok.")]
        public Vector2 blackout = new Vector2(0.1f, 0.3f);
        public Vector2 chaos = new Vector2(10f, 35f);
        public Vector2 dark = new Vector2(1f, 3f);
        public float restore = 2f;
        [Tooltip("İki olay arası en az (saniye).")]
        public float minimumGap = 60f;

        [Tooltip("Küçük olay: aralık (dakika), lambanın uzaklığı (metre), sönük kaldığı süre (saniye).")]
        public Vector2 smallMinutes = new Vector2(3f, 8f);
        public Vector2 smallMeters = new Vector2(15f, 30f);
        public Vector2 smallSeconds = new Vector2(20f, 60f);

        [Tooltip("Titremeyi azalt (erişilebilirlik): lambalar saniyede en çok 2.5 kez, hep aynı anda değişir.")]
        public bool reduceFlicker;
    }
}
