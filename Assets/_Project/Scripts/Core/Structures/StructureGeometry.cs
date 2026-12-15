using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// StructureGeometryBuilder'ın çıktısı; yeniden kullanılır. Konumlar bölgenin alt köşesine göredir.
    /// Aynı veri hem görüntü hem çarpışma mesh'idir.
    /// </summary>
    public sealed class StructureGeometry
    {
        /// <summary>Duvarların iç, dış ve kesit yüzleri.</summary>
        public MeshBuffer Walls { get; } = new MeshBuffer();

        /// <summary>Döşeme ve tavan. İlk PlateUpIndexCount indeks yukarı, kalanı aşağı bakan yüzlerdir.</summary>
        public MeshBuffer Plates { get; } = new MeshBuffer();

        public int PlateUpIndexCount { get; internal set; }

        /// <summary>Bu bölgede hiç yüz yok; chunk için hiçbir obje gerekmez.</summary>
        public bool IsEmpty => Walls.IndexCount == 0 && Plates.IndexCount == 0;

        internal void Clear()
        {
            Walls.Clear();
            Plates.Clear();
            PlateUpIndexCount = 0;
        }
    }
}
