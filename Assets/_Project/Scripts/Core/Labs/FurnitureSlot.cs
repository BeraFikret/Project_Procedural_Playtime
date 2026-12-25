using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>
    /// Adlandırılmış mobilya yuvası: bugün gri kutu, ileride aynı adın modeli. Kutu zemindedir; Center tabanın
    /// ortasıdır. Yaw kutunun "önünün" baktığı yöndür (0 +Z, 90 +X, 180 -Z, 270 -X).
    /// </summary>
    public readonly struct FurnitureSlot
    {
        public string Name { get; }
        public ulong CellId { get; }
        public Vec3 Center { get; }

        /// <summary>Ölçüler (metre): genişlik (önüne dik, duvar boyunca), derinlik (önü boyunca), yükseklik.</summary>
        public double Width { get; }
        public double Depth { get; }
        public double Height { get; }
        public int YawDegrees { get; }

        /// <summary>Gri kutunun hücrenin katıları içindeki sırası (model takılınca o katı çizilmez, çarpışır).</summary>
        public int SolidIndex { get; }

        public FurnitureSlot(
            string name, ulong cellId, Vec3 center, double width, double depth, double height, int yawDegrees, int solidIndex)
        {
            SolidIndex = solidIndex;
            Name = name;
            CellId = cellId;
            Center = center;
            Width = width;
            Depth = depth;
            Height = height;
            YawDegrees = yawDegrees;
        }

        /// <summary>Dünya eksenlerinde X ve Z boyu (yaw 90/270'te genişlik ile derinlik yer değiştirir).</summary>
        public double SizeX => YawDegrees % 180 == 0 ? Width : Depth;
        public double SizeZ => YawDegrees % 180 == 0 ? Depth : Width;

        public override string ToString() =>
            $"{Name} ({Center.X:F2}, {Center.Y:F2}, {Center.Z:F2}) {Width:F1}x{Depth:F1}x{Height:F1} yaw {YawDegrees}";
    }
}
