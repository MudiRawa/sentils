using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Sentils.Gameplay;

namespace Sentils.UI
{
    // Menampilkan data GameManager ke HUD (hanya mengubah teks dan warna, tidak mengubah gameplay).
    // Objek HUD dicari berdasarkan nama di CacheReferences, jadi jangan ganti nama objek di Canvas.
    public class HudController : MonoBehaviour
    {
        private GameManager gameManager;
        private SlingshotController slingshot;

        // Elemen HUD (diisi CacheReferences)
        // Level
        private TMP_Text levelNumber;
        private TMP_Text levelTotal;
        private TMP_Text levelBadgeLabel;

        // Skor target dan skor sekarang
        private TMP_Text targetValue;
        private TMP_Text scoreValue;
        private TMP_Text scoreMax;
        private RectTransform scoreFill;

        // Chips dan Mult
        private TMP_Text chipsValue;
        private TMP_Text multValue;

        // Jumlah tembakan
        private TMP_Text shotsCount;
        private Image[] shotDots;

        // Uang
        private TMP_Text moneyValue;

        // Bar kekuatan tarikan
        private RectTransform powerFill;
        private RectTransform powerKnob;
        private TMP_Text powerValue;

        // Tombol Geser
        private TMP_Text moveCount;
        private Button moveButton;
        private TMP_Text moveButtonLabel;

        // Nilai terakhir yang ditampilkan: teks hanya diganti kalau nilainya berubah
        private int cachedShots = -1;
        private int cachedChips = -1;
        private int cachedMult = -1;
        private int cachedCoins = -1;
        private int cachedMoves = -1;
        private int cachedLevel = -1;
        private int cachedTarget = -1;
        private int cachedScore = -1;
        private float cachedProgress = -1f;
        private float cachedPower = -1f;

        // Warna titik tembakan: Teal = masih ada, Track = sudah dipakai
        private static readonly Color Teal = new Color(0.165f, 0.616f, 0.561f, 1f);
        private static readonly Color Track = new Color(0.847f, 0.816f, 0.749f, 1f);

        private void Awake()
        {
            CacheReferences();
            EnsureMoveButton();
        }

        // Flow 2: scene belum punya tombol Geser, dibuat saat runtime lalu disambung ke GameManager.
        private void EnsureMoveButton()
        {
            Transform root = transform.Find("HUD_Root");
            if (root == null) root = transform;

            // Tombol Geser sekarang di-bake di scene; runtime hanya menyambung listener.
            Transform existing = root.Find("Move_Button");
            if (existing == null) existing = root.Find("Move_Button_Runtime");
            if (existing != null)
            {
                moveButton = existing.GetComponent<Button>();
                moveButtonLabel = existing.GetComponentInChildren<TMP_Text>();
            }
            else
            {
                var go = new GameObject("Move_Button", typeof(RectTransform));
                go.transform.SetParent(root, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-40f, 260f);
                rt.sizeDelta = new Vector2(200f, 68f);

                var img = go.AddComponent<Image>();
                img.color = new Color(0.165f, 0.616f, 0.561f, 0.95f);

                var labelGo = new GameObject("Label", typeof(RectTransform));
                labelGo.transform.SetParent(go.transform, false);
                var labelRect = (RectTransform)labelGo.transform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
                var labelText = labelGo.AddComponent<TextMeshProUGUI>();
                labelText.alignment = TextAlignmentOptions.Center;
                labelText.fontSize = 26f;
                labelText.fontStyle = FontStyles.Bold;
                labelText.color = new Color(0.98f, 0.96f, 0.90f);
                labelText.raycastTarget = false;

                moveButton = go.AddComponent<Button>();
                moveButton.targetGraphic = img;
                moveButtonLabel = labelText;
            }

            if (moveButton != null)
            {
                moveButton.onClick.RemoveAllListeners();
                moveButton.onClick.AddListener(() => GameManager.Instance?.TryMovePosition());
            }
        }

