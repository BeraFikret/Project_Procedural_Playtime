using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bakılan kapıyı bulur, ekranda ipucu gösterir ve E ile açıp kapatır.</summary>
    public class DoorInteractor : MonoBehaviour
    {
        private const float Reach = 3f;
        private const float RefusedSeconds = 1.5f;

        [Tooltip("Işının çıktığı kamera.")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private ChunkStreamer3D streamer;

        private readonly GUIContent openHint = new GUIContent("E: kapıyı aç");
        private readonly GUIContent closeHint = new GUIContent("E: kapıyı kapat");
        private readonly GUIContent refusedHint = new GUIContent("Kapının arasında duruyorsun");
        private readonly GUIContent lockedHint = new GUIContent("Kilitli");
        private readonly GUIContent openingHint = new GUIContent("Kapı açılıyor…");
        private readonly GUIContent notYetHint = new GUIContent("Bu kapak henüz açılmıyor");
        private string lockedReason;
        private GUIStyle style;
        private float refusedUntil;

        /// <summary>Şu an bakılan kapı; yoksa null.</summary>
        public DoorView LookedDoor { get; private set; }

        /// <summary>Ekrandaki ipucunun metni; kapıya bakılmıyorsa null.</summary>
        public string HintText => LookedDoor == null ? null : SelectHint().text;

        /// <summary>Referansları koddan verir (testler ve sahne kurulum script'i için).</summary>
        public void Configure(Transform cameraTransform, ChunkStreamer3D streamer)
        {
            this.cameraTransform = cameraTransform;
            this.streamer = streamer;
        }

        /// <summary>
        /// Bakılan kapıyı açar ya da kapatır (streamer'ın RequestOpen / RequestClose giriş noktasıyla). Kapı
        /// sırada ya da hareket ediyorsa true. "Kapının arasında duruyorsun" yalnızca bir gövde kapıyı engellerse.
        /// </summary>
        public bool TryInteract()
        {
            if (LookedDoor == null) return false;

            DoorAddress address = DoorAddress.Of(LookedDoor);
            bool isOpen = LookedDoor.State != DoorState.Closed && !LookedDoor.IsClosing;
            DoorRequestResult result = isOpen
                ? streamer.RequestClose(address, ChunkStreamer3D.PlayerRequester)
                : streamer.RequestOpen(address, ChunkStreamer3D.PlayerRequester, false);
            if (result == DoorRequestResult.Blocked) refusedUntil = Time.unscaledTime + RefusedSeconds;
            return result == DoorRequestResult.Started || result == DoorRequestResult.Pending;
        }

        private void Awake()
        {
            // GUILayout kullanılmıyor; kapatınca OnGUI'nin kare başına ek yükü azalır.
            useGUILayout = false;
            if (cameraTransform != null && streamer != null) return;

            Debug.LogError("DoorInteractor: Camera Transform ya da Streamer atanmamış.", this);
            enabled = false;
        }

        private void Update()
        {
            LookedDoor = null;

            // Eski hat (LegacyGrid) seçiliyken yapı akışı kapalıdır, kapı da yoktur.
            if (!streamer.isActiveAndEnabled) return;

            // Önce duvara değerse kapı bulunmaz: duvarın arkasından kapı açılamaz.
            if (Physics.Raycast(
                    cameraTransform.position, cameraTransform.forward, out RaycastHit hit, Reach,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide) &&
                streamer.TryGetDoor(hit.collider, out DoorView door))
            {
                LookedDoor = door;
            }

            if (Input.GetKeyDown(KeyCode.E)) TryInteract();
        }

        private void OnGUI()
        {
            if (LookedDoor == null) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
                style.normal.textColor = Color.white;
            }

            GUI.Box(new Rect(Screen.width * 0.5f - 180f, Screen.height * 0.6f, 360f, 32f), SelectHint(), style);
        }

        // M8: denenmemiş kapı kilitli görünmez; kilit yalnızca bir açma denemesinden sonra (nedeniyle).
        private GUIContent SelectHint()
        {
            if (LookedDoor.IsLocked)
            {
                string reason = LookedDoor.LockReason;
                if (reason != lockedReason)
                {
                    lockedReason = reason;
                    lockedHint.text = string.IsNullOrEmpty(reason) ? "Kilitli" : $"Kilitli: {reason}";
                }

                return lockedHint;
            }

            if (streamer.IsOpeningDoor(LookedDoor)) return openingHint;
            if (streamer.IsNotYetOpenable(LookedDoor)) return notYetHint;

            bool isOpen = LookedDoor.State != DoorState.Closed && !LookedDoor.IsClosing;
            return Time.unscaledTime < refusedUntil ? refusedHint : isOpen ? closeHint : openHint;
        }
    }
}
