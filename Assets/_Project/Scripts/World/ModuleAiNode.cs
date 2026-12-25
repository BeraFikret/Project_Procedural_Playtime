using System.Collections.Generic;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Modül prefab'ında yapay zekâ düğümü (devriye, saklanma noktası ...). Odanın içinde, zeminde olmalı.
    /// Links: bu düğümden yürünebilen öbür düğümler (iki yönlü sayılır).
    /// </summary>
    public sealed class ModuleAiNode : MonoBehaviour
    {
        [Tooltip("Düğüm türü (ör. patrol, hide, spawn).")]
        [SerializeField] private string kind = "patrol";

        [SerializeField] private List<ModuleAiNode> links = new List<ModuleAiNode>();

        public string Kind => kind;
        public IReadOnlyList<ModuleAiNode> Links => links;

        public void Configure(string nodeKind, params ModuleAiNode[] linked)
        {
            kind = nodeKind;
            links = new List<ModuleAiNode>(linked);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.9f);
            Gizmos.DrawSphere(transform.position, 0.15f);
            foreach (ModuleAiNode other in links)
            {
                if (other != null) Gizmos.DrawLine(transform.position, other.transform.position);
            }
#if UNITY_EDITOR
            UnityEditor.Handles.Label(transform.position + Vector3.up * 0.3f, $"{name} ({kind})");
#endif
        }
    }
}
