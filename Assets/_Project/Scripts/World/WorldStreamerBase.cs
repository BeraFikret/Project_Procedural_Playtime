using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>İki akış hattının (Legacy ve Structures) dışarıya ortak yüzü.</summary>
    public abstract class WorldStreamerBase : MonoBehaviour
    {
        protected const string GroundLayerName = "Ground";

        // Oyuncu kapsülünün merkezi, durduğu zeminden bu kadar yukarıdadır (bkz. DESIGN.md, spawn).
        protected const float TargetHeightAboveFloor = 1.1f;

        /// <summary>Yatay yükleme yarıçapı (chunk).</summary>
        public abstract int LoadRadius { get; }

        /// <summary>Chunk'ın yatay kenarının uzunluğu (metre).</summary>
        public abstract float ChunkWorldSize { get; }

        /// <summary>Sisin tamamen kapattığı uzaklık (metre); varsayılanı yükleme yarıçapının dörtte üçü.</summary>
        public virtual float FogEndMeters => 0.75f * LoadRadius * ChunkWorldSize;

        /// <summary>Sisin başladığı uzaklık (metre).</summary>
        public virtual float FogStartMeters => FogEndMeters * 0.3f;

        /// <summary>Objeyi taşır; Rigidbody'si varsa hızını da sıfırlar.</summary>
        protected static void Move(Transform moved, Vector3 position)
        {
            moved.position = position;
            if (!moved.TryGetComponent(out Rigidbody body)) return;

            body.position = position;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        protected int FindGroundLayer()
        {
            int layer = LayerMask.NameToLayer(GroundLayerName);
            if (layer >= 0) return layer;

            Debug.LogError($"{GetType().Name}: \"{GroundLayerName}\" layer'ı yok; zemin Default layer'a konacak.", this);
            return 0;
        }
    }
}
