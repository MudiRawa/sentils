using System.Collections;
using System.Collections.Generic;
using Sentils.VFXJuice;
using UnityEngine;

namespace Sentils.Gameplay
{
    // Ada di SEMUA kelereng (target dan tembak): penanda, daftar kelereng, dan efek umum
    // (pantul dinding, benturan, target jatuh). Perilaku kelereng tembak ada di ShotMarble.cs.
    public class Marble : MonoBehaviour
    {
        public bool IsTarget;
        public bool IsKnockedOut;
        // Mult +2 sudah diberikan saat kelereng ini pertama kali keluar arena.
        public bool MultAwarded;

        [Header("Hilang setelah keluar")]
        public float DespawnDelay = 0.8f;   // jeda setelah skor dihitung lalu bola hilang

        // Diisi oleh sistem lama; tidak dipakai kelereng tembak baru
        public bool IgnoresWind;            // true = kebal angin (Mata Kucing)
        public bool SuppressDefaultHitVfx;  // true = efek benturan biasa dimatikan (Gotri Besi)

        // Semua kelereng aktif, dipakai Magnet untuk mencari target
        public static readonly List<Marble> All = new List<Marble>();
        public Rigidbody Body { get; private set; }

        const float MinImpactSpeed = 1.5f;   // benturan lebih pelan tidak diberi efek
        bool _outsideFxPlayed;
        bool _despawning;
        bool _grounded;

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            // Fisika pasir: gesekan tinggi + hambatan guling supaya kelereng tidak meluncur terus-menerus.
            MarblePhysics.Apply(Body, GetComponent<SphereCollider>());
        }

        // Dipanggil GameManager SETELAH skor knockout dihitung, supaya skor tidak hilang.
        public void BeginDespawn()
        {
            if (_despawning) return;
            _despawning = true;
            StartCoroutine(DespawnRoutine());
        }

        IEnumerator DespawnRoutine()
        {
            yield return new WaitForSeconds(Mathf.Max(0.05f, DespawnDelay));
            Destroy(gameObject);
        }

        // Pengaman: kelereng yang tembus lantai di dalam arena dikembalikan ke atas lantai
        void FixedUpdate()
        {
            // Hambatan guling ala pasir supaya kelereng tidak menggelinding terus menerus.
            MarblePhysics.ApplyRollingResistance(Body, _grounded);

            // Catatan: Boss Modifier "Angin Puting Beliung" HANYA mempengaruhi kelereng
            // TEMBAK (ShotMarble/Gaco), BUKAN kelereng target di area. (lihat ShotMarble.FixedUpdate)

            var gm = GameManager.Instance;
            if (gm == null || gm.Arena == null || Body == null) return;

            Vector3 p = Body.position;
            Vector3 flat = p - gm.Arena.Center;
            flat.y = 0f;
            if (p.y < -0.3f && p.y > -3f && flat.magnitude < gm.Arena.Radius - 0.3f)
            {
                p.y = 0.5f;
                Body.position = p;
                Body.linearVelocity = new Vector3(Body.linearVelocity.x, 0f, Body.linearVelocity.z);
            }
        }

        // Kena lantai: buang pantulan ke atas supaya kelereng tidak lompat-lompat
        void KillHop()
        {
            Vector3 v = Body.linearVelocity;
            if (v.y > 0f)
            {
                v.y = 0f;
                Body.linearVelocity = v;
            }
        }

        void OnCollisionStay(Collision c)
        {
            if (c.GetContact(0).normal.y > 0.7f)
            {
                _grounded = true;
                KillHop();
            }
        }
        void OnCollisionExit(Collision c) { _grounded = false; }
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        // Target keluar arena -> mainkan efek di tepi arena (skor tetap dihitung GameManager)
        void Update()
        {
            if (!IsTarget || _outsideFxPlayed) return;

            var gm = GameManager.Instance;
            if (gm == null || gm.Arena == null || !gm.Arena.IsOutside(transform.position)) return;

            _outsideFxPlayed = true;

            // Mult +2 langsung saat keluar arena supaya angka Mult di HUD ikut berubah.
            gm.NotifyTargetLeftArena(this);

            Vector3 flat = transform.position - gm.Arena.Center;
            flat.y = 0f;
            Vector3 dir = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.right;
            Vector3 edge = gm.Arena.Center + dir * gm.Arena.Radius + Vector3.up * 0.5f;

            VFXDirector.PlayTargetKnockout(edge);
            if (ShotMarble.CurrentShotType == MarbleType.Sultan)
                VFXDirector.PlaySultanKnockout(edge);   // semburan koin
        }

        // Efek pantul dinding dan benturan antar kelereng
        void OnCollisionEnter(Collision c)
        {
            ContactPoint cp = c.GetContact(0);
            if (cp.normal.y > 0.7f)   // lantai
            {
                KillHop();
                return;
            }

            float speed = c.relativeVelocity.magnitude;
            if (speed < MinImpactSpeed) return;

            var other = c.collider.GetComponent<Marble>();
            if (other == null)
            {
                VFXDirector.PlayWallBounce(cp.point, cp.normal, speed);
                return;
            }

            // Dua kelereng = dua panggilan, hanya ID yang lebih besar memainkan efek
            if (GetInstanceID() < other.GetInstanceID()) return;
            var shot = other.GetComponent<ShotMarble>();
            if (SuppressDefaultHitVfx || (shot != null && shot.SuppressDefaultHitVfx)) return;

            VFXDirector.PlayMarbleHit(cp.point, speed);
        }
    }
}
