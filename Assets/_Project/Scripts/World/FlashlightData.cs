using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>El fenerinin sayıları (AtmosphereSettings'te düzenlenir; DESIGN.md bölüm 22).</summary>
    [Serializable]
    public sealed class FlashlightData
    {
        [Tooltip("Dış ve iç açı (derece), menzil (metre), güç.")]
        [Range(20f, 90f)] public float outerAngle = 46f;
        [Range(5f, 60f)] public float innerAngle = 18f;
        [Range(5f, 60f)] public float range = 35f;
        [Range(0f, 200f)] public float power = 75f;
        [Tooltip("Çok yakın yüzey beyaza patlamasın: bu uzaklığın altında güç azalır (metre).")]
        [Range(0f, 12f)] public float nearMeters = 9f;
        public Color color = new Color(1f, 0.95f, 0.86f);
        [Tooltip("Kameraya göre yeri: sağda ve aşağıda (sağ el). Gölgeler bu yüzden nesnenin yanında görünür.")]
        public Vector3 hand = new Vector3(0.25f, -0.2f, 0.05f);
        [Tooltip("Bakışı bu gecikmeyle izler (saniye).")]
        [Range(0f, 0.5f)] public float lagSeconds = 0.1f;
        [Tooltip("Yürürken ve dururken sallanma (derece).")]
        [Range(0f, 5f)] public float walkSway = 0.9f;
        [Range(0f, 1f)] public float idleSway = 0.12f;
        [Tooltip("Işının vurduğu yerden sekme taklidi: güç payı ve menzil (metre).")]
        [Range(0f, 0.2f)] public float bounce = 0.045f;
        [Range(1f, 20f)] public float bounceRange = 9f;
        [Tooltip("Huzmedeki toz parçacığı sayısı ve parlaklığı.")]
        [Range(0, 400)] public int dustCount = 160;
        [Range(0f, 4f)] public float dustBrightness = 1f;
    }
}
