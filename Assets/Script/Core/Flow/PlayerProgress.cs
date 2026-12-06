using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Progres pemain yang harus selamat dari reload scene (Figma Flow 3).
    /// Dipakai GameManager saat setup level, MarblePickerUI untuk karung 6 kelereng,
    /// dan FlowOverlayUI untuk Toko Bocah.
    ///
    /// Awal run pemain HANYA punya Kelereng Default. Kelereng lain dibeli di Toko Bocah
    /// (muncul setelah Level Clear) lalu bisa dipakai di level berikutnya.
    /// </summary>
    public static class PlayerProgress
    {
        public const int KarungSize = 6;
        public const int ArtifactSlotCount = 4;

        // Awal run: hanya Kelereng Default. Selebihnya dibeli di Toko Bocah.
        static readonly MarbleType[] StartKarung = { MarbleType.Default };

        public static int Level = 1;
        public static int Coins;               // uang awal 0 (Rupiah: 1 koin = Rp 1.000)
        public static int Savings;              // tabungan untuk bunga Rp 1.000 / Rp 5.000
        public static bool Endless;             // flag "Lanjut Endless"
        public static int RerollCost = 1;       // biaya Roll Toko, naik +Rp 1.000 tiap pemakaian
        public static int SelectedKarungIndex;  // slot kelereng yang sedang dipakai

        /// <summary>
        /// Uang di game memakai satuan koin internal (1 koin = Rp 1.000).
        /// Semua tampilan uang di UI memakai format Rupiah ini.
        /// </summary>
        public static string Rupiah(int coins)
        {
            return "Rp " + (coins * 1000).ToString("N0", CultureInfo.InvariantCulture).Replace(",", ".");
        }

        public static readonly List<MarbleType> Karung = new List<MarbleType>();
        public static readonly List<ArtefakType> Artifacts = new List<ArtefakType>();

        // Slot karung yang sudah dipakai menembak pada level ini.
        // Dipakai jimat Batu Kerikil (sisa kelereng Default) dan Piala Plastik (kelereng spesial USED).
        public static readonly bool[] KarungUsed = new bool[KarungSize];

        public static readonly MarbleType[] ShopMarbles = new MarbleType[2];
        public static readonly ArtefakType[] ShopArtifacts = new ArtefakType[2];

        // Barang toko yang sudah dibeli -> TERJUAL (tidak bisa dibeli dua kali)
        public static readonly bool[] ShopMarbleSold = new bool[2];
        public static readonly bool[] ShopArtifactSold = new bool[2];

        static bool initialized;
        static int lastConsumedLevel;   // level terakhir yang sudah membuang kelereng USED

        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            Reset();
        }

        public static void Reset()
        {
            Level = 1;
            Coins = 0;
            Savings = 0;
            Endless = false;
            RerollCost = 1;
            SelectedKarungIndex = 0;
            lastConsumedLevel = 0;

            Karung.Clear();
            Karung.AddRange(StartKarung);
            ResetKarungUsed();
            Artifacts.Clear();

            GenerateShop();
        }

        public static bool IsOwned(MarbleType type)
        {
            EnsureInitialized();
            return Karung.Contains(type);
        }

        /// <summary>
        /// Masukkan kelereng yang baru dibeli ke karung. Gagal kalau Default, sudah punya, atau karung penuh.
        /// Dipanggil Toko Bocah saat karung belum penuh.
        /// </summary>
        public static bool AddMarble(MarbleType type)
        {
            EnsureInitialized();
            if (type == MarbleType.Default || Karung.Contains(type)) return false;
            if (Karung.Count >= KarungSize) return false;
            Karung.Add(type);
            return true;
        }

        // ---------------- Status USED kelereng di karung (untuk efek jimat) ----------------
        public static void ResetKarungUsed()
        {
            for (int i = 0; i < KarungUsed.Length; i++) KarungUsed[i] = false;
        }

        /// <summary>Tandai jenis kelereng yang baru saja dipakai menembak sebagai USED.</summary>
        public static void MarkKarungUsed(MarbleType type)
        {
            // Kelereng Default gratis/bawaan: selalu bisa dipakai, tidak pernah habis.
            if (type == MarbleType.Default) return;
            int slot = Karung.IndexOf(type);
            if (slot >= 0 && slot < KarungUsed.Length) KarungUsed[slot] = true;
        }

        /// <summary>
        /// Buang kelereng belian yang dipakai di level SEBELUMNYA. Dipanggil GameManager saat
        /// LevelSetup. Kalau level sama (retry), kelereng dikembalikan seperti awal level.
        /// </summary>
        public static void ConsumeUsedMarbles(int level)
        {
            EnsureInitialized();

            if (level <= lastConsumedLevel)
            {
                ResetKarungUsed();   // retry level yang sama -> pakai ulang kelereng yang sama
                return;
            }

            lastConsumedLevel = level;
            for (int i = Karung.Count - 1; i >= 0; i--)
                if (i < KarungUsed.Length && KarungUsed[i] && Karung[i] != MarbleType.Default)
                    Karung.RemoveAt(i);
            ResetKarungUsed();
        }

        public static bool IsKarungUsed(int slot)
        {
            return slot >= 0 && slot < KarungUsed.Length && KarungUsed[slot];
        }

        /// <summary>Jumlah Kelereng Default (polos) di karung yang belum dipakai (Batu Kerikil).</summary>
        public static int CountUnusedDefaultMarbles()
        {
            int n = 0;
            for (int i = 0; i < KarungUsed.Length && i < Karung.Count; i++)
                if (!KarungUsed[i] && Karung[i] == MarbleType.Default) n++;
            return n;
        }

        /// <summary>Jumlah kelereng spesial (bukan Default) yang sudah USED (Piala Plastik).</summary>
        public static int CountUsedSpecialMarbles()
        {
            int n = 0;
            for (int i = 0; i < KarungUsed.Length && i < Karung.Count; i++)
                if (KarungUsed[i] && Karung[i] != MarbleType.Default) n++;
            return n;
        }

        public static void SyncTo(GameManager gm)
        {
            EnsureInitialized();
            if (gm == null) return;
            gm.Coins = Coins;
            gm.MovesLeft = 2;
        }

        /// <summary>Isi 2 slot kelereng + 2 slot jimat di Toko Bocah (acak, tidak dobel).</summary>
        public static void GenerateShop()
        {
            EnsureInitialized();

            // Kelereng Default (gratis, bawaan) tidak dijual di toko.
            // Utamakan yang belum dimiliki supaya pemain bisa melengkapi karung.
            var allMarbles = Array.FindAll((MarbleType[])Enum.GetValues(typeof(MarbleType)), t => t != MarbleType.Default);
            var available = Array.FindAll(allMarbles, t => !Karung.Contains(t));
            if (available.Length == 0) available = allMarbles;   // semua sudah punya -> boleh jual pengganti
            var allArtifacts = (ArtefakType[])Enum.GetValues(typeof(ArtefakType));

            ShopMarbles[0] = PickRandom(available, -1);
            ShopMarbles[1] = available.Length > 1
                ? PickRandom(available, (int)ShopMarbles[0])
                : PickRandom(allMarbles, (int)ShopMarbles[0]);
            ShopArtifacts[0] = PickRandom(allArtifacts, -1);
            ShopArtifacts[1] = PickRandom(allArtifacts, (int)ShopArtifacts[0]);

            ShopMarbleSold[0] = ShopMarbleSold[1] = false;
            ShopArtifactSold[0] = ShopArtifactSold[1] = false;
        }

        static MarbleType PickRandom(MarbleType[] source, int exclude)
        {
            for (int guard = 0; guard < 32; guard++)
            {
                var pick = source[UnityEngine.Random.Range(0, source.Length)];
                if ((int)pick != exclude) return pick;
            }
            return source[0];
        }

        static ArtefakType PickRandom(ArtefakType[] source, int exclude)
        {
            for (int guard = 0; guard < 64; guard++)
            {
                var pick = source[UnityEngine.Random.Range(0, source.Length)];
                if ((int)pick != exclude) return pick;
            }
            return source[0];
        }

        public static int MarblePrice(MarbleType type)
        {
            return Mathf.Max(0, MarbleDatabase.Get(type).Price);
        }

        public static int ArtifactBuyPrice(ArtefakType type)
        {
            return Mathf.Max(0, ArtefakDatabase.Get(type).PriceBuy);
        }

        public static int ArtifactSellValue(ArtefakType type)
        {
            // Harga jual di database sudah 50% harga beli -> pakai langsung (dulu terpotong 2x jadi 25%)
            var def = ArtefakDatabase.Get(type);
            return Mathf.Max(0, def.PriceSell > 0 ? def.PriceSell : def.PriceBuy / 2);
        }

        public static string MarbleName(MarbleType type)
        {
            return MarbleDatabase.Get(type).Name;
        }

        public static string ArtifactName(ArtefakType type)
        {
            return ArtefakDatabase.Get(type).Name;
        }

        public static string ArtifactEffect(ArtefakType type)
        {
            var def = ArtefakDatabase.Get(type);
            string text = string.IsNullOrEmpty(def.Effect) ? def.TriggerEvent : def.Effect;
            return string.IsNullOrEmpty(text) ? "-" : text;
        }
    }
}
