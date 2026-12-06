using Sentils.VFXJuice;
using UnityEngine;

namespace Sentils.Gameplay
{
    // Tampilan boss modifier (taruh di Map_Awal; diisi otomatis lewat menu Sentils > Map > Pasang Visual Boss Modifier)
    // Tanah Becek -> lantai Tanah Basah | Keramik Licin -> lantai Keramik | Angin -> VFX angin | Batu Penghalang -> model batu
    public class BossModifierVisual : MonoBehaviour
    {
        [Header("Lantai")]
        [SerializeField] GameObject lantaiNormal;    // lantai yang ada di scene (Ground_TanahKering)
        [SerializeField] GameObject lantaiBecek;     // Tanah Basah versi objek di scene (jadi template transform)
        [Tooltip("Model FBX Tanah Basah. Kalau diisi, lantai becek memakai FBX ini.")]
        [SerializeField] GameObject lantaiBecekFbx;  // FBX Assets/Resource/3D/Map/Tanah Basah.fbx
        [SerializeField] GameObject lantaiKeramik;   // Keramik (objek di scene, nonaktif) atau FBX

        [Header("Garis lingkaran (ditempel ke tiap lantai)")]
        [SerializeField] MeshFilter garis;
        [SerializeField] Mesh garisNormal, garisBecek, garisKeramik;

        [Header("Batu Penghalang")]
        [SerializeField] GameObject batuPenghalang;  // FBX Batu Penghalang
        [SerializeField] float skalaBatu = 0.6f;

        GameObject _lantaiAktif;

        void Awake()
        {
            if (garis != null && garisNormal == null) garisNormal = garis.sharedMesh;   // garis pasir dibuat ulang -> pakai yang sekarang
            if (GetComponent<BossLantaiVfx>() == null) gameObject.AddComponent<BossLantaiVfx>();   // VFX lumpur & keramik
            BossModifierSystem.ObstaclePrefab = batuPenghalang;
            BossModifierSystem.ObstacleScale = skalaBatu;
        }

        void OnEnable() => BossModifierSystem.OnModifierChanged += Terapkan;
        void OnDisable() => BossModifierSystem.OnModifierChanged -= Terapkan;

        void Terapkan(BossModifier m)
        {
            // lantai: Becek / Keramik ganti model, selain itu lantai normal
            GameObject pengganti = null;
            if (m == BossModifier.TanahBecekHabisHujan)
                pengganti = lantaiBecekFbx != null ? lantaiBecekFbx : lantaiBecek;
            else if (m == BossModifier.LantaiKeramikLicin) pengganti = lantaiKeramik;
            GantiLantai(pengganti);

            // keramik: batu hiasan disembunyikan (lantai luar tetap ada supaya kelereng tidak jatuh)
            var hiasan = transform.Find("Hiasan_Batu");
            if (hiasan != null)
                foreach (Transform anak in hiasan)
                    if (anak.name != "Lantai_Luar") anak.gameObject.SetActive(m != BossModifier.LantaiKeramikLicin);

            // keramik: rumput & semak hiasan juga disembunyikan (pagar & tanah tetap)
            var latar = transform.Find("Background");
            if (latar != null)
                foreach (Transform anak in latar)
                    if (anak.name.StartsWith("Rumput_") || anak.name.StartsWith("Semak_"))
                        anak.gameObject.SetActive(m != BossModifier.LantaiKeramikLicin);

            // garis lingkaran ikut bentuk lantai yang aktif
            if (garis != null)
            {
                Mesh mesh = garisNormal;
                if (m == BossModifier.TanahBecekHabisHujan && garisBecek != null) mesh = garisBecek;
                else if (m == BossModifier.LantaiKeramikLicin && garisKeramik != null) mesh = garisKeramik;
                if (mesh != null) garis.sharedMesh = mesh;
            }

            // angin: VFX tiup ke kanan arena (+X), sama dengan arah gaya angin
            if (m == BossModifier.AnginPutingBeliung) VFXDirector.StartAnginPutingBeliung(BossModifierSystem.WindForce);
            else VFXDirector.StopAnginPutingBeliung();
        }

        void GantiLantai(GameObject prefab)
        {
            if (_lantaiAktif != null) Destroy(_lantaiAktif);
            _lantaiAktif = null;

            // lantai boss yang sudah disiapkan di scene: cukup nyalakan/matikan
            if (lantaiBecek != null && lantaiBecek.scene.IsValid()) lantaiBecek.SetActive(prefab == lantaiBecek);
            if (lantaiKeramik != null && lantaiKeramik.scene.IsValid()) lantaiKeramik.SetActive(prefab == lantaiKeramik);

            bool normal = prefab == null || lantaiNormal == null;
            if (lantaiNormal != null) lantaiNormal.SetActive(normal);
            if (normal || prefab.scene.IsValid()) return;

            // FBX Tanah Basah memakai transform yang sudah disetel di Lantai_Becek di scene
            // (root scale dipipihkan), pengganti lain mengikuti lantai normal.
            Transform t = (prefab == lantaiBecekFbx && lantaiBecek != null && lantaiBecek.scene.IsValid())
                ? lantaiBecek.transform
                : lantaiNormal.transform;
            _lantaiAktif = Instantiate(prefab, t.parent);
            _lantaiAktif.name = prefab.name + " (Boss)";
            _lantaiAktif.transform.localPosition = t.localPosition;
            _lantaiAktif.transform.localRotation = t.localRotation;
            _lantaiAktif.transform.localScale = t.localScale;
        }
    }
}
