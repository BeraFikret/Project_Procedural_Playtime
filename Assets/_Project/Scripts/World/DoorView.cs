using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Kayar kapının sahnedeki hali: açıklığı tam dolduran bir kanat ve bakış ışınını yakalayan bir trigger.
    /// Havuzdan yeniden kullanılır; durumu DoorStateStore'dadır, burada yalnızca animasyonu yaşar.
    /// <para>
    /// Kanat, sahibi olan duvarın içinde ve dış yüzle aynı hizada durur: iki oda tam bu düzlemde buluşur,
    /// kapalıyken hangi taraftan bakılırsa bakılsın arkadaki (çizilmeyen) oda görünmez. Açılırken duvarın
    /// içine giriyormuş gibi daralır; düz renkli olduğu için bu, kaymakla aynı görünür.
    /// </para>
    /// </summary>
    public sealed class DoorView
    {
        public const int GameObjectsPerView = 2;
        public const float SlideSeconds = 0.4f;

        private const float LeafThickness = 0.1f;

        // Trigger kanadın iki yüzünden de biraz taşar; ışın önce ona değer.
        private const float TriggerMargin = 0.05f;

        private static readonly Collider[] Overlaps = new Collider[16];

        private readonly GameObject root;
        private readonly Transform leaf;
        private readonly MeshRenderer leafRenderer;
        private readonly BoxCollider leafCollider;
        private readonly BoxCollider trigger;

        private DoorStateStore store;
        private float width;
        private float height;

        // 0 = kapalı, 1 = açık; targetOpenness'e doğru ilerler.
        private float openness;
        private float targetOpenness;

        public CellPortal Portal { get; private set; }
        public ulong DoorId => Portal.DoorId;
        public DoorState State => store.Get(Portal);
        public bool IsMoving => openness != targetOpenness;
        public bool IsClosing => IsMoving && targetOpenness == 0f;

        /// <summary>Kilitli: görünür, açılmaz (M7 soketleri).</summary>
        public bool IsLocked => Portal.IsLockedDoor();

        /// <summary>Kilitliyse nedeni; değilse null.</summary>
        public string LockReason => Portal.Socket.LockReason;

        /// <summary>Geçişi kesen kanat.</summary>
        public BoxCollider LeafCollider => leafCollider;

        /// <summary>Açıklığın tamamını kaplar; kapı açıkken de ona bakılabilsin diye vardır.</summary>
        public BoxCollider Trigger => trigger;

        /// <summary>Açıklığın ortası (dünya).</summary>
        public Vector3 Center => root.transform.TransformPoint(new Vector3(0f, height * 0.5f, 0f));

        /// <summary>Kapının sahibi olan hücreden dışarı bakan yön.</summary>
        public Vector3 Outward => root.transform.forward;

        // DoorViewSet'in "bu planda hâlâ gerekli mi?" işareti.
        internal int Stamp { get; set; }

        internal DoorView(Transform parent, Material material)
        {
            root = new GameObject("Door");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;

            GameObject leafObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leafObject.name = "Leaf";
            leaf = leafObject.transform;
            leaf.SetParent(root.transform, false);
            leafRenderer = leafObject.GetComponent<MeshRenderer>();
            leafRenderer.sharedMaterial = material;
            leafCollider = leafObject.GetComponent<BoxCollider>();
        }

        /// <param name="owner">Kapının sahibi olan hücre (portal.OwnsDoor).</param>
        internal void Place(StructureCell owner, CellPortal portal, DoorStateStore store)
        {
            Portal = portal;
            this.store = store;

            // Yer Core'dan gelir: duvardaki kapı, ek açıklık ya da zemin/tavan kapağı aynı yoldan.
            DoorPlacement.Get(owner, portal, out Vec3 origin, out Vec3 forward, out Vec3 up, out double w, out double h);
            width = (float)w;
            height = (float)h;

            root.transform.SetPositionAndRotation(
                new Vector3((float)origin.X, (float)origin.Y, (float)origin.Z),
                Quaternion.LookRotation(
                    new Vector3((float)forward.X, (float)forward.Y, (float)forward.Z),
                    new Vector3((float)up.X, (float)up.Y, (float)up.Z)));
            trigger.center = new Vector3(0f, height * 0.5f, -LeafThickness * 0.5f);
            trigger.size = new Vector3(width, height, LeafThickness + 2f * TriggerMargin);

            openness = targetOpenness = State == DoorState.Closed ? 0f : 1f;
            ApplyOpenness();
            root.SetActive(true);
        }

        /// <summary>Kapıyı açmaya ya da kapatmaya başlar. Araya biri girmişse kapatmayı reddeder.</summary>
        internal bool TryToggle()
        {
            if (IsLocked) return false;

            if (targetOpenness == 0f)
            {
                targetOpenness = 1f;

                // Görünürlük açılışın başında açılır; aralıktan boşluk görünmez.
                if (State == DoorState.Closed) store.Set(Portal, DoorState.Opening);
                return true;
            }

            if (IsBlocked()) return false;
            targetOpenness = 0f;
            return true;
        }

        internal void Tick(float deltaTime)
        {
            if (!IsMoving) return;

            // Kapanırken araya giren olursa kapı geri açılır.
            if (IsClosing && IsBlocked()) targetOpenness = 1f;

            openness = Mathf.MoveTowards(openness, targetOpenness, deltaTime / SlideSeconds);
            ApplyOpenness();
            if (!IsMoving) CommitState();
        }

        internal void Release()
        {
            // Animasyon yarıdaysa niyet edilen durum kaydedilir.
            if (IsMoving)
            {
                openness = targetOpenness;
                CommitState();
            }

            root.SetActive(false);
        }

        internal void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }

        private void CommitState()
        {
            store.Set(Portal, targetOpenness == 0f ? DoorState.Closed : DoorState.Open);
        }

        // Kanadın kapalıyken duracağı yerde bir Rigidbody (oyuncu) var mı?
        private bool IsBlocked()
        {
            Vector3 center = root.transform.TransformPoint(new Vector3(0f, height * 0.5f, -LeafThickness * 0.5f));
            var halfExtents = new Vector3(width * 0.5f - 0.02f, height * 0.5f - 0.05f, LeafThickness * 0.5f + 0.02f);
            int count = Physics.OverlapBoxNonAlloc(
                center, halfExtents, Overlaps, root.transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (Overlaps[i].attachedRigidbody != null) return true;
            }

            return false;
        }

        // Kanat +x yanındaki pervaza doğru daralır.
        private void ApplyOpenness()
        {
            float open = Mathf.SmoothStep(0f, 1f, openness);
            bool hasLeaf = openness < 1f;
            leafRenderer.enabled = hasLeaf;
            leafCollider.enabled = hasLeaf;
            if (!hasLeaf) return;

            leaf.localPosition = new Vector3(width * 0.5f * open, height * 0.5f, -LeafThickness * 0.5f);
            leaf.localScale = new Vector3(Mathf.Max(width * (1f - open), 0.001f), height, LeafThickness);
        }
    }
}
