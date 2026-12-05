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

        RectTransform root;
        GameObject panel;
        TextMeshProUGUI statusText;
        Sprite rounded;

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
                $"Hadiah Level   +${levelReward}\n" +
                $"Bonus Sisa Shot   +${shotBonus}\n" +
                $"Bunga Tabungan ($1 / $5)   +${interest}\n\n" +
                $"Total Koin: ${coins}",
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

            var p = instance.MakePanel("TOKO BOCAH", "Post-Level Cash Out, Shop & Stage Progression");

            instance.statusText = instance.AddText(p, "", 24f, Gold, TextAlignmentOptions.Center,
                0f, 328f, 1100f, 48f);
            instance.RefreshStatus();

            instance.AddText(p, "KELERENG (2 SLOT)", 24f, Teal, TextAlignmentOptions.Center,
                -350f, 272f, 520f, 40f);
            instance.AddText(p, "JIMAT (2 SLOT)", 24f, Teal, TextAlignmentOptions.Center,
                350f, 272f, 520f, 40f);

            instance.AddShopCard(p, PlayerProgress.ShopMarbles[0], true, -350f, 170f);
            instance.AddShopCard(p, PlayerProgress.ShopMarbles[1], true, -350f, 10f);
            instance.AddShopCard(p, PlayerProgress.ShopArtifacts[0], false, 350f, 170f);
            instance.AddShopCard(p, PlayerProgress.ShopArtifacts[1], false, 350f, 10f);

            instance.AddText(p, $"KARUNG ({PlayerProgress.Karung.Count} / {PlayerProgress.KarungSize})",
                22f, Teal, TextAlignmentOptions.Center, 0f, -105f, 1100f, 40f);
            for (int i = 0; i < PlayerProgress.KarungSize; i++)
            {
                int slot = i;
                var type = PlayerProgress.Karung[i];
                instance.AddButton(p, PlayerProgress.MarbleName(type),
                    () => instance.SetStatus($"{PlayerProgress.MarbleName(type)} - {MarbleDatabase.Get(type).Description}"),
                    -500f + i * 200f, -175f, 180f, 56f, Card);
            }

            instance.AddText(p, $"RAK JIMAT ({PlayerProgress.Artifacts.Count} / {PlayerProgress.ArtifactSlotCount}) " +
                                "- klik untuk jual (50%)",
                22f, Teal, TextAlignmentOptions.Center, 0f, -245f, 1100f, 40f);
            for (int i = 0; i < PlayerProgress.ArtifactSlotCount; i++)
            {
                int slot = i;
                bool filled = i < PlayerProgress.Artifacts.Count;
                var label = filled ? PlayerProgress.ArtifactName(PlayerProgress.Artifacts[i]) : "KOSONG";
                instance.AddButton(p, label,
                    () => instance.SellArtifact(slot),
                    -405f + i * 270f, -310f, 250f, 58f, filled ? Card : Dim);
            }

            instance.AddButton(p, $"ROLL TOKO (${PlayerProgress.RerollCost})",
                () => instance.RollShop(), -260f, -395f, 400f, 70f);
            instance.AddButton(p, "LANJUT KE LEVEL", () =>
            {
                instance.ClearPanel();
                GameManager.Instance?.ContinueFromShop();
            }, 300f, -395f, 440f, 70f, Teal);
        }

        void AddShopCard(Transform parent, MarbleType type, bool isMarble, float x, float y)
        {
            string name = PlayerProgress.MarbleName(type);
            string effect = MarbleDatabase.Get(type).Description;
            int price = PlayerProgress.MarblePrice(type);
            AddShopCardBase(parent, name, effect, price, x, y, () => BuyMarble(type));
        }

        void AddShopCard(Transform parent, ArtefakType type, bool isMarble, float x, float y)
        {
            string name = PlayerProgress.ArtifactName(type);
            string effect = PlayerProgress.ArtifactEffect(type);
            int price = PlayerProgress.ArtifactBuyPrice(type);
            AddShopCardBase(parent, name, effect, price, x, y, () => BuyArtifact(type));
        }

        void AddShopCardBase(Transform parent, string name, string effect, int price, float x, float y, Action buy)
        {
            var card = NewRect("Card", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            card.anchoredPosition = new Vector2(x, y);
            card.sizeDelta = new Vector2(520f, 140f);

            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.color = Card;

            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() => buy?.Invoke());

            AddText(card, name, 28f, Cream, TextAlignmentOptions.TopLeft, -232f, 40f, 450f, 36f);
            AddText(card, Truncate(effect, 88), 18f, Dim, TextAlignmentOptions.TopLeft, -232f, -2f, 450f, 54f);
            AddText(card, $"BELI ${price}", 24f, Gold, TextAlignmentOptions.BottomRight, 232f, -48f, 220f, 34f);
        }

        void BuyMarble(MarbleType type)
        {
            int price = PlayerProgress.MarblePrice(type);
            if (!Spend(price)) return;
            ShowReplaceMarble(type);
        }

        void BuyArtifact(ArtefakType type)
        {
            int price = PlayerProgress.ArtifactBuyPrice(type);
            if (!Spend(price)) return;

            if (PlayerProgress.Artifacts.Count < PlayerProgress.ArtifactSlotCount)
            {
                PlayerProgress.Artifacts.Add(type);
                SetStatus($"{PlayerProgress.ArtifactName(type)} dipasang di rak.");
                ShowShop();
                return;
            }
            ShowReplaceArtifact(type);
        }

        void ShowReplaceMarble(MarbleType type)
        {
            ClearPanel();
            var p = MakePanel("GANTI KELERENG", "Pilih 1 dari 6 slot karung untuk diganti");
            for (int i = 0; i < PlayerProgress.KarungSize; i++)
            {
                int slot = i;
                AddButton(p, PlayerProgress.MarbleName(PlayerProgress.Karung[i]),
                    () =>
                    {
                        PlayerProgress.Karung[slot] = type;
                        SetStatus($"{PlayerProgress.MarbleName(type)} menggantikan slot {slot + 1}.");
                        ShowShop();
                    },
                    -500f + i * 200f, 20f, 180f, 64f, Card);
            }
            AddButton(p, "BATAL", ShowShop, 0f, -160f, 300f, 70f, Dim);
        }

        void ShowReplaceArtifact(ArtefakType type)
        {
            ClearPanel();
            var p = MakePanel("GANTI JIMAT", "Rak penuh (4/4). Pilih jimat yang diganti");
            for (int i = 0; i < PlayerProgress.ArtifactSlotCount; i++)
            {
                int slot = i;
                AddButton(p, PlayerProgress.ArtifactName(PlayerProgress.Artifacts[i]),
                    () =>
                    {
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
            SetStatus($"{PlayerProgress.ArtifactName(type)} dijual, dapat ${value} (50%).");
            ShowShop();
        }

        void RollShop()
        {
            int cost = PlayerProgress.RerollCost;
            if (!Spend(cost)) return;
            PlayerProgress.RerollCost++;
            PlayerProgress.GenerateShop();
            SetStatus($"Toko diacak ulang. Biaya roll berikutnya ${PlayerProgress.RerollCost}.");
            ShowShop();
        }

        bool Spend(int amount)
        {
            if (PlayerProgress.Coins < amount)
            {
                SetStatus($"Koin tidak cukup (butuh ${amount}).");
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
            statusText.text = $"KOIN: ${PlayerProgress.Coins}    |    TABUNGAN: ${PlayerProgress.Savings}    |    " +
                              $"ROLL: ${PlayerProgress.RerollCost}" +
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
            if (panel != null) Destroy(panel);
            panel = null;
            statusText = null;
        }

        Transform MakePanel(string title, string subtitle)
        {
            var rt = NewRect("Panel_" + title, root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f));
            rt.sizeDelta = new Vector2(1240f, 880f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.color = Ink;
            panel = rt.gameObject;

            AddText(rt, title, 48f, Teal, TextAlignmentOptions.Center, 0f, 370f, 1100f, 70f);
            AddText(rt, subtitle, 24f, Dim, TextAlignmentOptions.Center, 0f, 310f, 1100f, 44f);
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

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }
    }
}
