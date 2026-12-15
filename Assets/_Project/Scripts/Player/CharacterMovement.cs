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

    void Start()
    {
        rb = GetComponent<Rigidbody> ();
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

        if (isJumping)
        {
            Jumping();
        }

    }

    void GroundCheck()
    {
        Debug.DrawRay(transform.position, Vector3.down * groundCheckDistance, Color.cyan);
        isGrounded = Physics.Raycast(transform.position, Vector3.down, groundCheckDistance, groundMask);
    }

    void Jumping ()
    {  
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
