using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Sentils.UI;

namespace Sentils.Editor
{
    /// <summary>
    /// Bake panel Toko Bocah ke HUD_Canvas di scene (Edit Mode), supaya UI-nya langsung
    /// kelihatan dan bisa diatur di Scene view tanpa harus masuk Play.
    /// Jalankan: Sentils -> Bake Shop UI (Edit Mode).
    /// </summary>
    public static class ShopBaker
    {
        const string ScenePath = "Assets/Scenes/Gameplay.unity";
        const string PanelSpritePath = "Assets/Resource/2D/UI/Generated/RoundedPanel.png";
        const string CardSpritePath = "Assets/Resource/2D/UI/Generated/RoundedSmall.png";

        [MenuItem("Sentils/Bake Shop UI (Edit Mode)")]
        public static void BakeMenu()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath);
            }

            var hud = GameObject.Find("HUD_Canvas");
            if (hud == null)
            {
                Debug.LogError("[ShopBaker] HUD_Canvas tidak ditemukan di scene Gameplay.");
                return;
            }

            var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);
            var cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardSpritePath);
            if (panelSprite == null || cardSprite == null)
            {
                Debug.LogError($"[ShopBaker] Sprite tidak ditemukan: {PanelSpritePath} / {CardSpritePath}");
                return;
            }

            var flow = hud.GetComponent<FlowOverlayUI>();
            if (flow == null) flow = hud.AddComponent<FlowOverlayUI>();

            flow.BuildShopInEditor(panelSprite, cardSprite);

            EditorUtility.SetDirty(flow);
            EditorUtility.SetDirty(hud);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[ShopBaker] Toko Bocah di-bake ke HUD_Canvas & scene disimpan. " +
                      "Tidak perlu Play untuk melihatnya.");
        }
    }
}
