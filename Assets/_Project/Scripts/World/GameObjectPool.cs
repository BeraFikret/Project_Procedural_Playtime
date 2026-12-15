using ProjectProceduralPlaytime.Core.Pooling;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// SimplePool'un GameObject sürümü. Boştaki objeler kapalı halde havuz kökünün altında bekler.
    /// </summary>
    public sealed class GameObjectPool
    {
        private readonly GameObject template;
        private readonly Transform inactiveRoot;
        private readonly SimplePool<GameObject> pool;

        public long Created => pool.Created;
        public long Reused => pool.Reused;
        public long Destroyed => pool.Destroyed;
        public int ActiveCount => pool.ActiveCount;
        public int InactiveCount => pool.InactiveCount;

        /// <param name="template">Kopyalanacak, kapalı (SetActive(false)) örnek obje.</param>
        /// <param name="inactiveRoot">Boştaki objelerin duracağı kök.</param>
        /// <param name="maxRetained">Boşta tutulacak en fazla obje sayısı.</param>
        public GameObjectPool(GameObject template, Transform inactiveRoot, int maxRetained)
        {
            this.template = template;
            this.inactiveRoot = inactiveRoot;
            pool = new SimplePool<GameObject>(CreateInstance, null, Deactivate, Object.Destroy, maxRetained);
        }

        /// <summary>Objeyi verilen yere koyup açar.</summary>
        public GameObject Get(Transform parent, Vector3 position, Vector3 size)
        {
            GameObject instance = pool.Get();
            Transform instanceTransform = instance.transform;
            instanceTransform.SetParent(parent, false);
            instanceTransform.SetPositionAndRotation(position, Quaternion.identity);
            instanceTransform.localScale = size;

            // En son açılır; collider fizik dünyasına doğrudan doğru yerde girer.
            instance.SetActive(true);
            return instance;
        }

        public void Release(GameObject instance) => pool.Release(instance);

        private GameObject CreateInstance()
        {
            GameObject instance = Object.Instantiate(template, inactiveRoot);
            instance.name = template.name; // "(Clone)" eki olmasın.
            return instance;
        }

        private void Deactivate(GameObject instance)
        {
            instance.SetActive(false);
            instance.transform.SetParent(inactiveRoot, false);
        }
    }
}
