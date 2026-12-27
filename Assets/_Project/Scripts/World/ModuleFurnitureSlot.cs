using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Modül prefab'ında adlı mobilya yuvası: pivot yuvanın tabanının ortası, ölçü metre.</summary>
    public sealed class ModuleFurnitureSlot : MonoBehaviour
    {
        [SerializeField] private string slotName = "Desk_Office";
        [SerializeField] private Vector3 size = new Vector3(1f, 1f, 1f);

        public string SlotName => slotName;
        public Vector3 Size => size;

        public void Configure(string name, Vector3 slotSize)
        {
            slotName = name;
            size = slotSize;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.9f, 0.2f);
            Matrix4x4 old = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, size.y * 0.5f, 0f), size);
            Gizmos.matrix = old;
        }
    }
}
