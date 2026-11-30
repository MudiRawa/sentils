using UnityEngine;

namespace Sentils.Gameplay
{
    public class Arena : MonoBehaviour
    {
        public float Radius = 5f;
        public Vector3 Center = Vector3.zero;

        public bool IsOutside(Vector3 pos)
        {
            Vector3 flat = pos - Center;
            flat.y = 0f;
            return flat.magnitude > Radius || pos.y < -1f;
        }
    }
}
