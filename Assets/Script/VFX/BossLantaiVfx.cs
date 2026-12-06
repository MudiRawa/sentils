using System.Collections.Generic;
using Sentils.Gameplay;
using UnityEngine;

namespace Sentils.VFXJuice
{
    // VFX lantai boss (dibuat lewat kode, tanpa prefab):
    // Tanah Becek  -> cipratan lumpur saat kelereng menggelinding/menabrak + jejak lumpur di tanah
    // Keramik Licin -> kilau bintang + garis pantulan cahaya di belakang kelereng yang meluncur
    // Dipasang otomatis oleh BossModifierVisual.
    public class BossLantaiVfx : MonoBehaviour
    {
        enum Mode { Mati, Becek, Keramik }
        Mode _mode;

        ParticleSystem _ciprat, _jejak, _kilau, _garis;

        class Info { public Rigidbody rb; public float jari; public float speedLalu; public Vector3 posJejak; }
        readonly List<Info> _kelereng = new List<Info>();
        float _cariLagi;

        // dibuat lebih kontras dari lantai supaya cipratan kelihatan
        static readonly Color LumpurGelap = new Color(0.22f, 0.13f, 0.06f, 1f);
        static readonly Color LumpurTerang = new Color(0.52f, 0.36f, 0.20f, 1f);
        static readonly Color AirKeruh = new Color(0.75f, 0.68f, 0.55f, 0.9f);   // butiran air keruh mengilap

        void Awake()
        {
            var bulat = TeksturBulat(64, 0.5f);
            var bintang = TeksturBintang(64);
            _ciprat = Buat("VFX_CipratLumpur", bulat, false, 1.6f, ParticleSystemRenderMode.Billboard);
            _jejak = Buat("VFX_JejakLumpur", bulat, false, 0f, ParticleSystemRenderMode.HorizontalBillboard);
            _kilau = Buat("VFX_KilauKeramik", bintang, true, 0f, ParticleSystemRenderMode.Billboard);
            _garis = Buat("VFX_GarisKeramik", bulat, true, 0f, ParticleSystemRenderMode.HorizontalBillboard);
            Terapkan(BossModifierSystem.CurrentModifier);
        }

        void OnEnable() => BossModifierSystem.OnModifierChanged += Terapkan;
        void OnDisable() => BossModifierSystem.OnModifierChanged -= Terapkan;

        void Terapkan(BossModifier m)
        {
            _mode = m == BossModifier.TanahBecekHabisHujan ? Mode.Becek
                  : m == BossModifier.LantaiKeramikLicin ? Mode.Keramik : Mode.Mati;
        }

        void Update()
        {
            if (_mode == Mode.Mati) return;

            // daftar kelereng diperbarui tiap 0.25 detik (kelereng tembak muncul & hilang)
            _cariLagi -= Time.deltaTime;
            if (_cariLagi <= 0f) { CariKelereng(); _cariLagi = 0.25f; }

            foreach (var k in _kelereng)
            {
                if (k.rb == null || !k.rb.gameObject.activeInHierarchy) continue;
                Vector3 p = k.rb.position;
                Vector3 vel = k.rb.linearVelocity;
                Vector3 datar = new Vector3(vel.x, 0f, vel.z);
                float speed = datar.magnitude;
                bool diTanah = p.y - k.jari < 0.12f;

                if (diTanah && speed > 0.4f)
                {
                    Vector3 dasar = new Vector3(p.x, p.y - k.jari + 0.02f, p.z);
                    Vector3 arah = datar / speed;
                    if (_mode == Mode.Becek) Lumpur(k, dasar, arah, speed);
                    else Keramik(k, dasar, arah, speed);
                }

                // tabrakan keras (kecepatan berubah mendadak) -> semburan besar
                if (diTanah && Mathf.Abs(speed - k.speedLalu) > 1.8f)
                {
                    Vector3 dasar = new Vector3(p.x, p.y - k.jari + 0.03f, p.z);
                    if (_mode == Mode.Becek)
                    {
                        Sentils.Audio.AudioManager.Sfx("Lumpur_Ciprat", 0.8f, 0.12f);
                        Semburan(_ciprat, dasar, 45, 3.4f, LumpurGelap, LumpurTerang, 0.08f, 0.2f, 0.9f);
                        Semburan(_ciprat, dasar, 12, 2.6f, AirKeruh, Color.white, 0.05f, 0.1f, 0.6f);
                    }
                    else
                    {
                        Sentils.Audio.AudioManager.Sfx("Keramik_Licin", 0.7f, 0.1f);
                        Semburan(_kilau, dasar + Vector3.up * k.jari, 14, 1.6f, Color.white, new Color(0.7f, 0.9f, 1f), 0.08f, 0.18f, 0.45f);
                    }
                }
                k.speedLalu = speed;
            }
        }

