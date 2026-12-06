using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Sentils.Gameplay;

namespace Sentils.UI
{
    /// <summary>
    /// Inventory kelereng + jimat. Dibuka dari tombol "View_Marbles" yang sudah ada di HUD.
    /// Panel dibuat sebagai anak HUD_Canvas. Mendukung baking di Edit Mode (InventoryBaker),
    /// jadi perubahan UI langsung tersimpan di scene dan tidak perlu masuk Play untuk melihatnya.
    /// Runtime hanya mengisi teks/isi dan mewiring listener (UnityEvent tidak ikut tersimpan).
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        static InventoryUI instance;
        public static bool IsOpen => instance != null && instance.open;

        static readonly Color Ink = new Color(0.10f, 0.10f, 0.12f, 0.97f);
        static readonly Color Card = new Color(0.20f, 0.20f, 0.24f, 1f);
        static readonly Color Cream = new Color(0.98f, 0.96f, 0.90f, 1f);
        static readonly Color Teal = new Color(0.165f, 0.616f, 0.561f, 1f);
        static readonly Color Dim = new Color(0.55f, 0.55f, 0.58f, 1f);
        static readonly Color Gold = new Color(0.95f, 0.76f, 0.25f, 1f);

        bool open;
        Sprite rounded;

        [SerializeField] GameObject panel;
        [SerializeField] GameObject topArtifacts;
        [SerializeField] TextMeshProUGUI coinsLabel;
        [SerializeField] TextMeshProUGUI detailLabel;

