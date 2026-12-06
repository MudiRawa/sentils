using UnityEngine;

namespace Sentils.VFXJuice
{
    /// <summary>Efek yang menempel terus pada sebuah Kelereng Spesial selama bergerak.</summary>
    public enum MarbleAura
    {
        Sultan,   // Gundu Sultan (Emas)
        Hantu,    // Kelereng Hantu (Bening)
        Magnet,   // Kelereng Magnet
        BolaBekel,   // Bola Bekel (hijau)
        MataKucing   // Mata Kucing (cyan)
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
    ///   Bola Bekel: mantul dinding    -> PlayBekelBoing(position, normal, speed)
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
        [SerializeField] GameObject bekelBoing;   // Bola Bekel mantul dinding

        [Header("Aura kelereng")]
        [SerializeField] GameObject auraSultan;
        [SerializeField] GameObject auraHantu;
        [SerializeField] GameObject auraMagnet;
        [SerializeField] GameObject auraBolaBekel;
        [SerializeField] GameObject auraMataKucing;

        [Header("Lainnya")]
        [SerializeField] GameObject magnetBeam;
        [SerializeField] GameObject anginPutingBeliung;

        [Header("Intensitas (makin besar makin lebay)")]
        [Tooltip("Pengali ukuran SEMUA efek. 1 = ukuran asli prefab, 2 = dua kali lipat.")]
        [SerializeField] float effectScale = 2.2f;
        [Tooltip("Kekuatan guncangan kamera. 0 = tanpa guncangan.")]
        [SerializeField] float shakeStrength = 0.5f;
        [Tooltip("Lama guncangan (detik).")]
        [SerializeField] float shakeDuration = 0.4f;
        [Tooltip("Kekuatan kilatan layar saat ledakan besar (0-1). 0 = tanpa kilatan.")]
        [SerializeField] float screenFlash = 0.45f;
        [Tooltip("Lama game 'membeku' sesaat saat benturan besar (detik). 0 = tanpa.")]
        [SerializeField] float hitStop = 0.07f;

        [Header("Pengaturan")]
        [Tooltip("Radius ledakan yang digambar prefab Karbit (setengah diameter cincin). Dipakai untuk menskalakan ke explosionRadius fisika.")]
        [SerializeField] float karbitPrefabRadius = 2f;
        [Tooltip("Efek dihapus otomatis setelah detik ini. Harus lebih lama dari partikel terlama.")]
        [SerializeField] float effectLifetime = 3.5f;
        [SerializeField] float arenaSize = 12f;

        GameObject _wind;
        float _windBaseRate;

        void Awake() { _instance = this; }
        void OnDestroy()
        {
            if (_hitStop != null) Time.timeScale = _prevTimeScale;   // jangan sampai game tertinggal membeku
            if (_instance == this) _instance = null;
        }

        // ---------------------------------------------------------------- efek sekali tembak

        public static void PlayWallBounce(Vector3 position, Vector3 normal, float speed)
        {
            Sentils.Audio.AudioManager.Sfx("Pantul_Dinding", Mathf.Clamp01(speed / 8f));
            if (!Ready) return;
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            Spawn(_instance.wallBounce, position, Quaternion.LookRotation(normal), Scale(speed));
            if (speed > 6f) Shake(0.2f);
        }

        public static void PlayMarbleHit(Vector3 position, float impactSpeed)
        {
            Sentils.Audio.AudioManager.Sfx("Kelereng_Tabrak", Mathf.Clamp(impactSpeed / 7f, 0.25f, 1f), 0.1f);
            if (!Ready) return;
            Spawn(_instance.marbleHit, position, Quaternion.identity, Scale(impactSpeed));
            if (impactSpeed > 6f) Shake(0.15f);
        }

        public static void PlayTargetKnockout(Vector3 position)
        {
            Sentils.Audio.AudioManager.Sfx("Target_Keluar", 0.9f, 0.02f);
            if (!Ready) return;
            Spawn(_instance.targetKnockout, position, Quaternion.identity, 1f);
            Shake(0.7f);
            ScreenFlash(new Color(1f, 0.9f, 0.3f), 0.4f);
        }

        public static void PlayKarbitExplosion(Vector3 position, float explosionRadius)
        {
            Sentils.Audio.AudioManager.Sfx("Karbit_Ledak", 1f, 0.03f);
            if (!Ready) return;
            float scale = Mathf.Max(0.1f, explosionRadius / _instance.karbitPrefabRadius);
            Spawn(_instance.karbitExplosion, position, Quaternion.identity, scale);
            Shake(1f);
            ScreenFlash(new Color(1f, 0.8f, 0.4f), 1f);
            HitStop(1f);
        }

        /// <summary>'direction' = arah laju kelereng Retak saat membelah.</summary>
        public static void PlayRetakSplit(Vector3 position, Vector3 direction)
        {
            Sentils.Audio.AudioManager.Sfx("Retak_Pecah");
            if (!Ready) return;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f) direction = Vector3.forward;
            Spawn(_instance.retakSplit, position, Quaternion.LookRotation(direction), 1f);
            Shake(0.4f);
            ScreenFlash(new Color(1f, 0.6f, 0.85f), 0.4f);
        }

