using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir alanın takipçi satırı: kaç takipçi, hızları, uzaklıkları, iki iz arası süre ve izinli izler. Satırı olmayan
    /// alanda takipçi ve iz yoktur.
    /// </summary>
    [Serializable]
    public struct StalkerAreaData
    {
        [Tooltip("Alan kimliği (FacilityCatalog).")]
        [SerializeField] private string area;
        [Tooltip("İki iz arası en az ve en çok süre (saniye).")]
        [SerializeField] private Vector2 seconds;
        [SerializeField] private bool sensor;
        [SerializeField] private bool door;
        [SerializeField] private bool lamp;
        [SerializeField] private bool prop;
        [SerializeField] private bool move;
        [Tooltip("Elektrik olayında yaklaşır mı?")]
        [SerializeField] private bool powerEvent;

        [Tooltip("Aynı anda kaç takipçi (en çok 3).")]
        [SerializeField, Range(0, StalkerPack.Most)] private int count;
        [Tooltip("En az ve en çok yürüme hızı (m/sn).")]
        [SerializeField] private Vector2 speed;
        [Tooltip("Alana girince iz bırakılmayan süre (saniye).")]
        [SerializeField, Min(0f)] private float quietSeconds;
        [Tooltip("Bir lambanın yanından ilk kez geçerken titretme şansı (0-1).")]
        [SerializeField, Range(0f, 1f)] private float passingLamp;
        [Tooltip("Takipçi yakındayken elektrik olayı sayacının hız çarpanı.")]
        [SerializeField, Min(1f)] private float eventFactor;
        [Tooltip("Oyuncu bu kadar yaklaşınca çekilir (metre).")]
        [SerializeField, Min(3f)] private float retreat;
        [Tooltip("Görünmeden yerleştiği ve uzakta gezindiği ağ mesafesi (metre).")]
        [SerializeField] private Vector2 placing;
        [Tooltip("Durum seçiminde Uzak ve Takip payı; kalanı Önde.")]
        [SerializeField] private Vector2 shares;

        public StalkerAreaData(string area, float least, float most, bool sensor, bool door, bool lamp, bool prop, bool move, bool powerEvent,
            int count, Vector2 speed, float quietSeconds, float passingLamp, float eventFactor, float retreat, Vector2 placing, Vector2 shares)
        {
            this.count = count;
            this.speed = speed;
            this.quietSeconds = quietSeconds;
            this.passingLamp = passingLamp;
            this.eventFactor = eventFactor;
            this.retreat = retreat;
            this.placing = placing;
            this.shares = shares;
            this.area = area;
            seconds = new Vector2(least, most);
            this.sensor = sensor;
            this.door = door;
            this.lamp = lamp;
            this.prop = prop;
            this.move = move;
            this.powerEvent = powerEvent;
        }

        public string Area => area;
        public Vector2 Seconds => seconds;
        public bool PowerEvent => powerEvent;
        public int Count => count;
        public Vector2 Speed => speed;
        public float QuietSeconds => quietSeconds;
        public float PassingLamp => passingLamp;
        public float EventFactor => eventFactor;
        public float Retreat => retreat;
        public Vector2 Placing => placing;
        public Vector2 Shares => shares;

        public bool Allows(StalkerTraceKind kind)
        {
            switch (kind)
            {
                case StalkerTraceKind.Sensor: return sensor;
                case StalkerTraceKind.Door: return door;
                case StalkerTraceKind.Lamp: return lamp;
                case StalkerTraceKind.Prop: return prop;
                case StalkerTraceKind.Move: return move;
                default: return false;
            }
        }
    }
}
