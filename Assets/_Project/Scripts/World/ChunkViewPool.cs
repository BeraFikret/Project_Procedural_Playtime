using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Pooling;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// ChunkView havuzu. Görünümler mesh ve collider'larıyla birlikte saklanır; sayaçlar, ısınmadan
    /// sonra yeni bir şey yaratılmadığını görmeye yarar.
    /// </summary>
    public sealed class ChunkViewPool
    {
        private readonly SimplePool<ChunkView> pool;

        // Yaşayan bütün görünümler; kapanışta mesh'leri yok etmek için.
        private readonly List<ChunkView> alive = new List<ChunkView>();

        /// <summary>Her chunk mesh'ini içine alan yerel kutu (rampa aşağı iner, hacim yukarı uzar).</summary>
        internal Bounds MeshBounds { get; }

        public long ViewsCreated => pool.Created;
        public long ViewsReused => pool.Reused;
        public int ActiveViewCount => pool.ActiveCount;
        public int InactiveViewCount => pool.InactiveCount;

        /// <summary>Boştakiler dahil, var olan görünüm sayısı.</summary>
        public int AliveViewCount => alive.Count;

        public long MeshesCreated => pool.Created * ChunkView.MeshesPerView;
        public int ActiveMeshCount => pool.ActiveCount * ChunkView.MeshesPerView;

        /// <summary>Bugüne kadar eklenen collider bileşeni sayısı.</summary>
        public long CollidersCreated { get; private set; }

        /// <summary>Şu an açık olan collider sayısı.</summary>
        public int ActiveColliderCount { get; private set; }

        public ChunkViewPool(
            WorldSettings settings, Transform parent,
            Material wallMaterial, Material floorMaterial, Material ceilingMaterial, Material topCeilingMaterial,
            int groundLayer, int maxRetained)
        {
            float side = (float)settings.ChunkWorldSizeMeters;
            float margin = (float)settings.WallThicknessMeters;
            var bounds = new Bounds();
            bounds.SetMinMax(
                new Vector3(-margin, -(float)settings.LevelHeightMeters, -margin),
                new Vector3(
                    side + margin, (float)(settings.MaxVolumeLevelSpan * settings.LevelHeightMeters), side + margin));
            MeshBounds = bounds;

            pool = new SimplePool<ChunkView>(
                () =>
                {
                    var view = new ChunkView(
                        this, parent, wallMaterial, floorMaterial, ceilingMaterial, topCeilingMaterial, groundLayer);
                    alive.Add(view);
                    return view;
                },
                null, null,
                view =>
                {
                    alive.Remove(view);
                    view.Destroy();
                },
                maxRetained);
        }

        public ChunkView Get() => pool.Get();

        public void Release(ChunkView view) => pool.Release(view);

        /// <summary>Bütün görünümleri ve mesh'lerini yok eder; havuz bundan sonra kullanılmaz.</summary>
        public void DestroyAll()
        {
            foreach (ChunkView view in alive) view.Destroy();
            alive.Clear();
        }

        internal void OnColliderCreated() => CollidersCreated++;

        internal void OnColliderEnabled() => ActiveColliderCount++;

        internal void OnColliderDisabled() => ActiveColliderCount--;
    }
}
