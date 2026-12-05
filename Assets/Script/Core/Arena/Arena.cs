using UnityEngine;

namespace Sentils.Gameplay
{
    // Batas arena berbentuk lingkaran. Kelereng di luar Radius (atau jatuh di bawah lantai) dianggap keluar.
    public class Arena : MonoBehaviour
    {
        public float Radius = 5f;                  // jari-jari arena (meter)
        public Vector3 Center = Vector3.zero;      // titik tengah arena

        void Awake()
        {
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
            // Garis Kapur visual di scene tidak otomatis ikut; batas knockout memakai Radius ini.
            // Kalau punya visual ring, sinkronkan terpisah.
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
