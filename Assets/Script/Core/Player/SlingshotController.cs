using UnityEngine;
using UnityEngine.InputSystem;

namespace Sentils.Gameplay
{
    public class SlingshotController : MonoBehaviour
    {
        public GameManager GameManager;
        public Camera MainCamera;
        public GameObject ProjectilePrefab;
        public Transform LaunchOrigin;
        public float Power = 8f;
        public float MaxSpeed = 22f;
        public LineRenderer AimLine;

        public float CurrentPull01 { get; private set; }

        public event System.Action OnShotFired;

        private bool isDragging;
        private Vector3 dragStartWorld;

        void Awake()
        {
            if (MainCamera == null) MainCamera = Camera.main;
        }

        void Update()
        {
            if (GameManager != null && (GameManager.ShotsLeft <= 0 || GameManager.IsSettling))
            {
                CurrentPull01 = 0f;
                return;
            }

            var mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.leftButton.wasPressedThisFrame)
            {
                isDragging = true;
                dragStartWorld = ScreenToWorld(mouse.position.ReadValue());
                CurrentPull01 = 0f;
                if (AimLine != null)
                {
                    AimLine.enabled = true;
                    AimLine.positionCount = 2;
                }
            }

            if (mouse.leftButton.isPressed && isDragging)
            {
                Vector3 current = ScreenToWorld(mouse.position.ReadValue());
                Vector3 pull = dragStartWorld - current;
                pull.y = 0f;
                float maxPull = MaxSpeed / Mathf.Max(0.01f, Power);
                if (pull.magnitude > maxPull)
                    pull = pull.normalized * maxPull;
                CurrentPull01 = Mathf.Clamp01(pull.magnitude / Mathf.Max(0.001f, maxPull));
                if (AimLine != null)
                {
                    AimLine.SetPosition(0, LaunchOrigin.position);
                    AimLine.SetPosition(1, LaunchOrigin.position + pull);
                }
            }

            if (mouse.leftButton.wasReleasedThisFrame && isDragging)
            {
                isDragging = false;
                CurrentPull01 = 0f;
                if (AimLine != null) AimLine.enabled = false;
                Vector3 dragEnd = ScreenToWorld(mouse.position.ReadValue());
                Vector3 pull = dragStartWorld - dragEnd;
                pull.y = 0f;
                if (pull.sqrMagnitude < 0.05f) return;

                float speed = Mathf.Clamp(pull.magnitude * Power, 0f, MaxSpeed);
                Shoot(pull.normalized * speed);
            }
        }

        void Shoot(Vector3 velocity)
        {
            if (ProjectilePrefab == null || LaunchOrigin == null) return;

            GameObject go = Instantiate(ProjectilePrefab, LaunchOrigin.position, Quaternion.identity);
            go.SetActive(true);
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = velocity;
            }

            OnShotFired?.Invoke();
        }

        Vector3 ScreenToWorld(Vector2 screenPos)
        {
            if (MainCamera == null) return LaunchOrigin != null ? LaunchOrigin.position : Vector3.zero;
            Ray ray = MainCamera.ScreenPointToRay(screenPos);
            Vector3 origin = LaunchOrigin != null ? LaunchOrigin.position : Vector3.zero;
            Plane plane = new Plane(Vector3.up, new Vector3(0f, origin.y, 0f));
            if (plane.Raycast(ray, out float enter))
                return ray.GetPoint(enter);
            return origin;
        }
    }
}
