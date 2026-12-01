using UnityEngine;

namespace Sentils.Gameplay
{
    // Batas arena berbentuk lingkaran. Kelereng di luar Radius (atau jatuh di bawah lantai) dianggap keluar.
    public class Arena : MonoBehaviour
    {
        public float Radius = 5f;                  // jari-jari arena (meter)
        public Vector3 Center = Vector3.zero;      // titik tengah arena

        // Dipakai GameManager (hitung skor) dan Marble (efek jatuh)
        public bool IsOutside(Vector3 pos)
        {
            Vector3 flat = pos - Center;
            flat.y = 0f;
            return flat.magnitude > Radius || pos.y < -1f;
        }
    }
}
