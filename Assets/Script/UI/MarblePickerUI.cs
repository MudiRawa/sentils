using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Sentils.UI
{
    // Panel pilih kelereng di bawah layar: 9 kartu (klik atau tombol 1-9) + keterangan jenis.
    // Dibuat otomatis lewat kode saat scene jalan, tidak perlu dirakit di Inspector.
    public class MarblePickerUI : MonoBehaviour
    {
        // Dipakai SlingshotController supaya klik di panel tidak ikut menarik tembakan
        public static bool PointerOnPicker
        {
            get
            {
                // Panel lama disembunyikan; pemilihan sekarang lewat InventoryUI.
                return false;
            }
        }

        static MarblePickerUI instance;

        // Warna sama dengan HudController
        static readonly Color Teal = new Color(0.165f, 0.616f, 0.561f);
        static readonly Color Track = new Color(0.847f, 0.816f, 0.749f);
        static readonly Color DimColor = new Color(0.42f, 0.42f, 0.44f, 0.65f);
        static readonly Color Cream = new Color(0.98f, 0.96f, 0.90f);
        static readonly Color Ink = new Color(0.16f, 0.16f, 0.18f);

        const float CardSize = 112f;
        const float Gap = 6f;
        const float InfoHeight = 84f;

        Gameplay.SlingshotController slingshot;
        Gameplay.MarbleType shown = (Gameplay.MarbleType)(-1);
        int hovered = -1;

        [SerializeField] RectTransform root;
        [SerializeField] CanvasGroup group;
        [SerializeField] Image[] frames;
        [SerializeField] RectTransform[] cards;
        [SerializeField] TMP_Text infoTitle, infoBody;

        [Tooltip("Sprite aset dipakai supaya UI yang di-bake ke scene tetap muncul setelah reload.")]
        public Sprite round, box;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var slingshot = FindAnyObjectByType<Gameplay.SlingshotController>();
            if (slingshot == null || FindAnyObjectByType<MarblePickerUI>() != null) return;

            var go = new GameObject("MarblePicker_Canvas");
            go.AddComponent<MarblePickerUI>().Build(slingshot);
        }

        void Awake()
        {
            instance = this;
            if (slingshot == null) slingshot = FindAnyObjectByType<Gameplay.SlingshotController>();

            // Pemilihan kelereng sekarang lewat InventoryUI (tombol View_Marbles).
            // Sembunyikan panel bawah lama supaya tidak dobel UI.
            if (root != null) root.gameObject.SetActive(false);
            WireButtons();
            Refresh();
        }

        // onClick.AddListener tidak ikut tersimpan saat scene disave, jadi pasang ulang
        // listener tombol untuk UI yang sudah di-bake dari Editor.
        void WireButtons()
        {
            if (frames == null) return;
            int count = Mathf.Min(frames.Length, System.Enum.GetValues(typeof(Gameplay.MarbleType)).Length);
            for (int i = 0; i < count; i++)
            {
                var button = frames[i] != null ? frames[i].GetComponent<Button>() : null;
                if (button == null) continue;
                int index = i;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => Pick((Gameplay.MarbleType)index));
            }
        }

        // Dipanggil dari Editor untuk membuat UI langsung di scene (tanpa masuk Play).
        public void BakeInEditor(Gameplay.SlingshotController target)
        {
            if (round == null) round = MakeSprite(64, 32f, false);
            if (box == null) box = MakeSprite(32, 10f, true);
            Build(target);
        }

        void Build(Gameplay.SlingshotController target)
        {
            instance = this;
            slingshot = target;
            if (round == null) round = MakeSprite(64, 32f, false);
            if (box == null) box = MakeSprite(32, 10f, true);

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();

            int count = System.Enum.GetValues(typeof(Gameplay.MarbleType)).Length;
            float width = count * CardSize + (count - 1) * Gap;

            root = NewRect("Panel", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            root.anchoredPosition = new Vector2(0f, 24f);
            root.sizeDelta = new Vector2(width, CardSize + InfoHeight + Gap);
            group = root.gameObject.AddComponent<CanvasGroup>();

            // Keterangan jenis (atas)
            var info = NewImage("Keterangan", root, box, Cream);
            info.type = Image.Type.Sliced;
            Place(info.rectTransform, 0f, 1f, width, InfoHeight, new Vector2(0.5f, 1f));
            infoTitle = NewText("Judul", info.transform, 26, FontStyles.Bold, Teal, TextAlignmentOptions.TopLeft);
            Stretch(infoTitle.rectTransform, 16f, 8f, 16f, 40f);
            infoBody = NewText("Isi", info.transform, 20, FontStyles.Normal, Ink, TextAlignmentOptions.TopLeft);
            Stretch(infoBody.rectTransform, 16f, 38f, 16f, 6f);

            // Kartu jenis (bawah)
            frames = new Image[count];
            cards = new RectTransform[count];
            for (int i = 0; i < count; i++)
                BuildCard(i, (Gameplay.MarbleType)i);

            Refresh();
        }

        void BuildCard(int index, Gameplay.MarbleType type)
        {
            var stats = Gameplay.MarbleDatabase.Get(type);

            var frame = NewImage("Kartu_" + type, root, box, Track);
            frame.type = Image.Type.Sliced;
            Place(frame.rectTransform, index * (CardSize + Gap), 0f, CardSize, CardSize, Vector2.zero);
            var button = frame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => Pick(type));
            frames[index] = frame;
            cards[index] = frame.rectTransform;

            var fill = NewImage("Isi", frame.transform, box, Cream);
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            Stretch(fill.rectTransform, 4f, 4f, 4f, 4f);

            // Kelereng: lingkaran warna jenis + garis tepi gelap (Hantu hampir putih)
            Color tint = stats.UseTint ? stats.Tint : new Color(0.88f, 0.86f, 0.80f);
            var edge = NewImage("Tepi", fill.transform, round, Ink);
            edge.raycastTarget = false;
            Place(edge.rectTransform, 0f, -8f, 52f, 52f, new Vector2(0.5f, 0.5f));
            var ball = NewImage("Warna", edge.transform, round, tint);
            ball.raycastTarget = false;
            Stretch(ball.rectTransform, 3f, 3f, 3f, 3f);

            var key = NewText("Tombol", fill.transform, 18, FontStyles.Bold, Teal, TextAlignmentOptions.TopLeft);
            key.text = (index + 1).ToString();
            Stretch(key.rectTransform, 8f, 4f, 8f, 8f);

            var label = NewText("Nama", fill.transform, 17, FontStyles.Bold, Ink, TextAlignmentOptions.Center);
            label.text = ShortName(stats.Name);
            label.enableAutoSizing = true;
            label.fontSizeMin = 11f;
            label.fontSizeMax = 17f;
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = new Vector2(1f, 0f);
            label.rectTransform.pivot = new Vector2(0.5f, 0f);
            label.rectTransform.offsetMin = new Vector2(4f, 4f);
            label.rectTransform.offsetMax = new Vector2(-4f, 34f);
        }

        void Update()
        {
            if (slingshot == null) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key,
                                   kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key };
                for (int i = 0; i < keys.Length && i < cards.Length; i++)
                    if (keys[i].wasPressedThisFrame) Pick((Gameplay.MarbleType)i);
            }

            // Hover: keterangan ikut kartu yang disorot mouse
            int over = -1;
            if (Mouse.current != null)
            {
                Vector2 mouse = Mouse.current.position.ReadValue();
                for (int i = 0; i < cards.Length; i++)
                    if (Contains(cards[i], mouse)) { over = i; break; }
            }

            // Panel redup kalau tidak bisa menembak
            var gm = slingshot.GameManager;
            bool locked = gm != null && !gm.CanShoot;
            group.alpha = locked ? 0.55f : 1f;
            group.interactable = !locked;

            if (over != hovered || slingshot.SelectedType != shown)
            {
                hovered = over;
                Refresh();
            }
        }

        void Pick(Gameplay.MarbleType type)
        {
            // Flow 3: hanya kelereng yang ada di karung (6 slot) yang bisa dipakai.
            if (!Gameplay.PlayerProgress.IsOwned(type)) return;
            slingshot.SelectedType = type;
            Refresh();
        }

        // Warnai kartu terpilih dan isi keterangan
        void Refresh()
        {
            Gameplay.PlayerProgress.EnsureInitialized();
            shown = slingshot != null ? slingshot.SelectedType : Gameplay.MarbleType.Default;
            for (int i = 0; i < frames.Length; i++)
            {
                var marbleType = (Gameplay.MarbleType)i;
                bool owned = Gameplay.PlayerProgress.IsOwned(marbleType);
                bool selected = i == (int)shown && owned;

                // Kelereng yang belum dibeli di Toko Bocah tidak bisa dipilih.
                frames[i].color = !owned ? DimColor : (selected ? Teal : Track);
                cards[i].localScale = selected ? Vector3.one * 1.06f : Vector3.one;
                var button = frames[i] != null ? frames[i].GetComponent<Button>() : null;
                if (button != null) button.interactable = owned;
            }

            var type = hovered >= 0 ? (Gameplay.MarbleType)hovered : shown;
            var stats = Gameplay.MarbleDatabase.Get(type);
            infoTitle.text = stats.Name + "   <size=70%><color=#7A7468>" + stats.Rarity + "  •  $" + stats.Price + "</color></size>";
            infoBody.text = stats.Description;
        }

        static string ShortName(string full)
        {
            int p = full.IndexOf('(');
            if (p > 0) full = full.Substring(0, p).Trim();
            return full.Replace("Kelereng ", "");
        }

        bool Contains(RectTransform rect, Vector2 screenPoint)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, null);
        }

        static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<UnityEngine.EventSystems.EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        // ---------- pembantu UI ----------

        static RectTransform NewRect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot;
            return rt;
        }

        static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var rt = NewRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            return img;
        }

        static TMP_Text NewText(string name, Transform parent, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            var rt = NewRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = size; t.fontStyle = style; t.color = color; t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        // Ukuran tetap dengan jangkar di tengah / atas-tengah
        static void Place(RectTransform rt, float x, float y, float w, float h, Vector2 anchor)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // Isi penuh dengan jarak kiri, atas, kanan, bawah
        static void Stretch(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        // Sprite lingkaran / kotak membulat dibuat dari kode (tanpa aset gambar)
        static Sprite MakeSprite(int size, float radius, bool sliced)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a;
                if (sliced)
                {
                    float dx = Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius), 0f);
                    float dy = Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius), 0f);
                    a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                }
                else
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                    a = Mathf.Clamp01(radius - d + 0.5f);
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            var border = sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
