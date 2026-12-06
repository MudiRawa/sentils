using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Sentils.Gameplay;

namespace Sentils.UI
{
    /// <summary>
    /// UI runtime untuk Figma Flow 2 (Pause Menu) dan Flow 3 (Level Clear Overlay,
    /// Victory Screen, Toko Bocah, Game Over). Dibuat lewat kode seperti MarblePickerUI
    /// supaya tidak perlu merakit scene manual dan selamat dari reload scene.
    /// </summary>
    public class FlowOverlayUI : MonoBehaviour
    {
        static FlowOverlayUI instance;
        public static FlowOverlayUI Instance => instance;

        static readonly Color Ink = new Color(0.10f, 0.10f, 0.12f, 0.97f);
        static readonly Color Card = new Color(0.18f, 0.18f, 0.21f, 1f);
        static readonly Color Cream = new Color(0.98f, 0.96f, 0.90f, 1f);
        static readonly Color Teal = new Color(0.165f, 0.616f, 0.561f, 1f);
        static readonly Color Gold = new Color(0.95f, 0.76f, 0.25f, 1f);
        static readonly Color Dim = new Color(0.55f, 0.55f, 0.58f, 1f);

        [SerializeField] RectTransform root;

        [Header("Toko Bocah (dibake ke scene)")]
        [SerializeField] RectTransform shopPanel;
        [SerializeField] TextMeshProUGUI shopStatusText;
        [SerializeField] TextMeshProUGUI shopKarungHeader;
        [SerializeField] TextMeshProUGUI shopArtifactHeader;
        [SerializeField] TextMeshProUGUI shopRollLabel;
        [SerializeField] ShopCardRef[] shopMarbleCards = new ShopCardRef[2];
        [SerializeField] ShopCardRef[] shopArtifactCards = new ShopCardRef[2];
        [SerializeField] ShopSlotRef[] shopKarungSlots = new ShopSlotRef[PlayerProgress.KarungSize];
        [SerializeField] ShopSlotRef[] shopArtifactSlots = new ShopSlotRef[PlayerProgress.ArtifactSlotCount];
        [SerializeField] Button shopRollButton;
        [SerializeField] Button shopContinueButton;

        GameObject panel;
        TextMeshProUGUI statusText;
        Sprite rounded;

        /// <summary>Referensi elemen kartu barang toko (kelereng/jimat) yang dibake ke scene.</summary>
        [Serializable]
        public class ShopCardRef
        {
            public Button button;
            public Image background;
            public TextMeshProUGUI name;
            public TextMeshProUGUI effect;
            public TextMeshProUGUI price;
        }

        /// <summary>Referensi slot karung / rak jimat yang dibake ke scene.</summary>
        [Serializable]
        public class ShopSlotRef
        {
            public Button button;
            public Image background;
            public TextMeshProUGUI label;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            Ensure();
        }

        public static void Ensure()
        {
            if (instance != null) return;

            // Pakai canvas yang sudah ada (HUD_Canvas) supaya semua panel menyatu.
            var hud = GameObject.Find("HUD_Canvas");
            if (hud != null)
            {
                instance = hud.GetComponent<FlowOverlayUI>();
                if (instance == null) instance = hud.AddComponent<FlowOverlayUI>();
            }
            else
            {
                var go = new GameObject("FlowOverlay_Canvas");
                instance = go.AddComponent<FlowOverlayUI>();
            }
            instance.Build();
        }

        void Awake()
        {
            instance = this;
            if (root == null) Build();
            if (Application.isPlaying)
            {
                // Root bisa saja dimatikan di scene saat mengatur UI di Edit Mode.
                if (root != null) root.gameObject.SetActive(true);
                // Panel toko yang dibake ke scene hanya untuk mengatur tampilan di Edit Mode.
                if (shopPanel != null) shopPanel.gameObject.SetActive(false);
            }
        }

        void Build()
        {
            if (root != null) return;
            rounded = MakeRoundedSprite(64, 14f);

            // Kalau dipasang di HUD_Canvas yang sudah ada, jangan tambahkan Canvas kedua.
            var canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 60;
            }

            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            if (GetComponent<GraphicRaycaster>() == null)
                gameObject.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();

            root = NewRect("Root", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
        }

