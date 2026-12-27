using UnityEngine;

namespace ProjectProceduralPlaytime.Player
{
public class CharacterMovement : MonoBehaviour
{
    [SerializeField] private float movementSpeed; 
    [SerializeField] private float currentSpeed;
    [SerializeField] private float runningMultiplier;
    [SerializeField] private float stamina;
    [SerializeField] private float staminaDrain;
    [SerializeField] private float staminaRegen;
    [SerializeField] private float maxStamina;
    [SerializeField] private float groundCheckDistance;
    [SerializeField] private float jumpForce;
    [SerializeField] private float jumpStaminaCost = 10f;
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private Vector3 movementDirection;

    [SerializeField] private bool isSprinting;
    [SerializeField] private bool isGrounded;
    [SerializeField] private bool isJumping;

    Rigidbody rb;

    // Yer kontrolü ve yüzey takibi: basılabilen her yüzey zemindir (layer değil, temas eğimi).
    private const float MaxGroundAngle = 60f;   // bu eğime kadar yerde sayılır, zıplanabilir
    private const float MaxFollowAngle = 40f;   // bu eğime kadar dikey hız yüzeyi izler
    private const float JumpFollowPause = 0.1f;
    private const float CastInset = 0.01f;      // küre, kapsülden bu kadar ince
    private const float StepAllowance = 0.01f;  // bir adımda tan(40) x yol üstüne izin verilen yükselme
    private const float GroundSkin = 0.02f;     // takipte yüzeyin bu kadar üstünde durulur: chunk sınırındaki
                                                // collider kenarına değilmez (PhysX temas payı 0.01 m)
    private static readonly float MaxFollowSlope = Mathf.Tan(MaxFollowAngle * Mathf.Deg2Rad);
    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    private Vector3 groundNormal = Vector3.up;
    private float groundGap;
    private bool canFollow;
    private float followPausedUntil;
    private bool followRaised;      // son takip adımı yukarı hız verdi mi (bir sonraki adımda takip yoksa silinir)
    private CapsuleCollider capsule;

    void Start()
    {
        rb = GetComponent<Rigidbody> ();
        capsule = GetComponent<CapsuleCollider>();
    }


    void Update()
    {
        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            if (stamina > 0 && isGrounded)
            {
                isSprinting = true;
            }
        }

        if (Input.GetKey(KeyCode.LeftShift))
        {
            if (!isGrounded)
            {
                isSprinting = false;
                currentSpeed = movementSpeed;
            }
        }

        if (stamina <= 0)
        {
            isSprinting = false;
            currentSpeed = movementSpeed;
        }

        if (Input.GetKeyUp(KeyCode.LeftShift))
        {
            isSprinting = false;
            currentSpeed = movementSpeed;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (isGrounded && stamina >= jumpStaminaCost && Time.time >= followPausedUntil)
            {
                isJumping = true;
            }
        }
    }

    void FixedUpdate()
    {
        GroundCheck();
        WalkingandSprinting();
        FollowSlope();

        if (isJumping)
        {
            Jumping();
        }

    }

    void GroundCheck()
    {
        Debug.DrawRay(transform.position, Vector3.down * groundCheckDistance, Color.cyan);

        // Kapsül merkezinden aşağı küre; düz zeminde eski 1.2 m'lik ışının 0.2 m payıyla aynı uzaklığa bakar.
        float radius = capsule.radius - CastInset;
        bool hit = CastDown(Center, radius, groundCheckDistance - radius, out RaycastHit ground);
        float angle = hit ? Vector3.Angle(ground.normal, Vector3.up) : 180f;
        isGrounded = hit && angle <= MaxGroundAngle;
        canFollow = hit && angle <= MaxFollowAngle;
        groundNormal = hit ? ground.normal : Vector3.up;
        groundGap = hit ? ground.distance - RestDistance(ground.normal) : float.MaxValue;
    }

    // Kapsülün merkezi (dünyada).
    Vector3 Center => transform.TransformPoint(capsule.center);

