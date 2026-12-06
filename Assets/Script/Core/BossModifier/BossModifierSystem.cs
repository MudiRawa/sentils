using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Sistem Boss Modifier (Figma: "List Modifier Boss").
    ///
    /// - Modifier hanya aktif di LEVEL KELIPATAN 3 (<see cref="BossLevelInterval"/>): 3, 6, 9, ...
    /// - Di level tersebut salah satu modifier dipilih ACAK.
    /// - Satu modifier aktif per level; efek direset &amp; dibersihkan di level berikutnya.
    ///
    /// Kelas ini STATIC (tidak perlu wiring scene). Panggil <see cref="OnLevelSetup"/>
    /// dari GameManager, dan <see cref="OnShotCompleted"/> tiap tembakan selesai.
    /// Efek fisika dibaca Marble / ShotMarble / MarblePhysics.
    /// </summary>
    public static class BossModifierSystem
    {
        // ---------------- Konfigurasi ----------------
        /// <summary>Modifier aktif tiap kelipatan level ini.</summary>
        public const int BossLevelInterval = 3;

        /// <summary>Angin Puting Beliung: percepatan konstan (m/s^2) ke sisi kanan arena (+X).</summary>
        public const float WindStrength = 3f;

        /// <summary>Tanah Becek Habis Hujan: pengali linear drag (2x lipat).</summary>
        public const float MuddyDragMultiplier = 2f;

        /// <summary>Lantai Keramik Licin: pengali gesekan (berkurang 60% -> 0.4x).</summary>
        public const float SlipperyFrictionMultiplier = 0.4f;

        /// <summary>Lingkaran Membesar: diameter Garis Kapur naik 15% tiap tembakan selesai (radius x1.15).</summary>
        public const float CircleGrowthPerShot = 1.15f;

        /// <summary>Kelereng Raja: pengali ukuran (2x).</summary>
        public const float KelerengRajaScale = 2f;

        /// <summary>Kelereng Raja: pengali massa (3x).</summary>
        public const float KelerengRajaMassMultiplier = 3f;

        /// <summary>Batu Penghalang Tengah: jumlah balok statis.</summary>
        public const int ObstacleCount = 2;

        static readonly BossModifier[] AllModifiers =
        {
            BossModifier.AnginPutingBeliung,
            BossModifier.TanahBecekHabisHujan,
            BossModifier.LantaiKeramikLicin,
            BossModifier.KelerengRaja,
            BossModifier.LingkaranMembesar,
            BossModifier.BatuPenghalangTengah
        };

        // ---------------- State ----------------
        static BossModifier _currentModifier = BossModifier.None;
        static BossModifier _lastModifier = BossModifier.None;
        static int _currentLevel;
        static Arena _arena;
        static SlingshotController _slingshot;
        static Marble _kelerengRaja;
        static readonly List<GameObject> _spawned = new List<GameObject>();
        static float _baseArenaRadius = -1f;
        static float _windAcceleration;

        public static BossModifier CurrentModifier => _currentModifier;
        public static int CurrentLevel => _currentLevel;
        public static bool IsBossLevel => IsBossLevelFor(_currentLevel);

        /// <summary>Kelereng Raja yang sedang aktif (null kalau tidak ada).</summary>
        public static Marble KelerengRaja => _kelerengRaja;
        /// <summary>Objek yang dipasang modifier boss (Kelereng Raja / batu penghalang).</summary>
        public static IReadOnlyList<GameObject> SpawnedObjects => _spawned;

        /// <summary>Angin Puting Beliung: percepatan konstan (m/s^2). 0 = tidak ada angin.</summary>
        public static float WindAcceleration => _windAcceleration;
        /// <summary>Arah angin (sisi kanan arena, +X).</summary>
        public static Vector3 WindForce => Vector3.right * _windAcceleration;

        /// <summary>Pengali linear drag (Tanah Becek = 2x).</summary>
        public static float LinearDragMultiplier => MarblePhysics.LinearDragMultiplier;
        /// <summary>Pengali gesekan (Keramik Licin = 0.4x).</summary>
        public static float FrictionMultiplier => MarblePhysics.FrictionMultiplier;

        public static event Action<BossModifier> OnModifierChanged;

        /// <summary>Model batu penghalang (diisi BossModifierVisual). Kosong -> kubus polos.</summary>
        public static GameObject ObstaclePrefab;
        /// <summary>Skala model batu penghalang (FBX aslinya kira-kira 2 m).</summary>
        public static float ObstacleScale = 0.6f;

        /// <summary>Kunci EditorPrefs untuk memaksa modifier saat testing (hanya di Editor).</summary>
        public const string DebugPrefKey = "Sentils.PaksaBossModifier";

        // ---------------- API utama ----------------

        /// <summary>Apakah <paramref name="level"/> level kelipatan 3.</summary>
        public static bool IsBossLevelFor(int level) => level > 0 && level % BossLevelInterval == 0;

        /// <summary>Dipanggil GameManager di awal level (STATE 1). Tentukan &amp; terapkan modifier.</summary>
        public static void OnLevelSetup(int level, Arena arena, SlingshotController slingshot)
        {
            _currentLevel = level;
            _arena = arena;
            _slingshot = slingshot;

            ClearSpawned();
            ResetPhysics();

            if (_arena != null)
            {
                if (_baseArenaRadius < 0f) _baseArenaRadius = _arena.Radius;
                _arena.SetRadius(_baseArenaRadius);   // reset Garis Kapur
            }

            bool boss = IsBossLevelFor(level);
#if UNITY_EDITOR
            // Testing: menu Sentils > Debug > Paksa Boss Modifier -> modifier dipaksa di semua level
            var paksa = (BossModifier)UnityEditor.EditorPrefs.GetInt(DebugPrefKey, 0);
            if (paksa != BossModifier.None) { SetModifier(paksa); return; }
#endif
            SetModifier(boss ? SelectRandom() : BossModifier.None);
        }

        /// <summary>Dipanggil tiap kali pemain menyelesaikan 1 tembakan (setelah scoring).</summary>
        public static void OnShotCompleted()
        {
            if (_currentModifier != BossModifier.LingkaranMembesar) return;
            if (_arena == null) return;

            // diameter Garis Kapur +15%  ->  radius (jari-jari) x1.15.
            _arena.SetRadius(_arena.Radius * CircleGrowthPerShot);
        }

        /// <summary>True kalau skor level terkunci (0). Kelereng Raja masih di dalam lingkaran.</summary>
        public static bool ScoreLocked
        {
            get
            {
                if (_currentModifier != BossModifier.KelerengRaja) return false;
                if (_kelerengRaja == null) return false;                 // sudah keluar / hilang
                if (_kelerengRaja.IsKnockedOut) return false;            // sudah dihitung keluar
                if (_arena != null && _arena.IsOutside(_kelerengRaja.transform.position)) return false;
                return true;                                             // masih di dalam lingkaran -> skor 0
            }
        }

        /// <summary>Terapkan kunci skor: 0 kalau <see cref="ScoreLocked"/>, selain itu nilai apa adanya.</summary>
        public static int ApplyScoreLock(int rawScore) => ScoreLocked ? 0 : rawScore;

        // ---------------- Pilih modifier ----------------
        static BossModifier SelectRandom()
        {
            int n = AllModifiers.Length;
            BossModifier pick = AllModifiers[UnityEngine.Random.Range(0, n)];
            // hindari mengulang modifier sama dua boss beruntun kalau ada pilihan lain
            if (n > 1 && pick == _lastModifier)
                pick = AllModifiers[(Array.IndexOf(AllModifiers, pick) + UnityEngine.Random.Range(1, n)) % n];
            return pick;
        }

        static void SetModifier(BossModifier modifier)
        {
            _currentModifier = modifier;
            _lastModifier = modifier;

            ResetPhysics();   // mulai netral lalu terapkan efek

            switch (modifier)
            {
                case BossModifier.AnginPutingBeliung:
                    _windAcceleration = WindStrength;
                    break;

                case BossModifier.TanahBecekHabisHujan:
                    MarblePhysics.SetLinearDragMultiplier(MuddyDragMultiplier);
                    break;

                case BossModifier.LantaiKeramikLicin:
                    MarblePhysics.SetFrictionMultiplier(SlipperyFrictionMultiplier);
                    break;

                case BossModifier.KelerengRaja:
                    SpawnKelerengRaja();
                    break;

                case BossModifier.LingkaranMembesar:
                    // pertumbuhan Garis Kapur di OnShotCompleted; tidak ada efek awal.
                    break;

                case BossModifier.BatuPenghalangTengah:
                    SpawnObstacles();
                    break;
            }

            Debug.Log($"[BossModifier] Level {_currentLevel}: {modifier}");
            OnModifierChanged?.Invoke(modifier);
        }

        // ---------------- Fisika ----------------
        static void ResetPhysics()
        {
            _windAcceleration = 0f;
            MarblePhysics.SetLinearDragMultiplier(1f);
            MarblePhysics.SetFrictionMultiplier(1f);
        }

        // ---------------- Spawn / cleanup ----------------
        static void ClearSpawned()
        {
            foreach (var go in _spawned)
                if (go != null) UnityEngine.Object.Destroy(go);
            _spawned.Clear();
            _kelerengRaja = null;
        }

        static Marble FindTemplateTarget()
        {
            foreach (var m in UnityEngine.Object.FindObjectsByType<Marble>())
                if (m != null && m.IsTarget && !m.IsKnockedOut && !_spawned.Contains(m.gameObject))
                    return m;
            return null;
        }

        static void SpawnKelerengRaja()
        {
            if (_arena == null) return;
            var template = FindTemplateTarget();
            if (template == null)
            {
                Debug.LogWarning("[BossModifier] KelerengRaja: tidak ada target template.");
                return;
            }

            var go = UnityEngine.Object.Instantiate(template.gameObject);
            go.name = "Kelereng Raja (Boss Titan)";
            go.SetActive(true);

            var marble = go.GetComponent<Marble>();
            marble.IsTarget = true;
            marble.IsKnockedOut = false;

            float baseScale = Mathf.Max(0.01f, template.transform.localScale.x);
            go.transform.localScale = template.transform.localScale * KelerengRajaScale;

            Vector3 pos = _arena.Center;
            pos.y = 0.5f * KelerengRajaScale * baseScale + 0.1f;
            go.transform.position = pos;

            var rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.mass = (template.Body != null ? template.Body.mass : 1f) * KelerengRajaMassMultiplier;
                rb.linearDamping = MarblePhysics.EffectiveLinearDamping;
                if (rb.collisionDetectionMode == CollisionDetectionMode.Discrete)
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            _kelerengRaja = marble;
            _spawned.Add(go);
        }

        static void SpawnObstacles()
        {
            if (_arena == null) return;

            float frontOffset = -_arena.Radius * 0.45f;   // sisi depan -> blokir tembak langsung
            float spacing = _arena.Radius * 0.4f;

            for (int i = 0; i < ObstacleCount; i++)
            {
                float side = (i == 0 ? -1f : 1f);
                Vector3 pos = _arena.Center + new Vector3(side * spacing, 0.5f, frontOffset);

                // Ada model FBX -> pakai batu asli; kalau tidak -> kubus polos
                var block = ObstaclePrefab != null ? SpawnBatu(pos, i) : null;
                if (block == null)
                {
                    block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    block.transform.position = pos;
                    block.transform.localScale = Vector3.one;
                    var col = block.GetComponent<Collider>();
                    if (col != null) col.sharedMaterial = MarblePhysics.Sand;
                }
                block.name = "Batu Penghalang " + (i + 1);

                _spawned.Add(block);
            }
        }

        // Batu FBX -> diperkecil, diputar acak, dasarnya menempel lantai, collider mengikuti bentuk batu
        static GameObject SpawnBatu(Vector3 pos, int index)
        {
            var go = UnityEngine.Object.Instantiate(ObstaclePrefab);
            go.transform.position = new Vector3(pos.x, 0f, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, index * 137f + UnityEngine.Random.Range(-20f, 20f), 0f) * go.transform.rotation;
            go.transform.localScale *= ObstacleScale;

            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                go.transform.position += Vector3.up * (-b.min.y - 0.05f);   // sedikit tenggelam supaya tidak melayang
            }

            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                mc.sharedMaterial = MarblePhysics.Sand;
            }
            return go;
        }
    }
}