        // Tiap frame: cari GameManager lalu perbarui semua bagian HUD
        private void LateUpdate()
        {
            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
                if (gameManager == null)
                    gameManager = FindAnyObjectByType<GameManager>();
            }

            if (slingshot == null && gameManager != null)
                slingshot = gameManager.Slingshot;

            if (gameManager == null)
                return;

            if (slingshot == null)
                slingshot = FindAnyObjectByType<SlingshotController>();

            UpdateLevel();
            UpdateTarget();
            UpdateScore();
            UpdateChipsAndMult();
            UpdateShots();
            UpdateMoney();
            UpdateMoves();
            UpdatePower();
        }

        // Cari semua elemen HUD sekali di awal (berdasarkan nama objek)
        private void CacheReferences()
        {
            Transform root = transform.Find("HUD_Root");
            if (root == null)
                root = transform;

            Transform sidebar = root.Find("Sidebar");
            if (sidebar != null)
            {
                levelNumber = GetText(sidebar, "Level_Number");
                levelTotal = GetText(sidebar, "Level_Total");
                Transform badge = sidebar.Find("Level_Badge");
                if (badge != null)
                    levelBadgeLabel = GetText(badge, "Label");

                Transform targetCard = sidebar.Find("Target_Card");
                if (targetCard != null)
                    targetValue = GetText(targetCard, "Value");

                Transform scoreCard = sidebar.Find("Score_Card");
                if (scoreCard != null)
                {
                    scoreValue = GetText(scoreCard, "Value");
                    scoreMax = GetText(scoreCard, "Max");
                    Transform bar = scoreCard.Find("Bar");
                    if (bar != null)
                    {
                        Transform fill = bar.Find("Fill");
                        if (fill != null)
                            scoreFill = fill as RectTransform;
                    }
                }

                Transform chipsCard = sidebar.Find("Chips_Card");
                if (chipsCard != null)
                    chipsValue = GetText(chipsCard, "Value");

                Transform multCard = sidebar.Find("Mult_Card");
                if (multCard != null)
                    multValue = GetText(multCard, "Value");

                Transform shotsCard = sidebar.Find("Shots_Card");
                if (shotsCard != null)
                {
                    shotsCount = GetText(shotsCard, "Count");
                    shotDots = new Image[4];
                    for (int i = 0; i < 4; i++)
                    {
                        Transform shot = shotsCard.Find("Shot_" + (i + 1));
                        if (shot != null)
                        {
                            Transform inner = shot.Find("Inner");
                            if (inner != null)
                                shotDots[i] = inner.GetComponent<Image>();
                        }
                    }
                }

                Transform moneyCard = sidebar.Find("Money_Card");
                if (moneyCard != null)
                    moneyValue = GetText(moneyCard, "Value");
            }

            Transform powerRail = root.Find("Power_Rail");
            if (powerRail != null)
            {
                powerValue = GetText(powerRail, "Value");
                Transform track = powerRail.Find("Track");
                if (track != null)
                {
                    Transform fill = track.Find("Fill");
                    if (fill != null)
                        powerFill = fill as RectTransform;
                }
                Transform knob = powerRail.Find("Knob");
                if (knob != null)
                    powerKnob = knob as RectTransform;
            }

            Transform moveButton = root.Find("Move_Button");
            if (moveButton != null)
            {
                Transform badge = moveButton.Find("Count_Badge");
                if (badge != null)
                    moveCount = GetText(badge, "Text");
            }
        }

        // Ambil teks anak bernama `name` (null kalau tidak ada)
        private static TMP_Text GetText(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            return child != null ? child.GetComponent<TMP_Text>() : null;
        }

        // "LEVEL 1", "/ 6", dan label LEVEL BIASA / LEVEL BOSS
        private void UpdateLevel()
        {
            if (levelNumber == null)
                return;

            if (gameManager.Level != cachedLevel)
            {
                levelNumber.text = "LEVEL " + gameManager.Level;
                if (levelTotal != null)
                    levelTotal.text = "/ " + gameManager.MaxLevel;
                if (levelBadgeLabel != null)
                    levelBadgeLabel.text = gameManager.IsBossLevel ? "LEVEL BOSS" : "LEVEL BIASA";
                cachedLevel = gameManager.Level;
            }
        }