        // ---------------- Toko Bocah: bake ke scene (Edit Mode) ----------------
        /// <summary>
        /// Dipanggil ShopBaker. Membuat panel Toko Bocah langsung di scene supaya bisa
        /// dilihat dan diatur tanpa Play. Runtime hanya mengisi data & mewiring tombol.
        /// </summary>
        public void BuildShopInEditor(Sprite panelSprite, Sprite cardSprite)
        {
            Build();
            PlayerProgress.EnsureInitialized();
            if (root != null) root.SetAsLastSibling();
            if (shopPanel != null) DestroySafe(shopPanel.gameObject);

            shopPanel = NewRect("Shop_Dim", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            shopPanel.offsetMin = shopPanel.offsetMax = Vector2.zero;
            var dim = shopPanel.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            dim.raycastTarget = true;

            var rt = NewRect("Shop_Panel", shopPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            rt.sizeDelta = new Vector2(1240f, 880f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = panelSprite;
            bg.type = Image.Type.Sliced;
            bg.color = Ink;

            AddText(rt, "TOKO BOCAH", 48f, Teal, TextAlignmentOptions.Center, 0f, 370f, 1100f, 70f)
                .name = "Title";
            AddText(rt, "Belanja kelereng & jimat sebelum lanjut level", 24f, Dim,
                TextAlignmentOptions.Center, 0f, 318f, 1100f, 40f).name = "Subtitle";

            shopStatusText = AddText(rt, "", 22f, Gold, TextAlignmentOptions.Center, 0f, 268f, 1100f, 60f);
            shopStatusText.name = "Status_Text";

            AddText(rt, "KELERENG (2 SLOT)", 24f, Teal, TextAlignmentOptions.Center,
                -300f, 220f, 520f, 36f).name = "Header_Kelereng";
            AddText(rt, "JIMAT (2 SLOT)", 24f, Teal, TextAlignmentOptions.Center,
                300f, 220f, 520f, 36f).name = "Header_Jimat";

            shopMarbleCards = new[]
            {
                AddShopCard(rt, "Card_Kelereng_1", -300f, 128f, cardSprite),
                AddShopCard(rt, "Card_Kelereng_2", -300f, -22f, cardSprite),
            };
            shopArtifactCards = new[]
            {
                AddShopCard(rt, "Card_Jimat_1", 300f, 128f, cardSprite),
                AddShopCard(rt, "Card_Jimat_2", 300f, -22f, cardSprite),
            };

            shopKarungHeader = AddText(rt, "", 22f, Teal, TextAlignmentOptions.Center, 0f, -120f, 1100f, 36f);
            shopKarungHeader.name = "Header_Karung";
            shopKarungSlots = new ShopSlotRef[PlayerProgress.KarungSize];
            for (int i = 0; i < PlayerProgress.KarungSize; i++)
                shopKarungSlots[i] = AddShopSlot(rt, "Karung_" + (i + 1), -500f + i * 200f, -178f,
                    184f, 60f, cardSprite, 24f);

            shopArtifactHeader = AddText(rt, "", 22f, Teal, TextAlignmentOptions.Center, 0f, -242f, 1100f, 36f);
            shopArtifactHeader.name = "Header_Rak";
            shopArtifactSlots = new ShopSlotRef[PlayerProgress.ArtifactSlotCount];
            for (int i = 0; i < PlayerProgress.ArtifactSlotCount; i++)
                shopArtifactSlots[i] = AddShopSlot(rt, "Jimat_" + (i + 1), -405f + i * 270f, -300f,
                    250f, 58f, cardSprite, 24f);

            shopRollButton = AddButton(rt, "ROLL TOKO", null, -240f, -385f, 400f, 70f);
            shopRollButton.name = "Button_ROLL";
            shopRollLabel = shopRollButton.GetComponentInChildren<TextMeshProUGUI>();
            shopContinueButton = AddButton(rt, "LANJUT KE LEVEL", null, 240f, -385f, 400f, 70f, Teal);
            shopContinueButton.name = "Button_LANJUT";

            RefreshShop();
            shopPanel.gameObject.SetActive(true);
        }

        ShopCardRef AddShopCard(Transform parent, string name, float x, float y, Sprite sprite)
        {
            var rt = NewRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(540f, 140f);

            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = sprite;
            bg.type = Image.Type.Sliced;
            bg.color = Card;

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;

            var card = new ShopCardRef { button = button, background = bg };
            card.name = AddText(rt, "", 28f, Cream, TextAlignmentOptions.TopLeft, -10f, 40f, 480f, 36f);
            card.name.name = "Nama";
            card.effect = AddText(rt, "", 18f, Dim, TextAlignmentOptions.TopLeft, -10f, -4f, 480f, 50f);
            card.effect.name = "Efek";
            card.price = AddText(rt, "", 24f, Gold, TextAlignmentOptions.BottomRight, 130f, -46f, 240f, 34f);
            card.price.name = "Harga";
            return card;
        }

        ShopSlotRef AddShopSlot(Transform parent, string name, float x, float y, float w, float h,
            Sprite sprite, float fontSize)
        {
            var rt = NewRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);

            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = sprite;
            bg.type = Image.Type.Sliced;
            bg.color = Card;   // kosong = gelap

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.interactable = false;   // slot hanya untuk dilihat
            button.transition = Selectable.Transition.None;

            var label = AddText(rt, "KOSONG", fontSize, Cream, TextAlignmentOptions.Center,
                0f, 0f, w - 12f, h - 6f);
            label.name = "Label";
            return new ShopSlotRef { button = button, background = bg, label = label };
        }

        // ---------------- Toko Bocah: isi ulang panel yang dibake ----------------
        void RefreshShop()
        {
            PlayerProgress.EnsureInitialized();
            statusText = shopStatusText;
            RefreshStatus();

            if (shopKarungHeader != null)
                shopKarungHeader.text = $"KARUNG ({PlayerProgress.Karung.Count} / {PlayerProgress.KarungSize})";
            if (shopArtifactHeader != null)
                shopArtifactHeader.text = $"RAK JIMAT ({PlayerProgress.Artifacts.Count} / {PlayerProgress.ArtifactSlotCount})";

            for (int i = 0; i < 2 && shopMarbleCards != null && i < shopMarbleCards.Length; i++)
            {
                var type = PlayerProgress.ShopMarbles[i];
                RefreshShopCard(shopMarbleCards[i], PlayerProgress.ShopMarbleSold[i],
                    PlayerProgress.MarbleName(type), MarbleDatabase.Get(type).Description,
                    PlayerProgress.MarblePrice(type), KelerengIkon.Get(type));
            }
            for (int i = 0; i < 2 && shopArtifactCards != null && i < shopArtifactCards.Length; i++)
            {
                var type = PlayerProgress.ShopArtifacts[i];
                RefreshShopCard(shopArtifactCards[i], PlayerProgress.ShopArtifactSold[i],
                    PlayerProgress.ArtifactName(type), PlayerProgress.ArtifactEffect(type),
                    PlayerProgress.ArtifactBuyPrice(type), ArtefakIkon.Get(type));
            }

            if (shopKarungSlots != null)
            {
                for (int i = 0; i < shopKarungSlots.Length; i++)
                {
                    bool filled = i < PlayerProgress.Karung.Count;
                    bool used = filled && PlayerProgress.IsKarungUsed(i);
                    string label = !filled ? "KOSONG"
                        : PlayerProgress.MarbleName(PlayerProgress.Karung[i]) + (used ? " (USED)" : "");
                    RefreshShopSlot(shopKarungSlots[i], filled, label);
                }
            }

            if (shopArtifactSlots != null)
            {
                for (int i = 0; i < shopArtifactSlots.Length; i++)
                {
                    bool filled = i < PlayerProgress.Artifacts.Count;
                    string label = filled ? PlayerProgress.ArtifactName(PlayerProgress.Artifacts[i]) : "KOSONG";
                    RefreshShopSlot(shopArtifactSlots[i], filled, label);
                }
            }

            if (shopRollLabel != null)
                shopRollLabel.text = $"ROLL TOKO ({PlayerProgress.Rupiah(PlayerProgress.RerollCost)})";

            // UnityEvent tidak ikut tersimpan di scene -> listener dipasang ulang saat runtime.
            if (Application.isPlaying) WireShopButtons();
        }

        void RefreshShopCard(ShopCardRef card, bool sold, string nama, string efek, int harga, Sprite ikon)
        {
            if (card == null) return;
            if (card.button != null) card.button.interactable = !sold;
            if (card.background != null)
                card.background.color = sold ? new Color(Card.r, Card.g, Card.b, 0.45f) : Card;

            // ikon di kiri kartu -> teks digeser ke kanan (sama seperti versi runtime)
            float geser = ikon != null ? 60f : 0f;
            if (card.button != null)
            {
                var gambar = ArtefakIkon.Pasang(card.button.transform, ikon,
                    new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(105f, 105f));
                if (sold && gambar != null) gambar.color = new Color(1f, 1f, 1f, 0.45f);
            }
            if (card.name != null)
            {
                card.name.text = nama;
                card.name.rectTransform.anchoredPosition = new Vector2(-10f + geser, 40f);
                card.name.rectTransform.sizeDelta = new Vector2(480f - geser * 2f, 36f);
            }
            if (card.effect != null)
            {
                // Teks penuh + auto-size: mengecil sampai muat, jadi tidak pernah terpotong.
                card.effect.text = efek;
                card.effect.enableAutoSizing = true;
                card.effect.fontSizeMin = 10f;
                card.effect.fontSizeMax = 18f;
                card.effect.rectTransform.anchoredPosition = new Vector2(-10f + geser, -4f);
                card.effect.rectTransform.sizeDelta = new Vector2(480f - geser * 2f, 50f);
            }
            if (card.price != null)
            {
                card.price.text = sold ? "TERJUAL" : PlayerProgress.Rupiah(harga);
                card.price.color = sold ? Dim : Gold;
            }
        }

        void RefreshShopSlot(ShopSlotRef shopSlot, bool filled, string label)
        {
            if (shopSlot == null) return;
            if (shopSlot.label != null) shopSlot.label.text = label;
            // Kosong = gelap, terisi = terang.
            if (shopSlot.background != null) shopSlot.background.color = filled ? Dim : Card;
            if (shopSlot.button != null)
            {
                // Slot hanya untuk dilihat: tidak bisa diklik & tidak berubah warna saat disabled.
                shopSlot.button.interactable = false;
                shopSlot.button.transition = Selectable.Transition.None;
            }
        }

        void OnKarungSlotClicked(int slot)
        {
            if (slot >= PlayerProgress.Karung.Count)
            {
                SetStatus("Slot kosong. Beli kelereng di toko untuk mengisinya.");
                return;
            }
            var t = PlayerProgress.Karung[slot];
            string info = $"{PlayerProgress.MarbleName(t)} - {MarbleDatabase.Get(t).Description}";
            if (PlayerProgress.IsKarungUsed(slot)) info += " (sudah dipakai level ini, hilang di level berikutnya)";
            SetStatus(info);
        }

        void WireShopButtons()
        {
            for (int i = 0; i < 2 && shopMarbleCards != null && i < shopMarbleCards.Length; i++)
            {
                var card = shopMarbleCards[i];
                if (card == null || card.button == null) continue;
                int slot = i;
                card.button.onClick.RemoveAllListeners();
                card.button.onClick.AddListener(() => BuyMarble(slot, PlayerProgress.ShopMarbles[slot]));
            }
            for (int i = 0; i < 2 && shopArtifactCards != null && i < shopArtifactCards.Length; i++)
            {
                var card = shopArtifactCards[i];
                if (card == null || card.button == null) continue;
                int slot = i;
                card.button.onClick.RemoveAllListeners();
                card.button.onClick.AddListener(() => BuyArtifact(slot, PlayerProgress.ShopArtifacts[slot]));
            }
            if (shopKarungSlots != null)
            {
                for (int i = 0; i < shopKarungSlots.Length; i++)
                {
                    var button = shopKarungSlots[i]?.button;
                    if (button == null) continue;
                    int slot = i;
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => OnKarungSlotClicked(slot));
                }
            }
            if (shopArtifactSlots != null)
            {
                for (int i = 0; i < shopArtifactSlots.Length; i++)
                {
                    var button = shopArtifactSlots[i]?.button;
                    if (button == null) continue;
                    int slot = i;
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => SellArtifact(slot));
                }
            }
            if (shopRollButton != null)
            {
                shopRollButton.onClick.RemoveAllListeners();
                shopRollButton.onClick.AddListener(RollShop);
            }
            if (shopContinueButton != null)
            {
                shopContinueButton.onClick.RemoveAllListeners();
                shopContinueButton.onClick.AddListener(() =>
                {
                    ClearPanel();
                    GameManager.Instance?.ContinueFromShop();
                });
            }
        }

