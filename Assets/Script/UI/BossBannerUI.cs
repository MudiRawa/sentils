using System.Collections;
using Sentils.Gameplay;
using TMPro;
using UnityEngine;

namespace Sentils.UI
{
    // Banner boss di HUD (dibuat lewat menu Sentils > UI > Pasang Banner Boss)
    // Modifier aktif -> banner muncul (judul + penjelasan) -> setelah beberapa detik mengecil jadi judul saja
    public class BossBannerUI : MonoBehaviour
    {
        [SerializeField] float lamaTampil = 4.5f;   // detik banner penuh sebelum mengecil

        CanvasGroup _group;
        TMP_Text _judul, _desk, _badge;
        RectTransform _rt;
        Coroutine _anim;

        void Awake()
        {
            _rt = (RectTransform)transform;
            _group = GetComponent<CanvasGroup>();
            _judul = transform.Find("Judul")?.GetComponent<TMP_Text>();
            _desk = transform.Find("Deskripsi")?.GetComponent<TMP_Text>();
            // label pil "LEVEL BIASA / LEVEL BOSS" di sidebar
            _badge = transform.parent?.Find("Sidebar/Level_Badge/Label")?.GetComponent<TMP_Text>();
            if (Application.isPlaying && _group != null) _group.alpha = 0f;
        }

        void OnEnable() => BossModifierSystem.OnModifierChanged += Tampil;
        void OnDisable() => BossModifierSystem.OnModifierChanged -= Tampil;

        void Tampil(BossModifier m)
        {
            if (_anim != null) StopCoroutine(_anim);
            if (m == BossModifier.None)
            {
                if (_group != null) _group.alpha = 0f;
                return;
            }
            if (_badge != null) _badge.text = "LEVEL BOSS";
            if (_judul != null) _judul.text = "BOSS: " + Nama(m);
            if (_desk != null) _desk.text = Penjelasan(m);
            _anim = StartCoroutine(Animasi());
        }

        IEnumerator Animasi()
        {
            // muncul: fade + sedikit membesar
            _rt.localScale = Vector3.one * 1.15f;
            if (_desk != null) _desk.alpha = 1f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
            {
                if (_group != null) _group.alpha = t;
                _rt.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, t);
                yield return null;
            }
            if (_group != null) _group.alpha = 1f;
            _rt.localScale = Vector3.one;

            yield return new WaitForSecondsRealtime(lamaTampil);

            // mengecil: penjelasan hilang, banner tetap kecil sebagai pengingat
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.4f)
            {
                if (_desk != null) _desk.alpha = 1f - t;
                _rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.75f, t);
                yield return null;
            }
            if (_desk != null) _desk.alpha = 0f;
            _rt.localScale = Vector3.one * 0.75f;
            _anim = null;
        }

        public static string Nama(BossModifier m)
        {
            switch (m)
            {
                case BossModifier.AnginPutingBeliung: return "Angin Puting Beliung";
                case BossModifier.TanahBecekHabisHujan: return "Tanah Becek Habis Hujan";
                case BossModifier.LantaiKeramikLicin: return "Lantai Keramik Licin";
                case BossModifier.KelerengRaja: return "Kelereng Raja";
                case BossModifier.LingkaranMembesar: return "Lingkaran Membesar";
                case BossModifier.BatuPenghalangTengah: return "Batu Penghalang";
                default: return "";
            }
        }

        public static string Penjelasan(BossModifier m)
        {
            switch (m)
            {
                case BossModifier.AnginPutingBeliung: return "Angin mendorong kelereng tembakmu ke kanan. Mata Kucing kebal angin.";
                case BossModifier.TanahBecekHabisHujan: return "Lantai becek: kelereng cepat berhenti, dorongan lebih pendek.";
                case BossModifier.LantaiKeramikLicin: return "Lantai licin: kelereng meluncur jauh dan susah berhenti.";
                case BossModifier.KelerengRaja: return "Skor terkunci 0 sampai Kelereng Raja (besar & berat) keluar lingkaran.";
                case BossModifier.LingkaranMembesar: return "Tiap selesai menembak, lingkaran kapur membesar 15%.";
                case BossModifier.BatuPenghalangTengah: return "2 batu menghalangi tembakan lurus. Coba pantulkan ke dinding.";
                default: return "";
            }
        }
    }
}
