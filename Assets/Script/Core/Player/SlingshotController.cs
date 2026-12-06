using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Sentils.Gameplay
{
    // Bidik dan tembak: tahan mouse dan tarik -> garis bidik muncul -> lepas = tembak.
    // Tarikan di layar diterjemahkan ke arah lantai memakai orientasi kamera (third person).
    public class SlingshotController : MonoBehaviour
    {
        public GameManager GameManager;
        public Camera MainCamera;
        // Kelereng tembak dibuat dari MarbleDefinition lewat ShotMarble.Spawn() - tidak butuh prefab.
        public Transform LaunchOrigin;        // titik kelereng keluar
        public float Power = 8f;              // kecepatan tembak per satuan tarikan
        public float MaxSpeed = 22f;          // batas kecepatan tembak
        public LineRenderer AimLine;          // garis bidik

        // [JENIS KELERENG] Jenis kelereng yang ditembak berikutnya.
        // Dipilih pemain lewat InventoryUI (klik kartu di karung), BUKAN tombol angka.
        public MarbleType SelectedType = MarbleType.Default;

        public float CurrentPull01 { get; private set; }   // kekuatan tarikan 0-1 (dibaca HUD)
        /// <summary>Kekuatan tarikan pada tembakan terakhir (dibaca GameManager untuk jimat Ketapel Kayu).</summary>
        public float LastShotPower01 { get; private set; }

        public event System.Action OnShotFired;            // didengar GameManager

        /// <summary>Batalkan bidikan yang sedang berjalan (dipakai saat UI inventory/shop dibuka).</summary>
        public void CancelAim()
        {
            isDragging = false;
            CurrentPull01 = 0f;
            if (AimLine != null) AimLine.enabled = false;
        }

        private bool isDragging;
        private Vector2 dragStartScreen;

        void Awake()
        {
            if (MainCamera == null) MainCamera = Camera.main;
        }

        void Update()
        {
            // Flow 2: bidik hanya di STATE PlayerTurn dan masih ada tembakan.
            // Inventory yang sedang terbuka juga memblokir bidikan.
            if ((GameManager != null && !GameManager.CanShoot) || Sentils.UI.InventoryUI.IsOpen)
            {
                CancelAim();
                return;
            }

            var mouse = Mouse.current;
            if (mouse == null) return;

            // Mulai tarik (klik di atas panel pilih kelereng tidak dihitung)
            if (mouse.leftButton.wasPressedThisFrame && !PointerOverUI())
            {
                isDragging = true;
                dragStartScreen = mouse.position.ReadValue();
                CurrentPull01 = 0f;
                if (AimLine != null)
                {
                    AimLine.enabled = true;
                    AimLine.positionCount = 2;
                }
            }

            // Sedang tarik: perbarui kekuatan dan garis bidik
            if (mouse.leftButton.isPressed && isDragging)
            {
                Vector3 pull = ScreenDragToWorld(dragStartScreen, mouse.position.ReadValue());
                // Jimat Ketapel Kayu: kecepatan maksimal naik 25%.
                float maxPull = MaxSpeed * ArtefakSystem.MaxSpeedMultiplier / Mathf.Max(0.01f, Power);
                if (pull.magnitude > maxPull)
                    pull = pull.normalized * maxPull;
                CurrentPull01 = Mathf.Clamp01(pull.magnitude / Mathf.Max(0.001f, maxPull));
                if (AimLine != null)
                {
                    AimLine.SetPosition(0, LaunchOrigin.position);
                    // [JENIS KELERENG] panjang garis bidik tergantung jenis (Mata Kucing 2x lebih panjang)
                    // Jimat Kapur Tulis: perpanjang 2x lipat.
                    float aimLength = MarbleDatabase.Get(SelectedType).AimLineMultiplier *
                                      ArtefakSystem.AimLineMultiplier;
                    AimLine.SetPosition(1, LaunchOrigin.position + pull * aimLength);
                }
            }

            // Lepas: tembak ke arah berlawanan tarikan
            if (mouse.leftButton.wasReleasedThisFrame && isDragging)
            {
                isDragging = false;
                LastShotPower01 = CurrentPull01;   // simpan sebelum di-reset (dipakai jimat Ketapel Kayu)
                CurrentPull01 = 0f;
                if (AimLine != null) AimLine.enabled = false;
                Vector3 pull = ScreenDragToWorld(dragStartScreen, mouse.position.ReadValue());
                if (pull.sqrMagnitude < 0.05f) return;

                float maxSpeed = MaxSpeed * ArtefakSystem.MaxSpeedMultiplier;
                float speed = Mathf.Clamp(pull.magnitude * Power, 0f, maxSpeed);
                Shoot(pull.normalized * speed);
            }
        }

        // Buat kelereng langsung dari data MarbleDefinition (tanpa prefab / MarbleAbility)
        void Shoot(Vector3 velocity)
        {
            if (LaunchOrigin == null) return;

            // Jimat Lensa Pembesar: ukuran fisik semua Gaco membesar 35%.
            ShotMarble.Spawn(SelectedType, LaunchOrigin.position, velocity, ArtefakSystem.ShotScaleMultiplier);

            OnShotFired?.Invoke();
        }

        // Klik pada tombol/panel UI tidak boleh memulai bidikan.
        static bool PointerOverUI()
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject();
        }

        // Tarikan mouse (pixel) -> arah di lantai sesuai orientasi kamera.
        // Skala memakai jarak kamera ke kelereng supaya sensitivitas konsisten walau kamera
        // third person miring/dekat (ray ke bidang lantai jadi tidak merata di layar).
        Vector3 ScreenDragToWorld(Vector2 start, Vector2 end)
        {
            if (MainCamera == null) return Vector3.zero;

            Vector2 delta = start - end;   // tarik mundur = tembak maju
            float distance = LaunchOrigin != null
                ? Vector3.Distance(MainCamera.transform.position, LaunchOrigin.position)
                : 10f;
            float halfFov = MainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float worldPerPixel = (2f * distance * Mathf.Tan(halfFov)) / Mathf.Max(1f, Screen.height);

            Vector3 right = MainCamera.transform.right;
            right.y = 0f;
            if (right.sqrMagnitude > 0.0001f) right.Normalize();

            Vector3 forward = MainCamera.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f) forward.Normalize();
            else forward = Vector3.forward;

            return (right * delta.x + forward * delta.y) * worldPerPixel;
        }
    }
}
