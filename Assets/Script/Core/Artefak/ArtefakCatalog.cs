using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Kumpulan semua ArtefakDefinition. Pola sama dengan MarbleCatalog.
    /// Aset disimpan di Assets/Data/ArtefakDatabase (atau Assets/Resources/ArtefakDatabase untuk build).
    /// </summary>
    [CreateAssetMenu(menuName = "Sentils/Artefak/Catalog", fileName = "ArtefakCatalog")]
    public class ArtefakCatalog : ScriptableObject
    {
        public const string ResourcePath = "ArtefakDatabase/ArtefakCatalog";
        public const string EditorPath = "Assets/Data/ArtefakDatabase/ArtefakCatalog.asset";

        [Tooltip("Urutan bebas, yang penting field Type tiap aset unik dan tidak kosong.")]
        public ArtefakDefinition[] Definitions = new ArtefakDefinition[15];

        static ArtefakCatalog _loaded;
        Dictionary<ArtefakType, ArtefakDefinition> _map;

        public static ArtefakCatalog Load()
        {
            if (_loaded != null) return _loaded;

            _loaded = Resources.Load<ArtefakCatalog>(ResourcePath);
#if UNITY_EDITOR
            if (_loaded == null)
                _loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<ArtefakCatalog>(EditorPath);
            if (_loaded == null)
                _loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<ArtefakCatalog>(
                    "Assets/Resources/ArtefakDatabase/ArtefakCatalog.asset");
#endif
            return _loaded;
        }

        void OnEnable() => Rebuild();

        void OnValidate()
        {
            int count = Enum.GetValues(typeof(ArtefakType)).Length;
            if (Definitions == null || Definitions.Length != count)
                Array.Resize(ref Definitions, count);
            Rebuild();
        }

        public ArtefakDefinition Get(ArtefakType type)
        {
            if (_map == null) Rebuild();
            if (_map != null && _map.TryGetValue(type, out var def) && def != null)
                return def;

            Debug.LogError($"[ArtefakCatalog] Definition untuk {type} belum diisi di katalog.");
            return null;
        }

        void Rebuild()
        {
            _map = new Dictionary<ArtefakType, ArtefakDefinition>();
            if (Definitions == null) return;
            foreach (var def in Definitions)
                if (def != null) _map[def.Type] = def;
        }
    }
}
