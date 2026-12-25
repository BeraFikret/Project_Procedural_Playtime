using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Kapının bir parçası (çerçeve ya da kanat): gri kutu mesh'i, standart ölçüde kutu collider'ları ve isteğe bağlı
    /// model. Model kökün yerel çerçevesinde, pivotu kapının pivotunda (zemin, açıklığın ortası, dış yüz) durur;
    /// collider'ları kapatılır, çarpışma standarttan gelir.
    /// </summary>
    internal sealed class CoverPart
    {
        private readonly GameObject gameObject;
        private readonly MeshFilter filter;
        private readonly MeshRenderer renderer;
        private readonly BoxCollider[] colliders;
        private readonly Dictionary<GameObject, GameObject> instances = new Dictionary<GameObject, GameObject>();
        private readonly List<CoverBox> single = new List<CoverBox>(1);
        private GameObject shownModel;
        private int usedColliders;

        public CoverPart(string name, Transform parent, Material material, int maxColliders)
        {
            gameObject = new GameObject(name);
            gameObject.transform.SetParent(parent, false);
            filter = gameObject.AddComponent<MeshFilter>();
            renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            colliders = new BoxCollider[maxColliders];
            for (int i = 0; i < maxColliders; i++) colliders[i] = gameObject.AddComponent<BoxCollider>();
        }

        public BoxCollider Collider(int index) => colliders[index];

        public IEnumerable<Collider> Colliders()
        {
            foreach (BoxCollider c in colliders) yield return c;
        }

        public int ActiveColliderCount
        {
            get
            {
                if (!gameObject.activeSelf) return 0;

                int count = 0;
                for (int i = 0; i < usedColliders; i++) if (colliders[i].enabled) count++;
                return count;
            }
        }

        /// <param name="isDoor">Model ölçeği: kapıda 1.8 × 2.4, vent ve kapakta 1 × 1 standarttır.</param>
        /// <param name="mirrored">Öbür odanın duvarında: model Y çevresinde yarım tur döner.</param>
        public void Show(List<CoverBox> boxes, CoverMeshCache meshes, GameObject model, double width, double height, bool isDoor, bool mirrored = false)
        {
            if (boxes.Count == 0)
            {
                Hide();
                return;
            }

            gameObject.SetActive(true);
            gameObject.transform.localPosition = Vector3.zero;
            usedColliders = Mathf.Min(boxes.Count, colliders.Length);
            for (int i = 0; i < colliders.Length; i++)
            {
                bool used = i < usedColliders;
                colliders[i].enabled = used;
                if (!used) continue;

                colliders[i].center = ToVector(boxes[i].Center);
                colliders[i].size = ToVector(boxes[i].Size);
            }

            filter.sharedMesh = meshes.Get(boxes);
            ShowModel(model, width, height, isDoor, mirrored);
        }

        public void ShowSingle(in CoverBox box, CoverMeshCache meshes, GameObject model, double width, double height, bool isDoor)
        {
            single.Clear();
            single.Add(box);
            Show(single, meshes, model, width, height, isDoor);
        }

        public void Hide()
        {
            usedColliders = 0;
            gameObject.SetActive(false);
        }

        /// <summary>Kanadı X boyunca kaydırır; visible değilse çizilmez ve çarpışmaz.</summary>
        public void SetShift(float shift, bool visible)
        {
            gameObject.transform.localPosition = new Vector3(shift, 0f, 0f);
            for (int i = 0; i < usedColliders; i++) colliders[i].enabled = visible;
            renderer.enabled = visible && shownModel == null;
            if (shownModel != null) shownModel.SetActive(visible);
        }

        private void ShowModel(GameObject model, double width, double height, bool isDoor, bool mirrored)
        {
            if (shownModel != null) shownModel.SetActive(false);
            shownModel = null;
            renderer.enabled = model == null;
            if (model == null) return;

            if (!instances.TryGetValue(model, out GameObject instance))
            {
                instance = Object.Instantiate(model, gameObject.transform, false);
                foreach (Collider c in instance.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                instances.Add(model, instance);
            }

            double standardWidth = isDoor ? CoverStandard.DoorWidth : CoverStandard.VentSize;
            double standardHeight = isDoor ? CoverStandard.DoorHeight : CoverStandard.VentSize;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = mirrored ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            instance.transform.localScale = new Vector3((float)(width / standardWidth), (float)(height / standardHeight), 1f);
            instance.SetActive(true);
            shownModel = instance;
        }

        private static Vector3 ToVector(ProjectProceduralPlaytime.Core.Geometry.Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
    }
}
