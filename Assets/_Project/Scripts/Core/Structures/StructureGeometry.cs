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

        /// <summary>Yalnızca çarpışan duvar yüzleri (SolidRole.Guard).</summary>
        public MeshBuffer GuardWalls { get; } = new MeshBuffer();

        /// <summary>Ayrılmış korkuluklar (StructureGeometryBuilder.SeparateRails): çarpışır, çizimi açılıp kapatılabilir.</summary>
        public MeshBuffer RailWalls { get; } = new MeshBuffer();

        /// <summary>
        /// HasSplitParts iken çizilen duvarlar: Walls + VisualWalls (ilk RenderWallIndexCount indeks), sonra RailWalls.
        /// </summary>
        public MeshBuffer RenderWalls { get; } = new MeshBuffer();

        /// <summary>RenderWalls'un korkuluksuz indeks sayısı.</summary>
        public int RenderWallIndexCount { get; private set; }

        /// <summary>HasSplitParts iken çarpışan duvarlar: Walls + RailWalls.</summary>
        public MeshBuffer CollisionWalls { get; } = new MeshBuffer();

        /// <summary>
        /// HasSplitParts iken çizilen plakalar: önce yukarı bakanlar (Plates'in yukarı yüzleri + VisualPlates,
        /// ilk RenderPlateUpIndexCount indeks), sonra Plates'in aşağı yüzleri.
        /// </summary>
        public MeshBuffer RenderPlates { get; } = new MeshBuffer();

        public int RenderPlateUpIndexCount { get; private set; }

        /// <summary>HasSplitParts iken "Ground" collider'ı: Plates + CollisionOnly. Basamak yüzü içermez.</summary>
        public MeshBuffer CollisionPlates { get; } = new MeshBuffer();

        /// <summary>Görüntü ile çarpışma ayrışıyor mu (bu bölgede basamaklı merdiven var mı)?</summary>
        public bool HasSplitParts => VisualWalls.IndexCount > 0 || VisualPlates.IndexCount > 0 || CollisionOnly.IndexCount > 0 ||
            RailWalls.IndexCount > 0 || GuardWalls.IndexCount > 0 || hasHoles;

        private bool hasHoles;
        private readonly HoleCutter cutter = new HoleCutter();

        /// <summary>
        /// Kopukların deliklerini yalnızca çizilen yüzlerde açar (konumlar origin'e göre); çarpışma yüzleri aynı kalır. Delikleri
        /// kapatan dörtgenler korkuluklarla aynı aralıktadır: kit kapalıyken (gri görünüm) duvar ve tavan bütün görünür.
        /// </summary>
        public void CutHoles(System.Collections.Generic.IReadOnlyList<Kit.KitHole> holes, Aabb bounds)
        {
            if (!HoleCutter.HasAny(holes, bounds)) return;

            hasHoles = true;
            ComposeSplit();
            RenderWallIndexCount = cutter.Cut(RenderWalls, RenderWallIndexCount, holes, bounds, false);
            cutter.Cut(RenderPlates, RenderPlates.IndexCount, holes, bounds, true);
            cutter.AddPlugs(RenderWalls, holes, bounds);
        }

        /// <summary>Bu bölgede hiç yüz yok; chunk için hiçbir obje gerekmez.</summary>
        public bool IsEmpty => Walls.IndexCount == 0 && Plates.IndexCount == 0 && !HasSplitParts;

        // Ayrışan parçada çizim ve çarpışma tamponlarını birleştirir; ayrışmayan parçada boş kalırlar.
        internal void ComposeSplit()
        {
            ClearSplit();
            if (!HasSplitParts) return;

            int walls = RenderWalls.AppendVertices(Walls);
            RenderWalls.AppendIndices(Walls, 0, Walls.IndexCount, walls);
            int visualWalls = RenderWalls.AppendVertices(VisualWalls);
            RenderWalls.AppendIndices(VisualWalls, 0, VisualWalls.IndexCount, visualWalls);
            RenderWallIndexCount = RenderWalls.IndexCount;
            int rails = RenderWalls.AppendVertices(RailWalls);
            RenderWalls.AppendIndices(RailWalls, 0, RailWalls.IndexCount, rails);

            int solidWalls = CollisionWalls.AppendVertices(Walls);
            CollisionWalls.AppendIndices(Walls, 0, Walls.IndexCount, solidWalls);
            int solidRails = CollisionWalls.AppendVertices(RailWalls);
            CollisionWalls.AppendIndices(RailWalls, 0, RailWalls.IndexCount, solidRails);
            int guards = CollisionWalls.AppendVertices(GuardWalls);
            CollisionWalls.AppendIndices(GuardWalls, 0, GuardWalls.IndexCount, guards);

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
            GuardWalls.Clear();
            RailWalls.Clear();
            hasHoles = false;
            PlateUpIndexCount = 0;
            ClearSplit();
        }

        private void ClearSplit()
        {
            RenderWalls.Clear();
            CollisionWalls.Clear();
            RenderPlates.Clear();
            CollisionPlates.Clear();
            RenderPlateUpIndexCount = 0;
            RenderWallIndexCount = 0;
        }
    }
}