        // ---------------- show/hide ----------------
        public static void HideAll()
        {
            Ensure();
            instance.ClearPanel();
        }

        public static void ShowPause()
        {
            Ensure();
            instance.ClearPanel();
            var p = instance.MakePanel("PAUSE", "Resume / Restart / Quit");
            instance.AddButton(p, "RESUME", () => GameManager.Instance?.ResumeGame(), -190f, -140f, 300f, 78f, Teal);
            instance.AddButton(p, "RESTART RUN", () => GameManager.Instance?.RetryRun(), 190f, -140f, 300f, 78f);
            instance.AddButton(p, "MAIN MENU", () => GameManager.Instance?.MainMenu(), 0f, -250f, 300f, 70f, Dim);
        }

        public static void ShowLevelClear(int finalScore, int levelReward, int shotBonus, int interest, int coins)
        {
            Ensure();
            instance.ClearPanel();
            var p = instance.MakePanel("LEVEL CLEAR", $"Skor {finalScore} tercapai");

            instance.AddText(p,
                $"Hadiah Level   +{PlayerProgress.Rupiah(levelReward)}\n" +
                $"Bonus Sisa Shot   +{PlayerProgress.Rupiah(shotBonus)}\n" +
                $"Bunga Tabungan (Rp 1.000 / Rp 5.000)   +{PlayerProgress.Rupiah(interest)}\n\n" +
                $"Total Uang: {PlayerProgress.Rupiah(coins)}",
                30f, Cream, TextAlignmentOptions.Center, 0f, 60f, 900f, 320f);

            instance.AddButton(p, "LANJUT", () => GameManager.Instance?.ContinueAfterLevelClear(),
                0f, -230f, 360f, 86f, Teal);
        }

