using System.Collections.Generic;
using UnityEngine;

namespace Sentils.Gameplay
{
    public enum MarbleRarity { Starter, Common, Uncommon, Rare }

    /// <summary>
    /// Facade kompatibel dengan kode lama. Data aslinya sekarang ada di
    /// MarbleDefinition (1 aset per jenis) + MarbleCatalog (1 aset katalog).
    /// </summary>
    public static class MarbleDatabase
    {
        public const float BaseBounciness = 0.5f;

        static MarbleDefinition _fallback;
        static readonly Dictionary<MarbleType, PhysicsMaterial> Materials =
            new Dictionary<MarbleType, PhysicsMaterial>();

        public static MarbleDefinition Get(MarbleType type)
        {
            var catalog = MarbleCatalog.Load();
            if (catalog != null)
            {
                var def = catalog.Get(type);
                if (def != null) return def;
            }

            // Kalau katalog belum dibuat, game tetap jalan dengan stat netral (1x).
            if (_fallback == null)
            {
                _fallback = ScriptableObject.CreateInstance<MarbleDefinition>();
                _fallback.name = "Fallback_Marble";
                _fallback.Type = type;
                _fallback.Name = type.ToString();
                Debug.LogError("[MarbleDatabase] katalog MarbleCatalog belum ada. Pakai stat fallback.");
            }
            return _fallback;
        }

        public static PhysicsMaterial GetMaterial(MarbleType type)
        {
            float expected = BaseBounciness * Get(type).Bounce;
            if (Materials.TryGetValue(type, out var material) && material != null &&
                Mathf.Approximately(material.bounciness, expected) &&
                Mathf.Approximately(material.staticFriction, MarblePhysics.EffectiveMarbleStaticFriction) &&
                Mathf.Approximately(material.dynamicFriction, MarblePhysics.EffectiveMarbleDynamicFriction) &&
                material.frictionCombine == PhysicsMaterialCombine.Maximum)
                return material;

            if (material != null)
            {
                if (Application.isPlaying) Object.Destroy(material);
                else Object.DestroyImmediate(material);
            }

            // Material fisika dibuat sekali lalu dipakai ulang.
            // bounceCombine Maximum: pantulan kelereng yang menang, bukan dirata-rata dengan lantai (0).
            // Gesekan tinggi + frictionCombine Maximum: kelereng tidak licin, alas (pasir) juga menggigit;
            // kelereng tidak meluncur terus-menerus. Bounce TIDAK diubah.
            material = new PhysicsMaterial("Marble_" + type)
            {
                bounciness = expected,
                bounceCombine = PhysicsMaterialCombine.Maximum,
                staticFriction = MarblePhysics.EffectiveMarbleStaticFriction,
                dynamicFriction = MarblePhysics.EffectiveMarbleDynamicFriction,
                frictionCombine = PhysicsMaterialCombine.Maximum
            };
            Materials[type] = material;
            return material;
        }

        /// <summary>Perbarui nilai gesekan material per-jenis yang sudah dibuat (dipakai Boss Modifier).</summary>
        public static void RefreshMaterials()
        {
            foreach (var kv in Materials)
            {
                var material = kv.Value;
                if (material == null) continue;
                material.staticFriction = MarblePhysics.EffectiveMarbleStaticFriction;
                material.dynamicFriction = MarblePhysics.EffectiveMarbleDynamicFriction;
            }
        }
    }
}
