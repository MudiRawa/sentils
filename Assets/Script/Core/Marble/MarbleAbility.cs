using Sentils.VFXJuice;
using UnityEngine;

namespace Sentils.Gameplay
{
    // =====================================================================================
    //  MarbleAbility: perilaku khusus kelereng TEMBAK (Gotri Besi, Karbit, Retak, dst.)
    //
    //  ALUR:
    //    1. SlingshotController.Shoot() membuat kelereng, lalu memanggil MarbleAbility.Attach().
    //    2. Setup() menerapkan stat (berat, gesekan, pantulan) dan memasang aura VFX.
    //    3. Selama kelereng bergerak:
    //         FixedUpdate()       -> Hantu menembus target, Magnet menarik target
    //         OnCollisionEnter()  -> skor (Chips/Mult), ledakan Karbit, belahan Retak
    //
    //  YANG TIDAK DI SINI:
    //    - Efek umum (pantul dinding, benturan biasa, target jatuh) ada di Marble.cs
    //    - Angka stat per jenis ada di MarbleData.cs
    //    - Tampilan efek ada di prefab VFX (Assets/VFX/Prefabs), dipanggil lewat VFXDirector
    // =====================================================================================
    [RequireComponent(typeof(Rigidbody))]
    public class MarbleAbility : MonoBehaviour
    {
        // ---------------------------------------------------------------------------------
        //  ANGKA YANG BISA DISETEL
        //  GDD hanya menulis "radius kecil" atau "tarikan lemah", jadi angkanya ditentukan di sini.
        // ---------------------------------------------------------------------------------
        const float KarbitRadius = 2f;        // radius ledakan Karbit (meter)
        const float KarbitForce = 8f;         // dorongan di pusat ledakan, mengecil sampai 0 di tepi radius

        const float RetakSpreadAngle = 25f;   // sudut sebar dua anak kelereng (derajat dari arah laju)
        const float RetakChildScale = 0.6f;   // ukuran anak kelereng dibanding induknya

        const float MagnetRadius = 1.8f;      // jangkauan tarik Magnet (meter). Cincin VFX-nya berjari-jari 1,6
        const float MagnetPull = 5f;          // percepatan tarik terkuat (di dekat Magnet), mengecil ke tepi

        const int HantuMaxPierce = 2;         // Hantu menembus target pertama dan kedua

        const float StopSpeed = 0.2f;         // kecepatan di bawah ini dianggap diam
        const float StopTime = 0.6f;          // diam selama ini = aura dan garis tarik dimatikan

        /// <summary>
        /// Jenis kelereng pada tembakan yang sedang berjalan.
        /// Dibaca GameManager (bonus Sultan) dan Marble (efek koin saat target jatuh).
        /// </summary>
        public static MarbleType CurrentShotType { get; private set; }

        /// <summary>Jenis kelereng ini.</summary>
        public MarbleType Type { get; private set; }

        // ---------------------------------------------------------------------------------
        //  DATA INTERNAL
        // ---------------------------------------------------------------------------------
        Marble _marble;
        Rigidbody _rb;
        SphereCollider _col;

        Vector3 _lastVelocity;       // kecepatan sebelum langkah fisika = kecepatan sebelum benturan
        bool _firstImpactDone;       // Karbit dan Retak hanya bereaksi pada benturan pertama
        bool _sniperPaid;            // Mata Kucing: bonus +50 Chips hanya sekali per tembakan
        int _wallBounces;            // jumlah pantulan dinding (untuk Mata Kucing)
        int _pierced;                // jumlah target yang sudah ditembus (untuk Hantu)

        GameObject _aura;            // aura VFX yang menempel di kelereng
        GameObject _beam;            // garis tarik VFX milik Magnet
        Transform _beamTarget;       // target yang sedang dihubungkan garis tarik
        float _restTimer;            // berapa lama kelereng sudah diam
        bool _hasMoved, _stopped;

        // =================================================================================
        //  PEMASANGAN
        // =================================================================================

        /// <summary>
        /// Pasang perilaku jenis tertentu ke kelereng yang baru ditembak.
        /// Dipanggil dari SlingshotController.Shoot().
        /// </summary>
        public static MarbleAbility Attach(GameObject go, MarbleType type)
        {
            var ability = go.GetComponent<MarbleAbility>();
            if (ability == null) ability = go.AddComponent<MarbleAbility>();

            CurrentShotType = type;
            ability.Setup(type);
            return ability;
        }

