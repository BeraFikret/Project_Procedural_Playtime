using UnityEngine;

namespace ProjectProceduralPlaytime.Player
{
    /// <summary>
    /// Birinci şahıs fare bakışı. Dikey bakış kamerayı, yatay bakış oyuncunun gövdesini döndürür.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerLook : MonoBehaviour
    {
        private const float MaxPitch = 89f;

        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float mouseSensitivity = 2f;
        [SerializeField] private bool invertY;

        private Rigidbody rb;
        private float yaw;
        private float pitch;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();

            if (cameraTransform == null)
            {
                Debug.LogError("PlayerLook: Camera Transform atanmamış.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            // Awake'te kapatılmış olsa bile OnEnable çağrılabilir; kamera yoksa imleci kilitleme.
            if (cameraTransform == null) return;

            yaw = rb.rotation.eulerAngles.y;

            // eulerAngles 0..360 verir; -180..180'e çevrilmezse yukarı bakış yanlış sınırlanır.
            pitch = Mathf.DeltaAngle(0f, cameraTransform.localEulerAngles.x);
            SetCursorLocked(true);
        }

        private void OnDisable()
        {
            SetCursorLocked(false);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                SetCursorLocked(false);
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                // Kilitleme karesinde fare okunmaz; yoksa kamera sıçrayabilir.
                if (Input.GetMouseButtonDown(0)) SetCursorLocked(true);
                return;
            }

            // Mouse X/Y zaten "bu karede ne kadar oynadı" değeridir; Time.deltaTime ile çarpılmaz.
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

            yaw = Mathf.Repeat(yaw + mouseX, 360f);
            pitch = Mathf.Clamp(pitch + (invertY ? mouseY : -mouseY), -MaxPitch, MaxPitch);
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void FixedUpdate()
        {
            // Gövde fizik adımında döndürülür. Update'te transform'u döndürmek Rigidbody
            // interpolasyonunu bozar ve titretir; MoveRotation ise kareler arasında yumuşatılır.
            rb.MoveRotation(Quaternion.Euler(0f, yaw, 0f));
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
