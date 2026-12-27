namespace ProjectProceduralPlaytime.Core.Interiors
{
    /// <summary>
    /// Bir "asılı yer" kaydı (DESIGN.md bölüm 19): şimdilik düz gri küp, ileride buraya tek parça bir prefab (hazır
    /// laboratuvar) oturacak. Konum şaft merkezine göre (1/16 m, dünya eksenleri), Y küpün altı (dünya, 1/16 m). Turns
    /// 90 derecelik dönüş (0-3), Variant prefab türü (0-2). Hiçbir şeye bağlı değildir; köprüsü ve kapısı yoktur.
    /// </summary>
    public readonly struct HangingSite
    {
        public HangingSite(int slot, int x, int y, int z, int size, int turns, int variant)
        {
            Slot = slot;
            X = x;
            Y = y;
            Z = z;
            Size = size;
            Turns = turns;
            Variant = variant;
        }

        /// <summary>Dikey dilimi (en üstten 0).</summary>
        public int Slot { get; }

        /// <summary>Merkez (şaft merkezine göre, 1/16 m).</summary>
        public int X { get; }
        public int Z { get; }

        /// <summary>Alt yüz (dünya, 1/16 m).</summary>
        public int Y { get; }

        /// <summary>Kenar (1/16 m).</summary>
        public int Size { get; }

        public int Turns { get; }
        public int Variant { get; }

        public int Half => Size / 2;
        public int Top => Y + Size;

        public override string ToString() =>
            $"küp #{Slot} ({X / 16.0:F1}, {Y / 16.0:F1}, {Z / 16.0:F1}) {Size / 16.0:F2} m, {Turns * 90}°, v{Variant}";
    }
}
