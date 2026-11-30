using UnityEngine;

namespace Sentils.VFXJuice
{
    /// <summary>Efek yang menempel terus pada sebuah Kelereng Spesial selama bergerak.</summary>
    public enum MarbleAura
    {
        Sultan,   // Gundu Sultan (Emas)
        Hantu,    // Kelereng Hantu (Bening)
        Magnet    // Kelereng Magnet
    }

    /// <summary>
    /// Pintu masuk semua VFX, dipanggil dari event fisika (GameEvents).
    /// Letakkan prefab VFXDirector satu kali di scene. Tampilan tiap efek diedit di prefab-nya
    /// (Assets/VFX/Prefabs), bukan di kode ini.
    ///
    /// Pemetaan event ke method:
    ///   OnWallBounce                  -> PlayWallBounce(position, normal, speed)
    ///   OnMarbleHit                   -> PlayMarbleHit(position, impactSpeed)
    ///   OnTargetKnockout              -> PlayTargetKnockout(position)
    ///   OnSultanKnockout              -> PlaySultanKnockout(position)
    ///   Karbit: OnCollisionEnter 1    -> PlayKarbitExplosion(position, explosionRadius)
    ///   Retak (Belah): split          -> PlayRetakSplit(position, direction)
    ///   Hantu: IgnoreCollision        -> PlayHantuPierce(position)
    ///   Gotri Besi: tabrakan          -> PlayGotriHeavyHit(position, impactSpeed)
    ///   Boss Angin Puting Beliung     -> StartAnginPutingBeliung(windVector) / StopAnginPutingBeliung()
    /// </summary>
    public sealed class VFXDirector : MonoBehaviour
    {
        static VFXDirector _instance;
        static bool _warned;

        [Header("Efek sekali tembak")]
        [SerializeField] GameObject wallBounce;
        [SerializeField] GameObject marbleHit;
        [SerializeField] GameObject targetKnockout;
        [SerializeField] GameObject karbitExplosion;
        [SerializeField] GameObject retakSplit;
        [SerializeField] GameObject hantuPierce;
        [SerializeField] GameObject gotriHeavyHit;
        [SerializeField] GameObject sultanKnockout;

        [Header("Aura kelereng")]
        [SerializeField] GameObject auraSultan;
        [SerializeField] GameObject auraHantu;
        [SerializeField] GameObject auraMagnet;

        [Header("Lainnya")]
        [SerializeField] GameObject magnetBeam;
        [SerializeField] GameObject anginPutingBeliung;

        [Header("Pengaturan")]
        [Tooltip("Radius ledakan yang digambar prefab Karbit (setengah diameter cincin). Dipakai untuk menskalakan ke explosionRadius fisika.")]
        [SerializeField] float karbitPrefabRadius = 2f;
        [Tooltip("Efek dihapus otomatis setelah detik ini. Harus lebih lama dari partikel terlama.")]
        [SerializeField] float effectLifetime = 3f;
        [SerializeField] float arenaSize = 20f;

        GameObject _wind;
        float _windBaseRate;

        void Awake() { _instance = this; }
        void OnDestroy() { if (_instance == this) _instance = null; }

        // ---------------------------------------------------------------- efek sekali tembak

        public static void PlayWallBounce(Vector3 position, Vector3 normal, float speed)
        {
            if (!Ready) return;
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            Spawn(_instance.wallBounce, position, Quaternion.LookRotation(normal), Scale(speed));
        }

        public static void PlayMarbleHit(Vector3 position, float impactSpeed)
        {
            if (!Ready) return;
            Spawn(_instance.marbleHit, position, Quaternion.identity, Scale(impactSpeed));
        }

        public static void PlayTargetKnockout(Vector3 position)
        {
            if (!Ready) return;
            Spawn(_instance.targetKnockout, position, Quaternion.identity, 1f);
        }

        public static void PlayKarbitExplosion(Vector3 position, float explosionRadius)
        {
            if (!Ready) return;
            float scale = Mathf.Max(0.1f, explosionRadius / _instance.karbitPrefabRadius);
            Spawn(_instance.karbitExplosion, position, Quaternion.identity, scale);
        }

        /// <summary>'direction' = arah laju Gaco saat membelah.</summary>
        public static void PlayRetakSplit(Vector3 position, Vector3 direction)
        {
            if (!Ready) return;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f) direction = Vector3.forward;
            Spawn(_instance.retakSplit, position, Quaternion.LookRotation(direction), 1f);
        }

