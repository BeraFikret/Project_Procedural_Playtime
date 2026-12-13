using UnityEngine;

public class Character_Controller : MonoBehaviour
{
    [SerializeField] private float movementSpeed;
    [SerializeField] private float currentSpeed;
    [SerializeField] private float runningMultplier;
    [SerializeField] private float runningDrain;
    [SerializeField] private float jumpForce;
    [SerializeField] private float mouseSensitivity;
    [SerializeField] private float groundCheckDistance = 1.2f;
    [SerializeField] private float stamina;
    [SerializeField] private bool isGrounded;
    [SerializeField] bool jumpRequested;
    [SerializeField] bool isSprinting;
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private Vector3 movementDirection;
    [SerializeField] Rigidbody rb;




    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }


    void Update()
    {

        Walking();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            jumpRequested = true;
        }

        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            if (isGrounded && 0 < stamina)
            {
                isSprinting = true;
            }
        }
        else
        {
            isSprinting = false;

        }

    }

    void FixedUpdate()
    {

        CheckGround();


        if (isGrounded)
        {
            rb.linearVelocity = new Vector3(movementDirection.x * movementSpeed, rb.linearVelocity.y, movementDirection.z * movementSpeed);
        }
        else
        {
            rb.linearVelocity = new Vector3(movementDirection.x * movementSpeed /2, rb.linearVelocity.y, movementDirection.z * movementSpeed /2);
        }

        if (jumpRequested && isGrounded)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            jumpRequested = false;
        }

        if (isSprinting)
        {
            Running();
        }
    }

    void CheckGround()
    {
        Debug.DrawRay(transform.position, Vector3.down * groundCheckDistance, Color.cyan);
        isGrounded = Physics.Raycast(transform.position, Vector3.down, groundCheckDistance, groundMask);
    }

    void Walking()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        movementDirection = (transform.right * horizontal + transform.forward * vertical).normalized;

    }

    void Running()
    {
        
    
        currentSpeed = movementSpeed * runningMultplier;
        stamina =- Time.deltaTime * runningDrain;



    }

}
