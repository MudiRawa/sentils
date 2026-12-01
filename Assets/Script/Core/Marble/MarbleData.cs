using System.Collections.Generic;
using UnityEngine;

namespace Sentils.Gameplay
{
    // =====================================================================================
    //  MarbleData: tabel angka tiap jenis kelereng (berat, pantulan, gesekan, harga, dst.).
    //
    //  Sumber angka: sheet GDD Balancing, tab "Daftar Kelereng".
    //  Kalau sheet berubah, ubah angkanya di tabel Table (di bawah), tidak perlu ke Inspector.
    //
    //  Dipakai oleh:
    //    - MarbleAbility.Setup()        -> menerapkan berat, gesekan, pantulan, dan warna ke kelereng
    //    - SlingshotController          -> panjang garis bidik (AimLineMultiplier)
    // =====================================================================================

    public enum MarbleRarity { Starter, Common, Uncommon, Rare }

    /// <summary>Data satu jenis kelereng.</summary>
    public class MarbleStats
    {
        public string Name;
        public MarbleRarity Rarity;
        public int Price;                    // harga di toko ($)

        // Semua pengali di bawah dihitung terhadap nilai dasar kelereng polos (1.0 = sama).
        public float Mass = 1f;              // pengali berat
        public float Bounce = 1f;            // pengali pantulan
        public float Drag = 1f;              // pengali gesekan (dipakai ke linearDamping dan angularDamping)

        public float AimLineMultiplier = 1f; // pengali panjang garis bidik (Mata Kucing = 2)

        // Warna badan kelereng supaya tiap jenis mudah dibedakan.
        // Kosong (null) = pakai warna bawaan prefab (dipakai kelereng Default).
        public Color? Tint;
        public string Description;           // teks efek khusus dari GDD
    }

    public static class MarbleDatabase
    {
        // Prefab kelereng belum punya material fisika, jadi pantulannya 0.
        // Pengali Bounce butuh angka dasar supaya ada artinya: pantulan akhir = BaseBounciness x Bounce.
        // Naikkan kalau semua kelereng terasa kurang memantul, turunkan kalau terlalu liar.
        public const float BaseBounciness = 0.5f;

