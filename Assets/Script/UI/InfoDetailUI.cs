using System;
using Sentils.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Sentils.UI
{
    // Panel detail (tooltip) untuk jimat/artefak & kelereng: muncul saat kursor di atas kartu/slot.
    // Dibuat lewat kode di Canvas sendiri (selalu paling atas), tidak perlu diatur di Inspector.
    public class InfoDetailUI : MonoBehaviour
    {
        static InfoDetailUI _inst;

        static readonly Color Ink = new Color(0.10f, 0.11f, 0.13f, 0.97f);
        static readonly Color Garis = new Color(1f, 1f, 1f, 0.08f);
        static readonly Color Cream = new Color(0.98f, 0.95f, 0.88f, 1f);
        static readonly Color Redup = new Color(0.72f, 0.74f, 0.78f, 1f);
        static readonly Color Teal = new Color(0.16f, 0.62f, 0.56f, 1f);
        static readonly Color Gold = new Color(0.98f, 0.76f, 0.22f, 1f);

        class Tampilan
        {
            public RectTransform panel;
            public Image ikon, badge;
            public TextMeshProUGUI nama, rarity, jenis, efek, aktifJudul, aktif, harga;
        }

        RectTransform _canvasRt;
        Tampilan _tip, _pop;
        GameObject _popRoot;
        object _pemilik;
        Sprite _bulat;

        // ---------------------------------------------------------------- API

        public static void TampilArtefak(object pemilik, ArtefakType type, bool punyaSendiri) => Artefak(pemilik, type, punyaSendiri, false);
        /// <summary>Popup besar di tengah layar (tombol DETAIL). Tutup: tombol TUTUP / klik di luar / Esc.</summary>
        public static void PopupArtefak(ArtefakType type, bool punyaSendiri) => Artefak(null, type, punyaSendiri, true);
        public static void PopupKelereng(MarbleType type, bool punyaSendiri) => Kelereng(null, type, punyaSendiri, true);

        static void Artefak(object pemilik, ArtefakType type, bool punyaSendiri, bool popup)
        {
            var def = ArtefakDatabase.Get(type);
            if (def == null) return;
            var i = Pastikan();
            string harga = punyaSendiri
                ? "Nilai jual  <color=#FAC238>" + PlayerProgress.Rupiah(PlayerProgress.ArtifactSellValue(type)) + "</color>"
                : "Harga  <color=#FAC238>" + PlayerProgress.Rupiah(PlayerProgress.ArtifactBuyPrice(type)) + "</color>" +
                  "   ·   Jual lagi " + PlayerProgress.Rupiah(PlayerProgress.ArtifactSellValue(type));
            i.Isi(popup, pemilik, ArtefakIkon.Get(type), def.Name, def.Rarity.ToString().ToUpperInvariant(), WarnaRarity(def.Rarity),
                  "JIMAT", PlayerProgress.ArtifactEffect(type), def.TriggerEvent, harga);
        }

        public static void TampilKelereng(object pemilik, MarbleType type, bool punyaSendiri) => Kelereng(pemilik, type, punyaSendiri, false);

        static void Kelereng(object pemilik, MarbleType type, bool punyaSendiri, bool popup)
        {
            var def = MarbleDatabase.Get(type);
            if (def == null) return;
            var i = Pastikan();
            string harga = punyaSendiri ? "Ada di karung" : "Harga  <color=#FAC238>" + PlayerProgress.Rupiah(PlayerProgress.MarblePrice(type)) + "</color>";
            i.Isi(popup, pemilik, KelerengIkon.Get(type), def.Name, def.Rarity.ToString().ToUpperInvariant(), WarnaRarityKelereng(def.Rarity),
                  "KELERENG", def.Description, FisikaSingkat(def), harga);
        }

        public static void Sembunyi(object pemilik)
        {
            if (_inst == null || _inst._pemilik != pemilik) return;
            _inst._pemilik = null;
            _inst._tip.panel.gameObject.SetActive(false);
        }

        public static void TutupPopup()
        {
            if (_inst != null && _inst._popRoot != null) _inst._popRoot.SetActive(false);
        }

        public static bool PopupTerbuka => _inst != null && _inst._popRoot != null && _inst._popRoot.activeSelf;

        // ---------------------------------------------------------------- isi

        void Isi(bool popup, object pemilik, Sprite ikon, string nama, string rarity, Color warnaRarity, string jenis, string efek, string aktif, string harga)
        {
            var v = popup ? _pop : _tip;
            if (!popup) _pemilik = pemilik;
            else _tip.panel.gameObject.SetActive(false);
            v.ikon.sprite = ikon; v.ikon.enabled = ikon != null;
            v.nama.text = nama;
            v.rarity.text = rarity; v.badge.color = warnaRarity;
            v.rarity.color = warnaRarity.grayscale > 0.6f ? Ink : Cream;
            v.jenis.text = jenis;
            v.efek.text = string.IsNullOrEmpty(efek) ? "-" : efek;
            bool adaAktif = !string.IsNullOrEmpty(aktif);
            v.aktifJudul.gameObject.SetActive(adaAktif); v.aktif.gameObject.SetActive(adaAktif);
            v.aktifJudul.text = jenis == "JIMAT" ? "AKTIF SAAT" : "SIFAT";
            v.aktif.text = aktif;
            v.harga.text = harga;
            if (popup) { _popRoot.SetActive(true); _popRoot.transform.SetAsLastSibling(); }
            else { v.panel.gameObject.SetActive(true); v.panel.SetAsLastSibling(); }
            LayoutRebuilder.ForceRebuildLayoutImmediate(v.panel);
            if (!popup) IkutiKursor();
        }

        void LateUpdate()
        {
            if (_tip != null && _tip.panel.gameObject.activeSelf) IkutiKursor();
            var kb = Keyboard.current;
            if (PopupTerbuka && kb != null && kb.escapeKey.wasPressedThisFrame) TutupPopup();
        }

        void IkutiKursor()
        {
            var m = Mouse.current;
            Vector2 layar = m != null ? m.position.ReadValue() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, layar, null, out var lokal);
            var _panel = _tip.panel;
            var ukuran = _panel.rect.size;
            var batas = _canvasRt.rect;
            // default di kanan-bawah kursor; pindah ke kiri/atas kalau keluar layar
            float x = lokal.x + 28f, y = lokal.y - 20f;
            if (x + ukuran.x > batas.xMax - 10f) x = lokal.x - 28f - ukuran.x;
            if (y - ukuran.y < batas.yMin + 10f) y = lokal.y + 20f + ukuran.y;
            x = Mathf.Clamp(x, batas.xMin + 10f, batas.xMax - ukuran.x - 10f);
            y = Mathf.Clamp(y, batas.yMin + ukuran.y + 10f, batas.yMax - 10f);
            _panel.anchoredPosition = new Vector2(x, y);
        }

        // ---------------------------------------------------------------- bangun panel

        static InfoDetailUI Pastikan()
        {
            if (_inst != null) return _inst;
            var go = new GameObject("InfoDetail_Canvas", typeof(RectTransform));
            var cv = go.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 1000;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            _inst = go.AddComponent<InfoDetailUI>();
            _inst.Bangun();
            return _inst;
        }

        void OnDestroy() { if (_inst == this) _inst = null; }

        void Bangun()
        {
            _canvasRt = (RectTransform)transform;
            _bulat = SpriteBulat(64, 18f);

            // tooltip kecil (ikut kursor)
            _tip = BangunTampilan(_canvasRt, "Panel_Detail", 540f, 1f);
            _tip.panel.pivot = new Vector2(0f, 1f);
            _tip.panel.gameObject.SetActive(false);

            // popup besar di tengah + latar gelap (klik latar = tutup)
            var root = Baru("Popup_Detail", _canvasRt);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            var dim = root.gameObject.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.72f);
            root.gameObject.AddComponent<Button>().onClick.AddListener(TutupPopup);
            _popRoot = root.gameObject;

            _pop = BangunTampilan(root, "Panel_Popup", 760f, 1.25f);
            _pop.panel.pivot = new Vector2(0.5f, 0.5f);
            _pop.panel.anchoredPosition = Vector2.zero;
            _pop.panel.GetComponent<Image>().raycastTarget = true;   // klik di panel tidak menutup

            var tutup = Baru("Tombol_Tutup", _pop.panel);
            var timg = tutup.gameObject.AddComponent<Image>(); timg.sprite = _bulat; timg.type = Image.Type.Sliced; timg.color = Teal;
            tutup.gameObject.AddComponent<Button>().onClick.AddListener(TutupPopup);
            var tle = tutup.gameObject.AddComponent<LayoutElement>(); tle.preferredHeight = 64f; tle.minHeight = 64f;
            var tt = Teks(tutup, 26f, Cream, FontStyles.Bold);
            tt.text = "TUTUP"; tt.alignment = TextAlignmentOptions.Center;
            var trt = tt.rectTransform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;

            _popRoot.SetActive(false);
        }

        Tampilan BangunTampilan(Transform induk, string nama, float lebar, float k)
        {
            var v = new Tampilan();
            v.panel = Baru(nama, induk);
            v.panel.anchorMin = v.panel.anchorMax = new Vector2(0.5f, 0.5f);
            v.panel.sizeDelta = new Vector2(lebar, 0f);
            var bg = v.panel.gameObject.AddComponent<Image>();
            bg.sprite = _bulat; bg.type = Image.Type.Sliced; bg.color = Ink; bg.raycastTarget = false;
            var outline = v.panel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.98f, 0.76f, 0.22f, 0.35f); outline.effectDistance = new Vector2(2f, -2f);
            var vl = v.panel.gameObject.AddComponent<VerticalLayoutGroup>();
            int pad = Mathf.RoundToInt(24 * k);
            vl.padding = new RectOffset(pad, pad, pad, pad); vl.spacing = 10f * k;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false;
            var fit = v.panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var kepala = Baru("Kepala", v.panel);
            var h = kepala.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16f * k; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            kepala.gameObject.AddComponent<LayoutElement>().minHeight = 104f * k;

            var ikonRt = Baru("Ikon", kepala);
            v.ikon = ikonRt.gameObject.AddComponent<Image>(); v.ikon.preserveAspect = true; v.ikon.raycastTarget = false;
            var leI = ikonRt.gameObject.AddComponent<LayoutElement>(); leI.preferredWidth = leI.preferredHeight = 100f * k;

            var kanan = Baru("Judul", kepala);
            var v2 = kanan.gameObject.AddComponent<VerticalLayoutGroup>();
            v2.spacing = 6f; v2.childControlWidth = true; v2.childControlHeight = true; v2.childForceExpandHeight = false;
            kanan.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            v.jenis = Teks(kanan, 16f * k, Teal, FontStyles.Bold);
            v.nama = Teks(kanan, 32f * k, Cream, FontStyles.Bold);
            var baris = Baru("BadgeRow", kanan);
            var hr = baris.gameObject.AddComponent<HorizontalLayoutGroup>();
            hr.childControlWidth = true; hr.childControlHeight = true; hr.childForceExpandWidth = false;
            var badgeRt = Baru("Badge", baris);
            v.badge = badgeRt.gameObject.AddComponent<Image>(); v.badge.sprite = _bulat; v.badge.type = Image.Type.Sliced; v.badge.raycastTarget = false;
            var hb = badgeRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hb.padding = new RectOffset(12, 12, 3, 3); hb.childControlWidth = true; hb.childControlHeight = true;
            v.rarity = Teks(badgeRt, 15f * k, Ink, FontStyles.Bold);

            Pemisah(v.panel);
            Teks(v.panel, 16f * k, Teal, FontStyles.Bold).text = "EFEK";
            v.efek = Teks(v.panel, 22f * k, Cream, FontStyles.Normal);
            v.aktifJudul = Teks(v.panel, 16f * k, Teal, FontStyles.Bold);
            v.aktif = Teks(v.panel, 19f * k, Redup, FontStyles.Italic);
            Pemisah(v.panel);
            v.harga = Teks(v.panel, 20f * k, Cream, FontStyles.Bold);
            return v;
        }

        static RectTransform Baru(string nama, Transform induk)
        {
            var go = new GameObject(nama, typeof(RectTransform));
            go.transform.SetParent(induk, false);
            return (RectTransform)go.transform;
        }

        static TextMeshProUGUI Teks(Transform induk, float ukuran, Color warna, FontStyles gaya)
        {
            var rt = Baru("Teks", induk);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = ukuran; t.color = warna; t.fontStyle = gaya;
            t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false; t.richText = true;
            t.alignment = TextAlignmentOptions.TopLeft;
            return t;
        }

        void Pemisah(Transform induk)
        {
            var rt = Baru("Garis", induk);
            var img = rt.gameObject.AddComponent<Image>(); img.color = Garis; img.raycastTarget = false;
            var le = rt.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 2f; le.minHeight = 2f;
        }

        static string FisikaSingkat(MarbleDefinition d)
        {
            string s = "";
            if (d.Mass > 1.05f) s += "Berat ×" + d.Mass.ToString("0.#") + "   ";
            else if (d.Mass < 0.95f) s += "Ringan ×" + d.Mass.ToString("0.#") + "   ";
            if (d.Bounce > 1.05f) s += "Mantul ×" + d.Bounce.ToString("0.#") + "   ";
            if (d.AimLineMultiplier > 1.05f) s += "Garis bidik ×" + d.AimLineMultiplier.ToString("0.#") + "   ";
            if (d.IgnoresWind) s += "Tahan angin";
            return s.Trim();
        }

        static Color WarnaRarity(ArtefakRarity r)
        {
            switch (r)
            {
                case ArtefakRarity.Common: return new Color(0.78f, 0.80f, 0.82f, 1f);
                case ArtefakRarity.Uncommon: return new Color(0.25f, 0.72f, 0.55f, 1f);
                case ArtefakRarity.Rare: return Gold;
                default: return new Color(0.80f, 0.45f, 0.95f, 1f);
            }
        }

        static Color WarnaRarityKelereng(MarbleRarity r)
        {
            switch (r)
            {
                case MarbleRarity.Starter: return new Color(0.55f, 0.70f, 0.85f, 1f);
                case MarbleRarity.Common: return new Color(0.78f, 0.80f, 0.82f, 1f);
                case MarbleRarity.Uncommon: return new Color(0.25f, 0.72f, 0.55f, 1f);
                default: return Gold;
            }
        }

        static Sprite SpriteBulat(int size, float radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(radius - x, x - (size - 1 - radius)));
                float dy = Mathf.Max(0f, Mathf.Max(radius - y, y - (size - 1 - radius)));
                float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }
    }

    // Dipasang di kartu/slot: arahkan kursor -> panel detail muncul. Isi dibaca saat itu juga (slot bisa berganti isi).
    public class InfoHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Func<ArtefakType?> Artefak;
        public Func<MarbleType?> Kelereng;
        public bool PunyaSendiri;

        public static InfoHover Pasang(GameObject go)
        {
            var h = go.GetComponent<InfoHover>();
            if (h == null) h = go.AddComponent<InfoHover>();
            var g = go.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;   // supaya kursor terdeteksi
            return h;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            var a = Artefak?.Invoke();
            if (a.HasValue) { InfoDetailUI.TampilArtefak(this, a.Value, PunyaSendiri); return; }
            var k = Kelereng?.Invoke();
            if (k.HasValue) InfoDetailUI.TampilKelereng(this, k.Value, PunyaSendiri);
        }

        public void OnPointerExit(PointerEventData e) => InfoDetailUI.Sembunyi(this);
        void OnDisable() => InfoDetailUI.Sembunyi(this);
    }

    // Tombol DETAIL / slot yang diklik -> popup penjelasan di tengah layar
    public class InfoKlik : MonoBehaviour, IPointerClickHandler
    {
        public Func<ArtefakType?> Artefak;
        public Func<MarbleType?> Kelereng;
        public bool PunyaSendiri;

        public static InfoKlik Pasang(GameObject go)
        {
            var k = go.GetComponent<InfoKlik>();
            if (k == null) k = go.AddComponent<InfoKlik>();
            var g = go.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            return k;
        }

        public void OnPointerClick(PointerEventData e)
        {
            var a = Artefak?.Invoke();
            if (a.HasValue) { InfoDetailUI.PopupArtefak(a.Value, PunyaSendiri); return; }
            var m = Kelereng?.Invoke();
            if (m.HasValue) InfoDetailUI.PopupKelereng(m.Value, PunyaSendiri);
        }
    }
}
