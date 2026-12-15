using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Chunk kurarken kullanılan dört havuz: chunk kökü, duvar, zemin ve tavan.</summary>
    public sealed class ChunkObjectPools
    {
        /// <summary>Sahnedeki chunk köklerinin üst objesi.</summary>
        public Transform ChunkRoot { get; }

        public GameObjectPool Roots { get; }
        public GameObjectPool Walls { get; }
        public GameObjectPool Floors { get; }
        public GameObjectPool Ceilings { get; }

        /// <param name="chunkRoot">Sahnedeki chunk'ların toplanacağı kök.</param>
        /// <param name="poolRoot">Şablonların ve boştaki objelerin duracağı kök.</param>
        /// <param name="maxRetainedPerChunkPiece">Boşta tutulacak en fazla kök/zemin/tavan sayısı.</param>
        public ChunkObjectPools(
            Transform chunkRoot, Transform poolRoot,
            Material wallMaterial, Material floorMaterial, Material ceilingMaterial,
            int floorLayer, int wallMaxRetained, int maxRetainedPerChunkPiece)
        {
            ChunkRoot = chunkRoot;

            var rootTemplate = new GameObject("Chunk");
            rootTemplate.SetActive(false);
            rootTemplate.transform.SetParent(poolRoot, false);

            Roots = new GameObjectPool(rootTemplate, poolRoot, maxRetainedPerChunkPiece);
            Walls = new GameObjectPool(
                CreateBoxTemplate("Wall", poolRoot, wallMaterial, 0), poolRoot, wallMaxRetained);
            Floors = new GameObjectPool(
                CreateBoxTemplate("Floor", poolRoot, floorMaterial, floorLayer), poolRoot, maxRetainedPerChunkPiece);
            Ceilings = new GameObjectPool(
                CreateBoxTemplate("Ceiling", poolRoot, ceilingMaterial, 0), poolRoot, maxRetainedPerChunkPiece);
        }

        private static GameObject CreateBoxTemplate(string name, Transform parent, Material material, int layer)
        {
            // Cube, MeshRenderer ve BoxCollider ile birlikte gelir.
            GameObject template = GameObject.CreatePrimitive(PrimitiveType.Cube);
            template.SetActive(false);
            template.name = name;
            template.layer = layer;
            template.transform.SetParent(parent, false);

            var renderer = template.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (material != null) renderer.sharedMaterial = material;

            return template;
        }
    }
}