    // Kapsül yüzeye otururken, merkezden atılan kürenin değdiği uzaklık.
    float RestDistance(Vector3 normal) =>
        capsule.height * 0.5f - capsule.radius + CastInset / Mathf.Max(normal.y, 0.01f);

    // En yakın zemin: kendi collider'ı, tetikleyiciler ve başlangıçta değenler sayılmaz.
    bool CastDown(Vector3 origin, float radius, float distance, out RaycastHit nearest)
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

    // Yerdeyken (40 dereceye kadar) kapsülün bir sonraki adımda duracağı yükseklik bulunur ve dikey hız oraya
    // (yüzeyin GroundSkin üstü) götürür; böylece merdiven girişinde kapsülün önü eğime çarpmaz. Yükselme tan(40) x yol + 0.01 m'yi aşarsa
    // engeldir: bulunduğun yerin normaliyle devam edilir. Zemin önde düşüyorsa (kenar) ya da kapsül yüzeye
    // değmiyorsa normal fizik. Takip açıkken yerçekimi tamamen dengelenir (dururken kaymaz).
    void FollowSlope()
    {
        bool raised = followRaised;
        followRaised = false;

        // Zıplanan adımda takip yok: yerçekimi dengesi zıplamayı uzatmasın (her zıplama aynı yükseklikte).
        // Oyuncunun kendi zıplamasının hızına dokunulmaz.
        if (isJumping || Time.time < followPausedUntil) return;

        if (!canFollow || capsule == null)
        {
            DropFollowRise(raised);
            return;
        }

        Vector3 velocity = rb.linearVelocity;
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
        else if (!float.IsNaN(rise) && rise > allowed && groundGap <= GroundSkin + StepAllowance)
        {
            velocity.y = -(groundNormal.x * velocity.x + groundNormal.z * velocity.z) / groundNormal.y;
        }
        else
        {
            DropFollowRise(raised);
            return;
        }

        rb.linearVelocity = velocity;
        rb.AddForce(-Physics.gravity, ForceMode.Acceleration);
        followRaised = velocity.y > 0f;
    }

    // Takipten gelen yukarı hız, takip bu adımda uygulanmadıysa silinir: çıkarken aniden durunca kapsül
    // merdivenden fırlamasın.
    void DropFollowRise(bool raised)
    {
        if (!raised) return;

        Vector3 velocity = rb.linearVelocity;
        if (velocity.y <= 0f) return;

        velocity.y = 0f;
        rb.linearVelocity = velocity;
    }

    void Jumping ()
    {  
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        followPausedUntil = Time.time + JumpFollowPause;
        rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        stamina = Mathf.Max(stamina - jumpStaminaCost, 0f);
        isJumping = false;
    }

    void WalkingandSprinting()
    {    
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        movementDirection = (transform.right * horizontal + transform.forward * vertical).normalized;


        if (isSprinting)
        {
            currentSpeed = movementSpeed * runningMultiplier;

            if (isGrounded)
            {
                rb.linearVelocity = new Vector3(movementDirection.x * currentSpeed, rb.linearVelocity.y, movementDirection.z * currentSpeed);
                
                if (movementDirection.magnitude != 0)
                {
                    stamina -= staminaDrain * Time.deltaTime;
                    stamina = Mathf.Clamp(stamina, 0f, maxStamina);
                }
            }
        }
        else
        {

            stamina += staminaRegen * Time.deltaTime;
            stamina = Mathf.Clamp(stamina, 0f, maxStamina);

            if (isGrounded)
            {
                rb.linearVelocity = new Vector3(movementDirection.x * movementSpeed, rb.linearVelocity.y, movementDirection.z * movementSpeed);
            }
            else
            {
                rb.linearVelocity = new Vector3(movementDirection.x * movementSpeed /2, rb.linearVelocity.y, movementDirection.z * movementSpeed /2);
            }

        }

    }

}
}
