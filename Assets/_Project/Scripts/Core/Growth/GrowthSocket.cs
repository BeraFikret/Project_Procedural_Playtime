using System;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Growth
{
    /// <summary>
    /// Büyüme için bir açıklık: kimliği (kapının kimliği), sahibi (hücre, numara), türü, yönü ve ölçüsü, çerçevesi
    /// ve çerçevedeki yerel konumu (dış yüz ortası, eşik). Dünya konumu çerçeveden hesaplanır. Değişmez.
    /// </summary>
    public readonly struct GrowthSocket
    {
        /// <summary>Konum eşleşmesinin payı (metre): ayrı çerçevelerden gelen double'lar için.</summary>
        public const double Tolerance = 1e-3;

        public ulong Id { get; }
        public ulong CellId { get; }
        public int Slot { get; }
        public string Type { get; }
        public SocketFacing Facing { get; }

        /// <summary>Santimetre.</summary>
        public int Width { get; }
        public int Height { get; }

        public GrowthFrame Frame { get; }
        public int LocalX { get; }
        public int LocalY { get; }
        public int LocalZ { get; }

        public GrowthSocket(
            ulong id, ulong cellId, int slot, string type, SocketFacing facing, int width, int height, GrowthFrame frame,
            int localX, int localY, int localZ)
        {
            Id = id;
            CellId = cellId;
            Slot = slot;
            Type = type;
            Facing = facing;
            Width = width;
            Height = height;
            Frame = frame;
            LocalX = localX;
            LocalY = localY;
            LocalZ = localZ;
        }

        public double X => Frame.WorldX(LocalX);
        public int Y => Frame.WorldY(LocalY);
        public double Z => Frame.WorldZ(LocalZ);

        /// <summary>Duvarda mı (yatay yön)?</summary>
        public bool IsWall => Facing <= SocketFacing.South;

        /// <summary>
        /// Kural (a): öbür soket bununla tam karşı karşıya mı? Aynı konum (payla), zıt yön, aynı tür ve ölçü.
        /// </summary>
        public bool Faces(in GrowthSocket other) =>
            other.Facing == Socket.Opposite(Facing) && other.Type == Type && other.Width == Width && other.Height == Height &&
            other.Y == Y && Math.Abs(other.X - X) < Tolerance && Math.Abs(other.Z - Z) < Tolerance;

        public override string ToString() => $"{Type} {Facing} ({X:F3}, {Y / 16.0:F2}, {Z:F3}) #{Id:X}";
    }
}