        public static void PlayHantuPierce(Vector3 position)
        {
            if (!Ready) return;
            Spawn(_instance.hantuPierce, position, Quaternion.identity, 1f);
        }

        public static void PlayGotriHeavyHit(Vector3 position, float impactSpeed)
        {
            if (!Ready) return;
            Spawn(_instance.gotriHeavyHit, position, Quaternion.identity, Scale(impactSpeed));
        }

        public static void PlaySultanKnockout(Vector3 position)
        {
            if (!Ready) return;
            Spawn(_instance.sultanKnockout, position, Quaternion.identity, 1f);
        }

        // ---------------------------------------------------------------- aura, beam, angin

        /// <summary>Pasang aura di kelereng. Simpan hasilnya, panggil DetachMarbleAura saat kelereng berhenti.</summary>
        public static GameObject AttachMarbleAura(Transform marble, MarbleAura aura)
        {
            if (!Ready) return null;

            GameObject prefab = aura == MarbleAura.Sultan ? _instance.auraSultan
                              : aura == MarbleAura.Hantu ? _instance.auraHantu
                              : _instance.auraMagnet;
            if (prefab == null) return null;

            var go = Instantiate(prefab, marble);
            go.transform.localPosition = Vector3.zero;
            return go;
        }

        public static void DetachMarbleAura(GameObject handle)
        {
            if (handle == null) return;
            handle.transform.SetParent(null, true);
            foreach (var ps in handle.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Destroy(handle, 2f);
        }

        /// <summary>Garis energi dari kelereng 'from' ke 'to'. Hilang sendiri kalau salah satunya hilang.</summary>
        public static GameObject AttachMagnetBeam(Transform from, Transform to)
        {
            if (!Ready || _instance.magnetBeam == null) return null;

            var go = Instantiate(_instance.magnetBeam);
            var beam = go.GetComponent<MagnetBeam>();
            beam.From = from;
            beam.To = to;
            return go;
        }

        public static void DetachMagnetBeam(GameObject handle)
        {
            if (handle != null) Destroy(handle);
        }

        /// <summary>'windVector' = arah angin di bidang lantai (boleh vektor yang sama dengan gaya fisika).</summary>
        public static void StartAnginPutingBeliung(Vector3 windVector, float strength01 = 1f)
        {
            if (!Ready || _instance.anginPutingBeliung == null) return;
            _instance.StartWind(windVector, strength01);
        }

        public static void StopAnginPutingBeliung()
        {
            if (_instance == null || _instance._wind == null) return;
            foreach (var ps in _instance._wind.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        void StartWind(Vector3 windVector, float strength01)
        {
            windVector.y = 0f;
            if (windVector.sqrMagnitude < 1e-4f) windVector = Vector3.right;
            windVector.Normalize();

            if (_wind == null)
            {
                _wind = Instantiate(anginPutingBeliung, transform);
                _windBaseRate = _wind.GetComponentInChildren<ParticleSystem>().emission.rateOverTimeMultiplier;
            }

            // Sumber di sisi arena yang berlawanan arah angin, kotak memanjang tegak lurus arah angin.
            _wind.transform.SetPositionAndRotation(
                -windVector * (arenaSize * 0.5f + 1f) + Vector3.up * 0.6f,
                Quaternion.LookRotation(windVector, Vector3.up));

            foreach (var ps in _wind.GetComponentsInChildren<ParticleSystem>())
            {
                var em = ps.emission;
                em.rateOverTimeMultiplier = _windBaseRate * Mathf.Lerp(0.6f, 1.6f, Mathf.Clamp01(strength01));
                if (!ps.isPlaying) ps.Play();
            }
        }

        // ---------------------------------------------------------------- helper

        static bool Ready
        {
            get
            {
                if (_instance != null) return true;
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning("[VFX] Tidak ada VFXDirector di scene. Taruh prefab VFXDirector (Assets/VFX/Prefabs) satu kali.");
                }
                return false;
            }
        }

        static float Scale(float speed) => Mathf.Lerp(0.7f, 1.3f, Mathf.InverseLerp(1f, 14f, speed));

        static void Spawn(GameObject prefab, Vector3 position, Quaternion rotation, float scale)
        {
            if (prefab == null) return;
            var go = Instantiate(prefab, position, rotation);
            go.transform.localScale = Vector3.one * scale;
            Destroy(go, _instance.effectLifetime);
        }
    }
}
