using Sentils.Gameplay;
using Sentils.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sentils.Editor
{
    public static class MarblePickerBaker
    {
        public const string RoundSpritePath = "Assets/Data/UI/Sprites/Round.png";
        public const string BoxSpritePath = "Assets/Data/UI/Sprites/Box.png";

        [MenuItem("Sentils/UI/Bake Marble Picker Into Scene")]
        public static void Bake()
        {
            var slingshot = Object.FindAnyObjectByType<SlingshotController>();
            if (slingshot == null)
            {
                Debug.LogError("[Sentils] Tidak ada SlingshotController di scene aktif.");
                return;
            }

            var existing = Object.FindAnyObjectByType<MarblePickerUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                Debug.Log("[Sentils] MarblePickerUI sudah ada di scene: " + existing.name);
                return;
            }

            var round = AssetDatabase.LoadAssetAtPath<Sprite>(RoundSpritePath);
            var box = AssetDatabase.LoadAssetAtPath<Sprite>(BoxSpritePath);
            if (round == null || box == null)
                Debug.LogWarning("[Sentils] Sprite UI belum ada, fallback ke sprite generated.");

            var go = new GameObject("MarblePicker_Canvas");
            var ui = go.AddComponent<MarblePickerUI>();
            ui.round = round;
            ui.box = box;
            ui.BakeInEditor(slingshot);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = go;
            Debug.Log("[Sentils] MarblePickerUI di-bake ke scene. Simpan scene untuk menyimpan hasilnya.");
        }
    }
}
