using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// StructureGeometryBuilder'ın çıktısı; yeniden kullanılır. Konumlar bölgenin alt köşesine göredir.
    /// Walls ve Plates hem görüntü hem çarpışma mesh'idir. Visual* yalnızca çizilir (basamaklar), CollisionOnly
    /// yalnızca çarpışır (basamakların altındaki eğik yüzey, "Ground" layer'ı).
    /// </summary>
    public sealed class StructureGeometry
    {
        /// <summary>Duvarların iç, dış ve kesit yüzleri.</summary>
        public MeshBuffer Walls { get; } = new MeshBuffer();

        /// <summary>Döşeme ve tavan. İlk PlateUpIndexCount indeks yukarı, kalanı aşağı bakan yüzlerdir.</summary>
        public MeshBuffer Plates { get; } = new MeshBuffer();

        public int PlateUpIndexCount { get; internal set; }

        /// <summary>Yalnızca çizilen duvar yüzleri (basamakların yanları ve altı).</summary>
        public MeshBuffer VisualWalls { get; } = new MeshBuffer();

        /// <summary>Yalnızca çizilen, yukarı bakan yüzler (basamak üstleri).</summary>
        public MeshBuffer VisualPlates { get; } = new MeshBuffer();

        /// <summary>Yalnızca çarpışan yüzler; hepsi yürünebilir katılardandır.</summary>
        public MeshBuffer CollisionOnly { get; } = new MeshBuffer();

        /// <summary>Görüntü ile çarpışma ayrışıyor mu (bu bölgede basamaklı merdiven var mı)?</summary>
        public bool HasSplitParts => VisualWalls.IndexCount > 0 || VisualPlates.IndexCount > 0 || CollisionOnly.IndexCount > 0;

        /// <summary>Bu bölgede hiç yüz yok; chunk için hiçbir obje gerekmez.</summary>
        public bool IsEmpty => Walls.IndexCount == 0 && Plates.IndexCount == 0 && !HasSplitParts;

        internal void Clear()
        {
            Walls.Clear();
            Plates.Clear();
            VisualWalls.Clear();
            VisualPlates.Clear();
            CollisionOnly.Clear();
            PlateUpIndexCount = 0;
        }
    }
}
