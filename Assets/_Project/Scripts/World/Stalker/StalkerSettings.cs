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
        // Dosyada yoksa 0 kalır: eksik alanlar varsayılan değeri alır, eskilik başka türlü anlaşılmaz.
        private const int Version = 2;
        [SerializeField, HideInInspector] private int version;

        [Tooltip("Alan başına takipçi sayısı, hız, iz aralığı ve izinli izler; listede olmayan alanda takipçi yoktur.")]
        [SerializeField] private List<StalkerAreaData> areas = DefaultAreas();

        [Header("Oyuncudan kopmama")]
        [Tooltip("Ağ mesafesi bunu aşınca alanın en yüksek hızıyla yürür (metre).")]
        [SerializeField] private float hurryRange = 60f;
        [Tooltip("Ağ mesafesi bunu farSeconds boyunca aşarsa görünmeden taşınır (metre).")]
        [SerializeField] private float farRange = 90f;
        [SerializeField] private float farSeconds = 3f;
        [Tooltip("Noclip, düşüş ya da taşıyıcı ayak bitince taşındığı ağ mesafesi (metre).")]
        [SerializeField] private Vector2 returnRange = new Vector2(25f, 45f);

        [Header("Birden çok takipçi")]
        [Tooltip("İki takipçinin hedefleri arasındaki en az uzaklık (metre).")]
        [SerializeField] private float goalSpacing = 15f;
        [Tooltip("Sayı değişirken iki takipçi arasındaki süre (saniye).")]
        [SerializeField] private float countSeconds = 5f;

        [Header("Geçerken lamba")]
        [SerializeField] private float passingRange = 5f;
        [SerializeField] private Vector2 passingSeconds = new Vector2(0.3f, 1.2f);
        [Tooltip("Bir takipçinin iki titretmesi arasındaki en az süre (saniye).")]
        [SerializeField] private float passingGap = 12f;

        [Header("Elektrik olayı")]
        [Tooltip("Takipçi ağ üzerinden bundan yakınsa olay sayacı alanın çarpanıyla ilerler (metre).")]
        [SerializeField] private float eventRange = 20f;

        [Header("Gerilim")]
        [Tooltip("Gerilim saniyede: taban, erişim seviyesi başına ve yalnız geçen her dakika için.")]
        [SerializeField] private Vector3 tensionPerSecond = new Vector3(0.05f, 0.08f, 0.05f);
        [Tooltip("Elektrik olayı başlayınca eklenen gerilim.")]
        [SerializeField] private float eventTension = 25f;
        [Tooltip("Her izden sonra düşen gerilim.")]
        [SerializeField] private float traceRelief = 35f;

        public float HurryRange => hurryRange;
        public float FarRange => farRange;
        public float FarSeconds => farSeconds;
        public Vector2 ReturnRange => returnRange;
        public float GoalSpacing => goalSpacing;
        public float CountSeconds => countSeconds;
        public float PassingRange => passingRange;
        public Vector2 PassingSeconds => passingSeconds;
        public float PassingGap => passingGap;
        public float EventRange => eventRange;
        public Vector3 TensionPerSecond => tensionPerSecond;
        public float EventTension => eventTension;
        public float TraceRelief => traceRelief;

        private static List<StalkerAreaData> DefaultAreas()
        {
            Vector2 farPlace = new Vector2(40f, 80f), nearPlace = new Vector2(25f, 50f), calm = new Vector2(0.3f, 0.45f), eager = new Vector2(0.1f, 0.5f);
            return new List<StalkerAreaData>
            {
                new StalkerAreaData(FacilityCatalog.Lojistik, 150f, 300f, true, false, false, true, false, false, 1, new Vector2(2f, 4.5f), 60f, 0.05f, 1f, 12f, farPlace, calm),
                new StalkerAreaData(FacilityCatalog.UstDuzey, 100f, 200f, true, true, true, true, false, true, 1, new Vector2(2f, 4.5f), 60f, 0.08f, 1.15f, 12f, farPlace, calm),
                new StalkerAreaData(FacilityCatalog.Gizli, 45f, 100f, true, true, true, true, true, true, 2, new Vector2(3f, 6f), 30f, 0.15f, 1.3f, 9f, nearPlace, eager),
                new StalkerAreaData(FacilityCatalog.EskiTesis, 30f, 70f, true, true, true, true, true, true, 3, new Vector2(4f, 7.5f), 20f, 0.2f, 1.5f, 7f, nearPlace, eager),
            };
        }

        /// <summary>Eski biçimdeki (ya da yeni üretilen) varlığın satırlarını tabloyla değiştirir; değiştiyse true.</summary>
        public bool UpgradeAreas()
        {
            if (version >= Version) return false;
            version = Version;
            areas = DefaultAreas();
            return true;
        }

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
