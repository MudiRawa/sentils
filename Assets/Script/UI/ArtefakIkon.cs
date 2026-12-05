using Sentils.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Sentils.UI
{
    // Pasang gambar ikon artefak sebagai anak "Ikon" di dalam kartu/slot UI
    public static class ArtefakIkon
    {
        public static Sprite Get(ArtefakType type)
        {
            var def = ArtefakDatabase.Get(type);
            return def != null ? def.Icon : null;
        }

        // sprite null -> ikon disembunyikan
        public static Image Pasang(Transform parent, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            if (parent == null) return null;
            var t = parent.Find("Ikon");
            Image img;
            if (t == null)
            {
                var go = new GameObject("Ikon", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
                img = go.GetComponent<Image>();
                img.raycastTarget = false;
                img.preserveAspect = true;
            }
            else img = t.GetComponent<Image>();

            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            img.sprite = sprite;
            img.enabled = sprite != null;
            return img;
        }
    }
}
