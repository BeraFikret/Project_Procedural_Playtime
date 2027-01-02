using System.Diagnostics;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir hücrenin bir chunk'a düşen dolu parçasının sahnedeki karşılığı: 2 obje, 2 mesh, 2 MeshCollider
    /// (duvar ve döşeme/tavan). Bir kez yaratılır, sonra havuzdan hep yeniden kullanılır.
    /// <para>
    /// Basamaklı merdiven olan parçada (HasSplitParts) görüntü ile çarpışma ayrışır: collider'lar ayrı iki
    /// mesh kullanır (duvar: yalnızca Walls; "Ground": Plates + eğik çarpışma yüzeyleri). Basamaklar yalnızca
    /// çizilir, hiçbir collider'da basamak yüzü yoktur. Diğer parçalarda collider çizilen mesh'i kullanır.
    /// </para>
    /// <para>
    /// Uzak halkanın görünümü (hasColliders = false) yalnızca çizilir: MeshCollider'ı yoktur, fizik hazırlığı
    /// yapılmaz (UploadRenderOnly).
    /// </para>
    /// </summary>
    public sealed class ChunkView3D
    {
        /// <summary>Kök (duvarlar) ve döşeme/tavan objesi.</summary>
        public const int GameObjectsPerView = 2;

        private readonly GameObject root;
        private readonly Mesh wallMesh;
        private readonly Mesh plateMesh;
        private readonly Mesh wallColliderMesh;
        private readonly Mesh plateColliderMesh;
        private readonly MeshRenderer wallRenderer;
        private readonly MeshRenderer plateRenderer;
        private readonly MeshCollider wallCollider;
        private readonly MeshCollider plateCollider;
        private readonly Bounds meshBounds;

        private NativeArray<long> bakeTicks;
        private JobHandle bakeHandle;

        public CellPart Part { get; private set; }

        /// <summary>Hücresi görünüyor mu? Değilse mesh'ler hazır durur ama ne çizilir ne de çarpışır.</summary>
        public bool IsShown { get; private set; }

        public ChunkViewState State { get; private set; }
        /// <summary>Duvar collider'ının mesh'i dolu mu?</summary>
        public bool HasWalls { get; private set; }

        /// <summary>"Ground" collider'ının mesh'i dolu mu?</summary>
        public bool HasPlates { get; private set; }

        /// <summary>Görüntü ve çarpışma ayrı mesh'lerde mi (parçada basamaklı merdiven var)?</summary>
        public bool IsSplit { get; private set; }

        // Ayrılmış korkuluklar (kit): çizilen duvar mesh'inin son indeksleri; kit açıkken çizilmez, hep çarpışır.
        private int wallIndexCount;
        private int railIndexCount;
        private int wallVertexCount;

        // Çizilecek bir şey var mı? Boş mesh temizlenmez, yalnızca çizilmez: bir collider'ın gösterdiği mesh hiç
        // boşalmasın diye (Unity boş mesh'li MeshCollider için hata yazar). Sonraki yükleme üzerine yazar.
        private bool hasWallRender;
        private bool hasPlateRender;

        /// <summary>Şu an çizilen üçgen sayısı (kapalı renderer sayılmaz; bellek ayırmaz).</summary>
        public long DrawnTriangleCount =>
            ((wallRenderer.enabled ? (long)wallMesh.GetIndexCount(0) : 0L) +
             (plateRenderer.enabled ? (long)plateMesh.GetIndexCount(0) + plateMesh.GetIndexCount(1) : 0L)) / 3;

        public Mesh WallMesh => wallMesh;
        public Mesh PlateMesh => plateMesh;

        /// <summary>Default layer'da.</summary>
        public MeshCollider WallCollider => wallCollider;

        /// <summary>"Ground" layer'ında; yer kontrolü bunu görür.</summary>
        public MeshCollider PlateCollider => plateCollider;

        /// <summary>Arka plandaki iş bitti mi (ya da hiç başlamadı mı)?</summary>
        internal bool IsBakeCompleted => bakeHandle.IsCompleted;

        /// <summary>Son pişirmenin iş parçacığında sürdüğü zaman (milisaniye).</summary>
        internal double BakeMs => bakeTicks[0] * 1000.0 / Stopwatch.Frequency;

        internal ChunkView3D(
            Transform parent, Material wallMaterial, Material floorMaterial, Material ceilingMaterial,
            int groundLayer, Bounds meshBounds, bool hasColliders = true)
        {
            this.meshBounds = meshBounds;
            bakeTicks = new NativeArray<long>(1, Allocator.Persistent);

            // Odaların etrafı boş: güneş yandan da gelir, bu yüzden duvarlar da gölge düşürür.
            root = new GameObject("Chunk3D");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            wallMesh = ChunkMesh.Create(root, "StructureWalls", ShadowCastingMode.TwoSided, wallMaterial);
            wallRenderer = root.GetComponent<MeshRenderer>();
            if (hasColliders)
            {
                wallCollider = root.AddComponent<MeshCollider>();
                wallCollider.enabled = false;
            }

            // Layer obje başına tektir; döşeme "Ground" olsun diye ayrı objededir.
            var plate = new GameObject("Plates") { layer = groundLayer };
            plate.transform.SetParent(root.transform, false);
            plateMesh = ChunkMesh.Create(
                plate, "StructurePlates", ShadowCastingMode.TwoSided, floorMaterial, ceilingMaterial);
            plateRenderer = plate.GetComponent<MeshRenderer>();
            plateMaterials = new[] { floorMaterial, ceilingMaterial };
            if (hasColliders)
            {
                plateCollider = plate.AddComponent<MeshCollider>();
                plateCollider.enabled = false;
            }

            // Yalnızca ayrışan parçada dolar; obje değil, yalnızca mesh.
            wallColliderMesh = new Mesh { name = "StructureWallCollision", hideFlags = HideFlags.DontSave };
            plateColliderMesh = new Mesh { name = "StructureGroundCollision", hideFlags = HideFlags.DontSave };
        }

        /// <summary>Ayrılmış korkulukların çizimi (kit açılıp kapanınca); çarpışma mesh'ine dokunmaz.</summary>
        internal void SetRailsShown(bool shown)
        {
            if (AreRailsShown == shown) return;

            AreRailsShown = shown;
            if (hasWallRender && railIndexCount > 0) SetWallRange();
        }

        internal bool AreRailsShown { get; private set; } = true;

        private void SetWallRange() => ChunkMesh.SetSubMesh(wallMesh, 0, 0, AreRailsShown ? wallIndexCount + railIndexCount : wallIndexCount,
            wallVertexCount, meshBounds);

        /// <summary>Hücrenin ışık katmanı (CellLayers); görünen hücreler değişince yenilenir.</summary>
        internal void SetLayer(uint layer)
        {
            if (lightLayer == layer) return;

            lightLayer = layer;
            wallRenderer.renderingLayerMask = plateRenderer.renderingLayerMask = 1u | layer;
        }

        private uint lightLayer;

        /// <summary>Hücrenin zemin malzemesi (FloorPalette); tavanınki aynı kalır.</summary>
        internal void SetFloor(Material floor)
        {
            if (floor == null || plateMaterials[0] == floor) return;

            plateMaterials[0] = floor;
            plateRenderer.sharedMaterials = plateMaterials;
        }

        private readonly Material[] plateMaterials;

        internal void Begin(CellPart part, Vector3 position, bool isShown, uint layer)
        {
            Part = part;
            State = ChunkViewState.Building;
            IsShown = isShown;
            ApplyShown();
            root.transform.localPosition = position;
            SetLayer(layer);
            root.SetActive(true);
        }

        /// <summary>Çizimi ve çarpışmayı birlikte açar ya da kapatır; mesh'lere dokunmaz.</summary>
        internal void SetShown(bool isShown)
        {
            if (IsShown == isShown) return;

            IsShown = isShown;
            ApplyShown();
        }

        private void ApplyShown()
        {
            wallRenderer.enabled = IsShown && hasWallRender;
            plateRenderer.enabled = IsShown && hasPlateRender;

            // Fiziği henüz hazır olmayan mesh'in collider'ını FinishBake açar.
            if (wallCollider == null) return;
            bool isReady = State == ChunkViewState.Ready;
            wallCollider.enabled = IsShown && isReady && HasWalls;
            plateCollider.enabled = IsShown && isReady && HasPlates;
        }

        /// <summary>Yalnızca çizilen (collider'sız) görünüm: mesh'leri doldurur, hemen hazırdır.</summary>
        internal void UploadRenderOnly(StructureGeometry geometry)
        {
            UploadRender(geometry);
            State = ChunkViewState.Ready;
            ApplyShown();
        }

        /// <summary>Mesh'leri doldurur ve fizik hazırlığını arka planda başlatır; geometry bundan sonra serbesttir.</summary>
        internal void UploadAndStartBake(StructureGeometry geometry)
        {
            UploadRender(geometry);
            bakeHandle = new BakeMeshJob
            {
                Walls = WallColliderSource.GetEntityId(),
                Plates = PlateColliderSource.GetEntityId(),
                HasWalls = HasWalls,
                HasPlates = HasPlates,
                ElapsedTicks = bakeTicks,
            }.Schedule();
        }

        private void UploadRender(StructureGeometry geometry)
        {
            IsSplit = geometry.HasSplitParts;
            MeshBuffer walls = IsSplit ? geometry.RenderWalls : geometry.Walls;
            MeshBuffer plates = IsSplit ? geometry.RenderPlates : geometry.Plates;
            int up = IsSplit ? geometry.RenderPlateUpIndexCount : geometry.PlateUpIndexCount;
            hasWallRender = walls.IndexCount > 0;
            hasPlateRender = plates.IndexCount > 0;
            if (hasWallRender)
            {
                ChunkMesh.Upload(wallMesh, walls, 1, meshBounds);
                wallIndexCount = IsSplit ? geometry.RenderWallIndexCount : walls.IndexCount;
                railIndexCount = walls.IndexCount - wallIndexCount;
                wallVertexCount = walls.VertexCount;
                SetWallRange();
            }

            if (hasPlateRender)
            {
                ChunkMesh.Upload(plateMesh, plates, 2, meshBounds);
                ChunkMesh.SetSubMesh(plateMesh, 0, 0, up, plates.VertexCount, meshBounds);
                ChunkMesh.SetSubMesh(plateMesh, 1, up, plates.IndexCount - up, plates.VertexCount, meshBounds);
            }

            if (IsSplit)
            {
                UploadCollider(wallColliderMesh, geometry.CollisionWalls);
                UploadCollider(plateColliderMesh, geometry.CollisionPlates);
                HasWalls = geometry.CollisionWalls.IndexCount > 0;
                HasPlates = geometry.CollisionPlates.IndexCount > 0;
            }
            else
            {
                HasWalls = walls.IndexCount > 0;
                HasPlates = plates.IndexCount > 0;
            }
        }

        // Collider'ın kullandığı mesh: ayrışan parçada ayrı çarpışma mesh'i, diğerlerinde çizilen mesh.
        private Mesh WallColliderSource => IsSplit ? wallColliderMesh : wallMesh;
        private Mesh PlateColliderSource => IsSplit ? plateColliderMesh : plateMesh;

        private void UploadCollider(Mesh mesh, MeshBuffer buffer)
        {
            if (buffer.IndexCount == 0) return;

            ChunkMesh.Upload(mesh, buffer, 1, meshBounds);
            ChunkMesh.SetSubMesh(mesh, 0, 0, buffer.IndexCount, buffer.VertexCount, meshBounds);
        }

        /// <summary>Mesh'leri collider'lara verir. İş bitmemişse bekler; akış bunu yalnızca senkron kurulumda ister.</summary>
        internal void FinishBake()
        {
            bakeHandle.Complete();

            // Yeniden atama, değişen mesh'i fizik motoruna tanıtır. Önce null yapılmaz (bkz. DESIGN.md, 9).
            if (HasWalls) Assign(wallCollider, WallColliderSource);
            if (HasPlates) Assign(plateCollider, PlateColliderSource);
            State = ChunkViewState.Ready;
            ApplyShown();
        }

        /// <summary>
        /// Mesh'i collider'a verir ve collider'ı açar; gizli kalacaksa çağıran kapatır. Açmak şarttır: Unity 6.6 kapalıyken
        /// atanıp hiç açılmayan mesh'i fiziğe geçirmez, sonra bir önceki mesh'e dönülürse o atamayı da sessizce yutar
        /// (havuzdan gelen duvar eski şeklini korur, geçirgen kalır).
        /// </summary>
        public static void Assign(MeshCollider collider, Mesh mesh)
        {
            collider.sharedMesh = mesh;
            collider.enabled = true;
        }

        internal void BeginRelease()
        {
            State = ChunkViewState.Releasing;
            SetShown(false);
        }

        internal void Release()
        {
            bakeHandle.Complete();
            if (wallCollider != null)
            {
                wallCollider.enabled = false;
                plateCollider.enabled = false;
            }

            HasWalls = false;
            HasPlates = false;
            IsSplit = false;
            hasWallRender = false;
            hasPlateRender = false;
            root.SetActive(false);
        }

        /// <summary>Mesh'ler ve NativeArray GameObject ile birlikte silinmez; elle yok edilir.</summary>
        internal void Destroy()
        {
            bakeHandle.Complete();
            bakeTicks.Dispose();
            Object.Destroy(wallMesh);
            Object.Destroy(plateMesh);
            Object.Destroy(wallColliderMesh);
            Object.Destroy(plateColliderMesh);
            if (root != null) Object.Destroy(root);
        }
    }
}