        public static void ShowVictory()
        {
            Ensure();
            instance.ClearPanel();
            var p = instance.MakePanel("VICTORY!", "Boss Stage 2 berhasil dikalahkan");
            instance.AddText(p, "Semua level selesai. Mau lanjut mode Endless?", 30f, Cream,
                TextAlignmentOptions.Center, 0f, 60f, 900f, 100f);

            instance.AddButton(p, "MAIN MENU", () => GameManager.Instance?.MainMenu(),
                -200f, -140f, 320f, 80f);
            instance.AddButton(p, "LANJUT ENDLESS", () => GameManager.Instance?.ContinueEndless(),
                200f, -140f, 320f, 80f, Teal);
        }

        public static void ShowGameOver(int score, int target)
        {
            Ensure();
            instance.ClearPanel();
            var p = instance.MakePanel("GAME OVER", "Tembakan habis sebelum target tercapai");
            instance.AddText(p, $"Skor {score} / {target}", 34f, Cream,
                TextAlignmentOptions.Center, 0f, 70f, 700f, 80f);

            instance.AddButton(p, "RETRY RUN", () => GameManager.Instance?.RetryRun(),
                -200f, -140f, 320f, 80f, Teal);
            instance.AddButton(p, "MAIN MENU", () => GameManager.Instance?.MainMenu(),
                200f, -140f, 320f, 80f);
        }

