using System.Collections.Generic;
using Sentils.VFXJuice;
using UnityEngine;

namespace Sentils.Gameplay
{
    // Ada di SEMUA kelereng (target dan tembak): penanda, daftar kelereng, dan efek umum
    // (pantul dinding, benturan, target jatuh). Perilaku khusus tiap jenis ada di MarbleAbility.cs.
    public class Marble : MonoBehaviour
    {
        public bool IsTarget;
        public bool IsKnockedOut;

        // Diisi MarbleAbility
        public bool IgnoresWind;            // true = kebal angin (Mata Kucing)
        public bool SuppressDefaultHitVfx;  // true = efek benturan biasa dimatikan (Gotri Besi)

        // Semua kelereng aktif, dipakai Magnet untuk mencari target
        public static readonly List<Marble> All = new List<Marble>();
        public Rigidbody Body { get; private set; }

        const float MinImpactSpeed = 1.5f;   // benturan lebih pelan tidak diberi efek
        bool _outsideFxPlayed;

        void Awake() { Body = GetComponent<Rigidbody>(); }

        // Pengaman: kelereng yang tembus lantai di dalam arena dikembalikan ke atas lantai
        void FixedUpdate()
        {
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
            if (c.GetContact(0).normal.y > 0.7f) KillHop();
        }
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        // Target keluar arena -> mainkan efek di tepi arena (skor tetap dihitung GameManager)
        void Update()
        {
            if (!IsTarget || _outsideFxPlayed) return;

            var gm = GameManager.Instance;
            if (gm == null || gm.Arena == null || !gm.Arena.IsOutside(transform.position)) return;

            _outsideFxPlayed = true;

            Vector3 flat = transform.position - gm.Arena.Center;
            flat.y = 0f;
            Vector3 dir = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.right;
            Vector3 edge = gm.Arena.Center + dir * gm.Arena.Radius + Vector3.up * 0.5f;

            VFXDirector.PlayTargetKnockout(edge);
            if (MarbleAbility.CurrentShotType == MarbleType.Sultan)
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
            if (SuppressDefaultHitVfx || other.SuppressDefaultHitVfx) return;

            VFXDirector.PlayMarbleHit(cp.point, speed);
        }
    }
}
