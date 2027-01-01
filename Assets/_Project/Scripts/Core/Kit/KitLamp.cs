using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Lambanın ışık için bilgisi: tüpün ortası, uzun ekseni, ışığın baktığı yön ve durumu.</summary>
    public readonly struct KitLamp
    {
        public KitLamp(Vec3 position, Vec3 along, Vec3 facing, KitLampState state, int pair = -1, KitLampKind kind = KitLampKind.Tube)
        {
            Kind = kind;
            Position = position;
            Along = along;
            Facing = facing;
            State = state;
            Pair = pair;
        }

        public Vec3 Position { get; }
        public Vec3 Along { get; }
        public Vec3 Facing { get; }
        public KitLampState State { get; }
        public KitLampKind Kind { get; }

        /// <summary>İki sıralı koridorda karşılıklı duran lambaların ortak numarası (tek ışık alırlar); tekse -1.</summary>
        public int Pair { get; }

        public bool IsBroken => State == KitLampState.Broken;

        /// <summary>Işık verir mi (yanıyor ya da titriyor)?</summary>
        public bool IsGlowing => State <= KitLampState.Flickering;

        public KitLamp With(KitLampState state) => new KitLamp(Position, Along, Facing, state, Pair, Kind);
    }
}
