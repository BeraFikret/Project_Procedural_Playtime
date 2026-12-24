using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Serbest uçuş (noclip), yalnızca Editor ve Development build'de. V aç/kapa. WASD bakış yönünde uçar,
    /// Space yukarı, Ctrl yavaş, Shift hızlı; fare tekerleği temel hızı değiştirir (5-300 m/sn).
    /// <para>
    /// Açıkken çarpışma, yerçekimi ve düşme güvenliği kapalıdır; hareket bileşeni (CharacterMovement) geçici
    /// olarak devre dışıdır, bakış (PlayerLook) açık kalır. B, portal süzgecini açar/kapar (açılışta kapalıdır:
    /// yükleme kutusundaki bütün hücreler görünür). Kapanınca hız sıfırlanır, hepsi eski haline döner.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public class NoclipController : MonoBehaviour
    {
        public const float MinBaseSpeed = 5f;
        public const float MaxBaseSpeed = 300f;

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

        public bool IsActive { get; private set; }

        /// <summary>Tekerlekle değişen temel hız (m/sn).</summary>
        public float BaseSpeed => baseSpeed;

        /// <summary>Şu anki uçuş hızı (m/sn).</summary>
        public float CurrentSpeed => velocity.magnitude;

        /// <summary>Referansları koddan verir (sahne kurulum script'i ve testler için).</summary>
        public void Configure(Transform view, Behaviour movement, ChunkStreamer3D structureStreamer)
        {
            this.view = view;
            this.movement = movement;
            this.structureStreamer = structureStreamer;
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
            if (Input.GetKeyDown(KeyCode.V)) SetActive(!IsActive);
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
