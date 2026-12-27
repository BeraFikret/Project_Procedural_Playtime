using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Kapının (ya da vent/kapak) sahnedeki hali, kapı model standardına göre (CoverStandard): iki odanın
    /// duvarında birer çerçeve, yalnızca sahibin tarafında kanatlar (kapıda iki, vent ve kapakta bir) ve bakış
    /// ışınını yakalayan bir trigger. Havuzdan yeniden kullanılır; durumu DoorStateStore'dadır, burada yalnızca
    /// animasyonu yaşar.
    /// <para>
    /// Görsel DoorModelSet'teki modellerden gelir; boşsa aynı ölçülerde gri kutular. Çarpışma her zaman
    /// standardın kutularıdır, modelin kendi collider'ları kapatılır. Kanatlar daralmaz, kendi yanlarına kayar;
    /// tamamen açıkken duvarın içindedir ve çarpışmaları kapanır.
    /// </para>
    /// </summary>
    public sealed class DoorView
    {
        /// <summary>Kök (iki çerçeve ve trigger onda) ve iki kanat.</summary>
        public const int GameObjectsPerView = 3;

        // Kapalı kanatların collider'ı ortada üst üste biner: tam ortadan atılan ışın aradan sızmaz.
        private const float SeamOverlap = 0.01f;

        public const float SlideSeconds = 0.4f;

        // Trigger açıklığı iki yüzden de biraz taşar; ışın önce ona değer.
        private const float TriggerMargin = 0.05f;

        private static readonly Collider[] Overlaps = new Collider[16];
        private static readonly List<CoverBox> Boxes = new List<CoverBox>();

        private readonly GameObject root;
        private readonly BoxCollider trigger;
        private readonly CoverPart frames;
        private readonly List<CoverBox> frameBoxes = new List<CoverBox>();
        private readonly CoverPart[] leaves = new CoverPart[2];
        private readonly CoverMeshCache meshes;
        private readonly DoorModelSet models;

        private DoorStateStore store;
        private IDoorLocks locks;
        private CoverStyle style;
        private float width;
        private float height;
        private int leafCount;

        // 0 = kapalı, 1 = açık; targetOpenness'e doğru ilerler.
        private float openness;
        private float targetOpenness;

        public CellPortal Portal { get; private set; }

        /// <summary>Kapının sahibi olan hücre.</summary>
        public StructureCell Owner { get; private set; }
        public ulong DoorId => Portal.DoorId;
        public DoorState State => store.Get(Portal);
        public bool IsMoving => openness != targetOpenness;
        public bool IsClosing => IsMoving && targetOpenness == 0f;

        /// <summary>Kilitli: görünür, açılmaz. M8: kilit yalnızca açma denemesinde doğar (denenmemiş kapı kilitli değil).</summary>
        public bool IsLocked => locks != null ? locks.IsLocked(Portal, out _) : Portal.IsLockedDoor();

        /// <summary>Kilitliyse nedeni; değilse null.</summary>
        public string LockReason
        {
            get
            {
                if (locks != null) return locks.IsLocked(Portal, out string reason) ? reason : null;
                return Portal.IsLockedDoor() ? Portal.Socket.LockReason : null;
            }
        }

        /// <summary>Kapağın biçimi (çift kanat, tek kapak).</summary>
        public CoverStyle Style => style;

        /// <summary>Geçişi kesen ilk kanat (kapıda sol, vent ve kapakta tek kapak).</summary>
        public BoxCollider LeafCollider => leaves[0].Collider(0);

        /// <summary>İkinci kanat; tek kapakta null.</summary>
        public BoxCollider SecondLeafCollider => leafCount > 1 ? leaves[1].Collider(0) : null;

        /// <summary>Açıklığın tamamını kaplar; kapı açıkken de ona bakılabilsin diye vardır.</summary>
        public BoxCollider Trigger => trigger;

        /// <summary>Kanatlar dahil bütün collider'lar (bakış ve kayıt için).</summary>
        internal IEnumerable<Collider> AllColliders()
        {
            yield return trigger;
            foreach (Collider c in frames.Colliders()) yield return c;
            foreach (CoverPart leaf in leaves) foreach (Collider c in leaf.Colliders()) yield return c;
        }

        /// <summary>Açık collider sayısı.</summary>
        public int ActiveColliderCount
        {
            get
            {
                int count = trigger.enabled ? 1 : 0;
                count += frames.ActiveColliderCount;
                for (int i = 0; i < leafCount; i++) count += leaves[i].ActiveColliderCount;
                return count;
            }
        }

        /// <summary>Açıklığın ortası (dünya).</summary>
        public Vector3 Center => root.transform.TransformPoint(new Vector3(0f, height * 0.5f, 0f));

        /// <summary>Kapının sahibi olan hücreden dışarı bakan yön.</summary>
        public Vector3 Outward => root.transform.forward;

        /// <summary>Açıklığın genişliği ve yüksekliği (metre; büyük kapıda 6 × 5).</summary>
        public float Width => width;
        public float Height => height;

        // DoorViewSet'in "bu planda hâlâ gerekli mi?" işareti.
        internal int Stamp { get; set; }

        internal DoorView(Transform parent, Material material, CoverMeshCache meshes, DoorModelSet models)
        {
            this.meshes = meshes;
            this.models = models;
            root = new GameObject("Door");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;

            frames = new CoverPart(root, material, 8);
            leaves[0] = new CoverPart("Leaf_L", root.transform, material, 1);
            leaves[1] = new CoverPart("Leaf_R", root.transform, material, 1);
        }

        /// <summary>Sahibin yenilenmiş nesnesini tutar (aynı kapı, aynı yer); yeniden yerleştirmez.</summary>
        internal void Rebind(StructureCell owner, CellPortal portal)
        {
            Owner = owner;
            Portal = portal;
        }

        /// <param name="owner">Kapının sahibi olan hücre (portal.OwnsDoor).</param>
        /// <param name="partnerDepth">Öbür hücrenin duvar kalınlığı (metre); öbür taraf yoksa 0 (çerçeve yok).</param>
        internal void Place(StructureCell owner, CellPortal portal, DoorStateStore store, double partnerDepth, IDoorLocks locks = null)
        {
            Portal = portal;
            Owner = owner;
            this.store = store;
            this.locks = locks;

            // Yer Core'dan gelir: duvardaki kapı, ek açıklık ya da zemin/tavan kapağı aynı yoldan.
            DoorPlacement.Get(owner, portal, out Vec3 origin, out Vec3 forward, out Vec3 up, out double w, out double h);
            style = DoorPlacement.CoverOf(owner, portal);
            if (style == CoverStyle.None) style = CoverStyle.SlidingSingle;
            width = (float)w;
            height = (float)h;

            root.transform.SetPositionAndRotation(
                new Vector3((float)origin.X, (float)origin.Y, (float)origin.Z),
                Quaternion.LookRotation(
                    new Vector3((float)forward.X, (float)forward.Y, (float)forward.Z),
                    new Vector3((float)up.X, (float)up.Y, (float)up.Z)));
            float depth = (float)CoverStandard.FrameFar;
            trigger.center = new Vector3(0f, height * 0.5f, 0f);
            trigger.size = new Vector3(width, height, 2f * (depth + TriggerMargin));

            bool isDoor = style == CoverStyle.SlidingPair;
            // Sahibin ve öbür odanın çerçevesi tek mesh'te, kökün üstünde.
            CoverStandard.FrameBoxes(style, w, h, DoorPlacement.Depth(owner, portal), false, frameBoxes);
            CoverStandard.FrameBoxes(style, w, h, partnerDepth, true, Boxes);
            bool hasPartner = Boxes.Count > 0;
            frameBoxes.AddRange(Boxes);
            frames.Show(frameBoxes, meshes, isDoor ? models?.DoorFrame : models?.VentFrame, w, h, isDoor, hasPartner);

            CoverStandard.LeafBoxes(style, w, h, Boxes);
            leafCount = Boxes.Count;
            for (int i = 0; i < leaves.Length; i++)
            {
                if (i >= leafCount)
                {
                    leaves[i].Hide();
                    continue;
                }

                GameObject model = isDoor ? (i == 0 ? models?.DoorLeafLeft : models?.DoorLeafRight) : models?.VentCover;
                leaves[i].ShowSingle(Boxes[i], meshes, model, w, h, isDoor);
                if (leafCount > 1) leaves[i].ExtendCollider(0, SeamOverlap * 0.5f);
            }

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

        // Kanatların kapalıyken duracağı yerde bir Rigidbody (oyuncu) var mı?
        private bool IsBlocked()
        {
            Vector3 center = root.transform.TransformPoint(new Vector3(0f, height * 0.5f, -(float)CoverStandard.LeafThickness * 0.5f));
            var halfExtents = new Vector3(width * 0.5f - 0.02f, height * 0.5f - 0.05f, (float)CoverStandard.LeafThickness * 0.5f + 0.02f);
            int count = Physics.OverlapBoxNonAlloc(
                center, halfExtents, Overlaps, root.transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (Overlaps[i].attachedRigidbody != null) return true;
            }

            return false;
        }

        // Kanatlar kendi yanlarına kayar (daralmaz); tamamen açıkken duvarın içindedir, çizilmez ve çarpışmaz.
        private void ApplyOpenness()
        {
            float open = Mathf.SmoothStep(0f, 1f, openness);
            bool visible = openness < 1f;
            for (int i = 0; i < leafCount; i++)
            {
                float shift = (float)CoverStandard.LeafShift(style, width, i, open);
                leaves[i].SetShift(shift, visible);
            }
        }
    }
}
