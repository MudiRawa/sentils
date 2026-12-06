using UnityEditor;
using UnityEngine;

namespace Sentils.Editor
{
    // Pindahkan semua file audio Sentils (di mana pun letaknya) ke Assets/Resources/Audio/{BGM,Jingle,SFX}
    // supaya AudioManager bisa menemukannya. File .meta ikut pindah (aman).
    public static class AudioRapikanEditor
    {
        const string Root = "Assets/Resources/Audio";

        [MenuItem("Sentils/Audio/Rapikan Folder Audio")]
        static void Rapikan()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[Audio] Stop Play dulu."); return; }
            Folder("Assets", "Resources"); Folder("Assets/Resources", "Audio");
            Folder(Root, "BGM"); Folder(Root, "Jingle"); Folder(Root, "SFX");

            int pindah = 0, sudah = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string nama = System.IO.Path.GetFileName(path);
                string sub = nama.StartsWith("BGM_") ? "BGM" : nama.StartsWith("Jingle_") ? "Jingle" : Sfx(nama) ? "SFX" : null;
                if (sub == null) continue;   // bukan audio Sentils
                string tujuan = Root + "/" + sub + "/" + nama;
                if (path == tujuan) { sudah++; continue; }
                if (AssetDatabase.LoadAssetAtPath<AudioClip>(tujuan) != null)
                {
                    // sudah ada versi di tempat yang benar -> salinan lama dihapus supaya tidak dobel
                    AssetDatabase.DeleteAsset(path);
                    continue;
                }
                string err = AssetDatabase.MoveAsset(path, tujuan);
                if (string.IsNullOrEmpty(err)) pindah++;
                else Debug.LogWarning("[Audio] Gagal pindah " + path + ": " + err);
            }
            AssetDatabase.Refresh();

            int bgm = AssetDatabase.FindAssets("t:AudioClip", new[] { Root + "/BGM" }).Length;
            int jin = AssetDatabase.FindAssets("t:AudioClip", new[] { Root + "/Jingle" }).Length;
            int sfx = AssetDatabase.FindAssets("t:AudioClip", new[] { Root + "/SFX" }).Length;
            Debug.Log($"[Audio] SELESAI. {pindah} file dipindah, {sudah} sudah benar. Isi sekarang: BGM {bgm}, Jingle {jin}, SFX {sfx}. " +
                      (bgm == 0 ? "BGM KOSONG: file audio belum masuk ke project!" : "Siap, tekan Play."));
        }

        static readonly string[] AwalanSfx = {
            "UI_", "Kelereng_", "Pantul_", "Sentil", "Target_", "Karbit", "Retak", "Hantu", "Gotri", "Bekel", "Sultan",
            "Lumpur", "Keramik", "Angin", "TarikKetapel", "Karet_", "Gelinding_", "Mult_", "Chips_", "Skor_", "Batu_",
            "Lingkaran_", "Jimat_" };

        static bool Sfx(string nama)
        {
            foreach (var a in AwalanSfx) if (nama.StartsWith(a)) return true;
            return false;
        }

        static void Folder(string induk, string nama)
        {
            if (!AssetDatabase.IsValidFolder(induk + "/" + nama)) AssetDatabase.CreateFolder(induk, nama);
        }
    }
}
