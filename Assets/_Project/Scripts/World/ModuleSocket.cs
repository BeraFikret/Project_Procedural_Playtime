using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Modül prefab'ında bir açıklık (kapı, vent, kapak ...). Nesneyi odanın İÇ yüzüne koy: duvarda açıklığın alt
    /// kenarının ortasına (zeminde y = 0), zeminde/tavanda deliğin ortasına. Mavi ok (ileri, +Z) odanın DIŞINA
    /// bakmalı. Bake, soketi duvar kalınlığı kadar dış yüze taşır.
    /// </summary>
    public sealed class ModuleSocket : MonoBehaviour
    {
        [Tooltip("Soket türü: door, vent, hatch, window, open (SocketTypeCatalog).")]
        [SerializeField] private string socketType = SocketTypeCatalog.Door;

        [Tooltip("Genişlik (cm). 0 ise türün standardı (kapı 180, vent 100). Zemin/tavanda modülün X'i boyunca.")]
        [SerializeField] private int widthCm;

        [Tooltip("Yükseklik (cm). 0 ise türün standardı (kapı 240, vent 100). Zemin/tavanda modülün Z'si boyunca.")]
        [SerializeField] private int heightCm;

        [Tooltip("Etiketler: boşsa her sokete uyar; doluysa karşı tarafta ortak bir etiket olmalı.")]
        [SerializeField] private string[] tags = new string[0];

        public string SocketType => socketType;
        public IReadOnlyList<string> Tags => tags;

        public void Configure(string type, int width = 0, int height = 0, string[] socketTags = null)
        {
            socketType = type;
            widthCm = width;
            heightCm = height;
            tags = socketTags ?? new string[0];
        }

        /// <summary>Ölçü (cm); 0 verilmişse türün standardı.</summary>
        public void GetSize(SocketTypeCatalog catalog, out int width, out int height)
        {
            width = widthCm;
            height = heightCm;
            if ((width > 0 && height > 0) || catalog == null || !catalog.TryGet(socketType, out SocketTypeDefinition type)) return;

            if (width <= 0) width = type.DefaultWidth;
            if (height <= 0) height = type.DefaultHeight;
        }

        private void OnDrawGizmos()
        {
            GetSize(SocketTypeCatalog.Default, out int w, out int h);
            bool known = SocketTypeCatalog.Default.TryGet(socketType, out SocketTypeDefinition type);
            bool horizontal = known && type.IsHorizontal;
            Gizmos.color = !known ? Color.red : socketType == SocketTypeCatalog.Door ? new Color(0.2f, 0.9f, 0.3f)
                : horizontal ? new Color(1f, 0.6f, 0.1f) : new Color(0.2f, 0.7f, 1f);
            Matrix4x4 old = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            float width = w / 100f, height = h / 100f;
            if (horizontal)
            {
                // Delik: ileri yöne dik düzlemde, ortası pivotta.
                Gizmos.DrawWireCube(Vector3.zero, new Vector3(width, height, 0.02f));
            }
            else
            {
                Gizmos.DrawWireCube(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, 0.02f));
            }

            Gizmos.DrawLine(Vector3.zero, Vector3.forward * 0.6f);
            Gizmos.DrawWireSphere(Vector3.forward * 0.6f, 0.05f);
            Gizmos.matrix = old;
#if UNITY_EDITOR
            UnityEditor.Handles.Label(transform.position + Vector3.up * 0.2f, $"{name} ({socketType} {w}x{h})");
#endif
        }
    }
}
