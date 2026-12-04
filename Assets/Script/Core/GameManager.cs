using UnityEngine;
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

        // Data level
        public int TargetScore = 100;      // skor yang harus dicapai
        public int Coins = 4;
        public int MovesLeft = 2;          // jatah "Geser"
        public int Level = 1;
        public int MaxLevel = 6;
        public bool IsBossLevel;

        private Coroutine settleRoutine;
        public bool IsSettling;            // true saat menunggu kelereng berhenti (menembak diblokir)

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            ShotsLeft = MaxShots;
            TargetsRemaining = CountTargets();
            if (Slingshot != null)
                Slingshot.OnShotFired += HandleShotFired;
            Debug.Log($"[Prototype] Targets: {TargetsRemaining}, Shots: {ShotsLeft}");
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
            ShotsLeft = Mathf.Max(0, ShotsLeft - 1);
            Debug.Log($"[Prototype] Shot fired. Shots left: {ShotsLeft}");
            if (settleRoutine != null) StopCoroutine(settleRoutine);
            settleRoutine = StartCoroutine(SettleAndScore());
        }

        IEnumerator SettleAndScore()
        {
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

            // 4. Menang (target habis, bonus koin 4 + sisa tembakan) atau kalah (tembakan habis)
            if (TargetsRemaining <= 0)
            {
                Coins += 4 + ShotsLeft;
                Debug.Log($"[Prototype] LEVEL CLEAR! Final score: {ScoreChips * ScoreMult}. Coins: {Coins}");
            }
            else if (ShotsLeft <= 0)
            {
                Debug.Log($"[Prototype] GAME OVER. Targets left: {TargetsRemaining}. Score: {ScoreChips * ScoreMult}");
            }
            IsSettling = false;
        }
    }
}
