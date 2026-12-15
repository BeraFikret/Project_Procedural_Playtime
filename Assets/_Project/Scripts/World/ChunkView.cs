using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Geometry;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir kat-chunk'ın sahnedeki karşılığı: duvar mesh'i, plaka mesh'i, rampa ve collider'lar.
    /// Objeleri, mesh'leri ve collider'ları bir kez yaratılır, sonra hep yeniden kullanılır.
    /// Küçük adımlarla kurulur ve sökülür; ne zaman adım atılacağına ChunkStreamer karar verir.
    /// </summary>
    public sealed class ChunkView
    {
        /// <summary>Bir görünümün toplam GameObject sayısı: kök (duvarlar), plaka, rampa.</summary>
        public const int GameObjectsPerView = 3;

        /// <summary>Bir görünümün mesh sayısı: duvar ve plaka.</summary>
        public const int MeshesPerView = 2;

        private const MeshUpdateFlags UploadFlags =
            MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds |
            MeshUpdateFlags.DontResetBoneBounds;

        // Core'daki MeshVertex'in alanlarıyla aynı sırada olmalı.
        private static readonly VertexAttributeDescriptor[] VertexLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };

        private readonly ChunkViewPool pool;
        private readonly GameObject root;
        private readonly GameObject plate;
        private readonly MeshCollider wallCollider;
        private readonly BoxCollider rampCollider;
        private readonly Mesh wallMesh;
        private readonly Mesh plateMesh;

        // Listeler yalnızca büyür; ilk N tanesi (ActivePlateColliderCount vb.) açıktır.
        private readonly List<BoxCollider> plateColliders = new List<BoxCollider>();
        private readonly List<BoxCollider> ceilingColliders = new List<BoxCollider>();

        private ChunkGeometry geometry;
        private BuildStage stage;

        private enum BuildStage
        {
            WallMesh,
            PlateMesh,
            PlateColliders,
            WallBake,
            WallCollider,
            Done,
        }

        public LevelChunkCoord Coord { get; private set; }
        public ChunkViewState State { get; private set; }

        public int ActivePlateColliderCount { get; private set; }

        /// <summary>Hacim tavanları ve kat 0'da üst tavan.</summary>
        public int ActiveCeilingColliderCount { get; private set; }

        /// <summary>Bu chunk'tan aşağı inen bir rampa var mı?</summary>
        public bool HasRamp => rampCollider.enabled;

        /// <summary>Bütün duvarların tek collider'ı; WallMesh'i kullanır.</summary>
        public MeshCollider WallCollider => wallCollider;

        /// <summary>İlk ActivePlateColliderCount tanesi kullanımdadır.</summary>
        public IReadOnlyList<BoxCollider> PlateColliders => plateColliders;

        /// <summary>İlk ActiveCeilingColliderCount tanesi kullanımdadır.</summary>
        public IReadOnlyList<BoxCollider> CeilingColliders => ceilingColliders;

        public Mesh WallMesh => wallMesh;
        public Mesh PlateMesh => plateMesh;

        internal ChunkView(
            ChunkViewPool pool, Transform parent,
            Material wallMaterial, Material floorMaterial, Material ceilingMaterial, Material topCeilingMaterial,
            int groundLayer)
        {
            this.pool = pool;

            root = new GameObject("Chunk");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            wallMesh = CreateMesh(root, "ChunkWalls", ShadowCastingMode.Off, wallMaterial);
            wallCollider = root.AddComponent<MeshCollider>();
            wallCollider.enabled = false;
            pool.OnColliderCreated();

            // Zemin ve rampa "Ground" layer'ında olmalı; layer GameObject başına tek olduğu için ayrı obje.
            plate = new GameObject("Plate") { layer = groundLayer };
            plate.transform.SetParent(root.transform, false);

            // Tavan yalnızca aşağı bakan yüzdür; güneşi kesmesi için gölgeye iki yüzü de girmeli.
            plateMesh = CreateMesh(
                plate, "ChunkPlates", ShadowCastingMode.TwoSided, floorMaterial, ceilingMaterial, topCeilingMaterial);

            // BoxCollider objesiyle birlikte döner; eğik kutu bu yüzden kendi objesini ister.
            var ramp = new GameObject("Ramp") { layer = groundLayer };
            ramp.transform.SetParent(root.transform, false);
            rampCollider = ramp.AddComponent<BoxCollider>();
            rampCollider.enabled = false;
            pool.OnColliderCreated();
        }

        /// <summary>Kurulumu başlatır. geometry, kurulum bitene kadar değişmemelidir.</summary>
        internal void Begin(LevelChunkCoord coord, Vector3 position, ChunkGeometry geometry)
        {
            Coord = coord;
            State = ChunkViewState.Building;
            stage = BuildStage.WallMesh;
            this.geometry = geometry;
            root.transform.localPosition = position;
            root.SetActive(true);
        }

        /// <summary>Kurulumun bir adımını yapar; son adımda chunk Ready olur.</summary>
        internal void BuildStep()
        {
            switch (stage)
            {
                case BuildStage.WallMesh:
                    UploadWalls();
                    stage = BuildStage.PlateMesh;
                    break;
                case BuildStage.PlateMesh:
                    UploadPlates();
                    stage = BuildStage.PlateColliders;
                    break;
                case BuildStage.PlateColliders:
                    EnableBoxColliders();
                    stage = geometry.Walls.IndexCount > 0 ? BuildStage.WallBake : BuildStage.Done;
                    break;
                case BuildStage.WallBake:
                    // Fizik verisi ayrı adımda hazırlanır; sonraki adımda mesh'i atamak neredeyse bedavadır.
                    Physics.BakeMesh(wallMesh.GetEntityId(), false);
                    stage = BuildStage.WallCollider;
                    break;
                case BuildStage.WallCollider:
                    // Yeniden atama, değişen mesh'i fizik motoruna tanıtır. Önce null yapma: aynı mesh'i null'dan
                    // sonra geri atamak Unity 6.6'da her ikinci seferde boşa gidiyor ve duvarlar geçirgen kalıyor.
                    wallCollider.sharedMesh = wallMesh;
                    wallCollider.enabled = true;
                    pool.OnColliderEnabled();
                    stage = BuildStage.Done;
                    break;
            }

            if (stage != BuildStage.Done) return;
            geometry = null;
            State = ChunkViewState.Ready;
        }

        /// <summary>Sökmeyi başlatır. Yarım kalmış kurulumda da çağrılabilir.</summary>
        internal void BeginRelease()
        {
            geometry = null;
            State = ChunkViewState.Releasing;
        }

        /// <summary>Collider'ları kapatır, mesh'leri boşaltır ve objeyi kapatır.</summary>
        internal void Release()
        {
            if (wallCollider.enabled) Disable(wallCollider);
            while (ActivePlateColliderCount > 0) Disable(plateColliders[--ActivePlateColliderCount]);
            while (ActiveCeilingColliderCount > 0) Disable(ceilingColliders[--ActiveCeilingColliderCount]);
            if (rampCollider.enabled) Disable(rampCollider);

            wallMesh.Clear();
            plateMesh.Clear();
            root.SetActive(false);
        }

        /// <summary>Mesh'ler GameObject ile birlikte silinmez; elle yok edilmelidir.</summary>
        internal void Destroy()
        {
            Object.Destroy(wallMesh);
            Object.Destroy(plateMesh);
            if (root != null) Object.Destroy(root);
        }

        private void EnableBoxColliders()
        {
            for (int i = 0; i < geometry.PlateBoxes.Count; i++)
            {
                Enable(GetOrAdd(plateColliders, i, plate), geometry.PlateBoxes[i]);
                ActivePlateColliderCount++;
            }

            // Tavanlar "Ground" sayılmaz; duvarlarla aynı (Default) objede durur.
            for (int i = 0; i < geometry.VolumeCeilingBoxes.Count; i++) EnableCeiling(geometry.VolumeCeilingBoxes[i]);
            if (geometry.TopCeilingBox.HasValue) EnableCeiling(geometry.TopCeilingBox.Value);

            if (geometry.Ramp.HasValue)
            {
                RampBox ramp = geometry.Ramp.Value;
                rampCollider.transform.localPosition = ToVector3(ramp.Center);
                rampCollider.transform.localRotation =
                    Quaternion.Euler((float)ramp.PitchDegrees, (float)ramp.YawDegrees, 0f);
                rampCollider.size = ToVector3(ramp.Size);
                rampCollider.enabled = true;
                pool.OnColliderEnabled();
            }
        }

        private void EnableCeiling(SurfaceBox box)
        {
            Enable(GetOrAdd(ceilingColliders, ActiveCeilingColliderCount, root), box);
            ActiveCeilingColliderCount++;
        }

        private BoxCollider GetOrAdd(List<BoxCollider> colliders, int index, GameObject owner)
        {
            if (index == colliders.Count) colliders.Add(AddCollider(owner));
            return colliders[index];
        }

        private BoxCollider AddCollider(GameObject owner)
        {
            var added = owner.AddComponent<BoxCollider>();
            added.enabled = false;
            pool.OnColliderCreated();
            return added;
        }

        private void Enable(BoxCollider target, SurfaceBox box)
        {
            // Core double kullanır; float'a dönüşüm yalnızca burada, sahneye koyarken yapılır.
            target.center = new Vector3((float)box.CenterX, (float)box.CenterY, (float)box.CenterZ);
            target.size = new Vector3((float)box.SizeX, (float)box.SizeY, (float)box.SizeZ);

            // En son açılır; fizik dünyasına doğrudan doğru yer ve boyutla girer.
            target.enabled = true;
            pool.OnColliderEnabled();
        }

        private void Disable(Collider target)
        {
            target.enabled = false;
            pool.OnColliderDisabled();
        }

        private static Mesh CreateMesh(
            GameObject owner, string name, ShadowCastingMode shadows, params Material[] materials)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            owner.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows;
            renderer.receiveShadows = true;
            return mesh;
        }

        private void UploadWalls()
        {
            UploadBuffers(wallMesh, geometry.Walls, 1);
            SetSubMesh(wallMesh, 0, 0, geometry.Walls.IndexCount, geometry.Walls.VertexCount);
        }

        // Üç materyal: zemin, ışıyan alt kat tavanı, ışımayan en üst tavan. Boş parça çizilmez.
        private void UploadPlates()
        {
            int floorEnd = geometry.PlateFloorIndexCount;
            int topStart = geometry.PlateTopCeilingIndexStart;
            int vertexCount = geometry.Plates.VertexCount;
            UploadBuffers(plateMesh, geometry.Plates, 3);
            SetSubMesh(plateMesh, 0, 0, floorEnd, vertexCount);
            SetSubMesh(plateMesh, 1, floorEnd, topStart - floorEnd, vertexCount);
            SetSubMesh(plateMesh, 2, topStart, geometry.Plates.IndexCount - topStart, vertexCount);
        }

        private void UploadBuffers(Mesh mesh, MeshBuffer buffer, int subMeshCount)
        {
            mesh.Clear();
            mesh.SetVertexBufferParams(buffer.VertexCount, VertexLayout);
            mesh.SetVertexBufferData(buffer.Vertices, 0, 0, buffer.VertexCount, 0, UploadFlags);
            mesh.SetIndexBufferParams(buffer.IndexCount, IndexFormat.UInt32);
            mesh.SetIndexBufferData(buffer.Indices, 0, 0, buffer.IndexCount, UploadFlags);

            mesh.subMeshCount = subMeshCount;

            // Sınırları köşelerden hesaplatmak yerine chunk'ın bilinen kutusu verilir.
            mesh.bounds = pool.MeshBounds;
        }

        private void SetSubMesh(Mesh mesh, int index, int indexStart, int indexCount, int vertexCount)
        {
            mesh.SetSubMesh(
                index,
                new SubMeshDescriptor(indexStart, indexCount)
                {
                    bounds = pool.MeshBounds,
                    firstVertex = 0,
                    vertexCount = vertexCount,
                },
                UploadFlags);
        }

        private static Vector3 ToVector3(Vec3 value) => new Vector3((float)value.X, (float)value.Y, (float)value.Z);
    }
}
