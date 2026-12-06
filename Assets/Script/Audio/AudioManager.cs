using System.Collections;
using System.Collections.Generic;
using Sentils.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sentils.Audio
{
    // Pengatur suara satu-satunya. Dibuat OTOMATIS saat game mulai (tidak perlu ditaruh di scene / Inspector).
    // Klip diambil dari Assets/Resources/Audio/{BGM,Jingle,SFX} berdasarkan NAMA FILE.
    // Nama dengan variasi (_1, _2, ...) dipilih acak: Sfx("Sentil") -> Sentil_1 / Sentil_2 / Sentil_3.
    //
    // Yang ditangani otomatis:
    //  - BGM per scene/state: Main Menu, Gameplay, Boss, Toko (crossfade) + jingle menang/kalah/juara/boss
    //  - Semua tombol & slider UI: hover, klik, beli/jual/reroll/karung, tombol mati = suara gagal
    //  - Ketapel: derit karet selama ditarik (nada naik sesuai tarikan), sentil saat dilepas
    //  - Gelinding kelereng: loop pasir/lumpur/keramik, volume & nada ikut kecepatan
    //  - Skor: Chips bertambah, Mult naik (nada naik bertingkat), skor tembakan masuk total, koin bertambah
    //  - Boss modifier: angin (loop), batu penghalang jatuh, lingkaran melebar, Kelereng Raja
    //  - Tabrakan/ledakan/kelereng spesial lewat VFXDirector (lihat VFXDirector.cs)
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public const string KeyMaster = "Sentils.Volume";   // sama dengan slider di Pengaturan Main Menu
        public const string KeyMusik = "Sentils.VolMusik";
        public const string KeySfx = "Sentils.VolSfx";

        public const string BgmMenu = "BGM_MainMenu", BgmMain = "BGM_Gameplay", BgmBoss = "BGM_Boss", BgmToko = "BGM_Toko";

        // ---- campuran (mixing) dasar; ubah di sini kalau terlalu keras/pelan ----
        const float MusikDasar = 0.55f;
        const float SfxDasar = 1f;
        const float JingleDasar = 0.8f;
        const float GelindingDasar = 0.3f;

        readonly Dictionary<string, AudioClip> _klip = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, int> _jumlahVarian = new Dictionary<string, int>();
        readonly Dictionary<string, int> _varianTerakhir = new Dictionary<string, int>();
        readonly Dictionary<string, float> _waktuTerakhir = new Dictionary<string, float>();

        AudioSource _musikA, _musikB, _jingle, _loop;
        readonly List<AudioSource> _sfx = new List<AudioSource>();
        AudioSource _musikAktif;
        string _musikSekarang;
        float _volMusik = 0.8f, _volSfx = 1f, _duck = 1f, _duckPause = 1f;
        Coroutine _fade, _duckCo;

        // gameplay yang dipantau
        GameManager _gm;
        SlingshotController _ketapel;
        Arena _arena;
        GameFlowState _state;
        int _multLalu = 1, _chipsLalu, _skorLalu, _koinLalu;
        float _tarikLalu, _radiusLalu;

        // gelinding
        class Gulir { public AudioSource src; public Rigidbody rb; }
        readonly List<Gulir> _gulir = new List<Gulir>();
        readonly List<(Rigidbody rb, float jari)> _bola = new List<(Rigidbody, float)>();
        float _cariBola;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Buat()
        {
            if (Instance != null) return;
            var go = new GameObject("AudioManager");
            DontDestroyOnLoad(go);
            go.AddComponent<AudioManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            foreach (var c in Resources.LoadAll<AudioClip>("Audio")) _klip[c.name] = c;
#if UNITY_EDITOR
            // di Editor: kalau file audio salah folder, tetap dicari di seluruh project (supaya tetap bunyi saat tes)
            if (_klip.Count == 0)
            {
                foreach (var g in UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }))
                {
                    var c = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(UnityEditor.AssetDatabase.GUIDToAssetPath(g));
                    if (c != null && !_klip.ContainsKey(c.name)) _klip[c.name] = c;
                }
                if (_klip.Count > 0)
                    Debug.LogWarning("[Audio] Audio ketemu tapi BUKAN di Assets/Resources/Audio -> di build nanti tidak bunyi. Jalankan Sentils > Audio > Rapikan Folder Audio.");
            }