        // Angka skor target
        private void UpdateTarget()
        {
            if (targetValue == null)
                return;

            if (gameManager.TargetScore != cachedTarget)
            {
                targetValue.text = gameManager.TargetScore.ToString();
                cachedTarget = gameManager.TargetScore;
            }
        }

        // Skor sekarang (Chips x Mult) dan bar progres ke skor target
        private void UpdateScore()
        {
            int currentScore = gameManager.ScoreChips * gameManager.ScoreMult;

            if (scoreValue != null && currentScore != cachedScore)
            {
                scoreValue.text = currentScore.ToString();
                cachedScore = currentScore;
            }

            if (scoreMax != null && gameManager.TargetScore != cachedTarget)
            {
                scoreMax.text = "/ " + gameManager.TargetScore;
            }

            if (scoreFill != null)
            {
                float progress = gameManager.TargetScore > 0
                    ? Mathf.Clamp01((float)currentScore / gameManager.TargetScore)
                    : 0f;

                if (Mathf.Abs(progress - cachedProgress) > 0.001f)
                {
                    scoreFill.sizeDelta = new Vector2(272f * progress, 13f);
                    cachedProgress = progress;
                }
            }
        }

        // Angka Chips dan Mult
        private void UpdateChipsAndMult()
        {
            if (chipsValue != null && gameManager.ScoreChips != cachedChips)
            {
                chipsValue.text = gameManager.ScoreChips.ToString();
                cachedChips = gameManager.ScoreChips;
            }

            if (multValue != null && gameManager.ScoreMult != cachedMult)
            {
                multValue.text = "x" + gameManager.ScoreMult;
                cachedMult = gameManager.ScoreMult;
            }
        }

        // Sisa tembakan: teks dan titik-titiknya
        private void UpdateShots()
        {
            if (shotsCount != null && gameManager.ShotsLeft != cachedShots)
            {
                shotsCount.text = gameManager.ShotsLeft + " / " + gameManager.MaxShots;
                cachedShots = gameManager.ShotsLeft;
            }

            if (shotDots == null)
                return;

            for (int i = 0; i < shotDots.Length; i++)
            {
                if (shotDots[i] == null)
                    continue;
                bool active = i < gameManager.ShotsLeft;
                shotDots[i].color = active ? Teal : Track;
            }
        }

        // Uang ditampilkan sebagai Rp (Coins x 1000)
        private void UpdateMoney()
        {
            if (moneyValue == null || gameManager.Coins == cachedCoins)
                return;

            moneyValue.text = "Rp " + (gameManager.Coins * 1000).ToString("N0", CultureInfo.InvariantCulture).Replace(",", ".");
            cachedCoins = gameManager.Coins;
        }

        // Jatah Geser
        private void UpdateMoves()
        {
            if (moveButtonLabel != null)
                moveButtonLabel.text = "GESER  " + gameManager.MovesLeft;

            if (moveButton != null)
                moveButton.interactable = gameManager.CanShoot && gameManager.MovesLeft > 0;
        }

        // Bar dan persen kekuatan tarikan dari SlingshotController
        private void UpdatePower()
        {
            if (powerFill == null)
                return;

            float power = slingshot != null ? slingshot.CurrentPull01 : 0f;
            if (Mathf.Abs(power - cachedPower) < 0.001f)
                return;

            float height = 470f * power;
            powerFill.sizeDelta = new Vector2(-4f, Mathf.Max(2f, height));
            if (powerKnob != null)
                powerKnob.anchoredPosition = new Vector2(powerKnob.anchoredPosition.x, -(44f + 470f - height - 12f));

            if (powerValue != null)
                powerValue.text = Mathf.RoundToInt(power * 100f) + "%";

            cachedPower = power;
        }
    }
}
