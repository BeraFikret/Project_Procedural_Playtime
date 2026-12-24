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

        /// <summary>HasSplitParts iken çizilen duvarlar: Walls + VisualWalls. Çarpışan duvarlar yalnızca Walls'tur.</summary>
        public MeshBuffer RenderWalls { get; } = new MeshBuffer();

        /// <summary>
        /// HasSplitParts iken çizilen plakalar: önce yukarı bakanlar (Plates'in yukarı yüzleri + VisualPlates,
        /// ilk RenderPlateUpIndexCount indeks), sonra Plates'in aşağı yüzleri.
        /// </summary>
        public MeshBuffer RenderPlates { get; } = new MeshBuffer();

        public int RenderPlateUpIndexCount { get; private set; }

        /// <summary>HasSplitParts iken "Ground" collider'ı: Plates + CollisionOnly. Basamak yüzü içermez.</summary>
        public MeshBuffer CollisionPlates { get; } = new MeshBuffer();

        /// <summary>Görüntü ile çarpışma ayrışıyor mu (bu bölgede basamaklı merdiven var mı)?</summary>
        public bool HasSplitParts => VisualWalls.IndexCount > 0 || VisualPlates.IndexCount > 0 || CollisionOnly.IndexCount > 0;

        /// <summary>Bu bölgede hiç yüz yok; chunk için hiçbir obje gerekmez.</summary>
        public bool IsEmpty => Walls.IndexCount == 0 && Plates.IndexCount == 0 && !HasSplitParts;

        // Ayrışan parçada çizim ve çarpışma tamponlarını birleştirir; ayrışmayan parçada boş kalırlar.
        internal void ComposeSplit()
        {
            RenderWalls.Clear();
            RenderPlates.Clear();
            CollisionPlates.Clear();
            RenderPlateUpIndexCount = 0;
            if (!HasSplitParts) return;

            int walls = RenderWalls.AppendVertices(Walls);
            RenderWalls.AppendIndices(Walls, 0, Walls.IndexCount, walls);
            int visualWalls = RenderWalls.AppendVertices(VisualWalls);
            RenderWalls.AppendIndices(VisualWalls, 0, VisualWalls.IndexCount, visualWalls);

            int plates = RenderPlates.AppendVertices(Plates);
            int visualPlates = RenderPlates.AppendVertices(VisualPlates);
            RenderPlates.AppendIndices(Plates, 0, PlateUpIndexCount, plates);
            RenderPlates.AppendIndices(VisualPlates, 0, VisualPlates.IndexCount, visualPlates);
            RenderPlateUpIndexCount = RenderPlates.IndexCount;
            RenderPlates.AppendIndices(Plates, PlateUpIndexCount, Plates.IndexCount - PlateUpIndexCount, plates);

            int ground = CollisionPlates.AppendVertices(Plates);
            CollisionPlates.AppendIndices(Plates, 0, Plates.IndexCount, ground);
            int collision = CollisionPlates.AppendVertices(CollisionOnly);
            CollisionPlates.AppendIndices(CollisionOnly, 0, CollisionOnly.IndexCount, collision);
        }

        internal void Clear()
        {
            Walls.Clear();
            Plates.Clear();
            VisualWalls.Clear();
            VisualPlates.Clear();
            CollisionOnly.Clear();
            PlateUpIndexCount = 0;
            RenderWalls.Clear();
            RenderPlates.Clear();
            CollisionPlates.Clear();
            RenderPlateUpIndexCount = 0;
        }
    }
}
