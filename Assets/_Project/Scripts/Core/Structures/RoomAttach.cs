using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Bir odayı başka bir odanın kenarına yapıştırır: iki kenarın dış yüz ortası aynı noktaya gelir.</summary>
    public static class RoomAttach
    {
        /// <summary>
        /// room'u, verilen kenarının dış yüz ortası anchor'ın anchorEdge kenarının dış yüz ortasına değecek
        /// şekilde taşır (1/65536 m'ye). Normallerin zıt olması çağıranın işidir (yaw ile).
        /// </summary>
        public static PrismRoom Attach(in PrismRoom anchor, int anchorEdge, int edge, in PrismRoom room)
        {
            var footprint = new RoomFootprint();
            footprint.Compute(anchor);
            Vec3 target = footprint.OuterMiddle(anchorEdge);
            footprint.Compute(room);
            Vec3 offset = target - footprint.OuterMiddle(edge);
            return room.MovedToExact(room.CenterXMeters + offset.X, room.CenterZMeters + offset.Z);
        }
    }
}
