using System.Diagnostics;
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
    /// </summary>
    public sealed class ChunkView3D
    {
        /// <summary>Kök (duvarlar) ve döşeme/tavan objesi.</summary>
        public const int GameObjectsPerView = 2;

        private readonly GameObject root;
        private readonly Mesh wallMesh;
        private readonly Mesh plateMesh;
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
        public bool HasWalls { get; private set; }
        public bool HasPlates { get; private set; }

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
            int groundLayer, Bounds meshBounds)
        {
            this.meshBounds = meshBounds;
            bakeTicks = new NativeArray<long>(1, Allocator.Persistent);

            // Odaların etrafı boş: güneş yandan da gelir, bu yüzden duvarlar da gölge düşürür.
            root = new GameObject("Chunk3D");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            wallMesh = ChunkMesh.Create(root, "StructureWalls", ShadowCastingMode.TwoSided, wallMaterial);
            wallRenderer = root.GetComponent<MeshRenderer>();
            wallCollider = root.AddComponent<MeshCollider>();
            wallCollider.enabled = false;

            // Layer obje başına tektir; döşeme "Ground" olsun diye ayrı objededir.
            var plate = new GameObject("Plates") { layer = groundLayer };
            plate.transform.SetParent(root.transform, false);
            plateMesh = ChunkMesh.Create(
                plate, "StructurePlates", ShadowCastingMode.TwoSided, floorMaterial, ceilingMaterial);
            plateRenderer = plate.GetComponent<MeshRenderer>();
            plateCollider = plate.AddComponent<MeshCollider>();
            plateCollider.enabled = false;
        }

        internal void Begin(CellPart part, Vector3 position, bool isShown)
        {
            Part = part;
            State = ChunkViewState.Building;
            IsShown = isShown;
            ApplyShown();
            root.transform.localPosition = position;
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
            wallRenderer.enabled = IsShown;
            plateRenderer.enabled = IsShown;

            // Fiziği henüz hazır olmayan mesh'in collider'ını FinishBake açar.
            bool isReady = State == ChunkViewState.Ready;
            wallCollider.enabled = IsShown && isReady && HasWalls;
            plateCollider.enabled = IsShown && isReady && HasPlates;
        }

        /// <summary>Mesh'leri doldurur ve fizik hazırlığını arka planda başlatır; geometry bundan sonra serbesttir.</summary>
        internal void UploadAndStartBake(StructureGeometry geometry)
        {
            HasWalls = geometry.Walls.IndexCount > 0;
            HasPlates = geometry.Plates.IndexCount > 0;
            if (HasWalls)
            {
                ChunkMesh.Upload(wallMesh, geometry.Walls, 1, meshBounds);
                ChunkMesh.SetSubMesh(wallMesh, 0, 0, geometry.Walls.IndexCount, geometry.Walls.VertexCount, meshBounds);
            }

            if (HasPlates)
            {
                int up = geometry.PlateUpIndexCount;
                int vertexCount = geometry.Plates.VertexCount;
                ChunkMesh.Upload(plateMesh, geometry.Plates, 2, meshBounds);
                ChunkMesh.SetSubMesh(plateMesh, 0, 0, up, vertexCount, meshBounds);
                ChunkMesh.SetSubMesh(plateMesh, 1, up, geometry.Plates.IndexCount - up, vertexCount, meshBounds);
            }

            bakeHandle = new BakeMeshJob
            {
                Walls = wallMesh.GetEntityId(),
                Plates = plateMesh.GetEntityId(),
                HasWalls = HasWalls,
                HasPlates = HasPlates,
                ElapsedTicks = bakeTicks,
            }.Schedule();
        }

        /// <summary>Mesh'leri collider'lara verir. İş bitmemişse bekler; akış bunu yalnızca senkron kurulumda ister.</summary>
        internal void FinishBake()
        {
            bakeHandle.Complete();

            // Yeniden atama, değişen mesh'i fizik motoruna tanıtır. Önce null yapılmaz (bkz. DESIGN.md, 9).
            if (HasWalls) wallCollider.sharedMesh = wallMesh;
            if (HasPlates) plateCollider.sharedMesh = plateMesh;
            State = ChunkViewState.Ready;
            ApplyShown();
        }

        internal void BeginRelease()
        {
            State = ChunkViewState.Releasing;
            SetShown(false);
        }

        internal void Release()
        {
            bakeHandle.Complete();
            wallCollider.enabled = false;
            plateCollider.enabled = false;
            wallMesh.Clear();
            plateMesh.Clear();
            HasWalls = false;
            HasPlates = false;
            root.SetActive(false);
        }

        /// <summary>Mesh'ler ve NativeArray GameObject ile birlikte silinmez; elle yok edilir.</summary>
        internal void Destroy()
        {
            bakeHandle.Complete();
            bakeTicks.Dispose();
            Object.Destroy(wallMesh);
            Object.Destroy(plateMesh);
            if (root != null) Object.Destroy(root);
        }
    }
}
