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

    // Eğim desteği: 40 dereceden az eğimli zeminde dikey hız yüzeyi izler.
    private const float MaxSlopeAngle = 40f;
    private const float JumpFollowPause = 0.1f;
    private Vector3 groundNormal = Vector3.up;
    private float groundDistance;
    private float followPausedUntil;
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
            if (isGrounded && stamina >= jumpStaminaCost)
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
        isGrounded = Physics.Raycast(transform.position, Vector3.down, out RaycastHit groundHit, groundCheckDistance, groundMask);
        groundNormal = isGrounded ? groundHit.normal : Vector3.up;
        groundDistance = isGrounded ? groundHit.distance : float.MaxValue;
    }

    // Yerdeyken dikey hız yüzeyi izler ve yüzeyle aradaki boşluğu aynı adımda kapatır (tepede havalanmaz);
    // yerçekiminin yüzey boyunca bileşeni iptal edilir, böylece dururken kaymaz. Zıplamadan sonraki 0.1 sn izlenmez.
    void FollowSlope()
    {
        if (!isGrounded || capsule == null || Time.time < followPausedUntil) return;
        if (Vector3.Angle(groundNormal, Vector3.up) >= MaxSlopeAngle) return;

        // Eğimde yuvarlak alt uç yüzeye merkezden biraz aşağıda değer: değme uzaklığı r / cos(eğim) ile büyür.
        float contact = capsule.height * 0.5f - capsule.radius + capsule.radius / groundNormal.y - capsule.center.y;
        float gap = Mathf.Max(0f, groundDistance - contact);

        Vector3 velocity = rb.linearVelocity;
        velocity.y = -(groundNormal.x * velocity.x + groundNormal.z * velocity.z) / groundNormal.y - gap / Time.fixedDeltaTime;
        rb.linearVelocity = velocity;
        rb.AddForce(-Vector3.ProjectOnPlane(Physics.gravity, groundNormal), ForceMode.Acceleration);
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
