using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Ucu açık taşıyıcı ayakta sonsuz düşüş (DESIGN.md bölüm 19). CharacterMovement'a dokunmaz; oyuncunun gövdesinde ayrı
    /// küçük bir bileşendir. Veriler tesis kataloğundan (LoreAsset → Support Rule → Open).
    /// <para>
    /// Ayağın sütununda en alt kapının WrapDepth altına inen oyuncu fark edilmeden WrapStep yukarı taşınır: hız, dönüş ve
    /// kamera aynı kalır (yalnızca konum kayar; orada görüş içinde kapı, rampa ya da küp yoktur). Düşme hızı en çok
    /// MaxFallSpeed. GEÇİCİ: ReturnSeconds kesintisiz düşen oyuncu son bastığı yere döner (ileride ölüm). Noclip açıkken
    /// ne taşıma ne geri dönüş çalışır.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public class EndlessFall : MonoBehaviour
    {
        [Tooltip("Yapı hattı (ayaklar ve tesis verisi buradan okunur).")]
        [SerializeField] private ChunkStreamer3D streamer;
        [Tooltip("Açıkken taşıma ve geri dönüş çalışmaz.")]
        [SerializeField] private NoclipController noclip;
        [Tooltip("Basılan yüzeyler (CharacterMovement'ınkiyle aynı: Default + Ground).")]
        [SerializeField] private LayerMask groundMask = ~0;
        [Tooltip("GEÇİCİ geri dönüş açık mı (süresi tesis verisinde).")]
        [SerializeField] private bool returnEnabled = true;

        private readonly List<Leg> legs = new List<Leg>();
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private Rigidbody body;
        private CapsuleCollider capsule;
        private int knownPieces = -1;
        private Vector3 lastSafe;
        private bool hasSafe;

        private struct Leg
        {
            public float X, Z, RadiusSquared, WrapY;
        }

        /// <summary>Taşıma sayısı ve son taşımanın karesi (testler, HUD).</summary>
        public int WrapCount { get; private set; }
        public int LastWrapFrame { get; private set; } = -1;

        /// <summary>Geri dönüş sayısı.</summary>
        public int ReturnCount { get; private set; }

        /// <summary>Kesintisiz havada geçen süre (sn).</summary>
        public float AirSeconds { get; private set; }

        public Vector3 LastSafePosition => lastSafe;

        public bool ReturnEnabled
        {
            get => returnEnabled;
            set => returnEnabled = value;
        }

        /// <summary>Referansları koddan verir (sahne kurulum script'i ve testler için).</summary>
        public void Configure(ChunkStreamer3D streamer, NoclipController noclip, LayerMask groundMask)
        {
            this.streamer = streamer;
            this.noclip = noclip;
            this.groundMask = groundMask;
            knownPieces = -1;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
        }

        private void FixedUpdate()
        {
            if (body == null || body.isKinematic || (noclip != null && noclip.IsActive))
            {
                AirSeconds = 0f;
                return;
            }

            FacilitySupportOpening open = Opening();
            if (IsGrounded())
            {
                lastSafe = body.position;
                hasSafe = true;
                AirSeconds = 0f;
            }
            else
            {
                AirSeconds += Time.fixedDeltaTime;
            }

            // En yüksek düşme hızında yerçekimi dengelenir: hız tam sınırda kalır.
            Vector3 velocity = body.linearVelocity;
            float next = velocity.y + (body.useGravity ? Physics.gravity.y * Time.fixedDeltaTime : 0f);
            if (next <= -open.MaxFallSpeed)
            {
                velocity.y = -open.MaxFallSpeed;
                body.linearVelocity = velocity;
                if (body.useGravity) body.AddForce(-Physics.gravity, ForceMode.Acceleration);
            }

            if (open.IsOpen && IsBelowWrap(body.position)) Shift(Vector3.up * open.WrapStepMeters);

            if (returnEnabled && hasSafe && AirSeconds >= open.ReturnSeconds)
            {
                Teleport(lastSafe + Vector3.up * 0.05f);
                body.linearVelocity = Vector3.zero;
                AirSeconds = 0f;
                ReturnCount++;
            }
        }

        // Kataloğun verisi (yoksa başlangıç verisi).
        private FacilitySupportOpening Opening()
        {
            FacilityState state = streamer != null ? streamer.Growth?.Ledger.Facility : null;
            return state != null ? state.Catalog.Support.Open : FacilitySupportOpening.Default;
        }

        // Kapsülün altında, CharacterMovement'ın yer denetimiyle aynı uzaklıkta zemin var mı (kendi collider'ı sayılmaz)?
        private bool IsGrounded()
        {
            float radius = capsule != null ? capsule.radius - 0.01f : 0.49f;
            float half = capsule != null ? capsule.height * 0.5f : 1f;
            Vector3 center = capsule != null ? transform.TransformPoint(capsule.center) : body.position;
            int count = Physics.SphereCastNonAlloc(center, radius, Vector3.down, hits, half - radius + 0.2f, groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider != capsule && hits[i].distance > 0f) return true;
            }

            return false;
        }

        // Ucu açık bir ayağın sütununda, en alt kapının WrapDepth altında mı?
        private bool IsBelowWrap(Vector3 p)
        {
            RefreshLegs();
            for (int i = 0; i < legs.Count; i++)
            {
                Leg leg = legs[i];
                float dx = p.x - leg.X, dz = p.z - leg.Z;
                if (dx * dx + dz * dz < leg.RadiusSquared && p.y < leg.WrapY) return true;
            }

            return false;
        }

        // Kurulu, ucu açık ayakların merkezi, iç yarıçapı ve taşıma çizgisi; kayıt büyüyünce yenilenir.
        private void RefreshLegs()
        {
            GrowthEngine growth = streamer != null ? streamer.Growth : null;
            if (growth == null || growth.Ledger.Facility == null)
            {
                legs.Clear();
                return;
            }

            if (growth.Ledger.Pieces.Count == knownPieces) return;

            knownPieces = growth.Ledger.Pieces.Count;
            legs.Clear();
            FacilitySupportOpening open = growth.Ledger.Facility.Catalog.Support.Open;
            foreach (FacilitySupport support in growth.Ledger.Facility.Supports)
            {
                if (!support.IsBuilt || !support.Layout.IsOpen) continue;

                GrowthPiece piece = growth.Ledger.Pieces[support.PieceIndex];
                GrowthSocket door = piece.Sockets[0];
                float lowest = float.MaxValue;
                foreach (GrowthSocket s in piece.Sockets) lowest = Mathf.Min(lowest, s.Y / 16f);

                FacilitySupportLayout layout = support.Layout;
                float apothem = layout.Apothem / 16f;
                Vector3 inward = -Outward(door.Facing);
                float inner = apothem - FacilitySupportLayout.WallCentimeters / 100f;
                legs.Add(new Leg
                {
                    X = (float)door.X + inward.x * apothem,
                    Z = (float)door.Z + inward.z * apothem,
                    RadiusSquared = inner * inner,
                    WrapY = lowest - open.WrapDepthMeters,
                });
            }
        }

        // Konum kayar; hız ve dönüş aynı kalır (kamera gövdenin çocuğu: birlikte kayar, yumuşatma yok).
        private void Shift(Vector3 offset)
        {
            Teleport(body.position + offset);
            WrapCount++;
            LastWrapFrame = Time.frameCount;
        }

        private void Teleport(Vector3 position)
        {
            body.position = position;
            transform.position = position;
        }

        private static Vector3 Outward(SocketFacing facing)
        {
            switch (facing)
            {
                case SocketFacing.East: return Vector3.right;
                case SocketFacing.North: return Vector3.forward;
                case SocketFacing.West: return Vector3.left;
                default: return Vector3.back;
            }
        }
    }
}