#endif
            foreach (var nama in _klip.Keys)   // hitung variasi: Sentil_1..3 -> "Sentil" = 3
            {
                int i = nama.LastIndexOf('_');
                if (i > 0 && int.TryParse(nama.Substring(i + 1), out _))
                {
                    string dasar = nama.Substring(0, i);
                    _jumlahVarian[dasar] = _jumlahVarian.TryGetValue(dasar, out var k) ? k + 1 : 1;
                }
            }
            if (_klip.Count == 0) Debug.LogWarning("[Audio] Tidak ada klip di Assets/Resources/Audio. Cek folder audio.");

            _musikA = Sumber(true); _musikB = Sumber(true);
            _jingle = Sumber(false); _loop = Sumber(true);
            for (int i = 0; i < 16; i++) _sfx.Add(Sumber(false));
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Gelinding_" + i);   // ikut posisi kelereng -> kiri/kanan terdengar
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.loop = true; src.playOnAwake = false; src.spatialBlend = 0.55f; src.dopplerLevel = 0f;
                src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 4f; src.maxDistance = 40f;
                _gulir.Add(new Gulir { src = src });
            }

            AudioListener.volume = PlayerPrefs.GetFloat(KeyMaster, 1f);
            AudioListener.pause = false;
            _volMusik = PlayerPrefs.GetFloat(KeyMusik, 0.8f);
            _volSfx = PlayerPrefs.GetFloat(KeySfx, 1f);

            SceneManager.sceneLoaded += SceneDimuat;
            BossModifierSystem.OnModifierChanged += ModifierBerubah;
            StartCoroutine(PasangSuaraUI());
            StartCoroutine(Laporan());
        }

        // laporan sekali di Console (2 detik setelah mulai) -> memudahkan cek kenapa tidak bunyi
        IEnumerator Laporan()
        {
            yield return new WaitForSecondsRealtime(2f);
            var cfg = AudioSettings.GetConfiguration();
            int listener = FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length;
            int bgm = 0; foreach (var k in _klip.Keys) if (k.StartsWith("BGM_")) bgm++;
            string musik = _musikAktif != null && _musikAktif.clip != null
                ? _musikAktif.clip.name + (_musikAktif.isPlaying ? " (berbunyi, vol " + _musikAktif.volume.ToString("0.00") + ")" : " (TIDAK berbunyi)")
                : "belum ada";
            Debug.Log($"[Audio] LAPORAN: klip {_klip.Count} (BGM {bgm}) | AudioListener {listener} | volume utama {AudioListener.volume:0.00} | " +
                      $"musik {musik} | vol musik {_volMusik:0.00}, sfx {_volSfx:0.00} | sample rate {cfg.sampleRate} | scene {SceneManager.GetActiveScene().name}");
            if (listener == 0) Debug.LogWarning("[Audio] Tidak ada AudioListener di scene -> tidak ada suara sama sekali.");
            if (AudioListener.volume < 0.01f) Debug.LogWarning("[Audio] Volume utama 0 (slider Pengaturan di kiri mentok).");
            if (bgm > 0 && (_musikAktif == null || !_musikAktif.isPlaying)) { Debug.Log("[Audio] Musik belum jalan, dipaksa mulai."); MulaiMusikScene(); }
        }

        void MulaiMusikScene()
        {
            if (SceneManager.GetActiveScene().name == "MainMenu") Musik(BgmMenu, 1f);
            else Musik(BossModifierSystem.CurrentModifier != BossModifier.None ? BgmBoss : BgmMain, 1f);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneDimuat;
            BossModifierSystem.OnModifierChanged -= ModifierBerubah;
            LepasGameManager();
        }

        AudioSource Sumber(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f; s.dopplerLevel = 0f;
            return s;
        }

        // ================================================================ API (dipanggil dari mana saja)

        public static void Sfx(string nama, float volume = 1f, float acakNada = 0.05f)
        {
            if (Instance != null) Instance.MainkanSfx(nama, volume, 1f, acakNada);
        }

        /// <summary>SFX dengan nada tertentu (1 = asli, 2 = satu oktaf naik).</summary>
        public static void SfxNada(string nama, float volume, float nada)
        {
            if (Instance != null) Instance.MainkanSfx(nama, volume, nada, 0f);
        }

        public static void Musik(string nama, float fade = 1.2f) { if (Instance != null) Instance.GantiMusik(nama, fade); }
        public static void Jingle(string nama, bool hentikanMusik = false) { if (Instance != null) Instance.MainkanJingle(nama, hentikanMusik); }

        public static void Loop(string nama, bool nyala)
        {
            if (Instance == null) return;
            var s = Instance._loop;
            if (!nyala || string.IsNullOrEmpty(nama)) { s.Stop(); return; }
            if (!Instance._klip.TryGetValue(nama, out var c)) return;
            if (s.isPlaying && s.clip == c) return;
            s.clip = c; s.volume = 0f; s.Play();
        }

        public static float VolumeMusik
        {
            get => Instance != null ? Instance._volMusik : 0.8f;
            set { if (Instance == null) return; Instance._volMusik = Mathf.Clamp01(value); PlayerPrefs.SetFloat(KeyMusik, Instance._volMusik); }
        }

        public static float VolumeSfx
        {
            get => Instance != null ? Instance._volSfx : 1f;
            set { if (Instance == null) return; Instance._volSfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat(KeySfx, Instance._volSfx); }
        }

        // ================================================================ inti

        AudioClip Ambil(string nama)
        {
            if (_klip.TryGetValue(nama, out var c)) return c;
            if (!_jumlahVarian.TryGetValue(nama, out var k) || k == 0) return null;
            // variasi acak, tidak mengulang yang barusan
            int last = _varianTerakhir.TryGetValue(nama, out var l) ? l : -1;
            int pilih = Random.Range(1, k + 1);
            if (k > 1 && pilih == last) pilih = pilih % k + 1;
            _varianTerakhir[nama] = pilih;
            _klip.TryGetValue(nama + "_" + pilih, out c);
            return c;
        }

        void MainkanSfx(string nama, float volume, float nada, float acakNada)
        {
            var c = Ambil(nama);
            if (c == null) return;
            // suara yang sama tidak menumpuk terlalu rapat (tabrakan beruntun)
            if (_waktuTerakhir.TryGetValue(nama, out var t) && Time.unscaledTime - t < 0.035f) return;
            _waktuTerakhir[nama] = Time.unscaledTime;

            AudioSource s = null;
            foreach (var x in _sfx) if (!x.isPlaying) { s = x; break; }
            if (s == null) s = _sfx[Random.Range(0, _sfx.Count)];
            s.pitch = nada * (1f + Random.Range(-acakNada, acakNada));
            s.PlayOneShot(c, Mathf.Clamp01(volume) * _volSfx * SfxDasar);
        }

        float VolMusikEfektif => _volMusik * MusikDasar * _duck * _duckPause;

        void GantiMusik(string nama, float fade)
        {
            if (nama == _musikSekarang && _musikAktif != null && _musikAktif.isPlaying) return;
            if (!_klip.TryGetValue(nama, out var c)) return;
            _musikSekarang = nama;
            var baru = _musikAktif == _musikA ? _musikB : _musikA;
            var lama = _musikAktif;
            baru.clip = c; baru.volume = 0f; baru.time = 0f; baru.Play();
            _musikAktif = baru;
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(Crossfade(lama, baru, fade));
        }

        IEnumerator Crossfade(AudioSource lama, AudioSource baru, float durasi)
        {
            float awalLama = lama != null ? lama.volume : 0f;
            for (float t = 0f; t < durasi; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / durasi);
                baru.volume = VolMusikEfektif * k;
                if (lama != null) lama.volume = awalLama * (1f - k);
                yield return null;
            }
            if (lama != null) lama.Stop();
            _fade = null;
        }

        void MainkanJingle(string nama, bool hentikanMusik)
        {
            if (!_klip.TryGetValue(nama, out var c)) return;
            _jingle.Stop();
            _jingle.clip = c; _jingle.volume = _volMusik * JingleDasar; _jingle.Play();
            if (hentikanMusik && _musikAktif != null)
            {
                if (_fade != null) { StopCoroutine(_fade); _fade = null; }
                _musikA.Stop(); _musikB.Stop(); _musikSekarang = null;
            }
            if (_duckCo != null) StopCoroutine(_duckCo);
            _duckCo = StartCoroutine(Duck(Mathf.Min(c.length, 4f)));
        }

        IEnumerator Duck(float lama)   // musik dikecilkan selama jingle
        {
            for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime) { _duck = Mathf.Lerp(1f, 0.2f, t / 0.2f); yield return null; }
            _duck = 0.2f;
            yield return new WaitForSecondsRealtime(lama);
            for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime) { _duck = Mathf.Lerp(0.2f, 1f, t / 1.5f); yield return null; }
            _duck = 1f; _duckCo = null;
        }

        // ================================================================ tiap frame

        float _cekListener;

        void Update()
        {
            _cekListener -= Time.unscaledDeltaTime;
            if (_cekListener <= 0f) { _cekListener = 1f; PastikanListener(); }
            if (_musikAktif != null && _fade == null) _musikAktif.volume = VolMusikEfektif;
            if (_loop.isPlaying) _loop.volume = Mathf.MoveTowards(_loop.volume, _volSfx * 0.55f * _duckPause, Time.unscaledDeltaTime * 0.5f);

            if (_gm == null && GameManager.Instance != null) PasangGameManager(GameManager.Instance);
            if (_gm == null) { HentikanGelinding(); return; }

            PantauKetapel();
            PantauSkor();
            PantauArena();
            Gelinding();
        }

        void PantauKetapel()
        {
            if (_ketapel == null) return;
            float tarik = _ketapel.CurrentPull01;
            // derit karet tiap tarikan bertambah 9%, nadanya naik makin tegang
            if (tarik > _tarikLalu + 0.09f || (tarik > 0.03f && _tarikLalu == 0f))
            {
                SfxNada("Karet_Krek", 0.35f + tarik * 0.4f, 0.85f + tarik * 0.7f);
                _tarikLalu = tarik;
            }
            else if (tarik < _tarikLalu - 0.2f || tarik == 0f) _tarikLalu = tarik;
        }

        void PantauSkor()
        {
            // Mult naik -> nada bonang naik mengikuti tangga nada pentatonik
            if (_gm.ScoreMult > _multLalu && _state != GameFlowState.LevelSetup)
            {
                int[] tangga = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };
                int step = tangga[Mathf.Clamp(_gm.ScoreMult - 2, 0, tangga.Length - 1)];
                SfxNada("Mult_Naik", 0.7f, Mathf.Pow(2f, step / 12f));
            }
            if (_gm.ScoreChips > _chipsLalu && _state == GameFlowState.ShotScoring)
                Sfx("Chips_Tambah", 0.6f, 0.04f);
            if (_gm.TotalScore > _skorLalu && _state != GameFlowState.LevelSetup)
                Sfx("Skor_Tambah", 0.8f, 0.02f);
            if (_gm.Coins > _koinLalu && _state != GameFlowState.LevelSetup && _state != GameFlowState.LevelClear)
                Sfx("UI_Koin", 0.7f, 0.04f);

            _multLalu = _gm.ScoreMult; _chipsLalu = _gm.ScoreChips; _skorLalu = _gm.TotalScore; _koinLalu = _gm.Coins;
        }

        void PantauArena()
        {
            if (_arena == null) { _arena = FindAnyObjectByType<Arena>(); if (_arena != null) _radiusLalu = _arena.Radius; return; }
            if (_arena.Radius > _radiusLalu + 0.05f && _state != GameFlowState.LevelSetup) Sfx("Lingkaran_Melebar", 0.8f, 0f);
            _radiusLalu = _arena.Radius;
        }

        // ---------------------------------------------------------------- gelinding kelereng

        void Gelinding()
        {
            _cariBola -= Time.unscaledDeltaTime;
            if (_cariBola <= 0f)
            {
                _cariBola = 0.3f;
                _bola.Clear();
                foreach (var sc in FindObjectsByType<SphereCollider>(FindObjectsSortMode.None))
                {
                    var rb = sc.attachedRigidbody;
                    if (rb != null && !rb.isKinematic) _bola.Add((rb, sc.radius * sc.transform.lossyScale.x));
                }
            }

            // klip sesuai lantai
            var m = BossModifierSystem.CurrentModifier;
            // lumpur: bukan loop, tapi cipratan kecil berulang (lebih terasa lumpur)
            bool becek = m == BossModifier.TanahBecekHabisHujan;
            string nama = becek ? null
                        : m == BossModifier.LantaiKeramikLicin ? "Gelinding_Keramik_Loop" : "Gelinding_Pasir_Loop";
            AudioClip klip = null;
            if (nama != null) _klip.TryGetValue(nama, out klip);
            if (becek) CipratanJalan();
            float lantaiVol = nama == "Gelinding_Keramik_Loop" ? 0.12f : 0.07f;   // sangat pelan (naikkan kalau kurang terdengar)

            // 4 kelereng tercepat yang menyentuh tanah dapat suara
            _bola.Sort((a, b) => Kecepatan(b.rb).CompareTo(Kecepatan(a.rb)));
            bool jeda = _state == GameFlowState.Paused;
            for (int i = 0; i < _gulir.Count; i++)
            {
                var g = _gulir[i];
                float target = 0f, nada = 1f;
                if (!jeda && klip != null && i < _bola.Count && _bola[i].rb != null)
                {
                    var rb = _bola[i].rb;
                    float v = Kecepatan(rb);
                    bool diTanah = rb.position.y - _bola[i].jari < 0.15f;
                    if (diTanah && v > 0.25f)
                    {
                        target = Mathf.Pow(Mathf.Clamp01(v / 9f), 0.9f) * GelindingDasar * lantaiVol * _volSfx;
                        nada = Mathf.Clamp(0.75f + v * 0.06f, 0.75f, 1.4f);
                        g.src.transform.position = rb.position;
                    }
                }
                if (g.src.clip != klip && klip != null) { g.src.clip = klip; g.src.time = Random.Range(0f, klip.length * 0.9f); }
                if (target > 0.001f && !g.src.isPlaying) g.src.Play();
                g.src.volume = Mathf.MoveTowards(g.src.volume, target, Time.unscaledDeltaTime * 3f);
                g.src.pitch = Mathf.Lerp(g.src.pitch, nada, Time.unscaledDeltaTime * 8f);
                if (g.src.volume <= 0.001f && g.src.isPlaying && target <= 0.001f) g.src.Pause();
            }
        }

        // kelereng yang menggelinding di lumpur: "cepek" kecil makin rapat kalau makin cepat
        readonly Dictionary<Rigidbody, float> _jedaCiprat = new Dictionary<Rigidbody, float>();

        void CipratanJalan()
        {
            if (_state == GameFlowState.Paused) return;
            int dibunyikan = 0;
            foreach (var (rb, jari) in _bola)
            {
                if (rb == null || dibunyikan >= 3) continue;
                float v = Kecepatan(rb);
                if (v < 0.4f || rb.position.y - jari > 0.15f) continue;
                _jedaCiprat.TryGetValue(rb, out var sisa);
                sisa -= Time.unscaledDeltaTime;
                if (sisa <= 0f)
                {
                    float vol = Mathf.Lerp(0.08f, 0.3f, Mathf.Clamp01(v / 8f));
                    SfxNada("Lumpur_Ciprat", vol, Random.Range(1.05f, 1.35f));   // nada sedikit naik = cipratan kecil
                    sisa = Mathf.Lerp(0.45f, 0.16f, Mathf.Clamp01(v / 8f)) * Random.Range(0.8f, 1.2f);
                    dibunyikan++;
                }
                _jedaCiprat[rb] = sisa;
            }
        }

        static float Kecepatan(Rigidbody rb)
        {
            if (rb == null) return 0f;
            var v = rb.linearVelocity; v.y = 0f;
            return v.magnitude;
        }

        void HentikanGelinding()
        {
            foreach (var g in _gulir) { g.src.volume = 0f; if (g.src.isPlaying) g.src.Stop(); }
        }

        // ================================================================ scene & alur game

        void SceneDimuat(Scene s, LoadSceneMode mode)
        {
            PastikanListener();
            if (s.name == "MainMenu")
            {
                Musik(BgmMenu, 1.5f);
                Loop(null, false);
                HentikanGelinding();
            }
        }

        // Scene Gameplay tidak punya AudioListener & kameranya tidak ber-tag MainCamera -> dipasang otomatis
        void PastikanListener()
        {
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (l.enabled && l.gameObject.activeInHierarchy) return;
            Camera cam = Camera.main;
            if (cam == null)
                foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                    if (c.enabled && c.targetTexture == null && (cam == null || c.depth > cam.depth)) cam = c;
            var go = cam != null ? cam.gameObject : gameObject;
            var lis = go.GetComponent<AudioListener>();
            if (lis == null) lis = go.AddComponent<AudioListener>();
            lis.enabled = true;
            Debug.Log("[Audio] AudioListener dipasang di " + go.name);
        }

        void PasangGameManager(GameManager gm)
        {
            LepasGameManager();
            _gm = gm;
            _gm.OnStateChanged += StateBerubah;
            _ketapel = gm.Slingshot;
            if (_ketapel != null) _ketapel.OnShotFired += Tembak;
            _arena = null;
            _state = gm.State;
            _multLalu = gm.ScoreMult; _chipsLalu = gm.ScoreChips; _skorLalu = gm.TotalScore; _koinLalu = gm.Coins;
            PastikanListener();
            Musik(BossModifierSystem.CurrentModifier != BossModifier.None ? BgmBoss : BgmMain, 1.5f);
            ModifierLoop(BossModifierSystem.CurrentModifier);
        }

        void LepasGameManager()
        {
            if (_gm != null) _gm.OnStateChanged -= StateBerubah;
            if (_ketapel != null) _ketapel.OnShotFired -= Tembak;
            _gm = null; _ketapel = null;
        }

        void Tembak()
        {
            float p = _ketapel != null ? _ketapel.LastShotPower01 : 0.5f;
            Sfx("Sentil", 0.6f + p * 0.4f, 0.06f);
            _tarikLalu = 0f;
        }

        void StateBerubah(GameFlowState st)
        {
            var lama = _state;
            _state = st;
            _duckPause = st == GameFlowState.Paused ? 0.35f : 1f;
            switch (st)
            {
                case GameFlowState.LevelSetup:
                case GameFlowState.PlayerTurn:
                    Musik(BossModifierSystem.CurrentModifier != BossModifier.None ? BgmBoss : BgmMain);
                    ModifierLoop(BossModifierSystem.CurrentModifier);
                    break;
                case GameFlowState.LevelClear:
                    Jingle("Jingle_LevelClear");
                    Loop(null, false);
                    break;
                case GameFlowState.GameOver:
                    Jingle("Jingle_GameOver", true);
                    Loop(null, false);
                    break;
                case GameFlowState.Victory:
                    Jingle("Jingle_Victory", true);
                    Loop(null, false);
                    break;
                case GameFlowState.PostLevelShop:
                    Musik(BgmToko, 1.5f);
                    Loop(null, false);
                    break;
            }
            if (lama == GameFlowState.LevelSetup) { _multLalu = _gm.ScoreMult; _skorLalu = _gm.TotalScore; _koinLalu = _gm.Coins; }
        }

        void ModifierBerubah(BossModifier m)
        {
            if (m != BossModifier.None)
            {
                Jingle("Jingle_BossIntro");
                Musik(BgmBoss, 0.8f);
                if (m == BossModifier.BatuPenghalangTengah) StartCoroutine(BatuBerjatuhan());
                if (m == BossModifier.KelerengRaja) StartCoroutine(Tunda(0.6f, () => Sfx("Gotri_Hantam", 1f, 0f)));
            }
            ModifierLoop(m);
        }

        IEnumerator BatuBerjatuhan()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            for (int i = 0; i < 3; i++)
            {
                Sfx("Batu_Jatuh", 0.9f - i * 0.15f, 0.08f);
                yield return new WaitForSecondsRealtime(Random.Range(0.18f, 0.3f));
            }
        }

        IEnumerator Tunda(float detik, System.Action aksi)
        {
            yield return new WaitForSecondsRealtime(detik);
            aksi();
        }

        void ModifierLoop(BossModifier m) => Loop("Angin_Loop", m == BossModifier.AnginPutingBeliung);

        // ================================================================ UI (otomatis ke semua tombol & slider)

        IEnumerator PasangSuaraUI()
        {
            // UI toko/inventory dibuat saat game jalan -> dicek ulang tiap 0.5 detik
            var tunggu = new WaitForSecondsRealtime(0.5f);
            while (true)
            {
                foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (b.GetComponent<SuaraTombol>() == null) b.gameObject.AddComponent<SuaraTombol>();
                foreach (var s in FindObjectsByType<Slider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (s.GetComponent<SuaraSlider>() == null) s.gameObject.AddComponent<SuaraSlider>();
                yield return tunggu;
            }
        }
    }

    // Hover & klik tombol. Jenis suara ditebak dari nama/tulisan tombol.
    public class SuaraTombol : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        Button _btn;

        void Awake() => _btn = GetComponent<Button>();

        string JenisKlik()
        {
            // dibaca saat diklik (tulisan tombol toko bisa berubah: "BELI" -> "TERJUAL")
            string teks = name.ToLowerInvariant();
            var tmp = GetComponentInChildren<TMPro.TMP_Text>(true);
            if (tmp != null) teks += " " + tmp.text.ToLowerInvariant();
            if (teks.Contains("beli") || teks.Contains("buy")) return "UI_Beli";
            if (teks.Contains("jual") || teks.Contains("sell")) return "UI_Koin";
            if (teks.Contains("reroll") || teks.Contains("kocok") || teks.Contains("acak")) return "UI_Reroll";
            if (teks.Contains("karung") || teks.Contains("inventory") || teks.Contains("tas")) return "UI_BukaKarung";
            return "UI_Klik";
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (_btn != null && _btn.interactable) AudioManager.Sfx("UI_Hover", 0.45f, 0.04f);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (_btn != null && !_btn.interactable) { AudioManager.Sfx("UI_Gagal", 0.7f, 0.02f); return; }
            AudioManager.Sfx(JenisKlik(), 0.9f, 0.03f);
        }
    }

    // Slider: ketukan kecil tiap bergeser 10%
    public class SuaraSlider : MonoBehaviour
    {
        Slider _s; float _lalu;

        void Awake()
        {
            _s = GetComponent<Slider>();
            _lalu = _s.normalizedValue;
            _s.onValueChanged.AddListener(_ =>
            {
                if (Mathf.Abs(_s.normalizedValue - _lalu) < 0.1f) return;
                _lalu = _s.normalizedValue;
                AudioManager.SfxNada("UI_Slider", 0.5f, 0.8f + _s.normalizedValue * 0.5f);
            });
        }
    }
}
