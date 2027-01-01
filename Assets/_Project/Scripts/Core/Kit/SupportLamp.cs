using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Ayaktaki bir lamba (dünya, metre): tüpün arkasındaki montaj noktası, uzun ekseni, baktığı yön, durumu ve boy çarpanı.
    /// Door: kapının sırası (yukarıdan aşağıya), yalnızca kapı lambasında; yoksa -1.
    /// </summary>
    public readonly struct SupportLamp
    {
        public SupportLamp(SupportLampKind kind, Vec3 position, Vec3 along, Vec3 facing, KitLampState state, ulong hash, int door = -1, double scale = 1.0)
        {
            Kind = kind;
            Position = position;
            Along = along;
            Facing = facing;
            State = state;
            Hash = hash;
            Door = door;
            Scale = scale;
        }

        public SupportLampKind Kind { get; }
        public Vec3 Position { get; }
        public Vec3 Along { get; }
        public Vec3 Facing { get; }
        public KitLampState State { get; }

        /// <summary>Lambanın kimliği (titreme fazı ve ışık eşlemesi için).</summary>
        public ulong Hash { get; }
        public int Door { get; }
        public double Scale { get; }

        public bool IsGlowing => State <= KitLampState.Flickering;

        public override string ToString() => $"{Kind} {State} {Position} d{Door}";
    }
}
