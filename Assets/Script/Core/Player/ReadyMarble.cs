using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Kelereng yang kelihatan di depan kamera sebelum disentil.
    /// Dipasang di LaunchOrigin, mengikuti jenis yang dipilih, dan hilang saat
    /// kelereng tembak meluncur supaya tidak dobel di posisi yang sama.
    /// </summary>
    [RequireComponent(typeof(Transform))]
    public class ReadyMarble : MonoBehaviour
    {
        public SlingshotController Slingshot;

        GameObject _skin;
        MarbleType _shownType = (MarbleType)(-1);
        int _shownVarian = -1;

        void Awake()
        {
            if (Slingshot == null) Slingshot = FindAnyObjectByType<SlingshotController>();
        }

        void Update()
        {
            var type = Slingshot != null ? Slingshot.SelectedType : MarbleType.Default;
            // ganti tampilan kalau jenis berubah atau varian warna diacak ulang setelah menembak
            if (_skin == null || type != _shownType || _shownVarian != ShotMarble.VarianVersion) Refresh(type);

            // Sembunyikan saat tembakan sedang meluncur atau saat game menghitung skor.
            var gm = GameManager.Instance;
            bool ready = gm == null || (!gm.IsSettling && gm.ShotsLeft > 0);
            bool flying = ShotMarble.ActiveShot != null && ShotMarble.ActiveShot.IsMoving;
            if (_skin != null) _skin.SetActive(ready && !flying);
        }

        void Refresh(MarbleType type)
        {
            if (_skin != null) Destroy(_skin);
            _skin = ShotMarble.CreateVisual(type, transform);
            _skin.name = "ReadyMarble_Skin";
            // Jimat Lensa Pembesar bikin semua Gaco (termasuk yang siap disentil) membesar.
            _skin.transform.localScale *= ArtefakSystem.ShotScaleMultiplier;
            _skin.transform.position += Vector3.down * ShotMarble.TurunDariLama;   // kelereng lebih kecil -> tetap menyentuh tanah
            _shownType = type;
            _shownVarian = ShotMarble.VarianVersion;
        }
    }
}
