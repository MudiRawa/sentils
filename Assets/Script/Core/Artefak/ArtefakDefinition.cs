using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Satu aset untuk satu artefak/jimat. Source of truth untuk semua angka dan teks artefak.
    /// Pola sama dengan MarbleDefinition (kelereng): 1 aset per jenis + katalog.
    /// Data awal diambil dari Figma "Gamejam Arkavidia" -> "List Jimat".
    /// </summary>
    [CreateAssetMenu(menuName = "Sentils/Artefak/Definition", fileName = "ArtefakDefinition")]
    public class ArtefakDefinition : ScriptableObject
    {
        [Header("Identitas")]
        public ArtefakType Type;
        [Tooltip("Nomor urut di List Jimat (1-15).")]
        public int Order;
        public string Name;
        public ArtefakRarity Rarity;
        [Tooltip("Harga beli ($).")]
        public int PriceBuy;
        [Tooltip("Harga jual ($).")]
        public int PriceSell;

        [Header("Efek")]
        [Tooltip("Event pemicu: OnWallBounce, OnShotStart, OnShotEnd, OnMarbleHit, OnKnockout, OnFirstKnockout, OnLastShot, Passive.")]
        public string TriggerEvent;
        [TextArea(2, 5)]
        [Tooltip("Efek spesifik (teks).")]
        public string Effect;

        [Header("Visual")]
        [Tooltip("Tarik FBX / prefab artefak ke sini. Kosong = pakai tampilan default.")]
        public GameObject ModelPrefab;
        [Tooltip("Skala tambahan kalau ukuran FBX belum pas (1 = apa adanya).")]
        [Min(0.01f)] public float ModelScale = 1f;
        [Tooltip("Gambar ikon di UI (dibuat otomatis: Sentils > Artefak > Buat Ikon Artefak).")]
        public Sprite Icon;

        [Header("Fallback warna (dipakai kalau ModelPrefab kosong)")]
        public bool UseTint = true;
        public Color Tint = Color.white;

        void OnValidate()
        {
            if (string.IsNullOrEmpty(Name)) Name = Type.ToString();
            if (ModelScale <= 0f) ModelScale = 1f;
        }
    }
}
