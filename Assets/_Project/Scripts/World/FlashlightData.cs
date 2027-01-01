using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>El fenerinin sayıları (AtmosphereSettings'te düzenlenir; DESIGN.md bölüm 22).</summary>
    [Serializable]
    public sealed class FlashlightData
    {
        [Tooltip("Dış ve iç açı (derece), menzil (metre), güç.")]
        [Range(20f, 90f)] [SerializeField] private float outerAngle = 46f;
        [Range(5f, 60f)] [SerializeField] private float innerAngle = 18f;
        [Range(5f, 60f)] [SerializeField] private float range = 35f;
        [Range(0f, 200f)] [SerializeField] private float power = 75f;
        [Tooltip("Çok yakın yüzey beyaza patlamasın: bu uzaklığın altında güç azalır (metre).")]
        [Range(0f, 12f)] [SerializeField] private float nearMeters = 12f;
        [SerializeField] private Color color = new Color(1f, 0.95f, 0.86f);
        [Tooltip("Kameraya göre yeri: sağda ve aşağıda (sağ el). Gölgeler bu yüzden nesnenin yanında görünür.")]
        [SerializeField] private Vector3 hand = new Vector3(0.25f, -0.2f, 0.05f);
        [Tooltip("Bakışı bu gecikmeyle izler (saniye).")]
        [Range(0f, 0.5f)] [SerializeField] private float lagSeconds = 0.1f;
        [Tooltip("Yürürken ve dururken sallanma (derece).")]
        [Range(0f, 5f)] [SerializeField] private float walkSway = 0.9f;
        [Range(0f, 1f)] [SerializeField] private float idleSway = 0.12f;
        [Tooltip("Işının vurduğu yerden sekme taklidi: güç payı ve menzil (metre).")]
        [Range(0f, 0.2f)] [SerializeField] private float bounce = 0.045f;
        [Range(1f, 20f)] [SerializeField] private float bounceRange = 9f;
        [Tooltip("Huzmedeki toz parçacığı sayısı ve parlaklığı.")]
        [Range(0, 400)] [SerializeField] private int dustCount = 160;
        [Range(0f, 4f)] [SerializeField] private float dustBrightness = 1f;

        public float OuterAngle => outerAngle;
        public float InnerAngle => innerAngle;
        public float Range => range;
        public float Power => power;
        public float NearMeters => nearMeters;
        public Color Color => color;
        public Vector3 Hand => hand;
        public float LagSeconds => lagSeconds;
        public float WalkSway => walkSway;
        public float IdleSway => idleSway;
        public float Bounce => bounce;
        public float BounceRange => bounceRange;
        public int DustCount => dustCount;
        public float DustBrightness => dustBrightness;
    }
}
