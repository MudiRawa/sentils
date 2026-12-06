using System.Collections.Generic;
using UnityEngine;

namespace Sentils.Gameplay
{
    /// <summary>
    /// Menata kelereng target secara acak di dalam arena setiap level.
    /// Batasan supaya tidak terlalu menyebar / tumpuk:
    /// - semua titik berada di dalam radius sebaran (bagian dari jari-jari arena),
    /// - jarak antar kelereng mengikuti ukuran masing-masing + celah minimum,
    /// - tidak menimpa Kelereng Raja atau batu penghalang boss.
    /// </summary>
    public static class MarbleLayout
    {
        const int MaxAttempts = 240;

        struct Spot
        {
            public Vector2 Pos;
            public float Radius;

            public Spot(Vector2 pos, float radius)
            {
                Pos = pos;
                Radius = radius;
            }
        }

        /// <param name="spread01">Bagian jari-jari arena yang boleh dipakai (0..1).</param>
        /// <param name="minGap">Celah kosong tambahan antar kelereng (meter).</param>
        public static void Randomize(Arena arena, float spread01, float minGap)
        {
            if (arena == null) return;

            var targets = new List<Marble>();
            foreach (var m in Object.FindObjectsByType<Marble>())
            {
                if (m == null || !m.IsTarget || m.IsKnockedOut) continue;
                if (m == BossModifierSystem.KelerengRaja) continue;   // Raja tetap di tengah
                targets.Add(m);
            }
            if (targets.Count == 0) return;

            Vector3 center = arena.Center;
            float maxSpread = Mathf.Clamp(arena.Radius * Mathf.Clamp01(spread01),
                0.5f, Mathf.Max(0.5f, arena.Radius - 0.9f));

            var blockers = new List<Spot>();
            CollectBlockers(center, blockers);

            var placed = new List<Spot>();
            foreach (var m in targets)
            {
                float radius = RadiusOf(m);
                Vector2 p = FindSpot(maxSpread, radius, placed, blockers, minGap);
                placed.Add(new Spot(p, radius));

                Vector3 pos = new Vector3(center.x + p.x, m.transform.position.y, center.z + p.y);
                var body = m.Body;
                if (body != null)
                {
                    body.position = pos;
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                else
                {
                    m.transform.position = pos;
                }
            }
        }

        static Vector2 FindSpot(float maxSpread, float radius, List<Spot> placed,
            List<Spot> blockers, float gap)
        {
            for (int i = 0; i < MaxAttempts; i++)
            {
                Vector2 p = Random.insideUnitCircle * maxSpread;
                if (Fits(p, radius, placed, blockers, gap)) return p;
            }

            // Cadangan: cincin di dalam batas sebaran supaya tetap dekat tengah.
            for (int ring = 0; ring < 4; ring++)
            {
                float ringRadius = maxSpread * (0.25f + ring * 0.18f);
                int count = 12 + ring * 6;
                int offset = Random.Range(0, count);
                for (int i = 0; i < count; i++)
                {
                    float a = (i + offset) / (float)count * Mathf.PI * 2f;
                    Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ringRadius;
                    if (Fits(p, radius, placed, blockers, gap)) return p;
                }
            }

            return Random.insideUnitCircle * maxSpread;   // terakhir: acak apa adanya
        }

        static bool Fits(Vector2 p, float radius, List<Spot> placed, List<Spot> blockers, float gap)
        {
            foreach (var o in placed)
                if ((p - o.Pos).sqrMagnitude < Mathf.Pow(radius + o.Radius + gap, 2f)) return false;

            foreach (var b in blockers)
                if ((p - b.Pos).sqrMagnitude < Mathf.Pow(radius + b.Radius + gap, 2f)) return false;

            return true;
        }

        static float RadiusOf(Marble m)
        {
            var col = m.GetComponent<SphereCollider>();
            if (col == null) return 0.25f;
            return col.radius * Mathf.Max(0.01f, m.transform.lossyScale.x);
        }

        static void CollectBlockers(Vector3 center, List<Spot> blockers)
        {
            var raja = BossModifierSystem.KelerengRaja;
            if (raja != null)
            {
                Vector3 flat = raja.transform.position - center;
                blockers.Add(new Spot(new Vector2(flat.x, flat.z), RadiusOf(raja)));
            }

            foreach (var go in BossModifierSystem.SpawnedObjects)
            {
                if (go == null || !go.name.StartsWith("Batu Penghalang")) continue;
                var col = go.GetComponentInChildren<Collider>();
                if (col == null) continue;

                Bounds b = col.bounds;
                Vector3 flat = b.center - center;
                float radius = Mathf.Max(b.extents.x, b.extents.z);
                blockers.Add(new Spot(new Vector2(flat.x, flat.z), radius));
            }
        }
    }
}
