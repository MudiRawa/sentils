using UnityEngine;

namespace Sentils.Gameplay
{
    /// Facade sederhana. Data aslinya ada di ArtefakDefinition (1 aset per jenis) + ArtefakCatalog.
    /// Pola sama dengan MarbleDatabase.
    public static class ArtefakDatabase
    {
        static ArtefakDefinition _fallback;

        public static ArtefakDefinition Get(ArtefakType type)
        {
            var catalog = ArtefakCatalog.Load();
            if (catalog != null)
            {
                var def = catalog.Get(type);
                if (def != null) return def;
            }

            // Kalau katalog belum dibuat, game tetap jalan dengan stat netral.
            if (_fallback == null)
            {
                _fallback = ScriptableObject.CreateInstance<ArtefakDefinition>();
                _fallback.name = "Fallback_Artefak";
                _fallback.Type = type;
                _fallback.Name = type.ToString();
                Debug.LogError("[ArtefakDatabase] katalog ArtefakCatalog belum ada. Pakai stat fallback.");
            }
            return _fallback;
        }
    }
}
