using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Satu aset untuk satu jenis kelereng. Source of truth untuk semua angka dan teks kelereng.
    /// Model 3D (FBX) langsung ditarik ke slot ModelPrefab — tidak pakai Resources.Load by string.
    /// Kalau slot kosong, baru fallback ke warna Tint pada bola bawaan prefab.
    /// </summary>
    [CreateAssetMenu(menuName = "Sentils/Marble/Definition", fileName = "MarbleDefinition")]
    public class MarbleDefinition : ScriptableObject
    {
        [Header("Identitas")]
        public MarbleType Type;
        public string Name;
        public MarbleRarity Rarity;
        public int Price;
        [TextArea(2, 5)] public string Description;

        [Header("Model 3D")]
        [Tooltip("Tarik FBX / prefab kelereng ke sini. Kosong = pakai bola bawaan + Tint.")]
        public GameObject ModelPrefab;
        [Tooltip("Varian warna (opsional). Tiap tembakan dipilih acak: ModelPrefab atau salah satu varian.")]
        public GameObject[] ModelVariants;
        [Tooltip("Skala tambahan kalau ukuran FBX belum pas (1 = apa adanya).")]
        public float ModelScale = 1f;
        [Tooltip("Gambar ikon di UI Inventory & Toko (dibuat otomatis: Sentils > Kelereng > Buat Ikon Kelereng).")]
        public Sprite Icon;

        [Header("Fallback warna (dipakai kalau ModelPrefab kosong)")]
        public bool UseTint = true;
        public Color Tint = Color.white;

        [Header("Fisika (pengali terhadap kelereng polos)")]
        [Min(0.01f)] public float Mass = 1f;
        [Min(0f)] public float Bounce = 1f;
        [Min(0f)] public float Drag = 1f;
        [Min(0.01f)] public float AimLineMultiplier = 1f;

        [Header("Efek - Chips / Mult / Koin")]
        [Tooltip("Chips tambahan setiap kena kelereng target (Gotri Besi).")]
        public int BonusChipsOnTargetHit;
        [Tooltip("Chips sekali kalau langsung kena target (Mata Kucing).")]
        public int DirectHitChips;
        [Tooltip("Bonus DirectHitChips hanya kalau belum pernah memantul dinding.")]
        public bool DirectHitRequiresCleanPath;
        [Tooltip("Mult tiap pantul dinding (Bola Bekel).")]
        public int BonusMultPerWallBounce;
        [Tooltip("Mult tiap target yang ditembus (Hantu).")]
        public int BonusMultPerPierce;
        [Tooltip("Chips tambahan per target keluar arena (Sultan).")]
        public int BonusChipsPerKnockout;
        [Tooltip("Koin tambahan per target keluar arena (Sultan).")]
        public int BonusCoinsPerKnockout;

        [Header("Efek - Karbit")]
        public float KarbitRadius = 2f;
        public float KarbitForce = 8f;

        [Header("Efek - Retak")]
        public int RetakChildCount = 2;
        public float RetakChildScale = 0.6f;
        public float RetakSpreadAngle = 25f;
        public float RetakSplitSpeedMultiplier = 0.8f;

        [Header("Efek - Magnet")]
        public float MagnetRadius = 1.8f;
        public float MagnetPull = 5f;

        [Header("Efek - Hantu")]
        public int HantuMaxPierce = 2;

        [Header("Status khusus")]
        public bool IgnoresWind;
        public bool SuppressDefaultHitVfx;

        // Base 0.5 dari MarbleDatabase, dikali pengali jenis ini.
        public float EffectiveBounciness => MarbleDatabase.BaseBounciness * Bounce;

        void OnValidate()
        {
            if (string.IsNullOrEmpty(Name)) Name = Type.ToString();
            if (ModelScale <= 0f) ModelScale = 1f;
        }
    }
}
