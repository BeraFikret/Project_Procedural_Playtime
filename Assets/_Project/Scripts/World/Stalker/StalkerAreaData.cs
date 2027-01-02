using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bir alanın takipçi satırı: iki iz arası süre ve izinli izler. Satırı olmayan alanda iz yoktur.</summary>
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

        public StalkerAreaData(string area, float least, float most, bool sensor, bool door, bool lamp, bool prop, bool move, bool powerEvent)
        {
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
