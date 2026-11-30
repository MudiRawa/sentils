using UnityEngine;

namespace Sentils.VFXJuice
{
    /// <summary>
    /// Menjaga LineRenderer tetap terhubung antara dua kelereng. Menghapus diri sendiri
    /// kalau salah satu kelereng hilang. Dibuat lewat VFXDirector.AttachMagnetBeam.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class MagnetBeam : MonoBehaviour
    {
        internal Transform From;
        internal Transform To;
        LineRenderer _line;

        void Awake()
        {
            _line = GetComponent<LineRenderer>();
        }

        void LateUpdate()
        {
            if (From == null || To == null)
            {
                Destroy(gameObject);
                return;
            }

            _line.SetPosition(0, From.position);
            _line.SetPosition(1, To.position);
        }
    }
}
