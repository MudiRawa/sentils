using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using Sentils.Gameplay;
using Sentils.UI;

namespace Sentils.Editor
{
    /// <summary>
    /// Bake perubahan UI ke HUD_Canvas di scene (Edit Mode), supaya tidak berubah saat Play/Unplay.
    /// Jalankan: Sentils -> Bake Inventory UI (Edit Mode).
    /// </summary>
    public static class InventoryBaker
    {
        const string ScenePath = "Assets/Scenes/Gameplay.unity";
        static readonly Color Dim = new Color(0.55f, 0.55f, 0.58f, 1f);
        static readonly Color Cream = new Color(0.98f, 0.96f, 0.90f, 1f);
        static readonly Color Teal = new Color(0.165f, 0.616f, 0.561f, 1f);

        [MenuItem("Sentils/Bake Inventory UI (Edit Mode)")]
        public static void BakeMenu()
        {
            Bake();
        }

        public static void Bake()
        {
            var scene = EditorSceneManager.GetActiveScene();

            var hud = GameObject.Find("HUD_Canvas");
            if (hud == null)
            {
                Debug.LogError("[InventoryBaker] HUD_Canvas tidak ditemukan di scene.");
                return;
            }

            var root = hud.transform.Find("HUD_Root");

            // 1) Inventory panel.
            var inv = hud.GetComponent<InventoryUI>();
            if (inv == null) inv = hud.AddComponent<InventoryUI>();
            inv.BuildInEditor();
            EditorUtility.SetDirty(inv);
            EditorUtility.SetDirty(hud);

            // 2) Sembunyikan panel lama MarblePicker.
            var picker = GameObject.Find("MarblePicker_Canvas");
            if (picker != null)
            {
                Transform panel = picker.transform.Find("Panel");
                if (panel != null)
                {
                    panel.gameObject.SetActive(false);
                    EditorUtility.SetDirty(panel.gameObject);
                }
            }

            // 3) Tombol GESER (dibake, tidak dibuat runtime).
            if (root != null) BakeMoveButton(root);

            // 4) Slot artefak atas dalam kondisi kosong default + disimpan.
            if (root != null) BakeArtifactSlots(root);

            EditorUtility.SetDirty(hud);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[InventoryBaker] UI di-bake ke HUD_Canvas & scene disimpan. " +
                      "Tidak perlu Play untuk melihatnya; tidak akan reset saat Unplay.");
        }

        static void BakeMoveButton(Transform root)
        {
            Transform btn = root.Find("Move_Button");
            // bersihkan versi runtime lama kalau ada.
            Transform old = root.Find("Move_Button_Runtime");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            GameObject go;
            if (btn != null) go = btn.gameObject;
            else
            {
                go = new GameObject("Move_Button", typeof(RectTransform));
                go.transform.SetParent(root, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-40f, 260f);
                rt.sizeDelta = new Vector2(200f, 68f);
                go.AddComponent<Image>();
            }

            var img = go.GetComponent<Image>();
            if (img != null) img.color = new Color(0.165f, 0.616f, 0.561f, 0.95f);

            var button = go.GetComponent<Button>();
            if (button == null) button = go.AddComponent<Button>();
            button.targetGraphic = img;

            // label child "Label"
            var labelRt = go.transform.Find("Label");
            TextMeshProUGUI labelText;
            if (labelRt != null) labelText = labelRt.GetComponent<TextMeshProUGUI>();
            else
            {
                var labelGo = new GameObject("Label", typeof(RectTransform));
                labelGo.transform.SetParent(go.transform, false);
                var rt = (RectTransform)labelGo.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                labelText = labelGo.AddComponent<TextMeshProUGUI>();
            }
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.fontSize = 26f;
            labelText.fontStyle = FontStyles.Bold;
            labelText.color = Cream;
            labelText.raycastTarget = false;
            labelText.text = "GESER  2";

            // onClick tidak tersimpan; runtime HudController mewiring ulang. Bersihkan listener editor.
            button.onClick.RemoveAllListeners();

            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(button);
            EditorUtility.SetDirty(labelText);
        }

        static void BakeArtifactSlots(Transform root)
        {
            Transform top = root.Find("Top_Artifacts");
            if (top == null) return;

            for (int i = 1; i <= PlayerProgress.ArtifactSlotCount; i++)
            {
                Transform slot = top.Find("Artifact_Slot_" + i);
                if (slot == null) continue;

                var label = slot.Find("Label")?.GetComponent<TMP_Text>();
                var plus = slot.Find("Medallion/Plus")?.GetComponent<TMP_Text>();
                var medallion = slot.Find("Medallion")?.GetComponent<Image>();

                if (label != null) { label.text = "KOSONG"; EditorUtility.SetDirty(label); }
                if (plus != null) { plus.text = "+"; EditorUtility.SetDirty(plus); }
                if (medallion != null) { medallion.color = Dim; EditorUtility.SetDirty(medallion); }

                EditorUtility.SetDirty(slot.gameObject);
            }

            EditorUtility.SetDirty(top.gameObject);
        }
    }
}
