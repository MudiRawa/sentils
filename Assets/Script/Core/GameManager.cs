using System;
using System.Collections;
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

        // Pengaturan tembakan
        public int MaxShots = 4;
        public float SettleTime = 1.2f;
        public float BaseTargetScore = 100f;
        public int BossTargetBonus = 100;

        // Status level (dibaca HudController)
        public int ShotsLeft;
        public int ScoreChips;
        public int ScoreMult = 1;
        public int TargetsRemaining;

        // Status hasil level
        public bool IsLevelComplete;
        public bool IsGameOver;
        public bool AllLevelsComplete;
        public float NextLevelDelay = 1.5f;

        // Data level
        public int TargetScore = 100;
        public int Coins = 4;
        public int MovesLeft = 2;
        public int Level = 1;
        public int MaxLevel = 6;
        public bool IsBossLevel;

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
        int moveSlot;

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
            TargetScore = Mathf.RoundToInt(BaseTargetScore + Mathf.Max(0, Level - 1) * 50f) +
                          (IsBossLevel ? BossTargetBonus : 0);

            ShotsLeft = MaxShots;
            MovesLeft = 2;
            ScoreChips = 0;
            ScoreMult = 1;

            // Boss Modifier: level kelipatan 3 -> pilih 1 secara acak & terapkan.
            // Dipanggil sebelum CountTargets supaya Kelereng Raja ikut terhitung.
            BossModifierSystem.OnLevelSetup(Level, Arena, Slingshot);

            TargetsRemaining = CountTargets();
            IsLevelComplete = false;
            IsGameOver = false;
            AllLevelsComplete = false;
            moveSlot = 0;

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

        // ---------------- STATE 2 -> 3 -> 4 -> CEK ----------------
        void HandleShotFired()
        {
            if (State != GameFlowState.PlayerTurn) return;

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

            // Boss Modifier "Lingkaran Membesar": tiap tembakan selesai, Garis Kapur +15%.
            // Dijalankan setelah scoring supaya tidak mempengaruhi knockout tembakan ini.
            BossModifierSystem.OnShotCompleted();

            SetState(GameFlowState.EndOfTurnCheck);
            int rawScore = ScoreChips * ScoreMult;
            // Boss Modifier "Kelereng Raja": skor terkunci (0) sebelum Kelereng Raja keluar lingkaran.
            int finalScore = BossModifierSystem.ApplyScoreLock(rawScore);

            if (finalScore >= TargetScore)
            {
                LevelClear(finalScore);
            }
            else if (ShotsLeft <= 0)
            {
                GameOverSequence(finalScore);
            }
            else
            {
                // {Shot > 0 & Skor < Target} -> kembali ke STATE 2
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
                    ScoreChips += 10;
                    ScoreMult += 1;

                    var bonus = MarbleDatabase.Get(ShotMarble.CurrentShotType);
                    if (bonus.BonusChipsPerKnockout != 0) ScoreChips += bonus.BonusChipsPerKnockout;
                    if (bonus.BonusCoinsPerKnockout != 0)
                    {
                        Coins += bonus.BonusCoinsPerKnockout;
                        PlayerProgress.Coins = Coins;
                    }

                    Debug.Log($"[Flow2] Knockout {marble.name}. Score {ScoreChips} x {ScoreMult}");
                    marble.BeginDespawn();
                }
                else if (marble.IsKnockedOut)
                {
                    marble.BeginDespawn();
                }
            }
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
            Debug.Log($"[Flow2] GAME OVER. Score {finalScore}/{TargetScore}, shots {ShotsLeft}");
            SetState(GameFlowState.GameOver);
            Sentils.UI.FlowOverlayUI.ShowGameOver(finalScore, TargetScore);
        }

        // ---------------- AKSI PEMAIN: GESER / PAUSE ----------------
        /// <summary>(Klik Tombol Geser) -> {Geser > 0?} -> [Pindah Posisi].</summary>
        public bool TryMovePosition()
        {
            if (State != GameFlowState.PlayerTurn || MovesLeft <= 0) return false;
            if (Slingshot == null || Slingshot.LaunchOrigin == null || Arena == null) return false;

            MovesLeft--;
            moveSlot = (moveSlot + 1) % 3;
            float[] offsets = { -1.6f, 0f, 1.6f };
            Vector3 c = Arena.Center;
            float z = c.z - Arena.Radius + 0.9f;

            Slingshot.LaunchOrigin.position =
                new Vector3(c.x + offsets[moveSlot], launchHome.y, z);

            Debug.Log($"[Flow2] Pindah posisi #{moveSlot + 1}. Geser tersisa: {MovesLeft}");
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
            PlayerProgress.Level = Level;
            PlayerProgress.Coins = Coins;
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
