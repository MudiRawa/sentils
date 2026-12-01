using UnityEngine;
using UnityEngine.InputSystem;

namespace Sentils.Gameplay
{
    public class SlingshotController : MonoBehaviour
    {
        public GameManager GameManager;
        public Camera MainCamera;
        public GameObject ProjectilePrefab;
        public Transform LaunchOrigin;
        public float Power = 8f;
        public float MaxSpeed = 22f;
        public LineRenderer AimLine;

        // [JENIS KELERENG] Jenis kelereng yang ditembak berikutnya.
        // Sementara dipilih lewat tombol 1-9 (DebugPickType). Nanti diisi sistem karung/giliran.
        public MarbleType SelectedType = MarbleType.Default;

        public float CurrentPull01 { get; private set; }

        public event System.Action OnShotFired;

        private bool isDragging;
        private Vector3 dragStartWorld;

        void Awake()
        {
            if (MainCamera == null) MainCamera = Camera.main;
        }

        void Update()
        {
#if UNITY_EDITOR
            DebugPickType();   // [JENIS KELERENG] ganti jenis dengan tombol 1-9 (hanya di Editor)
#endif
            if (GameManager != null && (GameManager.ShotsLeft <= 0 || GameManager.IsSettling))
            {
                CurrentPull01 = 0f;
                return;
            }

            var mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.leftButton.wasPressedThisFrame)
            {
                isDragging = true;
                dragStartWorld = ScreenToWorld(mouse.position.ReadValue());
                CurrentPull01 = 0f;
                if (AimLine != null)
                {
                    AimLine.enabled = true;
                    AimLine.positionCount = 2;
                }
            }

            if (mouse.leftButton.isPressed && isDragging)
            {
                Vector3 current = ScreenToWorld(mouse.position.ReadValue());
                Vector3 pull = dragStartWorld - current;
                pull.y = 0f;
                float maxPull = MaxSpeed / Mathf.Max(0.01f, Power);
                if (pull.magnitude > maxPull)
                    pull = pull.normalized * maxPull;
                CurrentPull01 = Mathf.Clamp01(pull.magnitude / Mathf.Max(0.001f, maxPull));
                if (AimLine != null)
                {
                    AimLine.SetPosition(0, LaunchOrigin.position);
                    // [JENIS KELERENG] panjang garis bidik tergantung jenis (Mata Kucing 2x lebih panjang)
                    float aimLength = MarbleDatabase.Get(SelectedType).AimLineMultiplier;
                    AimLine.SetPosition(1, LaunchOrigin.position + pull * aimLength);
                }
            }

            if (mouse.leftButton.wasReleasedThisFrame && isDragging)
            {
                isDragging = false;
                CurrentPull01 = 0f;
                if (AimLine != null) AimLine.enabled = false;
                Vector3 dragEnd = ScreenToWorld(mouse.position.ReadValue());
                Vector3 pull = dragStartWorld - dragEnd;
                pull.y = 0f;
                if (pull.sqrMagnitude < 0.05f) return;

                float speed = Mathf.Clamp(pull.magnitude * Power, 0f, MaxSpeed);
                Shoot(pull.normalized * speed);
            }
        }

        void Shoot(Vector3 velocity)
        {
            if (ProjectilePrefab == null || LaunchOrigin == null) return;

            GameObject go = Instantiate(ProjectilePrefab, LaunchOrigin.position, Quaternion.identity);
            go.SetActive(true);
            MarbleAbility.Attach(go, SelectedType);   // [JENIS KELERENG] pasang perilaku khusus sesuai jenis
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = velocity;
            }

            OnShotFired?.Invoke();
        }

#if UNITY_EDITOR
        // [JENIS KELERENG] Tes di Editor: tombol 1-9 memilih jenis kelereng sesuai urutan MarbleType
        // (1 = Default, 2 = Gotri Besi, ... 9 = Sultan). Dipanggil dari Update().
        void DebugPickType()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key,
                               kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key };
            for (int i = 0; i < keys.Length; i++)
            {
                if (!keys[i].wasPressedThisFrame) continue;
                SelectedType = (MarbleType)i;
                Debug.Log($"[Prototype] Kelereng dipilih: {MarbleDatabase.Get(SelectedType).Name}");
            }
        }
#endif

        Vector3 ScreenToWorld(Vector2 screenPos)
        {
            if (MainCamera == null) return LaunchOrigin != null ? LaunchOrigin.position : Vector3.zero;
            Ray ray = MainCamera.ScreenPointToRay(screenPos);
            Vector3 origin = LaunchOrigin != null ? LaunchOrigin.position : Vector3.zero;
            Plane plane = new Plane(Vector3.up, new Vector3(0f, origin.y, 0f));
            if (plane.Raycast(ray, out float enter))
                return ray.GetPoint(enter);
            return origin;
        }
    }
}
