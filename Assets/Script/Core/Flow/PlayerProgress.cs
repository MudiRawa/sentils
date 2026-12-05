using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Progres pemain yang harus selamat dari reload scene (Figma Flow 3).
    /// Dipakai GameManager saat setup level, MarblePickerUI untuk karung 6 kelereng,
    /// dan FlowOverlayUI untuk Toko Bocah.
    /// </summary>
    public static class PlayerProgress
    {
        public const int KarungSize = 6;
        public const int ArtifactSlotCount = 4;

        // 6 kelereng READY di awal run.
        static readonly MarbleType[] StartKarung =
        {
            MarbleType.Default,
            MarbleType.GotriBesi,
            MarbleType.BolaBekel,
            MarbleType.MataKucing,
            MarbleType.Karbit,
            MarbleType.Retak
        };

        public static int Level = 1;
        public static int Coins = 4;
        public static int Savings;              // tabungan untuk bunga $1 / $5
        public static bool Endless;             // flag "Lanjut Endless"
        public static int RerollCost = 1;       // biaya Roll Toko, naik +$1 tiap pemakaian
        public static int SelectedKarungIndex;  // slot kelereng yang sedang dipakai

        public static readonly List<MarbleType> Karung = new List<MarbleType>();
        public static readonly List<ArtefakType> Artifacts = new List<ArtefakType>();

        public static readonly MarbleType[] ShopMarbles = new MarbleType[2];
        public static readonly ArtefakType[] ShopArtifacts = new ArtefakType[2];

        // Barang toko yang sudah dibeli -> TERJUAL (tidak bisa dibeli dua kali)
        public static readonly bool[] ShopMarbleSold = new bool[2];
        public static readonly bool[] ShopArtifactSold = new bool[2];

        static bool initialized;

        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            Reset();
        }

        public static void Reset()
        {
            Level = 1;
            Coins = 4;
            Savings = 0;
            Endless = false;
            RerollCost = 1;
            SelectedKarungIndex = 0;

            Karung.Clear();
            Karung.AddRange(StartKarung);
            Artifacts.Clear();

            GenerateShop();
        }

        public static bool IsOwned(MarbleType type)
        {
            EnsureInitialized();
            return Karung.Contains(type);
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

            // Kelereng Default (gratis, bawaan) tidak dijual di toko
            var allMarbles = Array.FindAll((MarbleType[])Enum.GetValues(typeof(MarbleType)), t => t != MarbleType.Default);
            var allArtifacts = (ArtefakType[])Enum.GetValues(typeof(ArtefakType));

            ShopMarbles[0] = PickRandom(allMarbles, -1);
            ShopMarbles[1] = PickRandom(allMarbles, (int)ShopMarbles[0]);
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
