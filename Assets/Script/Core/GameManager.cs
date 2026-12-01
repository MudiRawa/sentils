using UnityEngine;
using System.Collections;

namespace Sentils.Gameplay
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public Arena Arena;
        public SlingshotController Slingshot;

        public int MaxShots = 4;
        public float SettleTime = 1.2f;

        public int ShotsLeft;
        public int ScoreChips;
        public int ScoreMult = 1;
        public int TargetsRemaining;

        public int TargetScore = 100;
        public int Coins = 4;
        public int MovesLeft = 2;
        public int Level = 1;
        public int MaxLevel = 6;
        public bool IsBossLevel;

        private Coroutine settleRoutine;
        public bool IsSettling;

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

        int CountTargets()
        {
            int count = 0;
            foreach (var m in FindObjectsByType<Marble>(FindObjectsSortMode.None))
            {
                if (m.IsTarget) count++;
            }
            return count;
        }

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

            yield return new WaitForSeconds(SettleTime);

            foreach (var marble in FindObjectsByType<Marble>(FindObjectsSortMode.None))
            {
                if (marble.IsTarget && !marble.IsKnockedOut && Arena != null && Arena.IsOutside(marble.transform.position))
                {
                    marble.IsKnockedOut = true;
                    TargetsRemaining = Mathf.Max(0, TargetsRemaining - 1);
                    ScoreChips += 10;
                    ScoreMult += 1;
                    // [JENIS KELERENG] Bonus Gundu Sultan: tiap target yang keluar saat tembakan
                    // Sultan memberi tambahan Chips dan koin. (Jenis lain tidak memengaruhi blok ini.)
                    if (MarbleAbility.CurrentShotType == MarbleType.Sultan)
                    {
                        ScoreChips += 40;   // +40 Chips per target
                        Coins += 1;         // +$1 per target
                    }
                    Debug.Log($"[Prototype] Knockout! {marble.name}. Targets left: {TargetsRemaining}. Score: {ScoreChips} x {ScoreMult}");
                }
            }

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
