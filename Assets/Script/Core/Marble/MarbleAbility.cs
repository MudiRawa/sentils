using Sentils.VFXJuice;
using UnityEngine;

namespace Sentils.Gameplay
{
    // Perilaku khusus kelereng TEMBAK. Dipasang SlingshotController saat menembak.
    // Alur: Attach -> Setup (stat + warna + aura) -> FixedUpdate / OnCollisionEnter (poin dan efek).
    // Angka stat per jenis ada di MarbleData.cs. Efek umum (pantul, target jatuh) ada di Marble.cs.
    [RequireComponent(typeof(Rigidbody))]
    public class MarbleAbility : MonoBehaviour
    {
        // Angka yang bisa disetel
        const float KarbitRadius = 2f;       // radius ledakan (meter)
        const float KarbitForce = 8f;        // kekuatan dorong di pusat ledakan
        const float RetakSpreadAngle = 25f;  // sudut sebar dua belahan (derajat)
        const float RetakChildScale = 0.6f;  // ukuran belahan dibanding induk
        const float MagnetRadius = 1.8f;     // jangkauan tarik Magnet (meter)
        const float MagnetPull = 5f;         // kekuatan tarik terkuat
        const int HantuMaxPierce = 2;        // jumlah target yang ditembus Hantu
        const float StopSpeed = 0.2f;        // di bawah ini dianggap diam
        const float StopTime = 0.6f;         // diam selama ini = aura dimatikan

        // Jenis kelereng pada tembakan yang sedang jalan (dibaca GameManager dan Marble)
        public static MarbleType CurrentShotType { get; private set; }
        public MarbleType Type { get; private set; }

        Marble _marble;
        Rigidbody _rb;
        SphereCollider _col;
        Vector3 _lastVelocity;   // kecepatan sebelum benturan
        bool _firstImpactDone;   // Karbit dan Retak hanya bereaksi sekali
        bool _sniperPaid;        // bonus Mata Kucing hanya sekali
        int _wallBounces;
        int _pierced;
        GameObject _aura, _beam;
        Transform _beamTarget;
        float _restTimer;
        bool _hasMoved, _stopped;

        // Dipanggil dari SlingshotController.Shoot()
        public static MarbleAbility Attach(GameObject go, MarbleType type)
        {
            var ability = go.GetComponent<MarbleAbility>();
            if (ability == null) ability = go.AddComponent<MarbleAbility>();
            CurrentShotType = type;
            ability.Setup(type);
            return ability;
        }

