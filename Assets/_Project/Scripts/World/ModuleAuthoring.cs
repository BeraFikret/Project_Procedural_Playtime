using System.Collections.Generic;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Hazır oda prefab'ının kökü. Pivot (bu nesne) odanın iç zemininde; +Y yukarı, +Z kuzey. Duvarları, zemini ve
    /// tavanı motor kurar (0.25 m duvar); prefab'ın içeriği (mobilya, dekor) onların içinde durur. Soketler
    /// ModuleSocket, yapay zekâ düğümleri ModuleAiNode, mobilya yuvaları ModuleFurnitureSlot çocuklarıdır.
    /// Inspector'daki "Bake Module" düğmesi doğrular ve ModuleAsset üretir.
    /// </summary>
    public sealed class ModuleAuthoring : MonoBehaviour
    {
        [Tooltip("Kararlı kimlik (ör. lab_corner_office). Değişirse dünyadaki yerleşimler değişir.")]
        [SerializeField] private string moduleId = "";

        [SerializeField] private List<ModuleBoxAuthoring> boxes = new List<ModuleBoxAuthoring>
        {
            new ModuleBoxAuthoring(new Vector3(0f, 1.5f, 0f), new Vector3(5.5f, 3f, 5.5f)),
        };

        [Tooltip("Tesisteki rolü: oda (tek kapı; destekli oda iki kapı), destek, merkez …")]
        [SerializeField] private ModuleRole role = ModuleRole.Oda;

        [Tooltip("Ek etiketler. Alan etiketi (alan:…) Bake'te klasörden (Prefabs/Alanlar/<Alan>/) yazılır.")]
        [SerializeField] private string[] tags = new string[0];

        [Tooltip("Derinliğe göre ağırlık; boşsa her derinlikte 1.")]
        [SerializeField] private List<ModuleDepthKey> depthCurve = new List<ModuleDepthKey>();

        [Tooltip("Bir sektörde (eski dünyada sitede) en çok kaç kez yerleşir.")]
        [SerializeField] private int maxPerSite = 1;

        public string ModuleId => moduleId;
        public IReadOnlyList<ModuleBoxAuthoring> Boxes => boxes;
        public IReadOnlyList<string> Tags => tags;
        public ModuleRole Role => role;
        public IReadOnlyList<ModuleDepthKey> DepthCurve => depthCurve;
        public int MaxPerSite => maxPerSite;

        public void Configure(string id, IEnumerable<ModuleBoxAuthoring> volume, string[] moduleTags = null, int perSite = 1,
            IEnumerable<ModuleDepthKey> curve = null, ModuleRole moduleRole = ModuleRole.Oda)
        {
            role = moduleRole;
            moduleId = id;
            boxes = new List<ModuleBoxAuthoring>(volume);
            tags = moduleTags ?? new string[0];
            maxPerSite = perSite;
            depthCurve = curve != null ? new List<ModuleDepthKey>(curve) : new List<ModuleDepthKey>();
        }

        private void OnDrawGizmos()
        {
            Matrix4x4 old = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            foreach (ModuleBoxAuthoring box in boxes)
            {
                // İç hacim beyaz, motorun kuracağı dış sınır (duvar, döşeme, tavan) gri.
                Gizmos.color = Color.white;
                Gizmos.DrawWireCube(box.center, box.size);
                Gizmos.color = new Color(0.5f, 0.5f, 0.5f, 0.6f);
                Vector3 outer = box.size + new Vector3(0.5f, 0.75f, 0.5f);
                Gizmos.DrawWireCube(box.center + new Vector3(0f, -0.125f, 0f), outer);
            }

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(Vector3.zero, Vector3.forward);
            Gizmos.matrix = old;
#if UNITY_EDITOR
            UnityEditor.Handles.Label(transform.position + Vector3.up * 0.1f, string.IsNullOrEmpty(moduleId) ? "(Module Id boş)" : moduleId);
#endif
        }
    }
}
