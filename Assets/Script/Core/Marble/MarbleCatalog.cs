using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Kumpulan semua MarbleDefinition. Aset bisa disimpan di Assets/Data/MarbleDatabase
    /// (disarankan) atau di Assets/Resources/MarbleDatabase untuk build.
    /// MarbleDatabase.Get(type) membaca dari sini, jadi kode lama tetap jalan.
    /// </summary>
    [CreateAssetMenu(menuName = "Sentils/Marble/Catalog", fileName = "MarbleCatalog")]
    public class MarbleCatalog : ScriptableObject
    {
        public const string ResourcePath = "MarbleDatabase/MarbleCatalog";
        public const string EditorPath = "Assets/Data/MarbleDatabase/MarbleCatalog.asset";

        [Tooltip("Urutan bebas, yang penting field Type tiap aset unik dan tidak kosong.")]
        public MarbleDefinition[] Definitions = new MarbleDefinition[9];

        static MarbleCatalog _loaded;
        Dictionary<MarbleType, MarbleDefinition> _map;

        public static MarbleCatalog Load()
        {
            if (_loaded != null) return _loaded;

            // Untuk player build: taruh katalog di folder Resources.
            _loaded = Resources.Load<MarbleCatalog>(ResourcePath);
#if UNITY_EDITOR
            // Di Editor, izinkan katalog disimpan rapi di Assets/Data.
            if (_loaded == null)
                _loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<MarbleCatalog>(EditorPath);
            if (_loaded == null)
                _loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<MarbleCatalog>(
                    "Assets/Resources/MarbleDatabase/MarbleCatalog.asset");
#endif
            return _loaded;
        }

        void OnEnable() => Rebuild();

        void OnValidate()
        {
            int count = Enum.GetValues(typeof(MarbleType)).Length;
            if (Definitions == null || Definitions.Length != count)
                Array.Resize(ref Definitions, count);
            Rebuild();
        }

        public MarbleDefinition Get(MarbleType type)
        {
            if (_map == null) Rebuild();
            if (_map != null && _map.TryGetValue(type, out var def) && def != null)
                return def;

            Debug.LogError($"[MarbleCatalog] Definition untuk {type} belum diisi di katalog.");
            return null;
        }

        void Rebuild()
        {
            _map = new Dictionary<MarbleType, MarbleDefinition>();
            if (Definitions == null) return;
            foreach (var def in Definitions)
                if (def != null) _map[def.Type] = def;
        }
    }
}