        void Lumpur(Info k, Vector3 dasar, Vector3 arah, float speed)
        {
            // cipratan butiran lumpur ke belakang & atas
            int n = Mathf.Min(8, Mathf.FloorToInt(speed * 16f * Time.deltaTime + Random.value));
            for (int i = 0; i < n; i++)
            {
                var e = new ParticleSystem.EmitParams
                {
                    position = dasar + Random.insideUnitSphere * k.jari * 0.4f,
                    velocity = -arah * speed * Random.Range(0.2f, 0.45f) + Vector3.up * Random.Range(1.2f, 3f) + Random.insideUnitSphere * 0.8f,
                    startSize = Random.Range(0.06f, 0.15f),
                    startLifetime = Random.Range(0.5f, 0.9f),
                    startColor = Random.value < 0.25f ? AirKeruh : Color.Lerp(LumpurGelap, LumpurTerang, Random.value)
                };
                _ciprat.Emit(e, 1);
            }

            // jejak lumpur basah tiap kelereng maju 12 cm
            if ((dasar - k.posJejak).sqrMagnitude > 0.08f * 0.08f)
            {
                k.posJejak = dasar;
                var e = new ParticleSystem.EmitParams
                {
                    position = dasar + Vector3.up * 0.005f,
                    startSize = k.jari * Random.Range(1.5f, 2f),
                    startLifetime = 5f,
                    startColor = new Color(0.07f, 0.04f, 0.02f, 0.85f),
                    rotation = Random.Range(0f, 360f)
                };
                _jejak.Emit(e, 1);
            }
        }

        void Keramik(Info k, Vector3 dasar, Vector3 arah, float speed)
        {
            // garis pantulan cahaya di lantai, di belakang kelereng
            if ((dasar - k.posJejak).sqrMagnitude > 0.06f * 0.06f)
            {
                k.posJejak = dasar;
                var e = new ParticleSystem.EmitParams
                {
                    position = dasar + Vector3.up * 0.004f,
                    startSize = k.jari * 0.9f,
                    startLifetime = 0.45f,
                    startColor = new Color(0.75f, 0.9f, 1f, 0.45f)
                };
                _garis.Emit(e, 1);
            }

            // bintang kilau kecil di sekitar kelereng
            int n = Mathf.Min(3, Mathf.FloorToInt(speed * 3f * Time.deltaTime + Random.value * 0.6f));
            for (int i = 0; i < n; i++)
            {
                var e = new ParticleSystem.EmitParams
                {
                    position = dasar + Vector3.up * Random.Range(0.02f, k.jari * 1.6f) + Random.insideUnitSphere * k.jari * 0.8f,
                    velocity = Vector3.up * Random.Range(0.1f, 0.4f) - arah * 0.2f,
                    startSize = Random.Range(0.06f, 0.14f),
                    startLifetime = Random.Range(0.25f, 0.45f),
                    startColor = Color.Lerp(Color.white, new Color(0.7f, 0.9f, 1f), Random.value),
                    rotation = Random.Range(0f, 360f)
                };
                _kilau.Emit(e, 1);
            }
        }

        static void Semburan(ParticleSystem ps, Vector3 pos, int jumlah, float kuat, Color a, Color b, float minSize, float maxSize, float umur)
        {
            for (int i = 0; i < jumlah; i++)
            {
                var acak = Random.insideUnitSphere; acak.y = Mathf.Abs(acak.y) + 0.6f;
                var e = new ParticleSystem.EmitParams
                {
                    position = pos,
                    velocity = acak.normalized * kuat * Random.Range(0.5f, 1f),
                    startSize = Random.Range(minSize, maxSize),
                    startLifetime = umur * Random.Range(0.7f, 1.2f),
                    startColor = Color.Lerp(a, b, Random.value),
                    rotation = Random.Range(0f, 360f)
                };
                ps.Emit(e, 1);
            }
        }

        void CariKelereng()
        {
            _kelereng.RemoveAll(k => k.rb == null);
            foreach (var sc in FindObjectsByType<SphereCollider>(FindObjectsSortMode.None))
            {
                var rb = sc.attachedRigidbody;
                if (rb == null || rb.isKinematic) continue;
                if (_kelereng.Exists(k => k.rb == rb)) continue;
                _kelereng.Add(new Info { rb = rb, jari = sc.radius * sc.transform.lossyScale.x, speedLalu = 0f, posJejak = rb.position });
            }
        }

        // ---------- pembuatan sistem partikel ----------
        ParticleSystem Buat(string nama, Texture2D tex, bool tambah, float gravitasi, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(nama);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;   // tetap jalan supaya partikel hasil Emit ikut bergerak
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravitasi;
            main.maxParticles = 1500;

            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;

            // pudar di akhir umur
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            if (tambah)   // kilau mengecil
            {
                var sz = ps.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = mode;
            r.material = BuatMaterial(tex, tambah);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static Material BuatMaterial(Texture2D tex, bool tambah)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh);
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", tambah ? 2f : 0f);
            m.SetFloat("_SrcBlend", tambah ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", tambah ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            return m;
        }

        static Texture2D TeksturBulat(int n, float lembut)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01((1f - d) / lembut);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            t.Apply();
            return t;
        }

        static Texture2D TeksturBintang(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs(x - c) / c, dy = Mathf.Abs(y - c) / c;
                float silang = Mathf.Max(Mathf.Clamp01(1f - dx * 6f) * Mathf.Clamp01(1f - dy), Mathf.Clamp01(1f - dy * 6f) * Mathf.Clamp01(1f - dx));
                float inti = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.5f);
                float a = Mathf.Clamp01(silang + inti);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            t.Apply();
            return t;
        }
    }
}