        // Terapkan stat, warna, dan aura sesuai jenis
        void Setup(MarbleType type)
        {
            Type = type;
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<SphereCollider>();
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;   // cegah tembus lantai/target saat melaju cepat
            _marble = GetComponent<Marble>();
            if (_marble == null) _marble = gameObject.AddComponent<Marble>();

            var stats = MarbleDatabase.Get(type);
            _rb.mass *= stats.Mass;
            _rb.linearDamping *= stats.Drag;
            _rb.angularDamping *= stats.Drag;
            _col.sharedMaterial = MarbleDatabase.GetMaterial(type);
            if (!ApplySkin(type)) ApplyTint(stats.Tint);   // pakai model 3D kalau ada, kalau tidak pakai warna

            _marble.IgnoresWind = type == MarbleType.MataKucing;           // kebal angin
            _marble.SuppressDefaultHitVfx = type == MarbleType.GotriBesi;  // punya efek benturan sendiri

            if (type == MarbleType.Sultan) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.Sultan);
            if (type == MarbleType.Hantu) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.Hantu);
            if (type == MarbleType.Magnet) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.Magnet);
            if (type == MarbleType.BolaBekel) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.BolaBekel);
            if (type == MarbleType.MataKucing) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.MataKucing);
        }

        // Pasang model 3D dari Resources/MarbleSkins/<Jenis>. Prefab-nya dibuat lewat menu
        // Sentils > Marble > Generate Marble Skins. Return false kalau jenis ini belum punya model.
        bool ApplySkin(MarbleType type)
        {
            if (transform.Find("Skin") != null) return true;   // sudah punya (misal belahan Retak mewarisi dari induk)

            var prefab = Resources.Load<GameObject>("MarbleSkins/" + type);
            if (prefab == null) return false;

            var bawaan = GetComponent<MeshRenderer>();
            if (bawaan != null) bawaan.enabled = false;   // sembunyikan bola bawaan, collider tetap

            var skin = Instantiate(prefab, transform);
            skin.name = "Skin";
            skin.transform.localPosition = Vector3.zero;
            skin.transform.localRotation = Quaternion.identity;
            return true;
        }

        // Warna badan (kosong = warna prefab). Hanya dipakai kalau jenis belum punya model 3D.
        void ApplyTint(Color? tint)
        {
            if (tint == null) return;
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
            {
                Material m = r.material;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint.Value);
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint.Value);
            }
        }

        void FixedUpdate()
        {
            _lastVelocity = _rb.linearVelocity;   // disimpan sebelum fisika jalan
            float speed = _lastVelocity.magnitude;

            // Sudah diam cukup lama -> matikan aura dan garis tarik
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

            if (Type == MarbleType.Hantu) TryPierce(speed);
            if (Type == MarbleType.Magnet) PullTargets(speed);
        }

        void OnCollisionEnter(Collision c)
        {
            ContactPoint cp = c.GetContact(0);
            if (cp.normal.y > 0.7f) return;   // lantai, abaikan

            var other = c.collider.GetComponent<Marble>();
            bool isWall = other == null && Mathf.Abs(cp.normal.y) < 0.5f;
            bool hitTarget = other != null && other.IsTarget;

            // Bola Bekel: memantul dinding -> +2 Mult
            if (isWall)
            {
                _wallBounces++;
                if (Type == MarbleType.BolaBekel) AddMult(2);
            }

            if (hitTarget)
            {
                // Gotri Besi: kena target -> +35 Chips
                if (Type == MarbleType.GotriBesi)
                {
                    AddChips(35);
                    VFXDirector.PlayGotriHeavyHit(cp.point, c.relativeVelocity.magnitude);
                }

                // Mata Kucing: kena target sebelum memantul dinding -> +50 Chips (sekali)
                if (Type == MarbleType.MataKucing && _wallBounces == 0 && !_sniperPaid)
                {
                    _sniperPaid = true;
                    AddChips(50);
                }
            }

            // Karbit meledak dan Retak membelah, hanya di benturan pertama
            if (!_firstImpactDone && (isWall || other != null))
            {
                _firstImpactDone = true;
                if (Type == MarbleType.Karbit) Explode(cp.point);
                if (Type == MarbleType.Retak) Split();
            }
        }

        // Karbit: hempaskan semua kelereng dalam radius ledakan
        void Explode(Vector3 point)
        {
            VFXDirector.PlayKarbitExplosion(point, KarbitRadius);
            foreach (var hit in Physics.OverlapSphere(point, KarbitRadius))
            {
                var body = hit.attachedRigidbody;
                if (body == null || body == _rb) continue;
                body.AddExplosionForce(KarbitForce, point, KarbitRadius, 0f, ForceMode.Impulse);
            }
        }

        // Retak: ganti diri dengan dua kelereng kecil yang melebar kiri dan kanan
        void Split()
        {
            Vector3 dir = _lastVelocity;
            dir.y = 0f;
            dir = dir.sqrMagnitude < 0.01f ? transform.forward : dir.normalized;
            float speed = _lastVelocity.magnitude * 0.8f;

            VFXDirector.PlayRetakSplit(transform.position, dir);

            for (int i = -1; i <= 1; i += 2)   // -1 = kiri, +1 = kanan
            {
                Vector3 side = Vector3.Cross(Vector3.up, dir) * i;
                var child = Instantiate(gameObject, transform.position + side * 0.3f, Quaternion.identity);
                child.transform.localScale = transform.localScale * RetakChildScale;

                var body = child.GetComponent<Rigidbody>();
                body.mass *= 0.5f;
                body.angularVelocity = Vector3.zero;
                body.linearVelocity = Quaternion.AngleAxis(i * RetakSpreadAngle, Vector3.up) * dir * speed;

                child.GetComponent<MarbleAbility>().Setup(MarbleType.Default);   // belahan tidak membelah lagi
            }
            Destroy(gameObject);
        }

        // Hantu: lewati dua target pertama tanpa kehilangan kecepatan, +3 Mult tiap target
        void TryPierce(float speed)
        {
            if (_pierced >= HantuMaxPierce || speed < 0.5f) return;

            float radius = _col.radius * transform.lossyScale.x * 0.9f;
            float reach = speed * Time.fixedDeltaTime * 1.5f + 0.1f;
            if (!Physics.SphereCast(transform.position, radius, _lastVelocity.normalized, out RaycastHit hit,
                    reach, ~0, QueryTriggerInteraction.Ignore))
                return;

            var target = hit.collider.GetComponent<Marble>();
            if (target == null || !target.IsTarget || target.IsKnockedOut) return;

            Physics.IgnoreCollision(_col, hit.collider, true);   // matikan tabrakan sebelum terjadi
            _pierced++;
            AddMult(3);
            VFXDirector.PlayHantuPierce(hit.point);
        }

        // Magnet: tarik target di dekatnya saat menggelinding, garis VFX ke yang terdekat
        void PullTargets(float speed)
        {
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

                Vector3 toMe = transform.position - m.transform.position;
                toMe.y = 0f;
                float d = toMe.magnitude;
                if (d > MagnetRadius || d < 0.01f) continue;

                // makin dekat makin kuat
                m.Body.AddForce(toMe / d * (MagnetPull * (1f - d / MagnetRadius)), ForceMode.Acceleration);

                if (d < best)
                {
                    best = d;
                    nearest = m;
                }
            }
            SetBeamTarget(nearest != null ? nearest.transform : null);
        }

        void SetBeamTarget(Transform target)
        {
            if (target == _beamTarget) return;
            VFXDirector.DetachMagnetBeam(_beam);
            _beam = target != null ? VFXDirector.AttachMagnetBeam(transform, target) : null;
            _beamTarget = target;
        }

        void StopEffects()
        {
            _stopped = true;
            VFXDirector.DetachMarbleAura(_aura);
            VFXDirector.DetachMagnetBeam(_beam);
            _aura = null;
            _beam = null;
            _beamTarget = null;
        }

        static void AddChips(int amount)
        {
            if (GameManager.Instance != null) GameManager.Instance.ScoreChips += amount;
        }

        static void AddMult(int amount)
        {
            if (GameManager.Instance != null) GameManager.Instance.ScoreMult += amount;
        }
    }
}
