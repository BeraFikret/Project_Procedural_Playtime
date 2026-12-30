using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Lambanın ışık adımı için bilgisi: tüpün ortası, uzun ekseni, ışığın baktığı yön ve sağlamlığı.</summary>
    public readonly struct KitLamp
    {
        public KitLamp(Vec3 position, Vec3 along, Vec3 facing, bool isBroken)
        {
            Position = position;
            Along = along;
            Facing = facing;
            IsBroken = isBroken;
        }

        public Vec3 Position { get; }
        public Vec3 Along { get; }
        public Vec3 Facing { get; }
        public bool IsBroken { get; }
    }
}
