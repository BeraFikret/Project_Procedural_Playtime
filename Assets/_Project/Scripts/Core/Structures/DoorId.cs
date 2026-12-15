using ProjectProceduralPlaytime.Core.Hashing;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Kapı kimliği ve üretimden gelen varsayılan durumu.</summary>
    public static class DoorId
    {
        private const ulong ClosedPercent = 75;

        /// <summary>Mix64(roomId, edgeIndex). Kenar ayrıca karıştırılır; yakın kimlikler çakışmaz.</summary>
        public static ulong Create(ulong roomId, int edge) =>
            WorldHash.Mix64(roomId ^ WorldHash.Mix64(unchecked((ulong)edge + 1UL)));

        /// <summary>Kapıların yaklaşık %75'i kapalı doğar.</summary>
        public static DoorState DefaultState(ulong doorId) =>
            ((WorldHash.Mix64(~doorId) >> 32) * 100UL) >> 32 < ClosedPercent ? DoorState.Closed : DoorState.Open;
    }
}
