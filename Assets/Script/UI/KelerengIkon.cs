using Sentils.Gameplay;
using UnityEngine;

namespace Sentils.UI
{
    // Ikon kelereng untuk UI (Inventory & Toko). Dipasang pakai ArtefakIkon.Pasang (anak "Ikon").
    public static class KelerengIkon
    {
        public static Sprite Get(MarbleType type)
        {
            var def = MarbleDatabase.Get(type);
            return def != null ? def.Icon : null;
        }
    }
}