        // ---------------------------------------------------------------------------------
        //  TABEL STAT (urutan sama dengan sheet GDD)
        //  Kolom yang tidak ditulis berarti memakai nilai bawaan 1.0.
        // ---------------------------------------------------------------------------------
        static readonly Dictionary<MarbleType, MarbleStats> Table = new Dictionary<MarbleType, MarbleStats>
        {
            // 0. Polos: kelereng awal (5 buah di karung)
            { MarbleType.Default, new MarbleStats {
                Name = "Kelereng Default (Polos)", Rarity = MarbleRarity.Starter, Price = 0,
                Description = "Kelereng standar tanpa efek pasif (komposisi awal: 5 buah di dalam karung)." } },

            // 1. Gotri Besi: berat 2,5x, pantulan kecil, dorongan besar
            { MarbleType.GotriBesi, new MarbleStats {
                Name = "Gotri Besi", Rarity = MarbleRarity.Common, Price = 3,
                Mass = 2.5f, Bounce = 0.6f, Drag = 1.2f,
                Tint = new Color(0.30f, 0.32f, 0.38f),   // abu gelap (besi)
                Description = "Daya dorong (knockback) masif; memberi +35 Chips setiap menabrak kelereng target." } },

            // 2. Bola Bekel: ringan, pantulan 1,8x
            { MarbleType.BolaBekel, new MarbleStats {
                Name = "Bola Bekel", Rarity = MarbleRarity.Common, Price = 3,
                Mass = 0.8f, Bounce = 1.8f, Drag = 0.85f,
                Tint = new Color(0.35f, 0.85f, 0.30f),   // hijau
                Description = "Memantul sangat liar di dinding; memberi +2 Mult setiap memantul dinding luar." } },

            // 3. Mata Kucing: gesekan hanya 0,5x, garis bidik 2x panjang
            { MarbleType.MataKucing, new MarbleStats {
                Name = "Mata Kucing (Sniper)", Rarity = MarbleRarity.Common, Price = 4,
                Drag = 0.5f, AimLineMultiplier = 2f,
                Tint = new Color(0.15f, 0.85f, 0.90f),   // cyan
                Description = "Kebal terhadap angin/gesekan lantai arena dan menggandakan panjang garis bidik; +50 Chips jika langsung mengenai target tanpa pantulan dinding." } },

            // 4. Karbit: pantulan kecil
            { MarbleType.Karbit, new MarbleStats {
                Name = "Kelereng Karbit (Petasan)", Rarity = MarbleRarity.Uncommon, Price = 5,
                Bounce = 0.5f, Drag = 1.1f,
                Tint = new Color(1.00f, 0.50f, 0.10f),   // oranye
                Description = "Memicu gelombang ledakan radius kecil pada benturan pertama, mementalkan semua kelereng di sekitarnya." } },

            // 5. Retak: sedikit lebih ringan dan memantul
            { MarbleType.Retak, new MarbleStats {
                Name = "Kelereng Retak (Belah)", Rarity = MarbleRarity.Uncommon, Price = 5,
                Mass = 0.9f, Bounce = 1.1f,
                Tint = new Color(1.00f, 0.55f, 0.75f),   // pink
                Description = "Pada benturan pertama, kelereng membelah menjadi 2 kelereng kecil yang ikut memukul target lain." } },

            // 6. Magnet: lebih berat, pantulan kecil
            { MarbleType.Magnet, new MarbleStats {
                Name = "Kelereng Magnet", Rarity = MarbleRarity.Uncommon, Price = 6,
                Mass = 1.2f, Bounce = 0.8f, Drag = 1.15f,
                Tint = new Color(0.65f, 0.30f, 0.95f),   // ungu
                Description = "Memiliki medan tarik lemah saat menggelinding; menarik kelereng target di dekatnya agar ikut terseret keluar lingkaran." } },

            // 7. Hantu: gesekan kecil (0,7x) supaya meluncur jauh
            { MarbleType.Hantu, new MarbleStats {
                Name = "Kelereng Hantu (Bening)", Rarity = MarbleRarity.Rare, Price = 7,
                Drag = 0.7f,
                Tint = new Color(0.93f, 0.96f, 1.00f),   // putih kebiruan
                Description = "Menembus kelereng target pertama dan kedua tanpa kehilangan momentum kecepatan, sekaligus memberi +3 Mult per kelereng yang ditembus." } },

            // 8. Sultan: berat 1,3x
            { MarbleType.Sultan, new MarbleStats {
                Name = "Gundu Sultan (Emas)", Rarity = MarbleRarity.Rare, Price = 8,
                Mass = 1.3f, Drag = 1.05f,
                Tint = new Color(1.00f, 0.80f, 0.15f),   // emas
                Description = "Memberikan +40 Chips dan menghasilkan +$1 Koin untuk setiap kelereng target yang keluar lingkaran dalam tembakan ini." } },
        };

        // Material fisika per jenis. Dibuat sekali lalu dipakai ulang (tidak buat baru tiap tembakan).
        static readonly Dictionary<MarbleType, PhysicsMaterial> Materials = new Dictionary<MarbleType, PhysicsMaterial>();

        /// <summary>Ambil data satu jenis kelereng. Contoh: MarbleDatabase.Get(MarbleType.Karbit).Name</summary>
        public static MarbleStats Get(MarbleType type)
        {
            return Table[type];
        }

        /// <summary>
        /// Ambil material fisika (pantulan) untuk satu jenis.
        /// Dipanggil oleh MarbleAbility.Setup() lalu dipasang ke collider kelereng.
        /// </summary>
        public static PhysicsMaterial GetMaterial(MarbleType type)
        {
            if (!Materials.TryGetValue(type, out var material))
            {
                material = new PhysicsMaterial("Marble_" + type)
                {
                    bounciness = BaseBounciness * Table[type].Bounce,

                    // Maximum = pantulan kelereng ini yang berlaku, bukan rata-rata dengan lantai
                    // (lantai pantulannya 0, jadi tanpa ini semua pantulan jadi separuh).
                    bounceCombine = PhysicsMaterialCombine.Maximum
                };
                Materials[type] = material;
            }
            return material;
        }
    }
}
