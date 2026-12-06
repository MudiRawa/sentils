using System.Collections;
using System.Collections.Generic;
using Sentils.VFXJuice;
using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Kelereng TEMBAK versi baru. GameObject dibuat dari nol memakai MarbleDefinition,
    /// tidak butuh prefab, Marble.cs, atau MarbleAbility.cs pada kelereng tembak.
    /// Model FBX dari aset langsung dipasang lalu dinormalisasi ke ukuran collider,
    /// jadi tidak lagi bergantung pada skala import FBX yang不一致.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class ShotMarble : MonoBehaviour
    {
        // diameter kelereng = ukuran asli prefab Kelereng Default (0.55 m), sama dengan kelereng target
        public const float ColliderRadius = 0.275f;
        // posisi lama dirancang untuk kelereng 1 m (jari 0.5) -> diturunkan supaya tetap menyentuh tanah
        public const float TurunDariLama = 0.5f - ColliderRadius;
        const float StopSpeed = 0.2f;
        const float StopTime = 0.6f;

        [Header("Hilang otomatis")]
        public float DespawnDelay = 1.2f;        // jeda setelah bola berhenti lalu hilang
        public float OutsideDespawnDelay = 0.6f; // jeda setelah keluar arena lalu hilang
        public float MaxLifetime = 12f;          // pengaman kalau bola tidak pernah berhenti

        public static MarbleType CurrentShotType { get; private set; }

        // Kelereng tembak yang sedang dipakai kamera third person.
        public static ShotMarble ActiveShot { get; private set; }

        public MarbleType Type { get; private set; }

        public Rigidbody Body => _rb;
        public bool IsMoving => _rb != null && _rb.linearVelocity.sqrMagnitude > 0.09f;

        public static void SetActiveShot(ShotMarble shot) { ActiveShot = shot; }

        // Dipakai Marble.cs supaya efek benturan default tidak dobel dengan efek Gotri.
        public bool SuppressDefaultHitVfx { get; private set; }

        static readonly Dictionary<int, Material> TintMaterials = new Dictionary<int, Material>();

        MarbleDefinition _def;
        Rigidbody _rb;
        SphereCollider _col;
        Vector3 _lastVelocity;
        bool _firstImpactDone, _sniperPaid, _stopped, _hasMoved, _despawning, _insideArena, _grounded;
        float _age;
        int _wallBounces, _pierced;
        GameObject _aura, _beam;
        Transform _beamTarget;
        float _restTimer;

        /// <summary>Buat kelereng tembak lengkap dari data. Tidak perlu prefab.</summary>
        public static ShotMarble Spawn(MarbleType type, Vector3 position, Vector3 velocity,
            float scale = 1f, float massMultiplier = 1f, bool setAsCurrentShot = true)
        {
            var def = MarbleDatabase.Get(type);

            var go = new GameObject("Shot_" + type);
            if (setAsCurrentShot) position.y -= TurunDariLama;   // tembakan dari ketapel: dasar tetap di tanah
            go.transform.position = position;
            go.transform.localScale = Vector3.one * scale;

            var col = go.AddComponent<SphereCollider>();
            col.radius = ColliderRadius;
            col.sharedMaterial = MarbleDatabase.GetMaterial(type);

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = def.Mass * massMultiplier;
            // Fisika pasir: hambatan + gesekan tinggi + hambatan guling supaya tidak meluncur terus.
            // linear damping memperhitungkan pengali Boss Modifier (mis. Tanah Becek 2x).
            rb.linearDamping = MarblePhysics.EffectiveLinearDamping;
            rb.angularDamping = MarblePhysics.AngularDamping * def.Drag;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = velocity;

            var shot = go.AddComponent<ShotMarble>();
            shot.Setup(type, def, rb, col);

            // varian warna untuk tembakan berikutnya diacak ulang (pecahan Retak ikut warna induknya)
            if (setAsCurrentShot)
            {
                _varian = -1;
                VarianVersion++;
            }

            // Belahan Retak memanggil Spawn dengan setAsCurrentShot=false supaya
            // bonus Sultan/GameManager tetap mengikuti tembakan utama.
            if (setAsCurrentShot)
            {
                CurrentShotType = type;
                ActiveShot = shot;
            }
            return shot;
        }

        void Setup(MarbleType type, MarbleDefinition def, Rigidbody rb, SphereCollider col)
        {
            Type = type;
            _def = def;
            _rb = rb;
            _col = col;
            SuppressDefaultHitVfx = def.SuppressDefaultHitVfx;

            AttachVisual();

            if (type == MarbleType.Sultan) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.Sultan);
            if (type == MarbleType.Hantu) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.Hantu);
            if (type == MarbleType.Magnet) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.Magnet);
            if (type == MarbleType.BolaBekel) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.BolaBekel);
            if (type == MarbleType.MataKucing) _aura = VFXDirector.AttachMarbleAura(transform, MarbleAura.MataKucing);
        }

        void AttachVisual() { CreateVisual(Type, transform); }

        /// <summary>
        /// Pasang model dari slot aset (atau bola warna Tint) sebagai child parent.
        /// Dipakai kelereng tembak dan kelereng "siap disentil" di LaunchOrigin.
        /// </summary>
        public static GameObject CreateVisual(MarbleType type, Transform parent)
        {
            var def = MarbleDatabase.Get(type);
            var model = PilihModel(def);
            GameObject skin;
            if (model != null)
            {
                skin = Instantiate(model, parent);
                skin.name = "Skin";
                skin.transform.localPosition = Vector3.zero;
                skin.transform.localRotation = Quaternion.identity;
                skin.transform.localScale = Vector3.one;
            }
            else
            {
                skin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skin.name = "Skin_Tint";
                skin.transform.SetParent(parent, false);
                skin.transform.localPosition = Vector3.zero;
                skin.transform.localRotation = Quaternion.identity;
                skin.transform.localScale = Vector3.one;

                var tempCollider = skin.GetComponent<Collider>();
                if (tempCollider != null)
                {
                    tempCollider.enabled = false;
                    Object.Destroy(tempCollider);
                }
                var renderer = skin.GetComponent<Renderer>();
                if (renderer != null) renderer.sharedMaterial = TintMaterial(def.Tint);
            }

            NormalizeSkin(skin, parent, def);
            return skin;
        }

        // Varian warna: kelereng siap-sentil & kelereng tembak pakai varian yang sama, lalu diacak lagi tiap tembakan
        static int _varian = -1;
        public static int VarianVersion { get; private set; }   // dibaca ReadyMarble untuk ganti tampilan

        static GameObject PilihModel(MarbleDefinition def)
        {
            var v = def.ModelVariants;
            if (v == null || v.Length == 0) return def.ModelPrefab;
            if (_varian < 0 || _varian > v.Length) _varian = Random.Range(0, v.Length + 1);   // 0 = model asli
            var pilih = _varian == 0 ? def.ModelPrefab : v[_varian - 1];
            return pilih != null ? pilih : def.ModelPrefab;
        }

        // Samakan ukuran visual dengan collider berapapun skala import FBX-nya.
        static void NormalizeSkin(GameObject skin, Transform parent, MarbleDefinition def)
        {
            Bounds b = Measure(skin);
            float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (size <= 0.001f) return;

            float parentScale = Mathf.Max(0.01f, parent.lossyScale.x);
            float target = ColliderRadius * 2f * parentScale;
            float factor = target / size * Mathf.Max(0.01f, def.ModelScale);
            skin.transform.localScale *= factor;

            // Pusatkan model ke tengah kelereng (pivot FBX sering tidak di tengah).
            Bounds after = Measure(skin);
            Vector3 offset = after.center - parent.position;
            skin.transform.localPosition -= offset / parentScale;
        }

        // ukur bola kaca saja (renderer terbesar); ulir warna di FBX letaknya geser
        static Bounds Measure(GameObject go)
        {
            Bounds best = new Bounds(go.transform.position, Vector3.zero);
            float vol = -1f;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                var s = r.bounds.size; float v = s.x * s.y * s.z;
                if (v > vol) { vol = v; best = r.bounds; }
            }
            return best;
        }

        static Material TintMaterial(Color color)
        {
            int key = color.GetHashCode();
            if (TintMaterials.TryGetValue(key, out var mat) && mat != null) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader) { name = "ShotTint_" + key };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            TintMaterials[key] = mat;
            return mat;
        }

        void FixedUpdate()
        {
            _lastVelocity = _rb.linearVelocity;
            float speed = _lastVelocity.magnitude;

            // Hambatan guling ala pasir supaya kelereng tidak menggelinding terus menerus.
            MarblePhysics.ApplyRollingResistance(_rb, _grounded);

            // Boss Modifier "Angin Puting Beliung": dorong konstan ke sisi kanan arena (+X).
            // Kelereng dengan IgnoresWind (mis. Mata Kucing) kebal.
            if (!(_def != null && _def.IgnoresWind) && BossModifierSystem.WindAcceleration != 0f && _rb != null && !_rb.isKinematic)
                _rb.AddForce(BossModifierSystem.WindForce, ForceMode.Acceleration);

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

            _age += Time.fixedDeltaTime;

            if (Type == MarbleType.Hantu) TryPierce(speed);
            if (Type == MarbleType.Magnet) PullTargets(speed);
            GuardFloor();

            // Bola yang keluar arena (atau terlalu lama berputar) segera kita hilangkan.
            if (!_despawning)
            {
                var gm = GameManager.Instance;
                bool outside = gm != null && gm.Arena != null && gm.Arena.IsOutside(transform.position);
                bool wasInside = _insideArena; // LaunchOrigin memang di luar arena saat spawn
                _insideArena = !outside;

                if (_age > MaxLifetime || (wasInside && _hasMoved && outside))
                    BeginDespawn(OutsideDespawnDelay);
            }
        }

        // Pengaman kalau kelereng tembus lantai di dalam arena (sama seperti Marble.cs lama).
        void GuardFloor()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Arena == null) return;

            Vector3 p = transform.position;
            Vector3 flat = p - gm.Arena.Center;
            flat.y = 0f;
            if (p.y < -0.3f && p.y > -3f && flat.magnitude < gm.Arena.Radius - 0.3f)
            {
                p.y = ColliderRadius + 0.05f;
                transform.position = p;
                var v = _rb.linearVelocity;
                v.y = 0f;
                _rb.linearVelocity = v;
            }
        }

        void OnCollisionStay(Collision c)
        {
            if (c.GetContact(0).normal.y > 0.7f)
            {
                _grounded = true;
                var v = _rb.linearVelocity;
                if (v.y > 0f)
                {
                    v.y = 0f;
                    _rb.linearVelocity = v;
                }
            }
        }

        void OnCollisionExit(Collision c)
        {
            // OnCollisionStay menyetel ulang _grounded tiap frame selama masih menyentuh alas.
            _grounded = false;
        }

        void OnCollisionEnter(Collision c)
        {
            ContactPoint cp = c.GetContact(0);
            if (cp.normal.y > 0.7f) return;   // lantai

            // Target masih ditandai Marble.cs di scene; kelereng tembak tidak memakainya.
            var other = c.collider.GetComponent<Marble>();
            bool isWall = other == null && Mathf.Abs(cp.normal.y) < 0.5f;
            bool hitTarget = other != null && other.IsTarget;

            if (isWall)
            {
                _wallBounces++;
                // Jimat Karet Gelang (+3 Mult per pantul dinding) & Koin Kerokan (hitung pantulan).
                ArtefakSystem.OnWallBounce();
                if (Type == MarbleType.BolaBekel)
                {
                    AddMult(_def.BonusMultPerWallBounce);
                    VFXDirector.PlayBekelBoing(cp.point, cp.normal, c.relativeVelocity.magnitude);   // Bola Bekel -> mantul -> efek boing
                }
            }

            if (hitTarget)
            {
                // Jimat Kotak Pensil Magnet menggandakan efek benturan kelereng spesial.
                int repeat = ArtefakSystem.MarbleHitRepeat;
                if (Type == MarbleType.GotriBesi)
                {
                    for (int i = 0; i < repeat; i++) AddChips(_def.BonusChipsOnTargetHit);
                    VFXDirector.PlayGotriHeavyHit(cp.point, c.relativeVelocity.magnitude);
                }

                if (Type == MarbleType.MataKucing && !_sniperPaid &&
                    (!_def.DirectHitRequiresCleanPath || _wallBounces == 0))
                {
                    _sniperPaid = true;
                    for (int i = 0; i < repeat; i++) AddChips(_def.DirectHitChips);
                }

                // Jimat Penghapus Karet: Gaco tidak terpental balik setelah menabrak target.
                // (OnCollisionEnter dipanggil setelah resolusi fisika, jadi buang komponen
                //  kecepatan yang menjauhi target / searah normal kontak.)
                if (ArtefakSystem.SuppressTargetBounce)
                {
                    Vector3 v = _rb.linearVelocity;
                    float along = Vector3.Dot(v, cp.normal);
                    if (along > 0f) _rb.linearVelocity = v - cp.normal * along;
                }
            }

            // Jimat Rautan Pensil (+2 Mult / benturan antar kelereng) & Penghapus Karet (+15 Chips
            // per benturan target). Kotak Pensil Magnet menggandakan keduanya.
            if (other != null)
            {
                ArtefakSystem.OnMarbleHit(hitTarget);
                // Mult tabrakan beruntun: kelereng ke-2 dst dalam 1 tembakan +1 Mult.
                if (GameManager.Instance != null) GameManager.Instance.RegisterMarbleHit(other);
            }

            if (!_firstImpactDone && (isWall || other != null))
            {
                _firstImpactDone = true;
                if (Type == MarbleType.Karbit) Explode(cp.point);
                if (Type == MarbleType.Retak) Split();
            }
        }

        void Explode(Vector3 point)
        {
            VFXDirector.PlayKarbitExplosion(point, _def.KarbitRadius);
            foreach (var hit in Physics.OverlapSphere(point, _def.KarbitRadius))
            {
                var body = hit.attachedRigidbody;
                if (body == null || body == _rb) continue;
                body.AddExplosionForce(_def.KarbitForce, point, _def.KarbitRadius, 0f, ForceMode.Impulse);
            }
        }

        void Split()
        {
            Vector3 dir = _lastVelocity;
            dir.y = 0f;
            dir = dir.sqrMagnitude < 0.01f ? transform.forward : dir.normalized;
            float speed = _lastVelocity.magnitude * _def.RetakSplitSpeedMultiplier;

            VFXDirector.PlayRetakSplit(transform.position, dir);

            int count = Mathf.Max(1, _def.RetakChildCount);
            ShotMarble firstChild = null;
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
                Vector3 side = Vector3.Cross(Vector3.up, dir) * t;
                Vector3 childVel = Quaternion.AngleAxis(t * _def.RetakSpreadAngle, Vector3.up) * dir * speed;

                var child = Spawn(MarbleType.Default, transform.position + side * 0.3f, childVel,
                    _def.RetakChildScale, _def.Mass * 0.5f, false);
                if (i == 0) firstChild = child;
            }
            // Kamera tetap mengikuti pecahan pertama (jenis tembakan utama tidak berubah).
            if (firstChild != null) SetActiveShot(firstChild);
            Destroy(gameObject);
        }

        void TryPierce(float speed)
        {
            if (_pierced >= _def.HantuMaxPierce || speed < 0.5f) return;

            float radius = _col.radius * transform.lossyScale.x * 0.9f;
            float reach = speed * Time.fixedDeltaTime * 1.5f + 0.1f;
            if (!Physics.SphereCast(transform.position, radius, _lastVelocity.normalized, out RaycastHit hit,
                    reach, ~0, QueryTriggerInteraction.Ignore))
                return;

            var target = hit.collider.GetComponent<Marble>();
            if (target == null || !target.IsTarget || target.IsKnockedOut) return;

            Physics.IgnoreCollision(_col, hit.collider, true);
            _pierced++;
            // Jimat Kotak Pensil Magnet juga menggandakan efek benturan Hantu.
            for (int i = 0; i < ArtefakSystem.MarbleHitRepeat; i++) AddMult(_def.BonusMultPerPierce);
            VFXDirector.PlayHantuPierce(hit.point);
        }

        void PullTargets(float speed)
        {
            if (speed < 0.5f)
            {
                SetBeamTarget(null);
                return;
            }

            Marble nearest = null;
            float best = _def.MagnetRadius;
            foreach (var m in Marble.All)
            {
                if (!m.IsTarget || m.IsKnockedOut || m.Body == null) continue;

                Vector3 toMe = transform.position - m.transform.position;
                toMe.y = 0f;
                float d = toMe.magnitude;
                if (d > _def.MagnetRadius || d < 0.01f) continue;

                m.Body.AddForce(toMe / d * (_def.MagnetPull * (1f - d / _def.MagnetRadius)), ForceMode.Acceleration);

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
            // Jimat Benang Kasur: catat apakah Gaco berhenti di dalam Lingkaran Kapur
            // (disebut sebelum bola hilang supaya info tetap ada saat skor dihitung).
            ArtefakSystem.RegisterShotStopped(transform.position);
            VFXDirector.DetachMarbleAura(_aura);
            VFXDirector.DetachMagnetBeam(_beam);
            _aura = null;
            _beam = null;
            _beamTarget = null;
            BeginDespawn(DespawnDelay);   // bola yang sudah berhenti ikut hilang juga
        }

        void BeginDespawn(float delay)
        {
            if (_despawning) return;
            _despawning = true;
            VFXDirector.DetachMarbleAura(_aura);
            VFXDirector.DetachMagnetBeam(_beam);
            _aura = null;
            _beam = null;
            _beamTarget = null;
            StartCoroutine(DespawnRoutine(Mathf.Max(0.05f, delay)));
        }

        IEnumerator DespawnRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (ActiveShot == this) ActiveShot = null;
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