        // ---------------- FLOW 3: TOKO BOCAH ----------------
        public static void ShowShop()
        {
            Ensure();
            PlayerProgress.EnsureInitialized();
            InventoryUI.RefreshAll();
            instance.ClearPanel();

            // Panel toko yang sudah dibake ke scene: cukup ditampilkan & diisi ulang.
            if (instance.shopPanel != null)
            {
                instance.PastikanRootAktif();
                instance.root.SetAsLastSibling();
                instance.shopPanel.gameObject.SetActive(true);
                instance.RefreshShop();
                return;
            }

            instance.BuildRuntimeShop();
        }

        void BuildRuntimeShop()
        {
            var p = MakePanel("TOKO BOCAH", "Belanja kelereng & jimat sebelum lanjut level");

            // koin + pesan terakhir (2 baris)
            instance.statusText = instance.AddText(p, "", 22f, Gold, TextAlignmentOptions.Center,
                0f, 268f, 1100f, 60f);
            instance.RefreshStatus();

            instance.AddText(p, "KELERENG (2 SLOT)", 24f, Teal, TextAlignmentOptions.Center,
                -300f, 220f, 520f, 36f);
            instance.AddText(p, "JIMAT (2 SLOT)", 24f, Teal, TextAlignmentOptions.Center,
                300f, 220f, 520f, 36f);

            instance.AddShopCard(p, 0, PlayerProgress.ShopMarbles[0], -300f, 128f);
            instance.AddShopCard(p, 1, PlayerProgress.ShopMarbles[1], -300f, -22f);
            instance.AddShopCard(p, 0, PlayerProgress.ShopArtifacts[0], 300f, 128f);
            instance.AddShopCard(p, 1, PlayerProgress.ShopArtifacts[1], 300f, -22f);

            instance.AddText(p, $"KARUNG ({PlayerProgress.Karung.Count} / {PlayerProgress.KarungSize})",
                22f, Teal, TextAlignmentOptions.Center, 0f, -120f, 1100f, 36f);
            for (int i = 0; i < PlayerProgress.KarungSize; i++)
            {
                bool filled = i < PlayerProgress.Karung.Count;
                bool used = filled && PlayerProgress.IsKarungUsed(i);
                string label = !filled ? "KOSONG"
                    : PlayerProgress.MarbleName(PlayerProgress.Karung[i]) + (used ? " (USED)" : "");
                var btnK = instance.AddButton(p, label, null,
                    -500f + i * 200f, -178f, 184f, 60f, filled ? Dim : Card);
                btnK.interactable = false;
                btnK.transition = Selectable.Transition.None;
            }

            instance.AddText(p, $"RAK JIMAT ({PlayerProgress.Artifacts.Count} / {PlayerProgress.ArtifactSlotCount})",
                22f, Teal, TextAlignmentOptions.Center, 0f, -242f, 1100f, 36f);
            for (int i = 0; i < PlayerProgress.ArtifactSlotCount; i++)
            {
                bool filled = i < PlayerProgress.Artifacts.Count;
                var label = filled ? PlayerProgress.ArtifactName(PlayerProgress.Artifacts[i]) : "KOSONG";
                var btnJ = instance.AddButton(p, label, null,
                    -405f + i * 270f, -300f, 250f, 58f, filled ? Dim : Card);
                btnJ.interactable = false;
                btnJ.transition = Selectable.Transition.None;
            }

            instance.AddButton(p, $"ROLL TOKO ({PlayerProgress.Rupiah(PlayerProgress.RerollCost)})",
                () => instance.RollShop(), -240f, -385f, 400f, 70f);
            instance.AddButton(p, "LANJUT KE LEVEL", () =>
            {
                instance.ClearPanel();
                GameManager.Instance?.ContinueFromShop();
            }, 240f, -385f, 400f, 70f, Teal);
        }

