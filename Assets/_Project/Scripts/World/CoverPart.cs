using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Kapının bir parçası (çerçeveler ya da bir kanat): gri kutu mesh'i, standart ölçüde kutu collider'ları ve
    /// isteğe bağlı model. Model kapının pivotunda (zemin, açıklığın ortası, dış yüz) durur; öbür odanın çerçevesi
    /// için Y çevresinde yarım tur dönmüş ikinci bir örnek. Modelin collider'ları kapatılır, çarpışma standarttan
    /// gelir. Çerçeveler kapının kök nesnesinde yaşar (ayrı GameObject yok).
    /// </summary>
    internal sealed class CoverPart
    {
        private readonly GameObject gameObject;
        private readonly MeshFilter filter;
        private readonly MeshRenderer renderer;
        private readonly BoxCollider[] colliders;
        private readonly Dictionary<GameObject, GameObject> instances = new Dictionary<GameObject, GameObject>();
        private readonly List<CoverBox> single = new List<CoverBox>(1);
        private readonly Dictionary<GameObject, GameObject> mirrors = new Dictionary<GameObject, GameObject>();
        private readonly bool ownsObject;
        private GameObject shownModel;
        private GameObject shownMirror;
        private int usedColliders;
        private bool shown;

        public CoverPart(string name, Transform parent, Material material, int maxColliders)
            : this(CreateChild(name, parent), material, maxColliders, true)
        {
        }

        /// <summary>Var olan nesnenin üstünde (kapının kökü).</summary>
        public CoverPart(GameObject host, Material material, int maxColliders)
            : this(host, material, maxColliders, false)
        {
        }

        private CoverPart(GameObject host, Material material, int maxColliders, bool ownsObject)
        {
            gameObject = host;
            this.ownsObject = ownsObject;
            filter = gameObject.AddComponent<MeshFilter>();
            renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderingLayerMask = uint.MaxValue; // Gölgesiz lambalar da aydınlatsın (ChunkView3D.LayerOf).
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
                if (!shown) return 0;

                int count = 0;
                for (int i = 0; i < usedColliders; i++) if (colliders[i].enabled) count++;
                return count;
            }
        }

        /// <param name="isDoor">Model ölçeği: kapıda 1.8 × 2.4, vent ve kapakta 1 × 1 standarttır.</param>
        /// <param name="withMirror">Öbür odanın duvarına da modelin yarım tur dönmüş bir örneği konur.</param>
        public void Show(List<CoverBox> boxes, CoverMeshCache meshes, GameObject model, double width, double height, bool isDoor, bool withMirror = false)
        {
            if (boxes.Count == 0)
            {
                Hide();
                return;
            }

            shown = true;
            if (ownsObject) gameObject.SetActive(true);
            renderer.enabled = true;

            // Kendi nesnesi olan parça (kanat) kapının pivotuna döner; kökün yerine dokunulmaz.
            if (ownsObject) gameObject.transform.localPosition = Vector3.zero;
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
            ShowModel(model, width, height, isDoor, withMirror);
        }

        public void ShowSingle(in CoverBox box, CoverMeshCache meshes, GameObject model, double width, double height, bool isDoor)
        {
            single.Clear();
            single.Add(box);
            Show(single, meshes, model, width, height, isDoor);
        }

        public void Hide()
        {
            shown = false;
            for (int i = 0; i < usedColliders; i++) colliders[i].enabled = false;
            usedColliders = 0;
            renderer.enabled = false;
            if (shownModel != null) shownModel.SetActive(false);
            if (shownMirror != null) shownMirror.SetActive(false);
            shownModel = shownMirror = null;
            if (ownsObject) gameObject.SetActive(false);
        }

        /// <summary>Kapalı kanadın collider'ı ortaya doğru bu kadar uzar (iki kanadın arasından ışın sızmasın).</summary>
        public void ExtendCollider(int index, float towardCenter)
        {
            BoxCollider c = colliders[index];
            float sign = c.center.x < 0f ? 1f : -1f;
            c.center += new Vector3(sign * towardCenter * 0.5f, 0f, 0f);
            c.size += new Vector3(towardCenter, 0f, 0f);
        }

        /// <summary>Kanadı X boyunca kaydırır; visible değilse çizilmez ve çarpışmaz.</summary>
        public void SetShift(float shift, bool visible)
        {
            gameObject.transform.localPosition = new Vector3(shift, 0f, 0f);
            for (int i = 0; i < usedColliders; i++) colliders[i].enabled = visible;
            renderer.enabled = visible && shownModel == null;
            if (shownModel != null) shownModel.SetActive(visible);
        }

        private void ShowModel(GameObject model, double width, double height, bool isDoor, bool withMirror)
        {
            if (shownModel != null) shownModel.SetActive(false);
            if (shownMirror != null) shownMirror.SetActive(false);
            shownModel = shownMirror = null;
            renderer.enabled = model == null;
            if (model == null) return;

            var scale = new Vector3(
                (float)(width / (isDoor ? CoverStandard.DoorWidth : CoverStandard.VentSize)),
                (float)(height / (isDoor ? CoverStandard.DoorHeight : CoverStandard.VentSize)), 1f);
            shownModel = Instance(instances, model, Quaternion.identity, scale);
            if (withMirror) shownMirror = Instance(mirrors, model, Quaternion.Euler(0f, 180f, 0f), scale);
        }

        private GameObject Instance(Dictionary<GameObject, GameObject> cache, GameObject model, Quaternion rotation, Vector3 scale)
        {
            if (!cache.TryGetValue(model, out GameObject instance))
            {
                instance = Object.Instantiate(model, gameObject.transform, false);
                foreach (Collider c in instance.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = uint.MaxValue;
                cache.Add(model, instance);
            }

            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = rotation;
            instance.transform.localScale = scale;
            instance.SetActive(true);
            return instance;
        }

        private static GameObject CreateChild(string name, Transform parent)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static Vector3 ToVector(ProjectProceduralPlaytime.Core.Geometry.Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
    }
}
