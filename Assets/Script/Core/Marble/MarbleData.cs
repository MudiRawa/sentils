using System.Collections.Generic;
using UnityEngine;

namespace Sentils.Gameplay
{
    // Tabel stat tiap jenis kelereng, dari sheet GDD "Daftar Kelereng". Ubah angka di sini.
    public enum MarbleRarity { Starter, Common, Uncommon, Rare }

    public class MarbleStats
    {
        public string Name;
        public MarbleRarity Rarity;
        public int Price;                    // harga di toko ($)

        // Pengali terhadap kelereng polos (1 = sama)
        public float Mass = 1f;
        public float Bounce = 1f;
        public float Drag = 1f;              // dipakai ke linearDamping dan angularDamping
        public float AimLineMultiplier = 1f;
        public Color? Tint;                  // null = warna bawaan prefab
        public string Description;
    }

    public static class MarbleDatabase
    {
        // Prefab belum punya material fisika, jadi pantulan akhir = BaseBounciness x Bounce.
        public const float BaseBounciness = 0.5f;

        static readonly Dictionary<MarbleType, MarbleStats> Table = new Dictionary<MarbleType, MarbleStats>
        {
            { MarbleType.Default, new MarbleStats {
                Name = "Kelereng Default (Polos)", Rarity = MarbleRarity.Starter, Price = 0,
                Description = "Kelereng standar tanpa efek pasif (komposisi awal: 5 buah di dalam karung)." } },

            { MarbleType.GotriBesi, new MarbleStats {
                Name = "Gotri Besi", Rarity = MarbleRarity.Common, Price = 3,
                Mass = 2.5f, Bounce = 0.6f, Drag = 1.2f,
                Tint = new Color(0.30f, 0.32f, 0.38f),   // abu gelap (besi)
                Description = "Daya dorong (knockback) masif; memberi +35 Chips setiap menabrak kelereng target." } },

            { MarbleType.BolaBekel, new MarbleStats {
                Name = "Bola Bekel", Rarity = MarbleRarity.Common, Price = 3,
                Mass = 0.8f, Bounce = 1.8f, Drag = 0.85f,
                Tint = new Color(0.35f, 0.85f, 0.30f),   // hijau
                Description = "Memantul sangat liar di dinding; memberi +2 Mult setiap memantul dinding luar." } },

            { MarbleType.MataKucing, new MarbleStats {
                Name = "Mata Kucing (Sniper)", Rarity = MarbleRarity.Common, Price = 4,
                Drag = 0.5f, AimLineMultiplier = 2f,
                Tint = new Color(0.15f, 0.85f, 0.90f),   // cyan
                Description = "Kebal terhadap angin/gesekan lantai arena dan menggandakan panjang garis bidik; +50 Chips jika langsung mengenai target tanpa pantulan dinding." } },

            { MarbleType.Karbit, new MarbleStats {
                Name = "Kelereng Karbit (Petasan)", Rarity = MarbleRarity.Uncommon, Price = 5,
                Bounce = 0.5f, Drag = 1.1f,
                Tint = new Color(1.00f, 0.50f, 0.10f),   // oranye
                Description = "Memicu gelombang ledakan radius kecil pada benturan pertama, mementalkan semua kelereng di sekitarnya." } },

            { MarbleType.Retak, new MarbleStats {
                Name = "Kelereng Retak (Belah)", Rarity = MarbleRarity.Uncommon, Price = 5,
                Mass = 0.9f, Bounce = 1.1f,
                Tint = new Color(1.00f, 0.55f, 0.75f),   // pink
                Description = "Pada benturan pertama, kelereng membelah menjadi 2 kelereng kecil yang ikut memukul target lain." } },

            { MarbleType.Magnet, new MarbleStats {
                Name = "Kelereng Magnet", Rarity = MarbleRarity.Uncommon, Price = 6,
                Mass = 1.2f, Bounce = 0.8f, Drag = 1.15f,
                Tint = new Color(0.65f, 0.30f, 0.95f),   // ungu
                Description = "Memiliki medan tarik lemah saat menggelinding; menarik kelereng target di dekatnya agar ikut terseret keluar lingkaran." } },

            { MarbleType.Hantu, new MarbleStats {
                Name = "Kelereng Hantu (Bening)", Rarity = MarbleRarity.Rare, Price = 7,
                Drag = 0.7f,
                Tint = new Color(0.93f, 0.96f, 1.00f),   // putih kebiruan
                Description = "Menembus kelereng target pertama dan kedua tanpa kehilangan momentum kecepatan, sekaligus memberi +3 Mult per kelereng yang ditembus." } },

            { MarbleType.Sultan, new MarbleStats {
                Name = "Gundu Sultan (Emas)", Rarity = MarbleRarity.Rare, Price = 8,
                Mass = 1.3f, Drag = 1.05f,
                Tint = new Color(1.00f, 0.80f, 0.15f),   // emas
                Description = "Memberikan +40 Chips dan menghasilkan +$1 Koin untuk setiap kelereng target yang keluar lingkaran dalam tembakan ini." } },
        };

        // Material fisika per jenis, dibuat sekali lalu dipakai ulang
        static readonly Dictionary<MarbleType, PhysicsMaterial> Materials = new Dictionary<MarbleType, PhysicsMaterial>();

        public static MarbleStats Get(MarbleType type)
        {
            return Table[type];
        }

        public static PhysicsMaterial GetMaterial(MarbleType type)
        {
            if (!Materials.TryGetValue(type, out var material))
            {
                material = new PhysicsMaterial("Marble_" + type)
                {
                    bounciness = BaseBounciness * Table[type].Bounce,

                    // Maximum: pantulan kelereng yang berlaku, bukan rata-rata dengan lantai (0)
                    bounceCombine = PhysicsMaterialCombine.Maximum
                };
                Materials[type] = material;
            }
            return material;
        }
    }
}