        void AddShopCard(Transform parent, int slot, MarbleType type, float x, float y)
        {
            string name = PlayerProgress.MarbleName(type);
            string effect = MarbleDatabase.Get(type).Description;
            int price = PlayerProgress.MarblePrice(type);
            var card = AddShopCardBase(parent, name, effect, price, x, y, PlayerProgress.ShopMarbleSold[slot], () => BuyMarble(slot, type),
                KelerengIkon.Get(type));
        }

        void AddShopCard(Transform parent, int slot, ArtefakType type, float x, float y)
        {
            string name = PlayerProgress.ArtifactName(type);
            string effect = PlayerProgress.ArtifactEffect(type);
            int price = PlayerProgress.ArtifactBuyPrice(type);
            var card = AddShopCardBase(parent, name, effect, price, x, y, PlayerProgress.ShopArtifactSold[slot], () => BuyArtifact(slot, type),
                ArtefakIkon.Get(type));
        }

        RectTransform AddShopCardBase(Transform parent, string name, string effect, int price, float x, float y, bool sold, Action buy, Sprite ikon = null)
        {
            var card = NewRect("Card", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            card.anchoredPosition = new Vector2(x, y);
            card.sizeDelta = new Vector2(540f, 140f);

            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = Image.Type.Sliced;   // sudut bulat tidak melar
            bg.color = Card;

            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() => buy?.Invoke());
            // sudah dibeli -> kartu redup & tidak bisa diklik
            button.interactable = !sold;
            if (sold) bg.color = new Color(Card.r, Card.g, Card.b, 0.45f);

            // nama (atas kiri) -> efek (tengah) -> harga (bawah kanan), semua di dalam kartu
            // ada ikon artefak -> ikon di kiri, teks digeser ke kanan
            float geser = ikon != null ? 60f : 0f;
            if (ikon != null)
            {
                var gambar = ArtefakIkon.Pasang(card, ikon, new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(105f, 105f));
                if (sold && gambar != null) gambar.color = new Color(1f, 1f, 1f, 0.45f);
            }
            AddText(card, name, 28f, Cream, TextAlignmentOptions.TopLeft, -10f + geser, 40f, 480f - geser * 2f, 36f);
            var efekText = AddText(card, effect, 18f, Dim, TextAlignmentOptions.TopLeft, -10f + geser, -4f, 480f - geser * 2f, 50f);
            // Teks penuh + auto-size: mengecil sampai muat, jadi tidak pernah terpotong.
            efekText.enableAutoSizing = true;
            efekText.fontSizeMin = 10f;
            efekText.fontSizeMax = 18f;
            AddText(card, sold ? "TERJUAL" : PlayerProgress.Rupiah(price), 24f, sold ? Dim : Gold, TextAlignmentOptions.BottomRight, 130f, -46f, 240f, 34f);
            return card;
        }

