using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

namespace Sentils.Gameplay
{
    // Pengatur jalannya level: tembakan, skor, dan target yang tersisa.
    // Alur: pemain menembak -> HandleShotFired -> SettleAndScore (tunggu semua berhenti, lalu hitung skor).
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        // Referensi (diisi di Inspector)
        public Arena Arena;
        public SlingshotController Slingshot;

        // Pengaturan tembakan
        public int MaxShots = 4;           // jumlah tembakan per level
        public float SettleTime = 1.2f;    // jeda setelah semua kelereng berhenti, sebelum skor dihitung

        // Status level (dibaca HudController)
        public int ShotsLeft;
        public int ScoreChips;             // skor akhir = ScoreChips x ScoreMult
        public int ScoreMult = 1;
        public int TargetsRemaining;

        // Status hasil level
        public bool IsLevelComplete;       // true saat skor total mencapai target skor
        public bool IsGameOver;            // true saat tembakan habis sebelum target tercapai
        public bool AllLevelsComplete;     // true saat level terakhir berhasil diselesaikan
        public float NextLevelDelay = 1.5f; // jeda sebentar sebelum lanjut ke level berikutnya

        // Data level
        public int TargetScore = 100;      // skor yang harus dicapai
        public int Coins = 4;
        public int MovesLeft = 2;          // jatah "Geser"
        public int Level = 1;
        public int MaxLevel = 6;
        public bool IsBossLevel;

        private Coroutine settleRoutine;
        public bool IsSettling;            // true saat menunggu kelereng berhenti (menembak diblokir)

        // Persistensi antar reload scene saat lanjut level (static agar selamat dari scene reload)
        private static int pendingLevel = -1;   // level yang akan dipakai di Start (-1 = pakai nilai scene)
        private static int pendingCoins = -1;   // koin yang dibawa ke level berikutnya (-1 = pakai nilai scene)

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            // Level & koin dari pendaratan sebelumnya (saat lanjut level / reload scene)
            if (pendingLevel > 0) { Level = pendingLevel; pendingLevel = -1; }
            if (pendingCoins >= 0) { Coins = pendingCoins; pendingCoins = -1; }
            Level = Mathf.Clamp(Level, 1, Mathf.Max(1, MaxLevel));

