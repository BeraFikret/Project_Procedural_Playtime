using UnityEngine;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// CharacterMovement'ın FixedUpdate kuralının test kopyası (Player derlemesine test başvuramaz). Sayılar
    /// sahnedeki Player'ınkilerdir. CharacterMovement değişirse bu da aynı biçimde değişmelidir; gerçek denetleyici
    /// elle de denenir.
    /// <para>
    /// Sıra: yer kontrolü, yatay hız (yürüyüş: yerde tam, havada yarım; koşu: yerde tam, havada dokunulmaz),
    /// yüzey takibi (40 dereceden az eğimde: dikey hız yüzeyi izler, aradaki boşluk aynı adımda kapanır), sonra
    /// varsa zıplama.
    /// </para>
    /// </summary>
    public sealed class PlayerMotor
    {
        public const float GroundCheckDistance = 1.2f;
        public const float JumpForce = 5f;
        public const float MaxSlopeAngle = 40f;
        public const float JumpFollowPause = 0.1f;

        private readonly Rigidbody body;
        private readonly CapsuleCollider capsule;
        private readonly int groundMask;
        private float followPausedUntil;

        public bool IsGrounded { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public float GroundDistance { get; private set; }

        /// <summary>Kapsülün bu normaldeki yüzeye değdiği ışın uzaklığı.</summary>
        public float ContactDistance(Vector3 normal) =>
            capsule.height * 0.5f - capsule.radius + capsule.radius / normal.y - capsule.center.y;

        /// <summary>Kapsülün altıyla yüzey arasındaki boşluk (yer ışını bir şey görmüyorsa sonsuz).</summary>
        public float Gap => IsGrounded ? GroundDistance - ContactDistance(GroundNormal) : float.PositiveInfinity;

        public PlayerMotor(Rigidbody body)
        {
            this.body = body;
            capsule = body.GetComponent<CapsuleCollider>();
            groundMask = LayerMask.GetMask("Ground");
        }

        /// <summary>Bir FixedUpdate adımı: direction yatay birim yön (ya da sıfır), sprint koşu mu.</summary>
        public void Step(Vector3 direction, float speed, bool sprint, bool jump = false)
        {
            GroundCheck();
            if (sprint)
            {
                if (IsGrounded) body.linearVelocity = new Vector3(direction.x * speed, body.linearVelocity.y, direction.z * speed);
            }
            else
            {
                float s = IsGrounded ? speed : speed / 2f;
                body.linearVelocity = new Vector3(direction.x * s, body.linearVelocity.y, direction.z * s);
            }

            FollowSlope();
            if (jump && IsGrounded)
            {
                body.linearVelocity = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
                followPausedUntil = Time.time + JumpFollowPause;
                body.AddForce(Vector3.up * JumpForce, ForceMode.Impulse);
            }
        }

        public void GroundCheck()
        {
            IsGrounded = Physics.Raycast(body.position, Vector3.down, out RaycastHit hit, GroundCheckDistance, groundMask);
            GroundNormal = IsGrounded ? hit.normal : Vector3.up;
            GroundDistance = IsGrounded ? hit.distance : float.MaxValue;
        }

        private void FollowSlope()
        {
            if (!IsGrounded || Time.time < followPausedUntil) return;
            if (Vector3.Angle(GroundNormal, Vector3.up) >= MaxSlopeAngle) return;
            float gap = Mathf.Max(0f, GroundDistance - ContactDistance(GroundNormal));

            Vector3 velocity = body.linearVelocity;
            velocity.y = -(GroundNormal.x * velocity.x + GroundNormal.z * velocity.z) / GroundNormal.y - gap / Time.fixedDeltaTime;
            body.linearVelocity = velocity;
            body.AddForce(-Vector3.ProjectOnPlane(Physics.gravity, GroundNormal), ForceMode.Acceleration);
        }
    }
}