        void BuyMarble(int slot, MarbleType type)
        {
            if (PlayerProgress.ShopMarbleSold[slot]) return;
            if (PlayerProgress.IsOwned(type))
            {
                SetStatus($"{PlayerProgress.MarbleName(type)} sudah ada di karung.");
                return;
            }

            int price = PlayerProgress.MarblePrice(type);
            if (PlayerProgress.Coins < price) { SetStatus($"Uang tidak cukup (butuh {PlayerProgress.Rupiah(price)})."); return; }

            // Karung belum penuh -> langsung masuk karung & bisa dipakai lewat InventoryUI.
            if (PlayerProgress.Karung.Count < PlayerProgress.KarungSize)
            {
                if (!Spend(price)) return;
                PlayerProgress.AddMarble(type);
                PlayerProgress.ShopMarbleSold[slot] = true;
                SetStatus($"{PlayerProgress.MarbleName(type)} dibeli! Masuk karung " +
                          $"({PlayerProgress.Karung.Count}/{PlayerProgress.KarungSize}). " +
                          "Klik View_Marbles untuk memakainya.");
                ShowShop();
                return;
            }

            // Karung penuh -> bayar baru setelah slot pengganti dipilih (BATAL = tidak bayar).
            ShowReplaceMarble(slot, type, price);
        }

        void BuyArtifact(int slot, ArtefakType type)
        {
            if (PlayerProgress.ShopArtifactSold[slot]) return;
            int price = PlayerProgress.ArtifactBuyPrice(type);
            if (PlayerProgress.Coins < price) { SetStatus($"Uang tidak cukup (butuh {PlayerProgress.Rupiah(price)})."); return; }

            if (PlayerProgress.Artifacts.Count < PlayerProgress.ArtifactSlotCount)
            {
                Spend(price);
                PlayerProgress.ShopArtifactSold[slot] = true;
                PlayerProgress.Artifacts.Add(type);
                SetStatus($"{PlayerProgress.ArtifactName(type)} dipasang di rak.");
                ShowShop();
                return;
            }
            ShowReplaceArtifact(slot, type, price);
        }

        void ShowReplaceMarble(int shopSlot, MarbleType type, int price)
        {
            ClearPanel();
            var p = MakePanel("GANTI KELERENG", "Karung penuh. Pilih 1 kelereng untuk diganti");
            for (int i = 0; i < PlayerProgress.Karung.Count; i++)
            {
                int slot = i;
                AddButton(p, PlayerProgress.MarbleName(PlayerProgress.Karung[i]),
                    () =>
                    {
                        if (!Spend(price)) { ShowShop(); return; }
                        PlayerProgress.ShopMarbleSold[shopSlot] = true;
                        var lama = PlayerProgress.Karung[slot];
                        PlayerProgress.Karung[slot] = type;
                        SetStatus($"{PlayerProgress.MarbleName(type)} menggantikan {PlayerProgress.MarbleName(lama)} (slot {slot + 1}).");
                        ShowShop();
                    },
                    -500f + i * 200f, 20f, 180f, 64f, Card);
            }
            AddButton(p, "BATAL", ShowShop, 0f, -160f, 300f, 70f, Dim);
        }

        void ShowReplaceArtifact(int shopSlot, ArtefakType type, int price)
        {
            ClearPanel();
            var p = MakePanel("GANTI JIMAT", "Rak penuh (4/4). Pilih jimat yang diganti");
            for (int i = 0; i < PlayerProgress.ArtifactSlotCount; i++)
            {
                int slot = i;
                AddButton(p, PlayerProgress.ArtifactName(PlayerProgress.Artifacts[i]),
                    () =>
                    {
                        if (!Spend(price)) { ShowShop(); return; }
                        PlayerProgress.ShopArtifactSold[shopSlot] = true;
                        PlayerProgress.Artifacts[slot] = type;
                        SetStatus($"{PlayerProgress.ArtifactName(type)} menggantikan slot {slot + 1}.");
                        ShowShop();
                    },
                    -405f + i * 270f, 20f, 250f, 70f, Card);
            }
            AddButton(p, "BATAL", ShowShop, 0f, -160f, 300f, 70f, Dim);
        }

