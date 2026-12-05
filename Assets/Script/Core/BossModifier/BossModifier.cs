namespace Sentils.Gameplay
{
    /// <summary>
    /// Boss Modifier dari desain Figma "Gamejam Arkavidia -> List Modifier Boss".
    /// Hanya ada di LEVEL KELIPATAN 3 (3, 6, 9, ...), dan salah satu dipilih ACAK.
    ///
    /// Pemetaan istilah Figma -> Unity:
    ///   Gaco            = kelereng TEMBAK (<see cref="ShotMarble"/>)
    ///   Kelereng        = kelereng target (<see cref="Marble"/> dengan IsTarget)
    ///   Garis Kapur     = batas arena lingkaran (<see cref="Arena.Radius"/>)
    ///   Zona Luar       = di luar arena (<see cref="Arena.IsOutside"/>)
    ///   Skor terkunci   = finalScore dipaksa 0 (lihat <see cref="BossModifierSystem.ScoreLocked"/>)
    /// </summary>
    public enum BossModifier
    {
        /// <summary>Level biasa / tidak ada modifier.</summary>
        None,

        /// <summary>1. ANGIN PUTING BELIUNG. Gaya dorong konstan ke sisi KANAN arena (+X),
        /// membelokkan lintasan Gaco dan kelereng. Kelereng berat &amp; IgnoresWind kurang terpengaruh.</summary>
        AnginPutingBeliung,

        /// <summary>2. TANAH BECEK HABIS HUJAN. Gesekan lantai (linear drag) 2x lipat;
        /// kelereng berhenti jauh lebih cepat, jarak dorong berkurang.</summary>
        TanahBecekHabisHujan,

        /// <summary>3. LANTAI KERAMIK LICIN. Gesekan lantai berkurang 60%;
        /// kelereng meluncur sangat jauh dan sulit berhenti.</summary>
        LantaiKeramikLicin,

        /// <summary>4. KELERENG RAJA (BOSS TITAN). 1 kelereng raksasa (ukuran 2x, berat 3x)
        /// di tengah formasi. Skor level terkunci (0) sebelum Kelereng Raja keluar lingkaran.</summary>
        KelerengRaja,

        /// <summary>5. LINGKARAN MEMBESAR. Tiap kali pemain menyelesaikan 1 tembakan,
        /// diameter Garis Kapur membesar 15% (jarak dorong untuk Knockout makin jauh).
        /// (Nama di Figma "Lingkaran Menyusut", aturannya membesar; user konfirmasi membesar.)</summary>
        LingkaranMembesar,

        /// <summary>6. BATU PENGHALANG TENGAH. 2 balok statis (kayu/bata) yang menghalangi
        /// jalur tembak langsung dari sisi depan; manfaatkan Bank Shot / kelereng tembus.</summary>
        BatuPenghalangTengah
    }
}
