using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Takipçinin sayıları (DESIGN.md bölüm 24). "Takipçi Kur" menüsü varlığı üretir ve sahneye bağlar; var olan değerler
    /// ezilmez.
    /// </summary>
    [CreateAssetMenu(fileName = "Takipci", menuName = "ProjectProceduralPlaytime/Stalker Settings")]
    public sealed class StalkerSettings : ScriptableObject
    {
        [Tooltip("Alan başına iz aralığı ve izinli izler; listede olmayan alanda hiç iz yoktur.")]
        [SerializeField] private List<StalkerAreaData> areas = new List<StalkerAreaData>
        {
            new StalkerAreaData(FacilityCatalog.Lojistik, 180f, 360f, true, false, false, true, false, false),
            new StalkerAreaData(FacilityCatalog.UstDuzey, 120f, 240f, true, true, true, true, false, true),
            new StalkerAreaData(FacilityCatalog.Gizli, 70f, 160f, true, true, true, true, true, true),
            new StalkerAreaData(FacilityCatalog.EskiTesis, 45f, 110f, true, true, true, true, true, true),
        };

        [Tooltip("Oyuncu alana girdikten sonra iz bırakılmayan süre (saniye).")]
        [SerializeField, Min(0f)] private float quietSeconds = 60f;
        [Tooltip("Gerilim saniyede: taban, erişim seviyesi başına ve yalnız geçen her dakika için.")]
        [SerializeField] private Vector3 tensionPerSecond = new Vector3(0.05f, 0.08f, 0.05f);
        [Tooltip("Elektrik olayı başlayınca eklenen gerilim.")]
        [SerializeField] private float eventTension = 25f;
        [Tooltip("Her izden sonra düşen gerilim.")]
        [SerializeField] private float traceRelief = 35f;

        public float QuietSeconds => quietSeconds;
        public Vector3 TensionPerSecond => tensionPerSecond;
        public float EventTension => eventTension;
        public float TraceRelief => traceRelief;

        public bool TryGetArea(string id, out StalkerAreaData row)
        {
            for (int i = 0; i < areas.Count; i++)
            {
                if (areas[i].Area != id) continue;
                row = areas[i];
                return true;
            }

            row = default;
            return false;
        }
    }
}
