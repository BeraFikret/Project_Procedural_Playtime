using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Sites;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Serbest uçuş (noclip), yalnızca Editor ve Development build'de. V aç/kapa. N ve Shift+N noclip kapalıyken de
    /// çalışır: önce noclip'i açar, sonra ışınlar. Shift+N çalışırken (kayıtta kapı açması birkaç kare sürebilir) ekranda kısa
    /// bir yazı gösterir; iş bir sonraki karede yapılır ki yazı önce görünsün. WASD bakış yönünde uçar,
    /// Space yukarı, Ctrl yavaş, Shift hızlı; fare tekerleği temel hızı değiştirir (5-300 m/sn).
    /// <para>
    /// Açıkken çarpışma, yerçekimi ve düşme güvenliği kapalıdır; hareket bileşeni (CharacterMovement) geçici
    /// olarak devre dışıdır, bakış (PlayerLook) açık kalır. B, portal süzgecini açar/kapar (açılışta kapalıdır:
    /// yükleme kutusundaki bütün hücreler görünür). N, sıradaki dolgu tipinin (köprüler → merdiven labirenti →
    /// merkez kule → boş) en yakın şaftının tepesine ışınlar; tesis yerleşiminde en yakın taşıyıcı ayağa (kuruluysa en
    /// üst kapısının sahanlığına, yalnızca planlıysa yaklaşma galerisinde büyük kapının önüne). Shift+N, kurulu ayak
    /// yoksa kayıtta kapı açarak (oyuncu gezmiş gibi, 250'şer, en çok 2000) bir ayak kurulana kadar büyütür; bu dünyayı
    /// değiştirir, yalnızca deneme içindir. K koridor kitini açıp kapatır. Kapanınca hız sıfırlanır, hepsi eski haline döner.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public class NoclipController : MonoBehaviour
    {
        public const float MinBaseSpeed = 5f;
        public const float MaxBaseSpeed = 300f;

        /// <summary>N'nin aradığı en uzak site halkası.</summary>
        public const int LayoutSearchRadius = 12;

        /// <summary>Shift+N'nin bir seferde ve en çok açtığı kapı.</summary>
        public const int GrowBatch = 250;
        public const int GrowLimit = 2000;

        [Tooltip("Bakış yönü (oyuncunun kamerası).")]
        [SerializeField] private Transform view;
        [Tooltip("Noclip açıkken kapatılacak hareket bileşeni (CharacterMovement).")]
        [SerializeField] private Behaviour movement;
        [Tooltip("Yapı hattı; boşsa düşme güvenliği ve görünürlük değişmez.")]
        [SerializeField] private ChunkStreamer3D structureStreamer;
        [SerializeField] private float baseSpeed = 20f;
        [SerializeField] private float fastMultiplier = 4f;
        [SerializeField] private float slowMultiplier = 0.25f;
        [Tooltip("Tekerleğin bir çentiğinde temel hızın çarpanı.")]
        [SerializeField] private float wheelFactor = 1.25f;

        private Rigidbody body;
        private bool wasKinematic;
        private bool hadCollisions;
        private bool movementWasEnabled;
        private Vector3 velocity;

        // Testler için klavye yerine verilen giriş.
        private bool hasSimulatedInput;
        private Vector3 simulatedMove;
        private bool simulatedSlow;
        private bool simulatedFast;

        // Shift+N: yazı bu karede görünür, iş sonraki karede yapılır.
        private bool growPending;
        private string message = string.Empty;
        private float messageUntil;

        public bool IsActive { get; private set; }

        /// <summary>Tekerlekle değişen temel hız (m/sn).</summary>
        public float BaseSpeed => baseSpeed;

        /// <summary>Şu anki uçuş hızı (m/sn).</summary>
        public float CurrentSpeed => velocity.magnitude;

        /// <summary>Ekrandaki kısa yazı (boşsa yok; testler ve HUD).</summary>
        public string Message => Time.unscaledTime < messageUntil ? message : string.Empty;

        /// <summary>
        /// N tuşunun işi: noclip kapalıysa açar, sonra ışınlar. grow (Shift+N): yazı hemen görünür, ayak kurma ve
        /// ışınlama bir sonraki karede yapılır.
        /// </summary>
        public void PressJump(bool grow)
        {
            if (!enabled) return;
            if (!IsActive) SetActive(true);

            if (grow)
            {
                growPending = true;
                Show("Shift+N: taşıyıcı ayak aranıyor, gerekirse kayıtta kapılar açılıyor...", 30f);
                return;
            }

            JumpToNextLayout(out _);
        }

        private void Show(string text, float seconds)
        {
            message = text;
            messageUntil = Time.unscaledTime + seconds;
        }

        /// <summary>Referansları koddan verir (sahne kurulum script'i ve testler için).</summary>
        public void Configure(Transform view, Behaviour movement, ChunkStreamer3D structureStreamer)
        {
            this.view = view;
            this.movement = movement;
            this.structureStreamer = structureStreamer;
        }

        /// <summary>
        /// Sıradaki dolgu tipinin en yakın şaftına (en üst sahanlığa) ışınlar; yalnızca noclip açıkken. Arama
        /// yalnızca şekil ve dolgu hash'ine bakar (site üretmez); yalnızca hedef site üretilir.
        /// </summary>
        public bool JumpToNextLayout(out Site reached)
        {
            reached = null;
            if (!IsActive || structureStreamer == null || structureStreamer.TargetSite == null) return false;

            // Tesis yerleşiminde şaft yoktur; N en yakın taşıyıcı ayağa götürür.
            if (!structureStreamer.TargetSite.HasShaft) return JumpToNearestSupport(false, out _);

            int seed = structureStreamer.WorldSeed;
            WorldSettings settings = WorldSettings.Default;
            Site current = structureStreamer.TargetSite;
            InteriorLayout wanted = NextLayout(current.Interior.Layout);
            for (int ring = 1; ring <= LayoutSearchRadius; ring++)
            {
                for (int dz = -ring; dz <= ring; dz++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring) continue;

                        var coord = new SiteCoord(current.Coord.X + dx, current.Coord.Z + dz);
                        ShaftShape shape = SiteShafts.ShapeOf(seed, settings, coord);
                        if (SiteShafts.LayoutOf(seed, coord, shape) != wanted) continue;

                        reached = structureStreamer.Source.GetSite(seed, coord);
                        Vec3 top = reached.Shaft.GetLandingCenter(0);
                        MoveTo(new Vector3((float)top.X, (float)top.Y + 1.1f, (float)top.Z));
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Tesis yerleşiminde en yakın taşıyıcı ayağa ışınlar (yalnızca noclip açıkken). Kuruluysa en üst kapının
        /// sahanlığına, yalnızca planlıysa yaklaşma galerisinin ucuna (büyük kapı önde, E ile açılır). grow: kurulu ayak
        /// yoksa kayıtta kapı açarak bir ayak kurulana kadar büyütür (dünyayı değiştirir).
        /// </summary>
        public bool JumpToNearestSupport(bool grow, out FacilitySupport reached)
        {
            reached = null;
            if (!IsActive || structureStreamer == null || structureStreamer.Growth == null) return false;

            GrowthEngine growth = structureStreamer.Growth;
            if (grow) GrowUntilSupport(growth);

            Vector3 here = transform.position;
            float best = float.MaxValue;
            Vector3 goal = Vector3.zero;
            foreach (FacilitySupport support in growth.Ledger.Facility.Supports)
            {
                if (!TryStandPoint(growth, support, out Vector3 point)) continue;

                float d = (point - here).sqrMagnitude;
                if (d >= best) continue;

                best = d;
                goal = point;
                reached = support;
            }

            if (reached == null)
            {
                Debug.Log("Henüz taşıyıcı ayak yok: kalabalık bir bölgede sektör bağlantı kapıları açın ya da Shift+N ile büyütün.", this);
                return false;
            }

            MoveTo(goal);
            Debug.Log($"Taşıyıcı ayak: {reached}", this);
            return true;
        }

        // Kuruluysa en üst kapının iç yanı (sahanlık), değilse yaklaşma galerisinde büyük kapının 4 m önü; göz yüksekliği.
        private static bool TryStandPoint(GrowthEngine growth, FacilitySupport support, out Vector3 point)
        {
            GrowthSocket door;
            float inward;
            if (support.IsBuilt)
            {
                door = growth.Ledger.Pieces[support.PieceIndex].Sockets[0];
                inward = 3f;
            }
            else if (growth.Ledger.TryGetExit(support.EntryDoor, out door))
            {
                inward = -4f;
            }
            else
            {
                point = default;
                return false;
            }

            point = new Vector3((float)door.X, door.Y / 16f + 1.1f, (float)door.Z) - Outward(door.Facing) * inward;
            return true;
        }

        private static Vector3 Outward(Core.Structures.SocketFacing facing)
        {
            switch (facing)
            {
                case Core.Structures.SocketFacing.East: return Vector3.right;
                case Core.Structures.SocketFacing.North: return Vector3.forward;
                case Core.Structures.SocketFacing.West: return Vector3.left;
                default: return Vector3.back;
            }
        }

        // Kurulu ayak yoksa kayıtta kapı açar (karışık sıra; oyuncunun açtıkları gibi kalıcıdır).
        private void GrowUntilSupport(GrowthEngine growth)
        {
            if (AnyBuilt(growth.Ledger.Facility)) return;

            bool defer = growth.Ledger.DeferUnreadyCells;
            growth.Ledger.DeferUnreadyCells = false;
            var explorer = new FacilityExplorer(growth);
            for (int opened = 0; opened < GrowLimit && !AnyBuilt(growth.Ledger.Facility); opened += GrowBatch)
            {
                explorer.Open(GrowBatch, false);
            }

            growth.Ledger.DeferUnreadyCells = defer;
            Debug.LogWarning($"Shift+N: kayıtta {explorer.Decisions.Count} kapı açıldı (dünya değişti).", this);
        }

        private static bool AnyBuilt(FacilityState state)
        {
            foreach (FacilitySupport support in state.Supports) if (support.IsBuilt) return true;
            return false;
        }

        private static InteriorLayout NextLayout(InteriorLayout layout)
        {
            switch (layout)
            {
                case InteriorLayout.Catwalks: return InteriorLayout.StairMaze;
                case InteriorLayout.StairMaze: return InteriorLayout.CentralCore;
                case InteriorLayout.CentralCore: return InteriorLayout.Empty;
                default: return InteriorLayout.Catwalks;
            }
        }

        // Kinematik gövdeye hız yazılmaz; akış yeni chunk'ı kendisi fark eder.
        private void MoveTo(Vector3 position)
        {
            transform.position = position;
            if (body != null) body.position = position;
            velocity = Vector3.zero;
        }

        /// <summary>Temel hızı verir; 5-300 m/sn aralığına kırpılır.</summary>
        public void SetBaseSpeed(float speed)
        {
            baseSpeed = Mathf.Clamp(speed, MinBaseSpeed, MaxBaseSpeed);
        }

        /// <summary>
        /// Testler için: klavye yerine bu giriş kullanılır. move: x sağ, y yukarı, z ileri (her biri -1..1).
        /// </summary>
        public void SetSimulatedInput(Vector3 move, bool slow = false, bool fast = false)
        {
            hasSimulatedInput = true;
            simulatedMove = move;
            simulatedSlow = slow;
            simulatedFast = fast;
        }

        public void ClearSimulatedInput()
        {
            hasSimulatedInput = false;
        }

        /// <summary>Noclip'i açar ya da kapatır.</summary>
        public void SetActive(bool active)
        {
            if (active == IsActive || (active && !enabled)) return;

            if (active) Enter();
            else Exit();
        }

        private void Awake()
        {
            // Yalnızca Editor ve Development build: oyunun sürümünde bu bileşen hiç çalışmaz.
            if (!Debug.isDebugBuild)
            {
                enabled = false;
                return;
            }

            body = GetComponent<Rigidbody>();
            if (view == null) view = transform;
            baseSpeed = Mathf.Clamp(baseSpeed, MinBaseSpeed, MaxBaseSpeed);
        }

        private void OnDisable()
        {
            SetActive(false);
        }

        private void Update()
        {
            if (growPending)
            {
                growPending = false;
                bool found = JumpToNearestSupport(true, out FacilitySupport reached);
                Show(found ? $"Shift+N: {reached}" : "Shift+N: ayak kurulamadı", 3f);
            }

            if (Input.GetKeyDown(KeyCode.V)) SetActive(!IsActive);

            // K: koridor kitini aç/kapa (noclip'ten bağımsız).
            if (Input.GetKeyDown(KeyCode.K) && structureStreamer != null) structureStreamer.IsKitShown = !structureStreamer.IsKitShown;

            // L: lamba ışığı ile eski düz gri görünüm.
            if (Input.GetKeyDown(KeyCode.L) && structureStreamer != null) structureStreamer.IsLampLit = !structureStreamer.IsLampLit;
            if (Input.GetKeyDown(KeyCode.N))
            {
                PressJump(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
            }

            if (!IsActive) return;

            if (Input.GetKeyDown(KeyCode.B) && structureStreamer != null)
            {
                structureStreamer.ShowAllCells = !structureStreamer.ShowAllCells;
            }

            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f) SetBaseSpeed(baseSpeed * Mathf.Pow(wheelFactor, wheel));

            ReadInput(out Vector3 move, out bool slow, out bool fast);
            Vector3 direction = view.right * move.x + Vector3.up * move.y + view.forward * move.z;
            if (direction.sqrMagnitude > 1f) direction.Normalize();

            float speed = baseSpeed * (fast ? fastMultiplier : slow ? slowMultiplier : 1f);
            velocity = direction * speed;

            // Rigidbody yoksa doğrudan taşınır; varsa fizik adımında (yumuşatılmış) taşınır.
            if (body == null) transform.position += velocity * Time.deltaTime;
        }

        // Kısa yazı ekranın üst ortasında.
        private void OnGUI()
        {
            string text = Message;
            if (text.Length == 0) return;

            var area = new Rect(Screen.width * 0.5f - 300f, 40f, 600f, 40f);
            GUI.Box(area, text);
        }

        private void FixedUpdate()
        {
            if (IsActive && body != null) body.MovePosition(body.position + velocity * Time.fixedDeltaTime);
        }

        private void ReadInput(out Vector3 move, out bool slow, out bool fast)
        {
            if (hasSimulatedInput)
            {
                move = simulatedMove;
                slow = simulatedSlow;
                fast = simulatedFast;
                return;
            }

            float right = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float forward = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            float up = Input.GetKey(KeyCode.Space) ? 1f : 0f;
            move = new Vector3(right, up, forward);
            slow = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        private void Enter()
        {
            IsActive = true;
            velocity = Vector3.zero;
            if (movement != null)
            {
                movementWasEnabled = movement.enabled;
                movement.enabled = false;
            }

            if (body != null)
            {
                // Kinematik gövdeye yerçekimi etki etmez; çarpışma da kapalıdır.
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                wasKinematic = body.isKinematic;
                hadCollisions = body.detectCollisions;
                body.isKinematic = true;
                body.detectCollisions = false;
            }

            if (structureStreamer != null)
            {
                structureStreamer.IsNoclip = true;
                structureStreamer.ShowAllCells = true;
            }
        }

        private void Exit()
        {
            IsActive = false;
            velocity = Vector3.zero;
            if (body != null)
            {
                body.isKinematic = wasKinematic;
                body.detectCollisions = hadCollisions;
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }

                body.WakeUp();
            }

            if (movement != null) movement.enabled = movementWasEnabled;
            if (structureStreamer != null) structureStreamer.IsNoclip = false;
        }
    }
}
