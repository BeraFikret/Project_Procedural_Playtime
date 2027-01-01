using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Taşıyıcı ayağın ışık satırı (KitSet'te düzenlenir; DESIGN.md bölüm 21, "Taşıyıcı ayak"): zifiri karanlık, seyrek ve
    /// soğuk lambalar. Lambaların yeri ve durumu Core'dadır (SupportLampRule); burada yalnızca görünüm.
    /// </summary>
    [Serializable]
    public sealed class SupportLightData
    {
        [Tooltip("Ortam ışığının parlaklığı (LINEAR).")]
        [Range(0f, 0.1f)] [SerializeField] private float ambient = 0.004f;
        [Tooltip("Sisin ve kamera arka planının parlaklığı (LINEAR).")]
        [Range(0f, 0.05f)] [SerializeField] private float fog = 0.001f;
        [Tooltip("Karanlık, galeride büyük kapıya bu kadar kala başlar (metre).")]
        [Range(8f, 150f)] [SerializeField] private float fadeMeters = 80f;
        [Tooltip("Lambaların rengi: soğuk beyaz, hafif mavi-yeşil.")]
        [SerializeField] private Color lampColor = new Color(0.86f, 1f, 0.97f);
        [Tooltip("Büyük kapının ışığı: güç ve menzil (metre).")]
        [Range(0f, 60f)] [SerializeField] private float doorPower = 34f;
        [Range(8f, 40f)] [SerializeField] private float doorRange = 28f;
        [Tooltip("Rampa, köprü ve küp lambalarının gücü.")]
        [Range(0f, 30f)] [SerializeField] private float smallPower = 9f;
        [Tooltip("Lambaların halesi (0: kapalı).")]
        [Range(0f, 4f)] [SerializeField] private float halo = 1f;
        [Tooltip("Oyuncunun çevresindeki çok zayıf dolgu ışığı (0: kapalı).")]
        [Range(0f, 1f)] [SerializeField] private float fillPower = 0.14f;
        [Range(1f, 10f)] [SerializeField] private float fillRange = 4f;
        [Tooltip("Kameranın çevresindeki toz parçacığı sayısı (0: kapalı) ve parlaklığı.")]
        [Range(0, 500)] [SerializeField] private int dustCount = 150;
        [Range(0f, 4f)] [SerializeField] private float dustBrightness = 1f;

        public float Ambient => ambient;
        public float Fog => fog;
        public float FadeMeters => fadeMeters;
        public Color LampColor => lampColor;
        public float DoorPower => doorPower;
        public float DoorRange => doorRange;
        public float SmallPower => smallPower;
        public float Halo => halo;
        public float FillPower => fillPower;
        public float FillRange => fillRange;
        public int DustCount => dustCount;
        public float DustBrightness => dustBrightness;
    }
}
