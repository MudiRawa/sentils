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
        [Tooltip("Fraksi tinggi layar untuk tarikan 100%. 0.22 = 22% tinggi layar.")]
        [Range(0.05f, 0.6f)] public float FullPullScreenFraction = 0.22f;
        [Tooltip("Tarikan 100% dijamin tercapai sebelum kursor mentok tepi layar. 0.9 = 90% jarak ke tepi.")]
        [Range(0.3f, 1f)] public float EdgeReachFraction = 0.9f;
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
                Vector2 now = mouse.position.ReadValue();
                Vector2 pullPixels = dragStartScreen - now;
                // Kekuatan dinormalisasi dari piksel (bukan jarak dunia) supaya 100% tetap
                // tercapai walau kelereng berada di bawah layar dan ruang tarik ke bawah sempit.
                CurrentPull01 = Mathf.Clamp01(pullPixels.magnitude / MaxPullPixels(dragStartScreen, pullPixels));

                // Jimat Ketapel Kayu: kecepatan maksimal naik 25%.
                float maxPull = MaxSpeed * ArtefakSystem.MaxSpeedMultiplier / Mathf.Max(0.01f, Power);
                Vector3 pullDir = ScreenDragToWorld(dragStartScreen, now);
                if (pullDir.sqrMagnitude > 0.0001f) pullDir.Normalize();
                Vector3 pull = pullDir * (CurrentPull01 * maxPull);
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
                Vector2 now = mouse.position.ReadValue();
                Vector2 pullPixels = dragStartScreen - now;
                float power01 = Mathf.Clamp01(pullPixels.magnitude / MaxPullPixels(dragStartScreen, pullPixels));
                LastShotPower01 = power01;   // simpan sebelum di-reset (dipakai jimat Ketapel Kayu)
                CurrentPull01 = 0f;
                if (AimLine != null) AimLine.enabled = false;
                if (pullPixels.sqrMagnitude < 25f) return;

                float maxSpeed = MaxSpeed * ArtefakSystem.MaxSpeedMultiplier;
                Shoot(ScreenDragToWorld(dragStartScreen, now).normalized * (power01 * maxSpeed));
            }
        }

        // Jarak tarik (piksel) yang dianggap 100%.
        // Adaptif: kalau tarikan dimulai dekat tepi layar (kelereng di bawah), 100% dicapai
        // sebelum kursor mentok tepi, jadi pemain tidak terkunci di separuh power.
        float MaxPullPixels(Vector2 start, Vector2 pullPixels)
        {
            float byScreen = Screen.height * FullPullScreenFraction;
            if (pullPixels.sqrMagnitude < 1f) return Mathf.Max(1f, byScreen);

            Vector2 dir = -pullPixels.normalized;   // arah kursor bergerak menuju tepi layar
            float room = float.PositiveInfinity;
            if (dir.x > 0.0001f) room = Mathf.Min(room, (Screen.width - start.x) / dir.x);
            else if (dir.x < -0.0001f) room = Mathf.Min(room, start.x / -dir.x);
            if (dir.y > 0.0001f) room = Mathf.Min(room, (Screen.height - start.y) / dir.y);
            else if (dir.y < -0.0001f) room = Mathf.Min(room, start.y / -dir.y);

            if (float.IsInfinity(room)) return Mathf.Max(1f, byScreen);
            return Mathf.Max(1f, Mathf.Min(byScreen, room * EdgeReachFraction));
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
