using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Pengaturan fisika kelereng bersama. Semua kelereng dan ALAS dianggap
    /// bertekstur PASIR: gesekan tinggi (tidak licin), tidak memantul, dan ada
    /// "hambatan guling" (rolling resistance) supaya bola bulat tidak
    /// meluncur/menggelinding terus menerus.
    ///
    /// Catatan Unity: PhysX tidak punya rolling friction bawaan. Bola bulat di
    /// lantai datar dengan gesekan biasa akan terus menggelinding selamanya,
    /// jadi hambatan guling ditambahkan manual di <see cref="ApplyRollingResistance"/>
    /// dan diperkuat sedikit dengan angular damping.
    /// </summary>
    public static class MarblePhysics
    {
        // Damping
        public const float LinearDamping = 0.05f;    // hambatan gerak lurus (kecil; pasir sudah via rolling resistance)
        public const float AngularDamping = 0.35f;   // hambatan putar (pengali Drag per kelereng)

        // Gesekan kelereng
        public const float MarbleStaticFriction = 1.0f;   // kelereng tidak licin
        public const float MarbleDynamicFriction = 0.9f;

        // Gesekan alas pasir
        public const float GroundStaticFriction = 1.0f;
        public const float GroundDynamicFriction = 1.0f;
        public const float GroundBounciness = 0.02f;      // pasir tidak memantul

        // Hambatan guling ala pasir.
        // Koefisien rolling resistance. Gaya = k * m * g berlawanan arah gerak.
        // Bola kelereng di pasir ~0.1-0.3; dipilih tengah supaya tidak berhenti kaku.
        public const float BaseRollingResistance = 0.18f;
        /// <summary>Koefisien rolling resistance efektif (dipengaruhi pengali gesekan boss).</summary>
        public static float RollingResistance { get; private set; } = BaseRollingResistance;

        // -------- Boss Modifier: pengali global (lihat BossModifierSystem) --------
        /// <summary>Pengali linear drag. Tanah Becek Habis Hujan = 2x.</summary>
        public static float LinearDragMultiplier { get; private set; } = 1f;
        /// <summary>Pengali gesekan lantai &amp; kelereng. Lantai Keramik Licin = 0.4x.</summary>
        public static float FrictionMultiplier { get; private set; } = 1f;

        /// <summary>Linear damping efektif = base * pengali boss.</summary>
        public static float EffectiveLinearDamping => LinearDamping * LinearDragMultiplier;

        // Gesekan efektif setelah pengali boss.
        public static float EffectiveMarbleStaticFriction => MarbleStaticFriction * FrictionMultiplier;
        public static float EffectiveMarbleDynamicFriction => MarbleDynamicFriction * FrictionMultiplier;
        public static float EffectiveGroundStaticFriction => GroundStaticFriction * FrictionMultiplier;
        public static float EffectiveGroundDynamicFriction => GroundDynamicFriction * FrictionMultiplier;

        /// <summary>Set pengali linear drag &amp; perbarui rigidbody yang sudah ada.</summary>
        public static void SetLinearDragMultiplier(float multiplier)
        {
            LinearDragMultiplier = Mathf.Max(0f, multiplier);
            RefreshDrag();
        }

        /// <summary>Set pengali gesekan &amp; perbarui material fisika yang sudah dibuat.</summary>
        public static void SetFrictionMultiplier(float multiplier)
        {
            FrictionMultiplier = Mathf.Max(0f, multiplier);
            RollingResistance = BaseRollingResistance * FrictionMultiplier;   // lantai licin -> hambatan guling juga turun
            RebuildMaterials();
        }

        /// <summary>Terapkan ulang linear damping ke semua kelereng aktif.</summary>
        public static void RefreshDrag()
        {
            float d = EffectiveLinearDamping;
            foreach (var m in Sentils.Gameplay.Marble.All)
                if (m != null && m.Body != null && !m.Body.isKinematic) m.Body.linearDamping = d;

            foreach (var shot in UnityEngine.Object.FindObjectsByType<ShotMarble>())
                if (shot != null && shot.Body != null && !shot.Body.isKinematic) shot.Body.linearDamping = d;
        }

        static PhysicsMaterial _sand;
        static PhysicsMaterial _marble;

        /// <summary>Material fisika "pasir" untuk ALAS (lantai/dinding arena).</summary>
        public static PhysicsMaterial Sand
        {
            get
            {
                if (_sand == null)
                {
                    _sand = new PhysicsMaterial("Sand_Ground")
                    {
                        staticFriction = EffectiveGroundStaticFriction,
                        dynamicFriction = EffectiveGroundDynamicFriction,
                        bounciness = GroundBounciness,
                        frictionCombine = PhysicsMaterialCombine.Maximum,
                        bounceCombine = PhysicsMaterialCombine.Minimum
                    };
                }
                return _sand;
            }
        }

        /// <summary>Material fisika kelereng generik (tanpa variasi per jenis) untuk target.</summary>
        public static PhysicsMaterial Marble
        {
            get
            {
                if (_marble == null)
                {
                    _marble = new PhysicsMaterial("Marble_Grip")
                    {
                        staticFriction = EffectiveMarbleStaticFriction,
                        dynamicFriction = EffectiveMarbleDynamicFriction,
                        bounciness = 0f,   // target sebelumnya tidak memantul (material kosong)
                        frictionCombine = PhysicsMaterialCombine.Maximum,
                        bounceCombine = PhysicsMaterialCombine.Average
                    };
                }
                return _marble;
            }
        }

        /// <summary>Terapkan damping + gesekan kelereng ke rigidbody.</summary>
        public static void Apply(Rigidbody rb, Collider col, float angularDampingScale = 1f)
        {
            if (rb != null)
            {
                rb.linearDamping = EffectiveLinearDamping;
                rb.angularDamping = AngularDamping * angularDampingScale;
            }
            if (col != null && col.sharedMaterial == null) col.sharedMaterial = Marble;
        }

        /// <summary>
        /// Hambatan guling ala pasir: selama kelereng menyentuh alas, kasih gaya
        /// berlawanan arah gerak horizontal supaya tidak menggelinding terus.
        /// Dibatasi supaya tidak mendorong kelereng ke arah sebaliknya.
        /// </summary>
        public static void ApplyRollingResistance(Rigidbody rb, bool grounded)
        {
            if (rb == null || !grounded || rb.isKinematic) return;

            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            float speed = v.magnitude;
            if (speed < 0.0001f) return;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float force = RollingResistance * rb.mass * gravity;             // k * m * g
            float maxForce = speed * rb.mass / Time.fixedDeltaTime;          // jangan lebih dari yang dibutuhkan untuk berhenti
            rb.AddForce(-v / speed * Mathf.Min(force, maxForce), ForceMode.Force);
        }

        /// <summary>Bangun ulang material fisika &amp; perbarui nilainya sesuai pengali saat ini.</summary>
        public static void RebuildMaterials()
        {
            // paksa buat
            var s = Sand;
            var m = Marble;

            // nilai efektif
            s.staticFriction = EffectiveGroundStaticFriction;
            s.dynamicFriction = EffectiveGroundDynamicFriction;
            m.staticFriction = EffectiveMarbleStaticFriction;
            m.dynamicFriction = EffectiveMarbleDynamicFriction;

            MarbleDatabase.RefreshMaterials();
        }
    }
}
