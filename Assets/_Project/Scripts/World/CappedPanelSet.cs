using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Görünürlük sınırındaki açık açıklıkları (arkası MaxPortalHops ya da mesafe yüzünden çizilmeyen) opak, koyu bir
    /// panelle kapatır: oyuncu boşluk (gri perde) görmez. Panel iki odanın duvarlarının değdiği düzlemdedir, collider'ı
    /// yoktur; arkası görünür olunca kalkar. Paneller havuzdan gelir, en çok aynı anda gerekenler kadar yaratılır.
    /// </summary>
    internal sealed class CappedPanelSet
    {
        private const float Thickness = 0.04f;
        private const float Margin = 0.1f;
        private static readonly Color Dark = new Color(0.02f, 0.02f, 0.02f, 1f);

        private readonly Transform root;
        private readonly Material material;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly List<GameObject> panels = new List<GameObject>();
        private Mesh cube;
        private int used;

        public CappedPanelSet(Transform root, Material material)
        {
            this.root = root;
            this.material = material;
            block.SetColor("_BaseColor", Dark);
            block.SetColor("_Color", Dark);
        }

        /// <summary>Şu an gösterilen panel sayısı.</summary>
        public int ActiveCount => used;

        /// <summary>Yaratılmış panel nesnesi sayısı.</summary>
        public int AliveCount => panels.Count;

        /// <summary>Sınırdaki açıklıklardan görüş geçirenleri (açık kapı, pencere, açık kenar) kapatır.</summary>
        public void Sync(List<CappedPortal> capped, DoorStateStore doors)
        {
            int count = 0;
            for (int i = 0; i < capped.Count; i++)
            {
                CellPortal portal = capped[i].Portal;
                if (portal.Kind == EdgeState.Door && doors.Get(portal) == DoorState.Closed) continue;

                DoorPlacement.Get(capped[i].Cell, portal, out Vec3 origin, out Vec3 forward, out Vec3 up, out double w, out double h);
                GameObject panel = count < panels.Count ? panels[count] : Create();
                count++;
                Vector3 f = ToVector(forward), u = ToVector(up);
                panel.transform.SetPositionAndRotation(ToVector(origin) + u * (float)(h * 0.5), Quaternion.LookRotation(f, u));
                panel.transform.localScale = new Vector3((float)w + Margin, (float)h + Margin, Thickness);
                if (!panel.activeSelf) panel.SetActive(true);
            }

            for (int i = count; i < used; i++) panels[i].SetActive(false);
            used = count;
        }

        public void Destroy()
        {
            foreach (GameObject panel in panels) Object.Destroy(panel);
            panels.Clear();
            if (cube != null) Object.Destroy(cube);
            used = 0;
        }

        private GameObject Create()
        {
            if (cube == null) cube = CreateCube();

            var panel = new GameObject("CappedPanel");
            panel.transform.SetParent(root, false);
            panel.AddComponent<MeshFilter>().sharedMesh = cube;
            var renderer = panel.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.SetPropertyBlock(block);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            panels.Add(panel);
            return panel;
        }

        // Birim küp (merkez orijinde), düz normallerle.
        private static Mesh CreateCube()
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 n in axes)
            {
                Vector3 a = n.y != 0f ? Vector3.right : Vector3.up;
                Vector3 b = Vector3.Cross(n, a);
                int start = vertices.Count;
                vertices.Add((n - a - b) * 0.5f);
                vertices.Add((n - a + b) * 0.5f);
                vertices.Add((n + a + b) * 0.5f);
                vertices.Add((n + a - b) * 0.5f);
                for (int k = 0; k < 4; k++) normals.Add(n);
                // İki sarım da: hangi yönden bakılırsa bakılsın opak.
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }

            var mesh = new Mesh { name = "CappedPanelCube" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 ToVector(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
    }
}