        public static void PlayHantuPierce(Vector3 position)
        {
            Sentils.Audio.AudioManager.Sfx("Hantu_Tembus", 0.85f);
            if (!Ready) return;
            Spawn(_instance.hantuPierce, position, Quaternion.identity, 1f);
            Shake(0.3f);
            ScreenFlash(new Color(0.5f, 1f, 1f), 0.35f);
        }

        public static void PlayGotriHeavyHit(Vector3 position, float impactSpeed)
        {
            Sentils.Audio.AudioManager.Sfx("Gotri_Hantam", Mathf.Clamp(impactSpeed / 6f, 0.5f, 1f));
            if (!Ready) return;
            Spawn(_instance.gotriHeavyHit, position, Quaternion.identity, Scale(impactSpeed));
            Shake(0.9f);
            ScreenFlash(Color.white, 0.5f);
            HitStop(0.6f);
        }

        // Bola Bekel mantul dinding -> cincin hijau "boing"
        public static void PlayBekelBoing(Vector3 position, Vector3 normal, float speed)
        {
            Sentils.Audio.AudioManager.Sfx("Bekel_Boing", Mathf.Clamp(speed / 6f, 0.4f, 1f), 0.12f);
            if (!Ready) return;
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            Spawn(_instance.bekelBoing, position, Quaternion.LookRotation(normal), Scale(speed));
            if (speed > 6f) Shake(0.25f);
        }

        public static void PlaySultanKnockout(Vector3 position)
        {
            Sentils.Audio.AudioManager.Sfx("Sultan_Koin", 1f, 0.02f);
            if (!Ready) return;
            Spawn(_instance.sultanKnockout, position, Quaternion.identity, 1f);
            Shake(0.7f);
            ScreenFlash(new Color(1f, 0.85f, 0.3f), 0.7f);
        }

        // ---------------------------------------------------------------- aura, beam, angin

        /// <summary>Pasang aura di kelereng. Simpan hasilnya, panggil DetachMarbleAura saat kelereng berhenti.</summary>
        public static GameObject AttachMarbleAura(Transform marble, MarbleAura aura)
        {
            if (!Ready) return null;

            GameObject prefab;
            switch (aura)
            {
                case MarbleAura.Sultan: prefab = _instance.auraSultan; break;
                case MarbleAura.Hantu: prefab = _instance.auraHantu; break;
                case MarbleAura.BolaBekel: prefab = _instance.auraBolaBekel; break;
                case MarbleAura.MataKucing: prefab = _instance.auraMataKucing; break;
                default: prefab = _instance.auraMagnet; break;
            }
            if (prefab == null) return null;

            var go = Instantiate(prefab, marble);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one * _instance.effectScale;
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
            go.transform.localScale = Vector3.one * (scale * _instance.effectScale);
            Destroy(go, _instance.effectLifetime);
        }

        // ---------------------------------------------------------------- kilatan layar dan hit stop

        float _flashAlpha;
        Color _flashColor;
        Coroutine _hitStop;
        float _prevTimeScale = 1f;

        // Layar berkilat sesaat. power01: 0-1 (dikali screenFlash)
        static void ScreenFlash(Color color, float power01)
        {
            if (_instance == null || _instance.screenFlash <= 0f) return;
            _instance._flashColor = color;
            _instance._flashAlpha = Mathf.Max(_instance._flashAlpha, _instance.screenFlash * power01);
        }

        // Game membeku sebentar supaya benturan besar terasa "nendang"
        static void HitStop(float power01)
        {
            if (_instance == null || _instance.hitStop <= 0f || _instance._hitStop != null) return;
            _instance._hitStop = _instance.StartCoroutine(_instance.HitStopRoutine(_instance.hitStop * power01));
        }

        System.Collections.IEnumerator HitStopRoutine(float seconds)
        {
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = _prevTimeScale;
            _hitStop = null;
        }

        void Update()
        {
            if (_flashAlpha > 0f)
                _flashAlpha = Mathf.MoveTowards(_flashAlpha, 0f, Time.unscaledDeltaTime * 2.5f);
        }

        void OnGUI()
        {
            if (_flashAlpha <= 0.001f || Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flashAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        // ---------------------------------------------------------------- guncangan kamera

        Coroutine _shake;
        Transform _shakeCam;
        Vector3 _shakeHome;

        // power01: 0-1, seberapa kuat guncangannya (dikali shakeStrength)
        static void Shake(float power01)
        {
            if (_instance == null || _instance.shakeStrength <= 0f) return;
            _instance.StartShake(power01);
        }

        void StartShake(float power01)
        {
            var cam = Camera.main;
            if (cam == null) return;

            // guncangan baru memotong yang lama, kamera dikembalikan dulu ke posisi asal
            if (_shake != null)
            {
                StopCoroutine(_shake);
                _shakeCam.position = _shakeHome;
            }
            _shakeCam = cam.transform;
            _shakeHome = _shakeCam.position;
            _shake = StartCoroutine(ShakeRoutine(power01));
        }

        System.Collections.IEnumerator ShakeRoutine(float power01)
        {
            float t = 0f;
            while (t < shakeDuration)
            {
                float fade = 1f - t / shakeDuration;   // makin lama makin kecil
                _shakeCam.position = _shakeHome + Random.insideUnitSphere * (shakeStrength * power01 * fade);
                t += Time.deltaTime;
                yield return null;
            }
            _shakeCam.position = _shakeHome;
            _shake = null;
        }
    }
}
