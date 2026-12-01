using System.Collections.Generic;
using Sentils.VFXJuice;
using UnityEngine;

namespace Sentils.Gameplay
{
    // =====================================================================================
    //  Marble: komponen yang ada di SEMUA kelereng (target dan kelereng tembak).
    //
    //  Isinya:
    //    - penanda dasar (IsTarget, IsKnockedOut) dari Rafi
    //    - daftar semua kelereng (All), dipakai Magnet untuk mencari target
    //    - efek umum: pantul dinding, benturan antar kelereng, target jatuh keluar
    //
    //  Perilaku KHUSUS tiap jenis kelereng tembak ada di MarbleAbility.cs.
    // =====================================================================================
    public class Marble : MonoBehaviour
    {
        // ---------------------------------------------------------------------------------
        //  PENANDA (dari Rafi)
        // ---------------------------------------------------------------------------------
        public bool IsTarget;        // true = kelereng sasaran yang harus dijatuhkan
        public bool IsKnockedOut;    // true = sudah dihitung keluar lingkaran oleh GameManager

        // ---------------------------------------------------------------------------------
        //  PENANDA BARU (diisi MarbleAbility)
        // ---------------------------------------------------------------------------------

        // Mata Kucing kebal angin. Sistem angin cukup melewati kelereng yang bernilai true.
        public bool IgnoresWind;

        // Gotri Besi punya efek benturannya sendiri, jadi MarbleHit biasa tidak ikut muncul.
        public bool SuppressDefaultHitVfx;

        // ---------------------------------------------------------------------------------
        //  DAFTAR SEMUA KELERENG
        // ---------------------------------------------------------------------------------

        /// <summary>Semua kelereng yang sedang aktif di scene. Dipakai Magnet untuk mencari target.</summary>
        public static readonly List<Marble> All = new List<Marble>();

        /// <summary>Rigidbody kelereng ini (disimpan supaya tidak GetComponent berulang).</summary>
        public Rigidbody Body { get; private set; }

        const float MinImpactSpeed = 1.5f;   // benturan lebih pelan dari ini tidak diberi efek
        bool _outsideFxPlayed;               // efek jatuh keluar hanya dimainkan sekali

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        // =================================================================================
        //  TARGET JATUH KELUAR
        // =================================================================================

        /// <summary>
        /// Memainkan efek jatuh keluar begitu target melewati tepi arena.
        /// Hanya efek: skor tetap dihitung GameManager setelah semua kelereng berhenti.
        /// </summary>
        void Update()
        {
            if (!IsTarget || _outsideFxPlayed) return;

            var gm = GameManager.Instance;
            if (gm == null || gm.Arena == null || !gm.Arena.IsOutside(transform.position)) return;

            _outsideFxPlayed = true;

            // Efek dimunculkan di tepi arena (titik tempat target keluar), bukan di posisi
            // target yang sudah jatuh jauh di bawah.
            Vector3 flat = transform.position - gm.Arena.Center;
            flat.y = 0f;
            Vector3 dir = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.right;
            Vector3 edge = gm.Arena.Center + dir * gm.Arena.Radius + Vector3.up * 0.5f;

            VFXDirector.PlayTargetKnockout(edge);

            // Tembakan Gundu Sultan: tambah semburan koin
            if (MarbleAbility.CurrentShotType == MarbleType.Sultan)
                VFXDirector.PlaySultanKnockout(edge);
        }

        // =================================================================================
        //  EFEK BENTURAN UMUM
        // =================================================================================

        /// <summary>Efek pantul dinding dan benturan antar kelereng, untuk semua kelereng.</summary>
        void OnCollisionEnter(Collision c)
        {
            float speed = c.relativeVelocity.magnitude;
            if (speed < MinImpactSpeed) return;

            ContactPoint cp = c.GetContact(0);
            if (cp.normal.y > 0.7f) return;   // menyentuh lantai, bukan benturan

            var other = c.collider.GetComponent<Marble>();

            // Menabrak benda non-kelereng (dinding): efek pantul
            if (other == null)
            {
                VFXDirector.PlayWallBounce(cp.point, cp.normal, speed);
                return;
            }

            // Dua kelereng saling menabrak = dua panggilan (satu dari tiap kelereng).
            // Hanya satu yang boleh memainkan efek, jadi yang ID-nya lebih kecil mengalah.
            if (GetInstanceID() < other.GetInstanceID()) return;

            // Gotri Besi memainkan efek benturannya sendiri
            if (SuppressDefaultHitVfx || other.SuppressDefaultHitVfx) return;

            VFXDirector.PlayMarbleHit(cp.point, speed);
        }
    }
}