        /// <summary>Terapkan stat dari MarbleData dan pasang aura VFX sesuai jenis.</summary>
        void Setup(MarbleType type)
        {
            Type = type;
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<SphereCollider>();

            // Kelereng tembak di prefab belum punya Marble, jadi ditambahkan di sini.
            _marble = GetComponent<Marble>();
            if (_marble == null) _marble = gameObject.AddComponent<Marble>();

            // Pengali dari sheet GDD. Nilai dasar (berat, gesekan) diambil dari Rigidbody di prefab.
            var stats = MarbleDatabase.Get(type);
            _rb.mass *= stats.Mass;
            _rb.linearDamping *= stats.Drag;
            _rb.angularDamping *= stats.Drag;
            _col.sharedMaterial = MarbleDatabase.GetMaterial(type);
            ApplyTint(stats.Tint);

            // Penanda untuk sistem lain
            _marble.IgnoresWind = type == MarbleType.MataKucing;           // sistem angin melewati kelereng ini
            _marble.SuppressDefaultHitVfx = type == MarbleType.GotriBesi;  // Gotri punya efek benturan sendiri

            // Aura VFX yang menempel di kelereng (Gotri, Karbit, dll. tidak punya aura)
            if (type == MarbleType.Sultan) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.Sultan);
            if (type == MarbleType.Hantu) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.Hantu);
            if (type == MarbleType.Magnet) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.Magnet);
        }

        /// <summary>
        /// Warnai badan kelereng sesuai jenisnya (null = biarkan warna prefab).
        /// Anak kelereng Retak memanggil Setup(Default) dengan tint kosong, jadi warna pink induknya tetap terbawa.
        /// </summary>
        void ApplyTint(Color? tint)
        {
            if (tint == null) return;

            foreach (var r in GetComponentsInChildren<MeshRenderer>())
            {
                Material m = r.material;   // salinan material, jadi prefab asli tidak ikut berubah
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint.Value);   // URP Lit
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint.Value);           // shader lama
            }
        }

        // =================================================================================
        //  SETIAP LANGKAH FISIKA
        // =================================================================================

        void FixedUpdate()
        {
            // Simpan kecepatan SEBELUM fisika berjalan. Kalau benturan terjadi di langkah ini,
            // _lastVelocity masih kecepatan sebelum benturan (dipakai Retak dan Hantu).
            _lastVelocity = _rb.linearVelocity;
            float speed = _lastVelocity.magnitude;

            CheckIfStopped(speed);

            if (Type == MarbleType.Hantu) TryPierce(speed);
            if (Type == MarbleType.Magnet) PullTargets(speed);
        }

        /// <summary>Kalau kelereng sudah diam cukup lama, matikan aura dan garis tarik.</summary>
        void CheckIfStopped(float speed)
        {
            if (speed > StopSpeed)
            {
                _hasMoved = true;
                _restTimer = 0f;
            }
            else if (_hasMoved && !_stopped)
            {
                _restTimer += Time.fixedDeltaTime;
                if (_restTimer > StopTime) StopEffects();
            }
        }

        // =================================================================================
        //  BENTURAN
        // =================================================================================

        void OnCollisionEnter(Collision c)
        {
            ContactPoint cp = c.GetContact(0);
            if (cp.normal.y > 0.7f) return;   // menyentuh lantai, bukan benturan

            var other = c.collider.GetComponent<Marble>();
            bool isWall = other == null && Mathf.Abs(cp.normal.y) < 0.5f;   // benda non-kelereng berbidang tegak
            bool hitTarget = other != null && other.IsTarget;
            float speed = c.relativeVelocity.magnitude;

            // --- Pantulan dinding
            if (isWall)
            {
                _wallBounces++;
                if (Type == MarbleType.BolaBekel) AddMult(2);   // Bola Bekel: +2 Mult tiap pantul
            }

            // --- Mengenai target
            if (hitTarget)
            {
                if (Type == MarbleType.GotriBesi)
                {
                    AddChips(35);                                       // Gotri Besi: +35 Chips tiap kena
                    VFXDirector.PlayGotriHeavyHit(cp.point, speed);
                }

                // Mata Kucing: +50 Chips kalau langsung kena target sebelum memantul dinding
                if (Type == MarbleType.MataKucing && _wallBounces == 0 && !_sniperPaid)
                {
                    _sniperPaid = true;
                    AddChips(50);
                }
            }

            // --- Benturan pertama (dinding atau kelereng lain): Karbit meledak, Retak membelah
            if (!_firstImpactDone && (isWall || other != null))
            {
                _firstImpactDone = true;
                if (Type == MarbleType.Karbit) Explode(cp.point);
                if (Type == MarbleType.Retak) Split();
            }
        }

        // =================================================================================
        //  KARBIT: ledakan di benturan pertama
        // =================================================================================

        /// <summary>Menghempaskan semua kelereng dalam radius ledakan, dan memainkan VFX ledakan.</summary>
        void Explode(Vector3 point)
        {
            VFXDirector.PlayKarbitExplosion(point, KarbitRadius);

            foreach (var hit in Physics.OverlapSphere(point, KarbitRadius))
            {
                var body = hit.attachedRigidbody;
                if (body == null || body == _rb) continue;   // lewati yang bukan benda fisik dan Karbit sendiri

                // upwardsModifier 0 = hempasan tetap mendatar, kelereng tidak melompat
                body.AddExplosionForce(KarbitForce, point, KarbitRadius, 0f, ForceMode.Impulse);
            }
        }

        // =================================================================================
        //  RETAK: membelah jadi dua kelereng kecil di benturan pertama
        // =================================================================================

        /// <summary>Ganti kelereng ini dengan dua kelereng kecil yang melebar ke kiri dan kanan.</summary>
        void Split()
        {
            // Arah laju sebelum benturan (mendatar)
            Vector3 dir = _lastVelocity;
            dir.y = 0f;
            dir = dir.sqrMagnitude < 0.01f ? transform.forward : dir.normalized;
            float speed = _lastVelocity.magnitude * 0.8f;   // anak kelereng sedikit lebih pelan dari induk

            VFXDirector.PlayRetakSplit(transform.position, dir);

            // i = -1 untuk anak kiri, i = +1 untuk anak kanan
            for (int i = -1; i <= 1; i += 2)
            {
                // Geser sedikit ke samping supaya dua anak tidak saling menumpuk
                Vector3 side = Vector3.Cross(Vector3.up, dir) * i;
                var child = Instantiate(gameObject, transform.position + side * 0.3f, Quaternion.identity);
                child.transform.localScale = transform.localScale * RetakChildScale;

                var body = child.GetComponent<Rigidbody>();
                body.mass *= 0.5f;
                body.angularVelocity = Vector3.zero;
                body.linearVelocity = Quaternion.AngleAxis(i * RetakSpreadAngle, Vector3.up) * dir * speed;

                // Anak kelereng menjadi kelereng polos, jadi tidak membelah lagi
                child.GetComponent<MarbleAbility>().Setup(MarbleType.Default);
            }

            Destroy(gameObject);   // induknya diganti dua anak
        }

        // =================================================================================
        //  HANTU: menembus dua target pertama
        // =================================================================================

        /// <summary>
        /// Cek ke depan apakah ada target di jalur. Kalau ada, tabrakan dengannya dimatikan
        /// SEBELUM terjadi, sehingga kecepatan tidak hilang dan target tidak terdorong.
        /// </summary>
        void TryPierce(float speed)
        {
            if (_pierced >= HantuMaxPierce || speed < 0.5f) return;

            // Sapuan bola ke depan sejauh gerakan 1,5 langkah fisika
            float radius = _col.radius * transform.lossyScale.x * 0.9f;
            float reach = speed * Time.fixedDeltaTime * 1.5f + 0.1f;
            if (!Physics.SphereCast(transform.position, radius, _lastVelocity.normalized, out RaycastHit hit,
                    reach, ~0, QueryTriggerInteraction.Ignore))
                return;

            var target = hit.collider.GetComponent<Marble>();
            if (target == null || !target.IsTarget || target.IsKnockedOut) return;

            Physics.IgnoreCollision(_col, hit.collider, true);   // lewati target ini selamanya
            _pierced++;
            AddMult(3);                                          // Hantu: +3 Mult tiap target yang ditembus
            VFXDirector.PlayHantuPierce(hit.point);
        }

        // =================================================================================
        //  MAGNET: menarik target di dekatnya
        // =================================================================================

        /// <summary>Tarik semua target dalam jangkauan ke arah Magnet, dan hubungkan garis ke yang terdekat.</summary>
        void PullTargets(float speed)
        {
            // Hanya menarik saat menggelinding
            if (speed < 0.5f)
            {
                SetBeamTarget(null);
                return;
            }

            Marble nearest = null;
            float best = MagnetRadius;
            foreach (var m in Marble.All)
            {
                if (!m.IsTarget || m.IsKnockedOut || m.Body == null) continue;

                // Arah dari target ke Magnet (mendatar) dan jaraknya
                Vector3 toMe = transform.position - m.transform.position;
                toMe.y = 0f;
                float d = toMe.magnitude;
                if (d > MagnetRadius || d < 0.01f) continue;

                // Makin dekat, makin kuat tariknya
                m.Body.AddForce(toMe / d * (MagnetPull * (1f - d / MagnetRadius)), ForceMode.Acceleration);

                if (d < best)
                {
                    best = d;
                    nearest = m;
                }
            }
            SetBeamTarget(nearest != null ? nearest.transform : null);
        }

        /// <summary>Pindahkan garis tarik VFX ke target baru (atau matikan kalau null).</summary>
        void SetBeamTarget(Transform target)
        {
            if (target == _beamTarget) return;

            VFXDirector.DetachMagnetBeam(_beam);
            _beam = target != null ? VFXDirector.AttachMagnetBeam(transform, target) : null;
            _beamTarget = target;
        }

        // =================================================================================
        //  BANTUAN
        // =================================================================================

        /// <summary>Matikan aura dan garis tarik (dipanggil saat kelereng sudah berhenti).</summary>
        void StopEffects()
        {
            _stopped = true;
            VFXDirector.DetachMarbleAura(_aura);
            VFXDirector.DetachMagnetBeam(_beam);
            _aura = null;
            _beam = null;
            _beamTarget = null;
        }

        /// <summary>Tambah Chips ke skor tembakan ini.</summary>
        static void AddChips(int amount)
        {
            if (GameManager.Instance != null) GameManager.Instance.ScoreChips += amount;
        }

        /// <summary>Tambah Mult ke skor tembakan ini.</summary>
        static void AddMult(int amount)
        {
            if (GameManager.Instance != null) GameManager.Instance.ScoreMult += amount;
        }
    }
}