            ShotsLeft = MaxShots;
            ScoreChips = 0;
            ScoreMult = 1;
            IsLevelComplete = false;
            IsGameOver = false;
            AllLevelsComplete = false;
            IsSettling = false;
            TargetsRemaining = CountTargets();
            if (Slingshot != null)
                Slingshot.OnShotFired += HandleShotFired;
            Debug.Log($"[Prototype] Level {Level}/{MaxLevel} - Target score: {TargetScore}, Targets: {TargetsRemaining}, Shots: {ShotsLeft}");
        }

        void OnDestroy()
        {
            if (Slingshot != null)
                Slingshot.OnShotFired -= HandleShotFired;
        }

        // Hitung kelereng yang IsTarget
        int CountTargets()
        {
            int count = 0;
            foreach (var m in FindObjectsByType<Marble>(FindObjectsSortMode.None))
            {
                if (m.IsTarget) count++;
            }
            return count;
        }

        // Dipanggil SlingshotController tiap menembak: kurangi tembakan, mulai hitung skor
        void HandleShotFired()
        {
            if (IsLevelComplete || IsGameOver) return;   // level sudah selesai, abaikan tembakan
            ShotsLeft = Mathf.Max(0, ShotsLeft - 1);
            Debug.Log($"[Prototype] Shot fired. Shots left: {ShotsLeft}");
            if (settleRoutine != null) StopCoroutine(settleRoutine);
            settleRoutine = StartCoroutine(SettleAndScore());
        }

        IEnumerator SettleAndScore()
        {
            if (IsLevelComplete || IsGameOver) yield break;   // jangan hitung ulang setelah selesai
            IsSettling = true;
            yield return new WaitForSeconds(0.3f);

            // 1. Tunggu semua benda berhenti (maksimal 8 detik)
            float timeout = 8f;
            float t = 0f;
            while (t < timeout)
            {
                bool moving = false;
                foreach (var rb in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
                {
                    if (rb.linearVelocity.sqrMagnitude > 0.01f || rb.angularVelocity.sqrMagnitude > 0.01f)
                        moving = true;
                }
                if (!moving) break;
                t += Time.deltaTime;
                yield return null;
            }

            // 2. Jeda sebentar
            yield return new WaitForSeconds(SettleTime);

            // 3. Target yang keluar arena: +10 Chips, +1 Mult
            foreach (var marble in FindObjectsByType<Marble>(FindObjectsSortMode.None))
            {
                if (marble.IsTarget && !marble.IsKnockedOut && Arena != null && Arena.IsOutside(marble.transform.position))
                {
                    marble.IsKnockedOut = true;
                    TargetsRemaining = Mathf.Max(0, TargetsRemaining - 1);
                    ScoreChips += 10;
                    ScoreMult += 1;
                    // [JENIS KELERENG] Sultan: bonus Chips & koin per target keluar, diambil dari aset
                    var bonus = MarbleDatabase.Get(ShotMarble.CurrentShotType);
                    if (bonus.BonusChipsPerKnockout != 0) ScoreChips += bonus.BonusChipsPerKnockout;
                    if (bonus.BonusCoinsPerKnockout != 0) Coins += bonus.BonusCoinsPerKnockout;
                    Debug.Log($"[Prototype] Knockout! {marble.name}. Targets left: {TargetsRemaining}. Score: {ScoreChips} x {ScoreMult}");
                    marble.BeginDespawn();   // bola keluar arena hilang setelah skor dicatat
                }
                else if (marble.IsKnockedOut)
                {
                    marble.BeginDespawn();   // sisa bola dari tembakan sebelumnya
                }
            }

            // 4. Menang jika skor total (Chips x Mult) mencapai target skor; kalah jika tembakan habis
            int finalScore = ScoreChips * ScoreMult;
            if (finalScore >= TargetScore)
            {
                WinLevel(finalScore);   // set IsSettling=true: blokir tembakan selama jeda lanjut level
                // jangan reset IsSettling
            }
            else
            {
                if (ShotsLeft <= 0)
                {
                    IsGameOver = true;
                    Debug.Log($"[Prototype] GAME OVER. Targets left: {TargetsRemaining}. Score: {finalScore} / {TargetScore}");
                }
                IsSettling = false;
            }
        }

        // Target skor terpenuhi: catat menang, beri bonus koin, lanjut ke level berikutnya
        void WinLevel(int finalScore)
        {
            if (IsLevelComplete) return;
            IsLevelComplete = true;
            IsSettling = true;             // blokir tembakan baru
            Coins += 4 + ShotsLeft;        // bonus koin menang + sisa tembakan
            Debug.Log($"[Prototype] LEVEL CLEAR! Score {finalScore} >= Target {TargetScore}. Level {Level}. Coins: {Coins}");

            if (Level >= MaxLevel)
            {
                AllLevelsComplete = true;
                Debug.Log($"[Prototype] ALL LEVELS COMPLETE! Level {Level}/{MaxLevel}.");
                return;                    // level terakhir: tidak ada level berikutnya
            }

            // Lanjut ke level berikutnya setelah jeda singkat
            StartCoroutine(AdvanceAfterDelay());
        }

        IEnumerator AdvanceAfterDelay()
        {
            yield return new WaitForSeconds(NextLevelDelay);
            GoToNextLevel();
        }

        // Naik ke level berikutnya: simpan progres lalu muat ulang scene (memulihkan target & reset arena)
        public void GoToNextLevel()
        {
            int nextLevel = Mathf.Clamp(Level + 1, 1, Mathf.Max(1, MaxLevel));
            pendingLevel = nextLevel;
            pendingCoins = Coins;

            var scene = SceneManager.GetActiveScene();
            Debug.Log($"[Prototype] Lanjut ke level {nextLevel}.");
            if (scene.buildIndex >= 0)
                SceneManager.LoadScene(scene.buildIndex);
            else
                SceneManager.LoadScene(scene.name);
        }
    }
}
