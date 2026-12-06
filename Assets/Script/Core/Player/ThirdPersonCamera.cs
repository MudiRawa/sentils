using UnityEngine;
using UnityEngine.InputSystem;

namespace Sentils.Gameplay
{
    /// <summary>
    /// POV "main kelereng": kamera nongkrong di belakang kelereng yang mau disentil
    /// (LaunchOrigin), lalu mengikuti kelereng tembak saat meluncur. Setelah berhenti,
    /// kamera balik ke belakang LaunchOrigin supaya bisa bidik tembakan berikutnya.
    /// Klik-kanan + geser mouse = putar sudut pandang (opsional).
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [Header("Referensi")]
        public Transform LaunchOrigin;      // kelereng yang siap disentil
        public Arena Arena;                 // opsional: arah hadap default ke tengah arena

        [Header("Third person")]
        public float FollowDistance = 4.5f; // jarak kamera di belakang kelereng
        public float LookAhead = 5f;        // titik lihat di depan kelereng saat siap bidik
        public float FollowLookAhead = 3.5f;// titik lihat di depan kelereng saat mengikuti
        public float SmoothTime = 0.12f;    // kehalusan mengikuti

        [Header("Orbit (opsional)")]
        public bool OrbitWithRightMouse = true;
        public float OrbitSpeed = 0.18f;    // derajat per pixel
        public float MinPitch = 8f;
        public float MaxPitch = 50f;

        [Header("Batas Orbit Kiri-Kanan")]
        public bool LimitYaw = true;
        public float MaxYawFromDefault = 75f; // derajat maksimal ke kiri/kanan dari arah awal

        float _yaw;
        float _defaultYaw;                 // arah hadap awal (dari LaunchOrigin ke tengah arena)
        float _pitch = 28f;
        Vector3 _followForward;
        Vector3 _positionVelocity;
        bool _ready;
        bool _wasReady;   // deteksi giliran baru supaya kamera balik ke posisi awal

        void Start()
        {
            ResetView();
            SnapToTarget();
        }

        /// <summary>Arah default: dari LaunchOrigin ke tengah arena (atau +Z).</summary>
        public void ResetView()
        {
            Vector3 dir = Vector3.forward;
            if (LaunchOrigin != null && Arena != null)
            {
                Vector3 toCenter = Arena.Center - LaunchOrigin.position;
                toCenter.y = 0f;
                if (toCenter.sqrMagnitude > 0.001f) dir = toCenter.normalized;
            }
            _yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            _defaultYaw = _yaw;
            _pitch = 28f;
            _followForward = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            _ready = true;
        }

        void Update()
        {
            if (!OrbitWithRightMouse) return;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.rightButton.isPressed) return;

            Vector2 delta = mouse.delta.ReadValue();
            _yaw += delta.x * OrbitSpeed;
            if (LimitYaw)
            {
                // Batasi putaran kiri-kanan relatif ke arah awal, supaya tidak bisa mutar 360 derajat.
                float offset = Mathf.Clamp(Mathf.DeltaAngle(_defaultYaw, _yaw),
                    -MaxYawFromDefault, MaxYawFromDefault);
                _yaw = _defaultYaw + offset;
            }
            _pitch = Mathf.Clamp(_pitch - delta.y * OrbitSpeed, MinPitch, MaxPitch);
        }

        void LateUpdate()
        {
            if (!_ready) return;

            // Begitu giliran menembak berikutnya siap, kamera WAJIB balik ke belakang
            // kelereng (posisi + sudut awal), tidak boleh diam di belakang bola lama.
            bool readyToShoot = IsReadyToShoot();
            if (readyToShoot && !_wasReady)
            {
                ResetView();     // kembalikan yaw/pitch ke arah default arena
                SnapToTarget();  // dan tempel ke posisi awal tanpa delay
            }
            _wasReady = readyToShoot;

            Vector3 focus = LaunchOrigin != null ? LaunchOrigin.position : Vector3.zero;
            Vector3 velocityDir = Vector3.zero;
            bool following = !readyToShoot && TryGetFollowTarget(out focus, out velocityDir);
            if (following)
            {
                // Arah belakang mengikuti laju kelereng, tapi dihaluskan supaya tidak menyentak
                // saat kelereng memantul dinding.
                float blend = 1f - Mathf.Exp(-8f * Time.deltaTime);
                Vector3 next = Vector3.Lerp(_followForward, velocityDir, blend);
                _followForward = next.sqrMagnitude < 0.0001f ? velocityDir : next.normalized;
            }
            else
            {
                Vector3 flatForward = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
                _followForward = Vector3.Slerp(_followForward, flatForward,
                    1f - Mathf.Exp(-10f * Time.deltaTime)).normalized;
            }

            GetPose(focus, following, out Vector3 targetPos, out Quaternion targetRot);

            transform.position = Vector3.SmoothDamp(transform.position, targetPos,
                ref _positionVelocity, Mathf.Max(0.01f, SmoothTime));
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot,
                1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        // Giliran siap = tidak sedang menunggu skor dan masih ada tembakan.
        bool IsReadyToShoot()
        {
            var gm = GameManager.Instance;
            return gm == null || (!gm.IsSettling && gm.ShotsLeft > 0);
        }

        // Ambil target: kelereng tembak yang sedang meluncur. Kalau tidak ada, pakai LaunchOrigin.
        bool TryGetFollowTarget(out Vector3 focus, out Vector3 velocityDir)
        {
            focus = LaunchOrigin != null ? LaunchOrigin.position : Vector3.zero;
            velocityDir = _followForward;
            var shot = ShotMarble.ActiveShot;
            if (shot == null || shot.Body == null || !shot.IsMoving) return false;
            var gm = GameManager.Instance;
            if (gm != null && gm.Arena != null && gm.Arena.IsOutside(shot.transform.position))
                return false;   // bola sudah keluar arena: jangan diikuti

            focus = shot.transform.position;
            Vector3 v = shot.Body.linearVelocity;
            v.y = 0f;
            if (v.sqrMagnitude < 0.09f) return false;
            velocityDir = v.normalized;
            return true;
        }

        void GetPose(Vector3 focus, bool following, out Vector3 targetPos, out Quaternion targetRot)
        {
            // Kamera di belakang focus, terangkat sesuai pitch.
            float pitch = _pitch * Mathf.Deg2Rad;
            Vector3 camDir = -_followForward * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
            targetPos = focus + camDir * FollowDistance;
            targetPos.y = Mathf.Max(targetPos.y, 0.6f); // jangan masuk ke bawah lantai

            Vector3 look = focus + _followForward * (following ? FollowLookAhead : LookAhead)
                           + Vector3.up * 0.3f;
            Vector3 toLook = look - targetPos;
            if (toLook.sqrMagnitude < 0.001f) toLook = _followForward;
            // LookRotation tidak boleh sejajar dengan up (bisa menghasilkan rotasi NaN).
            if (Mathf.Abs(Vector3.Dot(toLook.normalized, Vector3.up)) > 0.99f)
                toLook += _followForward * 0.5f;
            targetRot = Quaternion.LookRotation(toLook.normalized, Vector3.up);
        }

        void SnapToTarget()
        {
            GetPose(LaunchOrigin != null ? LaunchOrigin.position : Vector3.zero, false,
                out Vector3 pos, out Quaternion rot);
            transform.SetPositionAndRotation(pos, rot);
            _positionVelocity = Vector3.zero;
        }
    }
}
