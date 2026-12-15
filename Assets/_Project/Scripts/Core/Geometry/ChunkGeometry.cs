using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Geometry
{
    /// <summary>
    /// ChunkGeometryBuilder'ın çıktısı; yeniden kullanılır. Bütün konumlar chunk'ın güneybatı
    /// köşesine göredir (katın zemin üst yüzü y=0); yalnızca UV'ler dünya koordinatındadır.
    /// </summary>
    public sealed class ChunkGeometry
    {
        private readonly List<SurfaceBox> wallBoxes = new List<SurfaceBox>(128);
        private readonly List<SurfaceBox> plateBoxes = new List<SurfaceBox>(32);
        private readonly List<SurfaceBox> volumeCeilingBoxes = new List<SurfaceBox>(4);

        /// <summary>Duvarların görünür yüzleri.</summary>
        public MeshBuffer Walls { get; } = new MeshBuffer();

        /// <summary>
        /// Plaka yüzleri. İlk PlateFloorIndexCount indeks zemin, rampa ve delik kenarlarıdır;
        /// kalanı aşağı bakan tavandır.
        /// </summary>
        public MeshBuffer Plates { get; } = new MeshBuffer();

        public int PlateFloorIndexCount { get; internal set; }

        /// <summary>
        /// Bu indeksten sonrası en üst katın tavanıdır (kat 0'a uzanan hacimlerinki dahil);
        /// ışımayan ayrı materyalle çizilir.
        /// </summary>
        public int PlateTopCeilingIndexStart { get; internal set; }

        /// <summary>
        /// Her düz duvar parçası (run) için bir kutu. Sahnede çarpışma için Walls mesh'i kullanılır;
        /// kutular duvarların sade tarifidir (testler ve hata ayıklama).
        /// </summary>
        public IReadOnlyList<SurfaceBox> WallBoxes => wallBoxes;

        /// <summary>Zemin plakasının kutuları; deliksiz chunk'ta tek kutudur.</summary>
        public IReadOnlyList<SurfaceBox> PlateBoxes => plateBoxes;

        /// <summary>Zemini bu katta olan hacimlerin tavan plakaları (hacim başına bir kutu).</summary>
        public IReadOnlyList<SurfaceBox> VolumeCeilingBoxes => volumeCeilingBoxes;

        /// <summary>Yalnızca kat 0'da vardır; diğer katların tavanı üst katın zemin plakasıdır.</summary>
        public SurfaceBox? TopCeilingBox { get; internal set; }

        /// <summary>Bu chunk'tan aşağı inen rampanın çarpışma kutusu (varsa).</summary>
        public RampBox? Ramp { get; internal set; }

        internal void Clear()
        {
            Walls.Clear();
            Plates.Clear();
            wallBoxes.Clear();
            plateBoxes.Clear();
            volumeCeilingBoxes.Clear();
            PlateFloorIndexCount = 0;
            PlateTopCeilingIndexStart = 0;
            TopCeilingBox = null;
            Ramp = null;
        }

        internal void AddWallBox(SurfaceBox box) => wallBoxes.Add(box);

        internal void AddPlateBox(SurfaceBox box) => plateBoxes.Add(box);

        internal void AddVolumeCeilingBox(SurfaceBox box) => volumeCeilingBoxes.Add(box);
    }
}
