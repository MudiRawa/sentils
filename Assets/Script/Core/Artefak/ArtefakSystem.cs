using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Menjalankan efek Artefak/Jimat yang sedang dipasang pemain (<see cref="PlayerProgress.Artifacts"/>).
    /// Pola sama seperti BossModifierSystem: kelas STATIC, dipanggil dari titik-titik event gameplay
    /// (OnShotStart, OnWallBounce, OnMarbleHit, OnKnockout, OnShotEnd) oleh GameManager / ShotMarble /
    /// SlingshotController.
    ///
    /// Source of truth teks efek ada di ArtefakDefinition (TriggerEvent + Effect) pada ArtefakDatabase.
    /// Angka di bawah ini adalah terjemahan dari teks tersebut supaya bisa dipakai sebagai logika (bukan parse teks).
    /// </summary>
    public static class ArtefakSystem
    {
        // ---------- Konstanta efek (sesuai List Jimat di ArtefakDatabase) ----------
        const int KaretGelangMultPerWallBounce = 3;         // OnWallBounce
        const int KapurTulisStartChips = 20;                // OnShotStart
        const float KapurTulisAimMultiplier = 2f;           // Passive
        const int TutupBotolLimunChips = 50;                // OnFirstKnockout
        const int UangLogamLastShotMult = 4;                // OnLastShot
        const int PenghapusKaretChipsPerHit = 15;           // OnMarbleHit
        const int BatuKerikilChipsPerDefault = 25;          // OnShotEnd
        const float KetapelKayuSpeedMultiplier = 1.25f;     // OnShotStart
        const int KetapelKayuMaxPowerMult = 5;              // OnShotStart
        const int KalengKhongGuanStoredMultPercent = 50;    // OnShotEnd
        const int KoinKerokanMinWallBounces = 3;            // OnShotEnd
        const int KoinKerokanCoins = 1;                     // OnShotEnd
        const float LensaPembesarScale = 1.35f;             // Passive
        const float LensaPembesarScoreFactor = 1.5f;        // Passive
        const int PecahanGentengChipsPerKnockout = 10;      // OnKnockout
        const float PialaPlastikFactorPerUsedSpecial = 1.25f; // OnShotEnd
        const float BenangKasurScoreFactor = 2f;            // OnShotEnd

        // ---------- State ----------
        static int _wallBounces;                       // pantulan dinding pada tembakan ini
        static int _knockouts;                         // knockout pada tembakan ini
        static int _wallBouncesAtFirstTargetHit = -1;  // untuk syarat Tutup Botol Limun
        static int _storedMult;                        // Kaleng Khong Guan -> tembakan berikutnya
        static int _bonusScore;                        // akumulasi poin dari faktor skor jimat
        static float _scoreFactor = 1f;                // faktor skor untuk tembakan ini
        static bool _shotStoppedInside;                // Benang Kasur: Gaco berhenti di dalam lingkaran

        /// <summary>Apakah jimat ini sedang dipasang di rak?</summary>
        public static bool Has(ArtefakType type) => PlayerProgress.Artifacts.Contains(type);

        // Modifier pasif yang dibaca sistem lain.
        public static float AimLineMultiplier => Has(ArtefakType.KapurTulis) ? KapurTulisAimMultiplier : 1f;
        public static float MaxSpeedMultiplier => Has(ArtefakType.KetapelKayu) ? KetapelKayuSpeedMultiplier : 1f;
        public static float ShotScaleMultiplier => Has(ArtefakType.LensaPembesar) ? LensaPembesarScale : 1f;
        public static bool SuppressTargetBounce => Has(ArtefakType.PenghapusKaret);
        /// <summary>Kotak Pensil Magnet menggandakan semua efek benturan (OnMarbleHit).</summary>
        public static int MarbleHitRepeat => Has(ArtefakType.KotakPensilMagnet) ? 2 : 1;

        /// <summary>Poin tambahan tembakan ini akibat faktor skor jimat. Ditambahkan ke Chips x Mult di GameManager.</summary>
        public static int BonusScore => _bonusScore;

        // ---------- Siklus level / tembakan ----------

        /// <summary>Dipanggil GameManager saat LevelSetup, sebelum STATE PlayerTurn.</summary>
        public static void OnLevelSetup()
        {
            _storedMult = 0;
            PlayerProgress.ResetKarungUsed();
            ResetShot();

            if (PlayerProgress.Artifacts.Count > 0)
            {
                string names = "";
                foreach (var t in PlayerProgress.Artifacts)
                    names += (names.Length > 0 ? ", " : "") + PlayerProgress.ArtifactName(t);
                Debug.Log("[Artefak] Jimat aktif: " + names);
            }
        }

        static void ResetShot()
        {
            _wallBounces = 0;
            _knockouts = 0;
            _wallBouncesAtFirstTargetHit = -1;
            _scoreFactor = 1f;
            _shotStoppedInside = false;
            _bonusScore = 0;   // bonus skor hanya berlaku untuk tembakan ini
        }

        /// <summary>
        /// Dipanggil GameManager.HandleShotFired SEBELUM ShotsLeft dikurangi,
        /// supaya "shot terakhir" masih terdeteksi sebagai ShotsLeft == 1.
        /// </summary>
        public static void OnShotStart(int shotsLeft, float power01)
        {
            ResetShot();

            if (Has(ArtefakType.KapurTulis)) AddChips(KapurTulisStartChips);
            if (shotsLeft <= 1 && Has(ArtefakType.UangLogamRp100)) AddMult(UangLogamLastShotMult);
            if (power01 >= 0.99f && Has(ArtefakType.KetapelKayu)) AddMult(KetapelKayuMaxPowerMult);

            if (_storedMult > 0)
            {
                AddMult(_storedMult);
                Debug.Log("[Artefak] Kaleng Khong Guan: +" + _storedMult + " Mult tersimpan dipakai.");
                _storedMult = 0;
            }
        }

        /// <summary>Dipanggil ShotMarble setiap kali Gaco memantul dinding arena.</summary>
        public static void OnWallBounce()
        {
            _wallBounces++;
            if (Has(ArtefakType.KaretGelang)) AddMult(KaretGelangMultPerWallBounce);
        }

        /// <summary>Dipanggil ShotMarble saat Gaco membentur kelereng lain (target / non-target).</summary>
        public static void OnMarbleHit(bool hitTarget)
        {
            if (hitTarget && _wallBouncesAtFirstTargetHit < 0)
                _wallBouncesAtFirstTargetHit = _wallBounces;

            int repeat = MarbleHitRepeat;
            if (Has(ArtefakType.RautanPensil))
                for (int i = 0; i < repeat; i++) AddMult(2);

            if (hitTarget && Has(ArtefakType.PenghapusKaret))
                for (int i = 0; i < repeat; i++) AddChips(PenghapusKaretChipsPerHit);
        }

        /// <summary>Dipanggil GameManager.ScoreKnockouts untuk setiap target yang keluar lingkaran.</summary>
        public static void OnKnockout()
        {
            _knockouts++;
            if (Has(ArtefakType.PecahanGenteng)) AddChips(PecahanGentengChipsPerKnockout);

            if (_knockouts == 1 && Has(ArtefakType.TutupBotolLimun))
            {
                int bounces = _wallBouncesAtFirstTargetHit >= 0 ? _wallBouncesAtFirstTargetHit : _wallBounces;
                if (bounces == 0) AddChips(TutupBotolLimunChips);
            }
        }

        /// <summary>Dipanggil ShotMarble saat Gaco berhenti; dipakai Benang Kasur.</summary>
        public static void RegisterShotStopped(Vector3 position)
        {
            var gm = GameManager.Instance;
            _shotStoppedInside = gm != null && gm.Arena != null && !gm.Arena.IsOutside(position);
        }

        /// <summary>Dipanggil GameManager setelah scoring, sebelum skor akhir dihitung.</summary>
        public static void OnShotEnd()
        {
            var gm = GameManager.Instance;

            // Batu Kerikil: +25 Chips per Kelereng Default yang masih tersisa di karung.
            if (Has(ArtefakType.BatuKerikil))
            {
                int remaining = PlayerProgress.CountUnusedDefaultMarbles();
                if (remaining > 0) AddChips(remaining * BatuKerikilChipsPerDefault);
            }

            // Koin Kerokan: +$1 kalau tembakan menghasilkan minimal 3 pantulan dinding.
            if (Has(ArtefakType.KoinKerokan) && _wallBounces >= KoinKerokanMinWallBounces)
                AddCoins(KoinKerokanCoins);

            // Kaleng Khong Guan: simpan 50% Mult kalau tembakan ini 0 knockout.
            if (Has(ArtefakType.KalengKhongGuan) && _knockouts == 0 && gm != null)
            {
                _storedMult = Mathf.Max(0, gm.ScoreMult * KalengKhongGuanStoredMultPercent / 100);
                if (_storedMult > 0)
                    Debug.Log("[Artefak] Kaleng Khong Guan: simpan " + _storedMult + " Mult.");
            }

            // Faktor skor tembakan ini (dijumlahkan ke _bonusScore supaya tidak menghilang di tembakan berikutnya).
            _scoreFactor = 1f;
            if (Has(ArtefakType.LensaPembesar)) _scoreFactor *= LensaPembesarScoreFactor;
            if (Has(ArtefakType.PialaPlastik))
            {
                int used = PlayerProgress.CountUsedSpecialMarbles();
                for (int i = 0; i < used; i++) _scoreFactor *= PialaPlastikFactorPerUsedSpecial;
            }
            if (Has(ArtefakType.BenangKasur) && _shotStoppedInside) _scoreFactor *= BenangKasurScoreFactor;

            if (gm != null && _scoreFactor > 1f)
            {
                int baseScore = gm.ScoreChips * gm.ScoreMult;
                _bonusScore += Mathf.RoundToInt(baseScore * (_scoreFactor - 1f));
            }
        }

        // ---------- pembantu ----------
        static void AddChips(int amount)
        {
            if (GameManager.Instance != null) GameManager.Instance.ScoreChips += amount;
        }

        static void AddMult(int amount)
        {
            if (GameManager.Instance != null) GameManager.Instance.ScoreMult += amount;
        }

        static void AddCoins(int amount)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.Coins += amount;
            PlayerProgress.Coins = gm.Coins;
        }
    }
}
