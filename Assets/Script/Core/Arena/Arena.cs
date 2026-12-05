using UnityEngine;

namespace Sentils.Gameplay
{
    // Batas arena berbentuk lingkaran. Kelereng di luar Radius (atau jatuh di bawah lantai) dianggap keluar.
    public class Arena : MonoBehaviour
    {
        public float Radius = 5f;                  // jari-jari arena (meter)
        public Vector3 Center = Vector3.zero;      // titik tengah arena

        // Garis Kapur visual (dicari otomatis lewat nama) -> ikut membesar bersama Radius
        [SerializeField] string ringName = "PlayArea_LingkaranKelereng";
        Transform _ring;
        Vector3 _ringBaseScale;
        float _baseRadius;
        Coroutine _ringAnim;

        void Awake()
        {
            _baseRadius = Radius;
            var ringGo = GameObject.Find(ringName);
            if (ringGo != null)
            {
                _ring = ringGo.transform;
                _ringBaseScale = _ring.localScale;
            }

            // ALAS dianggap PASIR: gesekan tinggi, tidak licin, tidak memantul.
            foreach (var col in GetComponents<Collider>())
            {
                if (col.sharedMaterial == null) col.sharedMaterial = MarblePhysics.Sand;
            }
        }

        /// <summary>Set jari-jari (Garis Kapur). Dipakai Boss Modifier "Lingkaran Membesar".</summary>
        public void SetRadius(float radius)
        {
            Radius = Mathf.Max(0.1f, radius);

            // Garis Kapur visual ikut membesar (animasi singkat supaya terlihat)
            if (_ring == null || _baseRadius <= 0f) return;
            float k = Radius / _baseRadius;
            var target = new Vector3(_ringBaseScale.x * k, _ringBaseScale.y, _ringBaseScale.z * k);
            if (_ringAnim != null) StopCoroutine(_ringAnim);
            if (isActiveAndEnabled) _ringAnim = StartCoroutine(AnimRing(target));
            else _ring.localScale = target;
        }

        System.Collections.IEnumerator AnimRing(Vector3 target)
        {
            Vector3 from = _ring.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                // ease-out-back: sedikit melewati lalu balik (terasa "membesar")
                float e = 1f + 2.7f * Mathf.Pow(t - 1f, 3f) + 1.7f * Mathf.Pow(t - 1f, 2f);
                _ring.localScale = Vector3.LerpUnclamped(from, target, e);
                yield return null;
            }
            _ring.localScale = target;
            _ringAnim = null;
        }

        // Dipakai GameManager (hitung skor) dan Marble (efek jatuh)
        public bool IsOutside(Vector3 pos)
        {
            Vector3 flat = pos - Center;
            flat.y = 0f;
            return flat.magnitude > Radius || pos.y < -1f;
        }
    }
}
