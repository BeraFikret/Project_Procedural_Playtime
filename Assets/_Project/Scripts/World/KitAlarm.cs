using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bir döner alarmın ışığı için bilgisi: kafanın yeri ve başlangıç açısı (alarm başına farklı faz).</summary>
    internal readonly struct KitAlarm
    {
        public KitAlarm(ulong cellId, Vector3 position, float yaw)
        {
            CellId = cellId;
            Position = position;
            Yaw = yaw;
        }

        public ulong CellId { get; }
        public Vector3 Position { get; }

        /// <summary>Kafanın +X'inin dünyadaki açısı (derece), dönüş başlamadan.</summary>
        public float Yaw { get; }
    }
}
