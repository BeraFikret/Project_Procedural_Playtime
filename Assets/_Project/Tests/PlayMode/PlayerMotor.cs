using UnityEngine;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// CharacterMovement'ın kuralının test kopyası (Player derlemesine test başvuramaz). Sayılar sahnedeki
    /// Player'ınkilerdir. CharacterMovement değişirse bu da aynı biçimde değişmelidir; gerçek denetleyici elle de
    /// denenir.
    /// <para>
    /// Sıra (FixedUpdate): zıplama isteği (Update'teki koşul: önceki adımda yerde, mola bitmiş), yer kontrolü (küre),
    /// yatay hız (yürüyüş: yerde tam, havada yarım; koşu: yerde tam, havada dokunulmaz), yüzey takibi, zıplama.
    /// </para>
    /// </summary>
    public sealed class PlayerMotor
    {
        public const float GroundCheckDistance = 1.2f;
        public const float JumpForce = 5f;
        public const float MaxGroundAngle = 60f;
        public const float MaxFollowAngle = 40f;
        public const float JumpFollowPause = 0.1f;
        public const float CastInset = 0.01f;
        public const float StepAllowance = 0.01f;
        public const float GroundSkin = 0.02f;
        private static readonly float MaxFollowSlope = Mathf.Tan(MaxFollowAngle * Mathf.Deg2Rad);

        private readonly Rigidbody body;
        private readonly CapsuleCollider capsule;
        private readonly int groundMask;
        private readonly RaycastHit[] groundHits = new RaycastHit[16];
        private float followPausedUntil;
        private bool canFollow;
        private bool followRaised;

        public bool IsGrounded { get; private set; }
        public bool CanFollow => canFollow;
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public Collider GroundCollider { get; private set; }

        /// <summary>Kapsülün altıyla temas yüzeyi arasındaki boşluk (zemin görünmüyorsa çok büyük).</summary>
        public float Gap { get; private set; } = float.MaxValue;

        /// <summary>Son Step'te zıplandı mı?</summary>
        public bool Jumped { get; private set; }

        public PlayerMotor(Rigidbody body)
        {
            this.body = body;
            capsule = body.GetComponent<CapsuleCollider>();
            groundMask = LayerMask.GetMask("Default", "Ground");
        }

        /// <summary>Bir FixedUpdate adımı: direction yatay birim yön (ya da sıfır), sprint koşu mu, jump tuşa basıldı mı.</summary>
        public void Step(Vector3 direction, float speed, bool sprint, bool jump = false)
        {
            bool isJumping = jump && IsGrounded && Time.time >= followPausedUntil;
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

            if (!isJumping) FollowSlope();
            else followRaised = false;
            Jumped = isJumping;
            if (isJumping)
            {
                body.linearVelocity = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
                followPausedUntil = Time.time + JumpFollowPause;
                body.AddForce(Vector3.up * JumpForce, ForceMode.Impulse);
            }
        }

        public void GroundCheck()
        {
            float radius = capsule.radius - CastInset;
            bool hit = CastDown(Center, radius, GroundCheckDistance - radius, out RaycastHit ground);
            float angle = hit ? Vector3.Angle(ground.normal, Vector3.up) : 180f;
            IsGrounded = hit && angle <= MaxGroundAngle;
            canFollow = hit && angle <= MaxFollowAngle;
            GroundNormal = hit ? ground.normal : Vector3.up;
            GroundCollider = hit ? ground.collider : null;
            Gap = hit ? ground.distance - RestDistance(ground.normal) : float.MaxValue;
        }

        private Vector3 Center => body.transform.TransformPoint(capsule.center);

        private float RestDistance(Vector3 normal) =>
            capsule.height * 0.5f - capsule.radius + CastInset / Mathf.Max(normal.y, 0.01f);

        private bool CastDown(Vector3 origin, float radius, float distance, out RaycastHit nearest)
        {
            int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, groundHits, distance, groundMask,
                QueryTriggerInteraction.Ignore);
            nearest = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = groundHits[i];
                if (candidate.collider == capsule || candidate.distance <= 0f) continue;
                if (found && candidate.distance >= nearest.distance) continue;

                nearest = candidate;
                found = true;
            }

            return found;
        }

        private void FollowSlope()
        {
            bool raised = followRaised;
            followRaised = false;
            if (Time.time < followPausedUntil) return;

            if (!canFollow)
            {
                DropFollowRise(raised);
                return;
            }

            Vector3 velocity = body.linearVelocity;
            Vector3 step = new Vector3(velocity.x, 0f, velocity.z) * Time.fixedDeltaTime;
            float allowed = MaxFollowSlope * step.magnitude + StepAllowance;
            float radius = capsule.radius - CastInset;
            Vector3 center = Center;
            Vector3 start = center + step + Vector3.up * allowed;
            float reach = 2f * allowed + RestDistance(Vector3.up) + StepAllowance;

            float rise = float.NaN;
            if (CastDown(start, radius, reach, out RaycastHit ahead))
            {
                rise = start.y - ahead.distance + RestDistance(ahead.normal) + GroundSkin - center.y;
            }

            if (!float.IsNaN(rise) && Mathf.Abs(rise) <= allowed)
            {
                velocity.y = rise / Time.fixedDeltaTime;
            }
            else if (!float.IsNaN(rise) && rise > allowed && Gap <= GroundSkin + StepAllowance)
            {
                velocity.y = -(GroundNormal.x * velocity.x + GroundNormal.z * velocity.z) / GroundNormal.y;
            }
            else
            {
                DropFollowRise(raised);
                return;
            }

            body.linearVelocity = velocity;
            body.AddForce(-Physics.gravity, ForceMode.Acceleration);
            followRaised = velocity.y > 0f;
        }

        // CharacterMovement ile aynı: takipten gelen yukarı hız, takip bu adımda uygulanmadıysa silinir.
        private void DropFollowRise(bool raised)
        {
            if (!raised) return;

            Vector3 velocity = body.linearVelocity;
            if (velocity.y <= 0f) return;

            velocity.y = 0f;
            body.linearVelocity = velocity;
        }
    }
}
