using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir döner alarmın ışığı için bilgisi: kafanın yeri, dönme ekseni (takıldığı yüzeyin içine bakar: tavanda yukarı,
    /// duvarda duvarın normali) ve başlangıç açısı (alarm başına farklı faz).
    /// </summary>
    internal readonly struct KitAlarm
    {
        public KitAlarm(ulong cellId, Vector3 position, Vector3 axis, Vector3 start, float phaseDegrees)
        {
            CellId = cellId;
            Position = position;
            Axis = axis;
            Start = start;
            PhaseDegrees = phaseDegrees;
        }

        public ulong CellId { get; }
        public Vector3 Position { get; }

        public Vector3 Axis { get; }

        /// <summary>Kafanın +X'inin dünyadaki yönü, dönmeden önce.</summary>
        public Vector3 Start { get; }
        public float PhaseDegrees { get; }

        /// <summary>Tavandaki ve duvardaki alarmın konilerinin yüzeyden uzağa eğimi (derece).</summary>
        public const float CeilingTilt = 11f, WallTilt = 15f;
        public float Tilt => Mathf.Abs(Axis.y) > 0.5f ? CeilingTilt : WallTilt;

        /// <summary>İki zıt koniden birinin duruşu; kafanın modeli de eksen çevresinde aynı açıyı döner (KitMover.At).</summary>
        public Quaternion ConeAt(float degrees, int cone)
        {
            Vector3 way = Quaternion.AngleAxis(PhaseDegrees + degrees + 180f * cone, Axis) * Start;
            float tilt = Tilt * Mathf.Deg2Rad;
            return Quaternion.LookRotation(way * Mathf.Cos(tilt) - Axis * Mathf.Sin(tilt), Axis);
        }
    }
}