        void SellArtifact(int slot)
        {
            if (slot >= PlayerProgress.Artifacts.Count) return;
            var type = PlayerProgress.Artifacts[slot];
            int value = PlayerProgress.ArtifactSellValue(type);
            PlayerProgress.Coins += value;
            PlayerProgress.Artifacts.RemoveAt(slot);
            SyncCoins();
            SetStatus($"{PlayerProgress.ArtifactName(type)} dijual, dapat {PlayerProgress.Rupiah(value)} (50%).");
            ShowShop();
        }

        void RollShop()
        {
            int cost = PlayerProgress.RerollCost;
            if (!Spend(cost)) return;
            PlayerProgress.RerollCost++;
            PlayerProgress.GenerateShop();
            SetStatus($"Toko diacak ulang. Biaya roll berikutnya {PlayerProgress.Rupiah(PlayerProgress.RerollCost)}.");
            ShowShop();
        }

        bool Spend(int amount)
        {
            if (PlayerProgress.Coins < amount)
            {
                SetStatus($"Uang tidak cukup (butuh {PlayerProgress.Rupiah(amount)}).");
                return false;
            }
            PlayerProgress.Coins -= amount;
            SyncCoins();
            return true;
        }

        void SyncCoins()
        {
            if (GameManager.Instance != null) GameManager.Instance.Coins = PlayerProgress.Coins;
        }

        void RefreshStatus()
        {
            if (statusText == null) return;
            statusText.text = $"UANG: {PlayerProgress.Rupiah(PlayerProgress.Coins)}" +
                              (PlayerProgress.Endless ? "    |    ENDLESS" : "");
        }

        void SetStatus(string message)
        {
            RefreshStatus();
            if (statusText != null) statusText.text += "\n" + message;
            Debug.Log("[Flow3] " + message);
        }

        // ---------------- pembantu UI ----------------
        void ClearPanel()
        {
            if (panel != null) DestroySafe(panel);
            panel = null;
            statusText = null;
            // Panel toko yang dibake tidak dihapus, hanya disembunyikan.
            if (shopPanel != null) shopPanel.gameObject.SetActive(false);
        }

        static void DestroySafe(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        void PastikanRootAktif()
        {
            if (root != null && !root.gameObject.activeSelf) root.gameObject.SetActive(true);
        }

        Transform MakePanel(string title, string subtitle)
        {
            InventoryUI.Close();          // inventory tidak boleh tembus di belakang panel
            PastikanRootAktif();
            root.SetAsLastSibling();      // panel selalu di depan HUD

            // latar gelap layar penuh -> HUD di belakang tidak bisa diklik (mis. LIHAT KELERENG saat di toko)
            var blok = NewRect("Panel_Blocker", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            blok.offsetMin = blok.offsetMax = Vector2.zero;
            var blokImg = blok.gameObject.AddComponent<Image>();
            blokImg.color = new Color(0f, 0f, 0f, 0.55f);
            blokImg.raycastTarget = true;

            var rt = NewRect("Panel_" + title, blok, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            rt.sizeDelta = new Vector2(1240f, 880f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = Image.Type.Sliced;
            bg.color = Ink;
            panel = blok.gameObject;   // ClearPanel menghapus latar + panel sekaligus

            AddText(rt, title, 48f, Teal, TextAlignmentOptions.Center, 0f, 370f, 1100f, 70f);
            AddText(rt, subtitle, 24f, Dim, TextAlignmentOptions.Center, 0f, 318f, 1100f, 40f);
            return rt;
        }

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
            Color? color = null)
        {
            var rt = NewRect("Button_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);

            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = rounded;
            img.type = Image.Type.Sliced;
            img.color = color ?? new Color(0.28f, 0.28f, 0.32f, 1f);

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick?.Invoke());

            AddText(rt, label, 24f, Cream, TextAlignmentOptions.Center, 0f, 0f, w - 12f, h - 4f);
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

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }
    }
}
