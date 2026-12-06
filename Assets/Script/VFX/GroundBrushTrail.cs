using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Sentils.VFXJuice
{
    /// <summary>
    /// EFEK VISUAL SAJA: jejak kuas/eraser di lantai yang dilewati kelereng.
    /// Hanya aktif di scene "Gameplay_Test" dan dibuat otomatis saat scene itu jalan.
    /// Cap kuas tidak punya collider/rigidbody, tidak menyentuh fisika, skor, atau state game.
    ///
    /// Cara pakai di Play Mode:
    ///   - Kelereng yang bergerak meninggalkan jejak.
    ///   - Tombol B: ganti kuas gelap <-> eraser terang.
    ///   - Tombol C: hapus semua jejak.
    /// </summary>
    public sealed class GroundBrushTrail : MonoBehaviour
    {
        const string TargetScene = "Gameplay_Test";

        [Header("Sumber gambar kuas")]
        [Tooltip("Pakai SoftDot.png. Kosong = texture kuas dibuat otomatis dari kode.")]
        [SerializeField] Texture2D brushTexture;

        [Header("Sapuan kuas")]
        [SerializeField] Color brushColor = new Color(0.08f, 0.10f, 0.12f, 0.32f);
        [SerializeField] Color eraserColor = new Color(1f, 0.97f, 0.86f, 0.45f);
        [SerializeField, Min(0.05f)] float brushSize = 0.62f;
        [SerializeField, Min(0.02f)] float spacing = 0.14f;
        [SerializeField] float liftFromFloor = 0.02f;
        [SerializeField, Min(0f)] float lifeTime = 10f;      // 0 = jejak permanen
        [SerializeField, Min(8)] int maxStamps = 900;

        [Header("Scope & shortcut")]
        [SerializeField] bool includeTargets = true;
        [SerializeField] Key modeKey = Key.B;
        [SerializeField] Key clearKey = Key.C;

        struct Stamp
        {
            public Transform T;
            public MeshRenderer R;
            public Color Color;
            public float Born;
        }

        readonly List<Stamp> _stamps = new List<Stamp>();
        readonly Dictionary<Transform, Vector3> _lastPos = new Dictionary<Transform, Vector3>();
        MaterialPropertyBlock _block;   // dibuat di Awake (CreateImpl tidak boleh di constructor MonoBehaviour)

        Mesh _quad;
        Material _material;
        Texture2D _texture;
        Color _currentColor;
        float _groundY = 0.03f;
        bool _eraser;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (SceneManager.GetActiveScene().name != TargetScene) return;
            if (FindAnyObjectByType<GroundBrushTrail>() != null) return;
            new GameObject("GroundBrushTrail").AddComponent<GroundBrushTrail>();
        }

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            _currentColor = brushColor;
            _texture = brushTexture != null ? brushTexture : MakeSoftBrush();
            _quad = MakeGroundQuad();
            _material = MakeMaterial(_texture);

            var arena = FindAnyObjectByType<Sentils.Gameplay.Arena>();
            if (arena == null) return;
            var box = arena.GetComponent<BoxCollider>();
            _groundY = (box != null ? box.bounds.max.y : arena.transform.position.y) + liftFromFloor;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb[modeKey].wasPressedThisFrame) ToggleMode();
                if (kb[clearKey].wasPressedThisFrame) Clear();
            }

            // Kelereng tembak (termasuk pecahan Retak).
            foreach (var shot in FindObjectsByType<Sentils.Gameplay.ShotMarble>(FindObjectsSortMode.None))
                TryStamp(shot.transform, shot.IsMoving);

            // Kelereng target.
            if (includeTargets)
                foreach (var m in Sentils.Gameplay.Marble.All)
                    if (m != null && m.Body != null && m.Body.linearVelocity.sqrMagnitude > 0.001f)
                        TryStamp(m.transform, true);

            FadeAndCleanup();
        }

        void TryStamp(Transform t, bool moving)
        {
            if (t == null || !moving) return;

            Vector3 flat = t.position;
            flat.y = 0f;

            if (!_lastPos.TryGetValue(t, out Vector3 prev))
            {
                _lastPos[t] = flat;
                Spawn(flat);
                return;
            }

            float dist = Vector3.Distance(flat, prev);
            if (dist < spacing) return;

            // Interpolasi: bola cepat tetap menghasilkan sapuan yang nyambung.
            int steps = Mathf.Min(8, Mathf.CeilToInt(dist / spacing));
            for (int i = 1; i <= steps; i++)
                Spawn(Vector3.Lerp(prev, flat, i / (float)steps));

            _lastPos[t] = flat;
        }

        void Spawn(Vector3 flatPos)
        {
            var go = new GameObject("BrushDab");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(flatPos.x, _groundY, flatPos.z);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * brushSize * Random.Range(0.88f, 1.12f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var stamp = new Stamp
            {
                T = go.transform,
                R = mr,
                Color = _currentColor,
                Born = Time.time
            };

            if (_stamps.Count >= maxStamps)
            {
                var oldest = _stamps[0];
                _stamps.RemoveAt(0);
                if (oldest.T != null) Destroy(oldest.T.gameObject);
            }
            _stamps.Add(stamp);
            ApplyColor(stamp, 1f);
        }

        void FadeAndCleanup()
        {
            if (_stamps.Count == 0) return;

            for (int i = _stamps.Count - 1; i >= 0; i--)
            {
                var s = _stamps[i];
                if (s.T == null) { _stamps.RemoveAt(i); continue; }

                float alpha = 1f;
                if (lifeTime > 0f)
                {
                    float t = (Time.time - s.Born) / lifeTime;
                    if (t >= 1f)
                    {
                        Destroy(s.T.gameObject);
                        _stamps.RemoveAt(i);
                        continue;
                    }
                    alpha = 1f - t * t;   // fade-out halus
                }
                ApplyColor(s, alpha);
            }
        }

        void ApplyColor(Stamp s, float alpha)
        {
            if (s.R == null || _block == null) return;
            Color c = s.Color;
            c.a *= Mathf.Clamp01(alpha);
            _block.SetColor("_BaseColor", c);
            _block.SetColor("_Color", c);
            s.R.SetPropertyBlock(_block);
        }

        public void ToggleMode()
        {
            _eraser = !_eraser;
            _currentColor = _eraser ? eraserColor : brushColor;
            Debug.Log("[GroundBrushTrail] " + (_eraser ? "ERASER (terang)" : "BRUSH (gelap)"));
        }

        public void Clear()
        {
            foreach (var s in _stamps)
                if (s.T != null) Destroy(s.T.gameObject);
            _stamps.Clear();
            _lastPos.Clear();
        }

        void OnDestroy()
        {
            Clear();
            if (_quad != null) Destroy(_quad);
            if (_material != null) Destroy(_material);
            if (_texture != null && brushTexture == null) Destroy(_texture);
        }

        // ---------- pembantu ----------

        static Mesh MakeGroundQuad()
        {
            var mesh = new Mesh { name = "BrushDab_Quad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f)
            };
            mesh.uv = new[] { Vector2.zero, new Vector2(1f, 0f), Vector2.one, new Vector2(0f, 1f) };
            // winding berlawanan arah jarum jam dilihat dari atas -> normal menghadap +Y
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            return mesh;
        }

        static Material MakeMaterial(Texture2D texture)
        {
            Shader shader = Shader.Find("Sprites/Default") ??
                            Shader.Find("Universal Render Pipeline/Unlit") ??
                            Shader.Find("Unlit/Transparent");
            var mat = new Material(shader) { name = "GroundBrushTrail_Mat" };
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texture);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        static Texture2D MakeSoftBrush()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "BrushDab_Procedural",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                float edge = Mathf.Clamp01((1f - d) * 2.4f);
                float noise = Mathf.PerlinNoise(x * 0.11f, y * 0.11f) * 0.25f;
                float a = Mathf.Clamp01(edge * (0.75f + noise));
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