        readonly Button[] marbleButtons = new Button[PlayerProgress.KarungSize];
        readonly TextMeshProUGUI[] marbleTitles = new TextMeshProUGUI[PlayerProgress.KarungSize];
        readonly TextMeshProUGUI[] marbleEffects = new TextMeshProUGUI[PlayerProgress.KarungSize];
        readonly TextMeshProUGUI[] artifactLabels = new TextMeshProUGUI[PlayerProgress.ArtifactSlotCount];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var hud = GameObject.Find("HUD_Canvas");
            if (hud == null) return;
            if (hud.GetComponent<InventoryUI>() == null)
                hud.AddComponent<InventoryUI>();
        }

        void Awake()
        {
            instance = this;
            if (!Application.isPlaying) return;   // Edit Mode: jangan sembunyikan; baking mengatur tampilan.

            if (panel == null) panel = transform.Find("Inventory_Dim")?.gameObject;
            if (panel == null) Build();

            PasangSudutBulat();
            RebindArrays();
            WireButtons();
            ApplyClosed();
            RefreshArtifactSlots();
            RefreshPreviewLabel();
        }

        // Sprite bulat buatan kode tidak ikut tersimpan di scene -> dipasang lagi saat Play (sliced, tidak melar)
        void PasangSudutBulat()
        {
            if (panel == null) return;
            if (rounded == null) rounded = MakeRoundedSprite(64, 14f);
            foreach (var img in panel.GetComponentsInChildren<Image>(true))
            {
                if (img.gameObject == panel) continue;   // latar gelap tetap kotak
                if (img.sprite == null || img.sprite.name.Length == 0) img.sprite = rounded;
                img.type = Image.Type.Sliced;
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ---------------- baking di Edit Mode ----------------
        /// <summary>Dipanggil InventoryBaker. Buat hierarchy panel tanpa menyembunyikannya.</summary>
        public void BuildInEditor()
        {
            Build();
            RebindArrays();
            WireButtons();

            // Tampilkan panel di Edit Mode supaya bisa dilihat; runtime akan menyembunyikan.
            if (panel != null) panel.SetActive(true);
            if (topArtifacts != null) topArtifacts.SetActive(true);
            Refresh();
        }

        // ---------------- konstruksi hierarchy ----------------
        public void Build()
        {
            if (panel != null) return;
            PlayerProgress.EnsureInitialized();
            if (rounded == null) rounded = MakeRoundedSprite(64, 14f);

            var dim = NewRect("Inventory_Dim", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.88f);
            dimImg.raycastTarget = true;
            panel = dim.gameObject;

            var rt = NewRect("Inventory_Panel", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            rt.sizeDelta = new Vector2(1360f, 900f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.color = Ink;

            AddText(rt, "INVENTORY", 46f, Teal, TextAlignmentOptions.Center, 0f, 405f, 1200f, 64f);
            AddText(rt, "Kelereng di karung & jimat di rak. Klik kelereng untuk memakainya.",
                22f, Dim, TextAlignmentOptions.Center, 0f, 355f, 1200f, 40f);

            coinsLabel = AddText(rt, "", 24f, Gold, TextAlignmentOptions.Center, 0f, 310f, 1000f, 40f);
            if (coinsLabel != null) coinsLabel.name = "Coins_Label";
            AddText(rt, "KARUNG KELERENG (6)", 26f, Teal, TextAlignmentOptions.Center,
                0f, 265f, 1200f, 40f);

            for (int i = 0; i < PlayerProgress.KarungSize; i++)
            {
                int col = i % 3;
                int row = i / 3;
                float x = -420f + col * 420f;
                float y = 160f - row * 205f;

                var card = NewRect("Karung_" + (i + 1), rt, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                card.anchoredPosition = new Vector2(x, y);
                card.sizeDelta = new Vector2(390f, 165f);

                var img = card.gameObject.AddComponent<Image>();
                img.sprite = rounded;
                img.color = Card;

                card.gameObject.AddComponent<Button>().targetGraphic = img;

                AddText(card, "", 25f, Cream, TextAlignmentOptions.TopLeft, 0f, 50f, 356f, 40f);
                AddText(card, "", 18f, Dim, TextAlignmentOptions.TopLeft, 0f, -6f, 356f, 92f);
            }

            AddText(rt, "RAK JIMAT (4)", 26f, Teal, TextAlignmentOptions.Center,
                0f, -180f, 1200f, 40f);

            for (int i = 0; i < PlayerProgress.ArtifactSlotCount; i++)
            {
                float x = -480f + i * 320f;
                var card = NewRect("Jimat_" + (i + 1), rt, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                card.anchoredPosition = new Vector2(x, -255f);
                card.sizeDelta = new Vector2(290f, 95f);

                var img = card.gameObject.AddComponent<Image>();
                img.sprite = rounded;
                img.color = Card;

                AddText(card, "", 22f, Cream, TextAlignmentOptions.Center, 0f, 0f, 270f, 80f);
            }

            detailLabel = AddText(rt, "", 21f, Cream, TextAlignmentOptions.Center,
                0f, -340f, 1200f, 60f);
            if (detailLabel != null) detailLabel.name = "Detail_Label";

            AddButton(rt, "TUTUP", Close, 0f, -410f, 320f, 66f, Teal);

            topArtifacts = transform.Find("HUD_Root/Top_Artifacts")?.gameObject;
        }

        void RebindArrays()
        {
            Transform panelRoot = panel != null ? panel.transform.Find("Inventory_Panel") : null;
            if (panelRoot == null) return;

            for (int i = 0; i < PlayerProgress.KarungSize; i++)
            {
                Transform card = panelRoot.Find("Karung_" + (i + 1));
                marbleButtons[i] = card != null ? card.GetComponent<Button>() : null;
                var texts = card != null ? card.GetComponentsInChildren<TextMeshProUGUI>() : null;
                marbleTitles[i] = texts != null && texts.Length >= 1 ? texts[0] : null;
                marbleEffects[i] = texts != null && texts.Length >= 2 ? texts[1] : null;
            }

            for (int i = 0; i < PlayerProgress.ArtifactSlotCount; i++)
            {
                Transform card = panelRoot.Find("Jimat_" + (i + 1));
                artifactLabels[i] = card != null ? card.GetComponentInChildren<TextMeshProUGUI>() : null;
            }

            if (coinsLabel == null) coinsLabel = panelRoot.Find("Coins_Label")?.GetComponent<TextMeshProUGUI>();
            if (detailLabel == null) detailLabel = panelRoot.Find("Detail_Label")?.GetComponent<TextMeshProUGUI>();
        }

        /// <summary>Pasang listener. UnityEvent tidak ikut tersimpan saat scene disave, jadi dipasang ulang.</summary>
        public void WireButtons()
        {
            for (int i = 0; i < marbleButtons.Length; i++)
            {
                int slot = i;
                var button = marbleButtons[i];
                if (button == null) continue;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => SelectMarble(slot));
            }

            Transform panelRoot = panel != null ? panel.transform.Find("Inventory_Panel") : null;
            Transform closeBtn = panelRoot != null ? panelRoot.Find("Button_TUTUP") : null;
            if (closeBtn != null)
            {
                var b = closeBtn.GetComponent<Button>();
                if (b != null)
                {
                    b.onClick.RemoveAllListeners();
                    b.onClick.AddListener(Close);
                }
            }

            // Tombol "View_Marbles" yang sudah ada di scene dipakai untuk membuka inventory.
            Transform view = transform.Find("HUD_Root/Marble_Preview/View_Marbles");
            if (view != null)
            {
                var viewButton = view.GetComponent<Button>();
                if (viewButton == null) viewButton = view.gameObject.AddComponent<Button>();
                viewButton.onClick.RemoveAllListeners();
                viewButton.onClick.AddListener(Toggle);
            }
            else
            {
                Debug.LogWarning("[InventoryUI] Tombol View_Marbles tidak ditemukan di HUD_Canvas.");
            }
        }

        // ---------------- runtime ----------------
        void ApplyClosed()
        {
            open = false;
            if (panel != null) panel.SetActive(false);
            if (topArtifacts != null) topArtifacts.SetActive(true);
        }

        void Update()
        {
            if (!open) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        public static void Toggle()
        {
            EnsureInstance();
            if (instance == null) return;
            if (instance.open) Close();
            else Open();
        }

        public static void Open()
        {
            EnsureInstance();
            if (instance == null || instance.panel == null) return;
            instance.open = true;
            instance.panel.SetActive(true);
            if (instance.topArtifacts != null) instance.topArtifacts.SetActive(false);
            CancelSlingAim();
            instance.Refresh();
        }

        public static void Close()
        {
            if (instance == null) return;
            instance.open = false;
            CancelSlingAim();
            if (instance.topArtifacts != null) instance.topArtifacts.SetActive(true);
            if (instance.panel != null) instance.panel.SetActive(false);
        }

        static void CancelSlingAim()
        {
            var sling = FindAnyObjectByType<SlingshotController>();
            if (sling != null) sling.CancelAim();
        }

        static void EnsureInstance()
        {
            if (instance != null) return;
            var hud = GameObject.Find("HUD_Canvas");
            if (hud != null && hud.GetComponent<InventoryUI>() != null) instance = hud.GetComponent<InventoryUI>();
            else if (hud != null) instance = hud.AddComponent<InventoryUI>();
        }

        void SelectMarble(int slot)
        {
            if (slot < 0 || slot >= PlayerProgress.Karung.Count) return;
            // Kelereng belian hanya bisa dipakai 1x per level.
            if (PlayerProgress.IsKarungUsed(slot))
            {
                if (detailLabel != null) detailLabel.text = "Kelereng ini sudah dipakai di level ini.";
                return;
            }
            PlayerProgress.SelectedKarungIndex = slot;
            var type = PlayerProgress.Karung[slot];

            var sling = FindAnyObjectByType<SlingshotController>();
            if (sling != null) sling.SelectedType = type;

            Debug.Log($"[Inventory] Pakai {PlayerProgress.MarbleName(type)} (slot {slot + 1})");
            Refresh();
        }

        void Refresh()
        {
            PlayerProgress.EnsureInitialized();
            int selected = Mathf.Clamp(PlayerProgress.SelectedKarungIndex, 0, PlayerProgress.Karung.Count - 1);

            for (int i = 0; i < marbleButtons.Length; i++)
            {
                // Slot kosong (karung belum penuh) -> kosongkan & matikan tombolnya.
                if (i >= PlayerProgress.Karung.Count)
                {
                    if (marbleTitles[i] != null) marbleTitles[i].text = "";
                    if (marbleEffects[i] != null) marbleEffects[i].text = "KOSONG - beli di Toko Bocah";
                    var imgKosong = marbleButtons[i] != null ? marbleButtons[i].GetComponent<Image>() : null;
                    if (imgKosong != null) imgKosong.color = Card;
                    if (marbleButtons[i] != null) marbleButtons[i].interactable = false;
                    if (marbleButtons[i] != null) ArtefakIkon.Pasang(marbleButtons[i].transform, null, new Vector2(0f, 0.5f), Vector2.zero, Vector2.one);
                    TataKartuKelereng(marbleTitles[i], marbleEffects[i], false);
                    continue;
                }

                var type = PlayerProgress.Karung[i];
                var def = MarbleDatabase.Get(type);
                bool used = PlayerProgress.IsKarungUsed(i);   // kelereng belian yang sudah dipakai level ini

                if (marbleTitles[i] != null)
                    marbleTitles[i].text = PlayerProgress.MarbleName(type) + (used ? " (USED)" : "");
                if (marbleEffects[i] != null)
                    marbleEffects[i].text = used
                        ? "Sudah dipakai level ini - hilang di level berikutnya"
                        : def.Description;

                var img = marbleButtons[i] != null ? marbleButtons[i].GetComponent<Image>() : null;
                if (img != null) img.color = used ? Dim : (i == selected ? Teal : Card);
                // kartu terpilih (teal) -> teks efek krem supaya terbaca
                if (marbleEffects[i] != null) marbleEffects[i].color = !used && i == selected ? Cream : Dim;
                if (marbleButtons[i] != null) marbleButtons[i].interactable = !used;

                // ikon kelereng di kiri kartu + panel detail saat kursor di atas kartu
                if (marbleButtons[i] != null)
                {
                    var kartuK = marbleButtons[i].transform;
                    var ik = KelerengIkon.Get(type);
                    var gb = ArtefakIkon.Pasang(kartuK, ik, new Vector2(0f, 0.5f), new Vector2(66f, 0f), new Vector2(104f, 104f));
                    if (gb != null) gb.color = used ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                    TataKartuKelereng(marbleTitles[i], marbleEffects[i], ik != null);
                    int s = i;
                    var hv = InfoHover.Pasang(kartuK.gameObject);
                    hv.PunyaSendiri = true;
                    hv.Kelereng = () => s < PlayerProgress.Karung.Count ? PlayerProgress.Karung[s] : (MarbleType?)null;
                }
            }

            for (int i = 0; i < artifactLabels.Length; i++)
            {
                if (artifactLabels[i] == null) continue;
                bool terisi = i < PlayerProgress.Artifacts.Count;
                artifactLabels[i].text = terisi ? PlayerProgress.ArtifactName(PlayerProgress.Artifacts[i]) : "KOSONG";

                // ikon artefak di kiri kartu, nama di kanan, tombol DETAIL -> popup penjelasan
                Sprite ikon = terisi ? ArtefakIkon.Get(PlayerProgress.Artifacts[i]) : null;
                var kartu = artifactLabels[i].transform.parent;
                ArtefakIkon.Pasang(kartu, ikon, new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(68f, 68f));
                TataKartuJimat(artifactLabels[i], kartu, terisi, i);
            }

            RefreshCoinsLabel();

            if (detailLabel != null && PlayerProgress.Karung.Count > 0)
            {
                var def = MarbleDatabase.Get(PlayerProgress.Karung[selected]);
                detailLabel.text = "Dipakai: " + def.Name + "  —  " + Truncate(def.Description, 110);
            }

            RefreshArtifactSlots();
            RefreshPreviewLabel();
        }

        public static void RefreshArtifactSlots()
        {
            PlayerProgress.EnsureInitialized();
            var hud = GameObject.Find("HUD_Canvas");
            if (hud == null) return;
            Transform top = hud.transform.Find("HUD_Root/Top_Artifacts");
            if (top == null) return;

            for (int i = 0; i < PlayerProgress.ArtifactSlotCount; i++)
            {
                Transform slot = top.Find("Artifact_Slot_" + (i + 1));
                if (slot == null) continue;

                var label = slot.Find("Label")?.GetComponent<TMP_Text>();
                var plus = slot.Find("Medallion/Plus")?.GetComponent<TMP_Text>();
                var medallion = slot.Find("Medallion")?.GetComponent<Image>();
                if (medallion != null)
                {
                    int sm = i;
                    var hm = InfoKlik.Pasang(medallion.gameObject);
                    hm.PunyaSendiri = true;
                    hm.Artefak = () => sm < PlayerProgress.Artifacts.Count ? PlayerProgress.Artifacts[sm] : (ArtefakType?)null;
                }

                bool filled = i < PlayerProgress.Artifacts.Count;
                if (filled)
                {
                    var type = PlayerProgress.Artifacts[i];
                    string name = PlayerProgress.ArtifactName(type);
                    if (label != null) label.text = name;
                    if (plus != null) plus.text = string.IsNullOrEmpty(name) ? "?" : name[0].ToString().ToUpperInvariant();
                    if (medallion != null) medallion.color = RarityColor(ArtefakDatabase.Get(type).Rarity);
                    // ikon artefak menggantikan huruf di medali
                    var ikon = ArtefakIkon.Get(type);
                    if (medallion != null)
                    {
                        var ukuran = medallion.rectTransform.rect.size * 0.9f;
                        ArtefakIkon.Pasang(medallion.transform, ikon, new Vector2(0.5f, 0.5f), Vector2.zero, ukuran);
                    }
                    if (plus != null) plus.enabled = ikon == null;
                }
                else
                {
                    if (label != null) label.text = "KOSONG";
                    if (plus != null) plus.text = "+";
                    if (medallion != null) medallion.color = Dim;
                    if (medallion != null) ArtefakIkon.Pasang(medallion.transform, null, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one);
                    if (plus != null) plus.enabled = true;
                }
            }
        }

        // kartu karung (390x165): ikon kiri, nama 1 baris (mengecil otomatis), efek maks 3 baris + "..."
        static void TataKartuKelereng(TextMeshProUGUI judul, TextMeshProUGUI efek, bool adaIkon)
        {
            float x = adaIkon ? 62f : 0f, lebar = adaIkon ? 236f : 356f;
            if (judul != null)
            {
                var r = judul.rectTransform;
                r.anchoredPosition = new Vector2(x, 48f); r.sizeDelta = new Vector2(lebar, 36f);
                judul.enableAutoSizing = true; judul.fontSizeMin = 15f; judul.fontSizeMax = 24f;
                judul.textWrappingMode = TextWrappingModes.NoWrap; judul.overflowMode = TextOverflowModes.Ellipsis;
                judul.alignment = TextAlignmentOptions.MidlineLeft;
            }
            if (efek != null)
            {
                var r = efek.rectTransform;
                r.anchoredPosition = new Vector2(x, -18f); r.sizeDelta = new Vector2(lebar, 92f);
                efek.enableAutoSizing = false; efek.fontSize = 16f; efek.lineSpacing = -8f;
                efek.textWrappingMode = TextWrappingModes.Normal; efek.overflowMode = TextOverflowModes.Ellipsis;
                efek.alignment = TextAlignmentOptions.TopLeft;
            }
        }

        // kartu rak jimat (290x95): ikon kiri, nama 1 baris, tombol DETAIL di bawah nama
        static void TataKartuJimat(TextMeshProUGUI label, Transform kartu, bool terisi, int slot)
        {
            var r = label.rectTransform;
            r.anchoredPosition = new Vector2(terisi ? 36f : 0f, terisi ? 16f : 0f);
            r.sizeDelta = new Vector2(terisi ? 190f : 270f, terisi ? 34f : 80f);
            label.enableAutoSizing = true; label.fontSizeMin = 14f; label.fontSizeMax = 22f;
            label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = terisi ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;

            var tombol = kartu.Find("Tombol_Detail");
            if (tombol == null)
            {
                var go = new GameObject("Tombol_Detail", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(kartu, false);
                tombol = go.transform;
                var tr = (RectTransform)tombol;
                tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
                tr.anchoredPosition = new Vector2(-4f, -22f); tr.sizeDelta = new Vector2(112f, 30f);
                var img = go.GetComponent<Image>();
                img.sprite = instance != null ? instance.rounded : null; img.type = Image.Type.Sliced; img.color = Teal;
                go.GetComponent<Button>().targetGraphic = img;
                var tx = new GameObject("Teks", typeof(RectTransform), typeof(TextMeshProUGUI));
                tx.transform.SetParent(tombol, false);
                var trt = (RectTransform)tx.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
                trt.offsetMin = trt.offsetMax = Vector2.zero;
                var t = tx.GetComponent<TextMeshProUGUI>();
                t.text = "DETAIL"; t.fontSize = 16f; t.fontStyle = FontStyles.Bold; t.color = Cream;
                t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
            }
            tombol.gameObject.SetActive(terisi);
            var k = InfoKlik.Pasang(tombol.gameObject);
            k.PunyaSendiri = true;
            k.Artefak = () => slot < PlayerProgress.Artifacts.Count ? PlayerProgress.Artifacts[slot] : (ArtefakType?)null;
        }

        static void RefreshPreviewLabel()
        {
            var hud = GameObject.Find("HUD_Canvas");
            if (hud == null) return;
            var label = hud.transform.Find("HUD_Root/Marble_Preview/Ready_Pill/Label")?.GetComponent<TMP_Text>();
            if (label == null) return;

            int index = Mathf.Clamp(PlayerProgress.SelectedKarungIndex, 0, PlayerProgress.Karung.Count - 1);
            label.text = PlayerProgress.Karung.Count > 0
                ? PlayerProgress.MarbleName(PlayerProgress.Karung[index])
                : "KELERENG";
        }

        static Color RarityColor(ArtefakRarity rarity)
        {
            switch (rarity)
            {
                case ArtefakRarity.Common: return new Color(0.78f, 0.80f, 0.82f, 1f);
                case ArtefakRarity.Uncommon: return new Color(0.25f, 0.72f, 0.55f, 1f);
                case ArtefakRarity.Rare: return Gold;
                default: return Cream;
            }
        }

        void RefreshCoinsLabel()
        {
            if (coinsLabel == null) return;
            coinsLabel.text = "UANG: " + PlayerProgress.Rupiah(PlayerProgress.Coins) +
                              "    |    TABUNGAN: " + PlayerProgress.Rupiah(PlayerProgress.Savings);
        }

        public static void RefreshAll()
        {
            EnsureInstance();
            if (instance == null) return;
            RefreshArtifactSlots();
            RefreshPreviewLabel();
            instance.RefreshCoinsLabel();   // uang selalu ikut berubah walau panel tertutup
            if (instance.open) instance.Refresh();
        }

        // ---------- pembantu UI ----------
        TextMeshProUGUI AddText(Transform parent, string text, float size, Color color,
            TextAlignmentOptions align, float x, float y, float w, float h)
        {
            var rt = NewRect("Text", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);

            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        Button AddButton(Transform parent, string label, Action onClick, float x, float y, float w, float h,
            Color color)
        {
            var rt = NewRect("Button_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);

            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = rounded;
            img.color = color;

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick?.Invoke());

            AddText(rt, label, 26f, Cream, TextAlignmentOptions.Center, 0f, 0f, w - 12f, h - 4f);
            return button;
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            return rt;
        }

        static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return "-";
            text = text.Replace("\n", " ");
            return text.Length <= max ? text : text.Substring(0, max) + "...";
        }

        static Sprite MakeRoundedSprite(int size, float radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float limit = size - radius;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - x - 0.5f, x + 0.5f - limit, 0f);
                float dy = Mathf.Max(radius - y - 0.5f, y + 0.5f - limit, 0f);
                float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }
    }
}
