using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Geometry;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bir kat-chunk'ın sahnedeki karşılığı: duvar mesh'i, plaka mesh'i, rampa ve çarpışma kutuları.
    /// Objeleri, mesh'leri ve collider'ları bir kez yaratılır, sonra hep yeniden kullanılır.
    /// Küçük adımlarla kurulur ve sökülür; ne zaman adım atılacağına ChunkStreamer karar verir.
    /// </summary>
    public sealed class ChunkView
    {
        /// <summary>Bir görünümün toplam GameObject sayısı: kök (duvarlar), plaka, rampa.</summary>
        public const int GameObjectsPerView = 3;

        /// <summary>Bir görünümün mesh sayısı: duvar ve plaka.</summary>
        public const int MeshesPerView = 2;

        // Bir adımda açılacak ya da kapatılacak collider sayısı.
        private const int CollidersPerStep = 32;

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
        private readonly BoxCollider rampCollider;
        private readonly Mesh wallMesh;
        private readonly Mesh plateMesh;

        // Listeler yalnızca büyür; ilk N tanesi (ActiveWallColliderCount vb.) açıktır.
        private readonly List<BoxCollider> wallColliders = new List<BoxCollider>();
        private readonly List<BoxCollider> plateColliders = new List<BoxCollider>();
        private BoxCollider ceilingCollider;

        private ChunkGeometry geometry;
        private BuildStage stage;

        private enum BuildStage
        {
            WallMesh,
            PlateMesh,
            PlateColliders,
            WallColliders,
            Done,
        }

        public LevelChunkCoord Coord { get; private set; }
        public ChunkViewState State { get; private set; }

        public int ActiveWallColliderCount { get; private set; }
        public int ActivePlateColliderCount { get; private set; }

        /// <summary>Bu chunk'tan aşağı inen bir rampa var mı?</summary>
        public bool HasRamp => rampCollider.enabled;

        /// <summary>İlk ActiveWallColliderCount tanesi kullanımdadır.</summary>
        public IReadOnlyList<BoxCollider> WallColliders => wallColliders;

        /// <summary>İlk ActivePlateColliderCount tanesi kullanımdadır.</summary>
        public IReadOnlyList<BoxCollider> PlateColliders => plateColliders;

        public Mesh WallMesh => wallMesh;
        public Mesh PlateMesh => plateMesh;

        internal ChunkView(
            ChunkViewPool pool, Transform parent,
            Material wallMaterial, Material floorMaterial, Material ceilingMaterial, int groundLayer)
        {
            this.pool = pool;

            root = new GameObject("Chunk");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            wallMesh = CreateMesh(root, "ChunkWalls", wallMaterial);

            // Zemin ve rampa "Ground" layer'ında olmalı; layer GameObject başına tek olduğu için ayrı obje.
            plate = new GameObject("Plate") { layer = groundLayer };
            plate.transform.SetParent(root.transform, false);
            plateMesh = CreateMesh(plate, "ChunkPlates", floorMaterial, ceilingMaterial);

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
                    Upload(wallMesh, geometry.Walls, geometry.Walls.IndexCount);
                    stage = BuildStage.PlateMesh;
                    break;
                case BuildStage.PlateMesh:
                    Upload(plateMesh, geometry.Plates, geometry.PlateFloorIndexCount);
                    stage = BuildStage.PlateColliders;
                    break;
                case BuildStage.PlateColliders:
                    EnablePlateColliders();
                    stage = BuildStage.WallColliders;
                    break;
                case BuildStage.WallColliders:
                    EnableNextWallColliders();
                    if (ActiveWallColliderCount == geometry.WallBoxes.Count) stage = BuildStage.Done;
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

        /// <summary>Bir grup collider'ı kapatır; sonunda mesh'leri boşaltıp objeyi kapatır.</summary>
        /// <returns>Chunk tamamen söküldüyse true.</returns>
        internal bool ReleaseStep()
        {
            int keepCount = Mathf.Max(0, ActiveWallColliderCount - CollidersPerStep);
            while (ActiveWallColliderCount > keepCount) Disable(wallColliders[--ActiveWallColliderCount]);
            if (ActiveWallColliderCount > 0) return false;

            while (ActivePlateColliderCount > 0) Disable(plateColliders[--ActivePlateColliderCount]);
            if (ceilingCollider != null && ceilingCollider.enabled) Disable(ceilingCollider);
            if (rampCollider.enabled) Disable(rampCollider);

            wallMesh.Clear();
            plateMesh.Clear();
            root.SetActive(false);
            return true;
        }

        /// <summary>Mesh'ler GameObject ile birlikte silinmez; elle yok edilmelidir.</summary>
        internal void Destroy()
        {
            Object.Destroy(wallMesh);
            Object.Destroy(plateMesh);
            if (root != null) Object.Destroy(root);
        }

        private void EnablePlateColliders()
        {
            for (int i = 0; i < geometry.PlateBoxes.Count; i++)
            {
                Enable(GetOrAdd(plateColliders, i, plate), geometry.PlateBoxes[i]);
                ActivePlateColliderCount++;
            }

            if (geometry.TopCeilingBox.HasValue)
            {
                // Tavan "Ground" sayılmaz; duvarlarla aynı (Default) objede durur.
                if (ceilingCollider == null) ceilingCollider = AddCollider(root);
                Enable(ceilingCollider, geometry.TopCeilingBox.Value);
            }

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

        private void EnableNextWallColliders()
        {
            int end = Mathf.Min(geometry.WallBoxes.Count, ActiveWallColliderCount + CollidersPerStep);
            while (ActiveWallColliderCount < end)
            {
                Enable(GetOrAdd(wallColliders, ActiveWallColliderCount, root), geometry.WallBoxes[ActiveWallColliderCount]);
                ActiveWallColliderCount++;
            }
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

        private void Disable(BoxCollider target)
        {
            target.enabled = false;
            pool.OnColliderDisabled();
        }

        private static Mesh CreateMesh(GameObject owner, string name, params Material[] materials)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            owner.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        // İndekslerin ilk parçası birinci, kalanı ikinci materyalle çizilir.
        private void Upload(Mesh mesh, MeshBuffer buffer, int firstPartIndexCount)
        {
            mesh.Clear();
            mesh.SetVertexBufferParams(buffer.VertexCount, VertexLayout);
            mesh.SetVertexBufferData(buffer.Vertices, 0, 0, buffer.VertexCount, 0, UploadFlags);
            mesh.SetIndexBufferParams(buffer.IndexCount, IndexFormat.UInt32);
            mesh.SetIndexBufferData(buffer.Indices, 0, 0, buffer.IndexCount, UploadFlags);

            // Sınırları köşelerden hesaplatmak yerine chunk'ın bilinen kutusu verilir.
            bool hasSecondPart = firstPartIndexCount < buffer.IndexCount;
            mesh.subMeshCount = hasSecondPart ? 2 : 1;
            SetSubMesh(mesh, 0, 0, firstPartIndexCount, buffer.VertexCount);
            if (hasSecondPart)
            {
                SetSubMesh(mesh, 1, firstPartIndexCount, buffer.IndexCount - firstPartIndexCount, buffer.VertexCount);
            }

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
