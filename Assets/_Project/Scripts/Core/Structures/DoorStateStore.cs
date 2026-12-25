using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Oyuncunun değiştirdiği kapılar. Yalnızca varsayılandan farklı olanlar tutulur (delta); üretim
    /// hiç değişmez. Hücre boşaltılıp yeniden kurulsa da durum burada kalır. Diske yazılmaz.
    /// </summary>
    public sealed class DoorStateStore
    {
        private readonly Dictionary<ulong, DoorState> changes = new Dictionary<ulong, DoorState>();

        /// <summary>Varsayılandan farklı kapı sayısı.</summary>
        public int Count => changes.Count;

        /// <summary>Her gerçek değişiklikte artar; görünürlüğün yenilenmesi gerektiğini anlatır.</summary>
        public int Version { get; private set; }

        /// <summary>Kapının durumu. Kilitli kapı her zaman kapalıdır.</summary>
        public DoorState Get(in CellPortal door)
        {
            if (door.IsLockedDoor()) return DoorState.Closed;
            return changes.TryGetValue(door.DoorId, out DoorState state) ? state : door.DefaultDoorState;
        }

        /// <summary>Kilitli kapıda hiçbir şey yapmaz.</summary>
        public void Set(in CellPortal door, DoorState state)
        {
            if (door.IsLockedDoor() || Get(door) == state) return;

            if (state == door.DefaultDoorState) changes.Remove(door.DoorId);
            else changes[door.DoorId] = state;
            Version++;
        }
    }
}
