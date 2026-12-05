using TMPro;
using UnityEngine;

namespace Sentils.UI
{
    // Teks TMP melengkung di atas tombol kelereng (seperti desain Figma Main Menu)
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public class TeksMelengkung : MonoBehaviour
    {
        [Tooltip("Makin kecil = makin melengkung")]
        public float radius = 120f;

        TMP_Text _t;

        void OnEnable() => _t = GetComponent<TMP_Text>();

        void LateUpdate()
        {
            if (_t == null) _t = GetComponent<TMP_Text>();
            if (_t == null || radius <= 1f) return;

            _t.ForceMeshUpdate();
            var info = _t.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible) continue;

                var verts = info.meshInfo[ch.materialReferenceIndex].vertices;
                int v = ch.vertexIndex;

                // titik tengah bawah huruf -> diputar mengikuti busur lingkaran
                float midX = (verts[v].x + verts[v + 2].x) * 0.5f;
                float baseY = ch.baseLine;
                float sudut = midX / radius;   // radian
                var putar = Quaternion.Euler(0f, 0f, -sudut * Mathf.Rad2Deg);
                var posBaru = new Vector3(Mathf.Sin(sudut) * radius, Mathf.Cos(sudut) * radius - radius + baseY, 0f);

                for (int j = 0; j < 4; j++)
                {
                    var lokal = verts[v + j] - new Vector3(midX, baseY, 0f);
                    verts[v + j] = putar * lokal + posBaru;
                }
            }
            _t.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }
    }
}
