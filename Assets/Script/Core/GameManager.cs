using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Implementasi Figma Flow 2 (In-Game Level State Machine) dan pintu masuk Flow 3.
    /// Alur: LevelSetup -> PlayerTurn -> PhysicsResolution -> ShotScoring -> EndOfTurnCheck
    /// -> PlayerTurn / LevelClear / GameOver. Setelah LevelClear masuk Level Clear Overlay
    /// dan Toko Bocah (FlowOverlayUI).
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        // Referensi (diisi di Inspector)
        public Arena Arena;
        public SlingshotController Slingshot;

        [Header("Penataan Kelereng")]
        [Tooltip("Acak posisi kelereng target tiap level.")]
        public bool RandomizeMarbleLayout = true;
        [Range(0.2f, 0.8f)]
        [Tooltip("Radius sebaran sebagai bagian dari jari-jari arena (0.5 = setengah arena).")]
        public float MarbleSpread = 0.5f;
        [Min(0f)]
        [Tooltip("Celah kosong minimum antar kelereng (meter).")]
        public float MarbleMinGap = 0.12f;

        // Pengaturan tembakan
        public int MaxShots = 4;
        public float SettleTime = 1.2f;
        // Target skor per level (index 0 = level 1). Level setelah daftar ini
        // (endless) dikali EndlessTargetGrowth tiap level.
        public int[] LevelTargetScores = { 300, 650, 1100, 2000, 3500, 6000 };
        public float EndlessTargetGrowth = 1.8f;

        // Status level (dibaca HudController)
        public int ShotsLeft;
        // Chips & Mult berlaku PER TEMBAKAN: direset tiap nembak, lalu skor tembakan
        // (Chips x Mult) ditambahkan ke TotalScore.
        public int ScoreChips;
        public int ScoreMult = 1;
        public int TotalScore;
        public int TargetsRemaining;

        // Kelereng yang sudah ditabrak Gaco pada tembakan ini (tabrakan beruntun).
        readonly HashSet<int> hitMarblesThisShot = new HashSet<int>();

        // Status hasil level
        public bool IsLevelComplete;
        public bool IsGameOver;
        public bool AllLevelsComplete;
        public float NextLevelDelay = 1.5f;

        // Data level
        public int TargetScore = 100;
        public int Coins;
        public int MovesLeft = 2;
        public int Level = 1;
        public int MaxLevel = 6;
        public bool IsBossLevel;

        [Header("Geser Posisi")]
        [Min(0f)]
        [Tooltip("Jarak geser minimum tiap klik Geser (meter).")]
        public float MoveMinDistance = 0.6f;
        [Min(0f)]
        [Tooltip("Jarak geser maksimum tiap klik Geser (meter).")]
        public float MoveMaxDistance = 1.2f;
        [Min(0f)]
        [Tooltip("Batas posisi geser dari tengah arena (meter), supaya tidak meleset terlalu jauh.")]
        public float MoveLimit = 1.6f;

        // State-machine Flow 2
        public GameFlowState State { get; private set; } = GameFlowState.LevelSetup;
        public event Action<GameFlowState> OnStateChanged;

        /// <summary>Boleh bidik hanya di STATE 2 dan masih ada tembakan.</summary>
        public bool CanShoot => State == GameFlowState.PlayerTurn && ShotsLeft > 0;

        /// <summary>Dipertahankan supaya HUD/picker lama tetap jalan.</summary>
        public bool IsSettling => State == GameFlowState.PhysicsResolution ||
                                  State == GameFlowState.ShotScoring ||
                                  State == GameFlowState.EndOfTurnCheck;

        Coroutine settleRoutine;
        GameFlowState stateBeforePause;
        Vector3 launchHome;

        void Awake()
        {
            Instance = this;
            PlayerProgress.EnsureInitialized();
        }

        void OnEnable()
        {
            if (Slingshot != null) Slingshot.OnShotFired += HandleShotFired;
        }

        void Start()
        {
            PlayerProgress.EnsureInitialized();

            // Level & koin berasal dari progres Flow 3 (selamat dari reload scene).
            Level = Mathf.Max(1, PlayerProgress.Level);
            Coins = PlayerProgress.Coins;
            PlayerProgress.SyncTo(this);

            if (Slingshot != null && Slingshot.LaunchOrigin != null)
                launchHome = Slingshot.LaunchOrigin.position;
            else if (GameObject.Find("LaunchOrigin") != null)
                launchHome = GameObject.Find("LaunchOrigin").transform.position;

            StartCoroutine(LevelSetupRoutine());
        }

        void OnDisable()
        {
            if (Slingshot != null) Slingshot.OnShotFired -= HandleShotFired;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Update()
        {
            // Inventory menangani ESC-nya sendiri untuk menutup panel.
            if (Sentils.UI.InventoryUI.IsOpen) return;

            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;

            if (State == GameFlowState.Paused) ResumeGame();
            else if (State == GameFlowState.PlayerTurn || IsSettling) PauseGame();
        }

        void SetState(GameFlowState next)
        {
            if (State == next) return;
            State = next;
            OnStateChanged?.Invoke(next);
            Debug.Log("[Flow2] STATE -> " + next);
        }

        // ---------------- STATE 1: LEVEL SETUP ----------------
        IEnumerator LevelSetupRoutine()
        {
            SetState(GameFlowState.LevelSetup);

            IsBossLevel = BossModifierSystem.IsBossLevelFor(Level);
            TargetScore = TargetForLevel(Level);

            ShotsLeft = MaxShots;
            MovesLeft = 2;
            ScoreChips = 0;
            ScoreMult = 1;
            TotalScore = 0;

            // Boss Modifier: level kelipatan 3 -> pilih 1 secara acak & terapkan.
            // Dipanggil sebelum CountTargets supaya Kelereng Raja ikut terhitung.
            BossModifierSystem.OnLevelSetup(Level, Arena, Slingshot);

            // Tata ulang kelereng target secara acak (dibatasi supaya tidak menyebar),
            // setelah boss modifier supaya tidak menimpa Kelereng Raja / batu penghalang.
            if (RandomizeMarbleLayout && Arena != null)
                MarbleLayout.Randomize(Arena, MarbleSpread, MarbleMinGap);

            TargetsRemaining = CountTargets();
            IsLevelComplete = false;
            IsGameOver = false;
            AllLevelsComplete = false;

            // Kelereng belian yang dipakai di level sebelumnya hilang di level ini.
            // (Retry level yang sama tidak membuangnya.)
            PlayerProgress.ConsumeUsedMarbles(Level);

            // Jimat: reset state per level & per tembakan (juga menandai semua kelereng belum USED).
            ArtefakSystem.OnLevelSetup();

            if (Slingshot != null && Slingshot.LaunchOrigin != null)
                Slingshot.LaunchOrigin.position = launchHome;

            // Kelereng yang dipakai diambil dari karung inventory.
            PlayerProgress.SelectedKarungIndex =
                Mathf.Clamp(PlayerProgress.SelectedKarungIndex, 0, PlayerProgress.Karung.Count - 1);
            if (Slingshot != null && PlayerProgress.Karung.Count > 0)
                Slingshot.SelectedType = PlayerProgress.Karung[PlayerProgress.SelectedKarungIndex];
            Sentils.UI.InventoryUI.RefreshAll();

            Debug.Log($"[Flow2] Level {Level}{(PlayerProgress.Endless ? " (Endless)" : "")} " +
                      $"setup. Boss={IsBossLevel}, Target={TargetScore}, Shots={ShotsLeft}, " +
                      $"Geser={MovesLeft}, Kelereng READY={PlayerProgress.Karung.Count}");

            yield return null;
            SetState(GameFlowState.PlayerTurn);
        }

        int CountTargets()
        {
            int count = 0;
            foreach (var m in FindObjectsByType<Marble>())
                if (m.IsTarget) count++;
            return count;
        }

        /// <summary>
        /// Target skor level: tabel LevelTargetScores untuk level 1..N,
        /// setelah itu (endless) dikali <see cref="EndlessTargetGrowth"/> per level.
        /// </summary>
        public int TargetForLevel(int level)
        {
            if (LevelTargetScores == null || LevelTargetScores.Length == 0) return 0;

            int index = Mathf.Clamp(level - 1, 0, LevelTargetScores.Length - 1);
            float target = LevelTargetScores[index];
            if (level > LevelTargetScores.Length)
                target *= Mathf.Pow(EndlessTargetGrowth, level - LevelTargetScores.Length);
            return Mathf.RoundToInt(target);
        }

        // ---------------- STATE 2 -> 3 -> 4 -> CEK ----------------
        void HandleShotFired()
        {
            if (State != GameFlowState.PlayerTurn) return;

            // Tiap tembakan mulai lagi dari dasar: Chips 0 & Mult 1.
            // Artefak (OnShotStart) menambahkan bonus di atas nilai dasar ini.
            ScoreChips = 0;
            ScoreMult = 1;
            hitMarblesThisShot.Clear();

            // Jimat: event OnShotStart dipanggil SEBELUM ShotsLeft dikurangi
            // (Uang Logam Rp100 butuh tahu ini adalah shot terakhir).
            float power = Slingshot != null ? Slingshot.LastShotPower01 : 0f;
            ArtefakSystem.OnShotStart(ShotsLeft, power);
            if (Slingshot != null)
            {
                PlayerProgress.MarkKarungUsed(Slingshot.SelectedType);

                // Kelereng belian habis dipakai level ini -> otomatis balik ke Default.
                if (PlayerProgress.IsKarungUsed(PlayerProgress.SelectedKarungIndex))
                {
                    PlayerProgress.SelectedKarungIndex = Mathf.Max(0, PlayerProgress.Karung.IndexOf(MarbleType.Default));
                    Slingshot.SelectedType = MarbleType.Default;
                    Sentils.UI.InventoryUI.RefreshAll();
                }
            }

            ShotsLeft = Mathf.Max(0, ShotsLeft - 1);
            Debug.Log("[Flow2] Shot fired. Shots left: " + ShotsLeft);

            if (settleRoutine != null) StopCoroutine(settleRoutine);
            SetState(GameFlowState.PhysicsResolution);
            settleRoutine = StartCoroutine(ResolveShotRoutine());
        }

        IEnumerator ResolveShotRoutine()
        {
            if (State != GameFlowState.PhysicsResolution) yield break;

            yield return new WaitForSeconds(0.3f);

            // STATE 3: tunggu semua kelereng berhenti (maks 8 detik).
            float timeout = 8f;
            float t = 0f;
            while (t < timeout)
            {
                bool moving = false;
                foreach (var rb in FindObjectsByType<Rigidbody>())
                {
                    if (rb.linearVelocity.sqrMagnitude > 0.01f || rb.angularVelocity.sqrMagnitude > 0.01f)
                    {
                        moving = true;
                        break;
                    }
                }
                if (!moving) break;
                t += Time.deltaTime;
                yield return null;
            }

            yield return new WaitForSeconds(SettleTime);
            if (State != GameFlowState.PhysicsResolution) yield break;

            // STATE 4: SHOT SCORING & CLEANUP
            SetState(GameFlowState.ShotScoring);
            ScoreKnockouts();

            // Jimat: hitung efek akhir tembakan (Batu Kerikil, Koin Kerokan, Kaleng Khong Guan,
            // Lensa Pembesar, Piala Plastik, Benang Kasur) sebelum skor akhir dihitung.
            ArtefakSystem.OnShotEnd();

            // Boss Modifier "Lingkaran Membesar": tiap tembakan selesai, Garis Kapur +15%.
            // Dijalankan setelah scoring supaya tidak mempengaruhi knockout tembakan ini.
            BossModifierSystem.OnShotCompleted();

            SetState(GameFlowState.EndOfTurnCheck);
            // Skor tembakan ini = Chips x Mult + bonus faktor skor dari jimat,
            // lalu diakumulasikan ke TotalScore level.
            int shotScore = ScoreChips * ScoreMult + ArtefakSystem.BonusScore;
            TotalScore += shotScore;
            Debug.Log($"[Flow2] Shot score {ScoreChips} x {ScoreMult} + {ArtefakSystem.BonusScore} = {shotScore}. Total {TotalScore}/{TargetScore}");

            // Boss Modifier "Kelereng Raja": skor terkunci (0) sebelum Kelereng Raja keluar lingkaran.
            int finalScore = BossModifierSystem.ApplyScoreLock(TotalScore);

            if (finalScore >= TargetScore)
            {
                LevelClear(finalScore);
            }
            else if (ShotsLeft <= 0 || TargetsRemaining <= 0)
            {
                // Kalah kalau kesempatan menembak habis ATAU semua kelereng target
                // sudah keluar arena, sementara skor belum mencapai target.
                GameOverSequence(finalScore);
            }
            else
            {
                // {Shot > 0 & Skor < Target} -> kembali ke STATE 2.
                // Kelereng siap ditembak lagi: Mult di UI kembali ke default (1).
                ScoreChips = 0;
                ScoreMult = 1;
                SetState(GameFlowState.PlayerTurn);
            }
        }

        void ScoreKnockouts()
        {
            foreach (var marble in FindObjectsByType<Marble>())
            {
                if (marble.IsTarget && !marble.IsKnockedOut && Arena != null &&
                    Arena.IsOutside(marble.transform.position))
                {
                    marble.IsKnockedOut = true;
                    TargetsRemaining = Mathf.Max(0, TargetsRemaining - 1);
                    ScoreChips += 50;   // 1 kelereng keluar = 50 poin dasar (belum dikali Mult)
                    // Mult +2 biasanya sudah diberikan saat kelereng keluar arena
                    // (NotifyTargetLeftArena). Ini cadangan kalau belum sempat.
                    if (!marble.MultAwarded)
                    {
                        marble.MultAwarded = true;
                        ScoreMult += 2;
                    }

                    var bonus = MarbleDatabase.Get(ShotMarble.CurrentShotType);
                    if (bonus.BonusChipsPerKnockout != 0) ScoreChips += bonus.BonusChipsPerKnockout;
                    if (bonus.BonusCoinsPerKnockout != 0)
                    {
                        Coins += bonus.BonusCoinsPerKnockout;
                        PlayerProgress.Coins = Coins;
                    }

                    // Jimat: Pecahan Genteng (+10 Chips permanen) & Tutup Botol Limun (+50 Chips
                    // kalau ini knockout pertama tanpa Gaco menyentuh dinding dulu).
                    ArtefakSystem.OnKnockout();

                    Debug.Log($"[Flow2] Knockout {marble.name}. Score {ScoreChips} x {ScoreMult}");
                    marble.BeginDespawn();
                }
                else if (marble.IsKnockedOut)
                {
                    marble.BeginDespawn();
                }
            }
        }

        /// <summary>
        /// Dipanggil ShotMarble tiap kali Gaco membentur kelereng lain.
        /// Tabrakan beruntun: kelereng pertama tidak memberi Mult, tiap kelereng
        /// berikutnya (yang berbeda) +1 Mult. Kelereng yang sama tidak dihitung dua kali.
        /// </summary>
        public void RegisterMarbleHit(Marble other)
        {
            if (other == null) return;
            if (!hitMarblesThisShot.Add(other.GetInstanceID())) return;

            if (hitMarblesThisShot.Count > 1) ScoreMult += 1;
            Debug.Log($"[Flow2] Tabrakan beruntun {hitMarblesThisShot.Count} kelereng. Mult {ScoreMult}");
        }

        /// <summary>
        /// Dipanggil Marble saat target pertama kali keluar arena.
        /// Mult +2 langsung diberikan supaya angka Mult di HUD berubah saat itu juga
        /// (poin 50 tetap dihitung saat scoring di akhir tembakan).
        /// </summary>
        public void NotifyTargetLeftArena(Marble marble)
        {
            if (marble == null || marble.MultAwarded) return;
            if (State != GameFlowState.PhysicsResolution) return;

            marble.MultAwarded = true;
            ScoreMult += 2;
            Debug.Log($"[Flow2] {marble.name} keluar arena. Mult +2 -> {ScoreMult}");
        }

        // ---------------- LEVEL CLEAR -> FLOW 3 ----------------
        void LevelClear(int finalScore)
        {
            if (IsLevelComplete) return;
            IsLevelComplete = true;

            // Flow 3: [LEVEL CLEAR OVERLAY] Hitung Koin
            int levelReward = IsBossLevel ? 6 : 4;
            int shotBonus = ShotsLeft;                        // $1 / sisa shot
            int interest = PlayerProgress.Coins / 5;          // $1 / $5 tabungan

            PlayerProgress.Coins += levelReward + shotBonus + interest;
            PlayerProgress.Savings = PlayerProgress.Coins;
            PlayerProgress.Level = Level;
            Coins = PlayerProgress.Coins;

            AllLevelsComplete = Level >= MaxLevel && !PlayerProgress.Endless;
            Debug.Log($"[Flow3] LEVEL CLEAR. Score {finalScore}/{TargetScore}. " +
                      $"Koin: +{levelReward} level +{shotBonus} shot +{interest} bunga = {Coins}");

            SetState(GameFlowState.LevelClear);
            Sentils.UI.FlowOverlayUI.ShowLevelClear(finalScore, levelReward, shotBonus, interest, Coins);
        }

        /// <summary>Dipanggil tombol LANJUT di Level Clear Overlay.</summary>
        public void ContinueAfterLevelClear()
        {
            if (State != GameFlowState.LevelClear) return;

            if (AllLevelsComplete)
            {
                SetState(GameFlowState.Victory);
                Sentils.UI.FlowOverlayUI.ShowVictory();
                return;
            }

            PlayerProgress.RerollCost = 1;   // biaya roll mulai dari $1 lagi tiap masuk toko
            PlayerProgress.GenerateShop();
            SetState(GameFlowState.PostLevelShop);
            Sentils.UI.FlowOverlayUI.ShowShop();
        }

        /// <summary>Dipanggil tombol LANJUT di Toko Bocah -> kembali ke STATE 1 level berikutnya.</summary>
        public void ContinueFromShop()
        {
            PlayerProgress.Level = Level + 1;
            PlayerProgress.Coins = Coins;
            ReloadScene();
        }

        /// <summary>Lanjut Endless dari Victory Screen (Flow 3, Set Flag: Endless = True).</summary>
        public void ContinueEndless()
        {
            PlayerProgress.Endless = true;
            PlayerProgress.Level = Mathf.Max(Level, MaxLevel);
            PlayerProgress.Coins = Coins;
            PlayerProgress.RerollCost = 1;
            PlayerProgress.GenerateShop();
            SetState(GameFlowState.PostLevelShop);
            Sentils.UI.FlowOverlayUI.ShowShop();
        }

        void GameOverSequence(int finalScore)
        {
            IsGameOver = true;
            Debug.Log($"[Flow2] GAME OVER. Score {finalScore}/{TargetScore}, shots {ShotsLeft}, targets {TargetsRemaining}");
            SetState(GameFlowState.GameOver);
            Sentils.UI.FlowOverlayUI.ShowGameOver(finalScore, TargetScore);
        }

        // ---------------- AKSI PEMAIN: GESER / PAUSE ----------------
        /// <summary>(Klik Tombol Geser) -> {Geser > 0?} -> [Pindah Posisi acak kiri/kanan].</summary>
        public bool TryMovePosition()
        {
            if (State != GameFlowState.PlayerTurn || MovesLeft <= 0) return false;
            if (Slingshot == null || Slingshot.LaunchOrigin == null || Arena == null) return false;

            MovesLeft--;

            // Arah acak kiri/kanan, jarak acak pendek supaya tidak meleset terlalu jauh.
            float direction = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            float minD = Mathf.Min(MoveMinDistance, MoveMaxDistance);
            float maxD = Mathf.Max(MoveMinDistance, MoveMaxDistance);
            float distance = UnityEngine.Random.Range(minD, maxD);

            Vector3 c = Arena.Center;
            float limit = Mathf.Max(0f, MoveLimit);
            float x = Mathf.Clamp(Slingshot.LaunchOrigin.position.x + direction * distance,
                                 c.x - limit, c.x + limit);
            float z = launchHome.z;

            // Tetap di LUAR lingkaran arena (mis. saat Lingkaran Membesar):
            // kalau titik masuk ke dalam radius, dorong keluar menjauh dari pusat.
            Vector2 flat = new Vector2(x - c.x, z - c.z);
            float minDist = Arena.Radius + 0.5f;
            if (flat.sqrMagnitude < minDist * minDist)
            {
                flat = flat.sqrMagnitude > 0.0001f
                    ? flat.normalized * minDist
                    : Vector2.down * minDist;
                x = c.x + flat.x;
                z = c.z + flat.y;
            }

            Slingshot.LaunchOrigin.position = new Vector3(x, launchHome.y, z);

            Debug.Log($"[Flow2] Geser acak {(direction < 0f ? "kiri" : "kanan")} {distance:0.00}m -> x={x:0.00}. Geser tersisa: {MovesLeft}");
            return true;
        }

        public void PauseGame()
        {
            if (State == GameFlowState.Paused) return;
            stateBeforePause = State;
            Time.timeScale = 0f;
            SetState(GameFlowState.Paused);
            Sentils.UI.FlowOverlayUI.ShowPause();
        }

        public void ResumeGame()
        {
            if (State != GameFlowState.Paused) return;
            Time.timeScale = 1f;
            Sentils.UI.FlowOverlayUI.HideAll();
            SetState(stateBeforePause);
        }

        public void RetryRun()
        {
            Time.timeScale = 1f;
            // Restart = run baru dari awal permainan: balik ke level 1, koin 0,
            // karung default, tanpa jimat. Progres lama tidak dibawa.
            PlayerProgress.Reset();
            ReloadScene();
        }

        public void MainMenu()
        {
            Time.timeScale = 1f;
            PlayerProgress.Reset();
            // Ada scene MainMenu di Build Settings -> ke sana; kalau belum ada -> ulang Gameplay
            if (Application.CanStreamedLevelBeLoaded("MainMenu")) SceneManager.LoadScene("MainMenu");
            else ReloadScene();
        }

        void ReloadScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }
    }
}
