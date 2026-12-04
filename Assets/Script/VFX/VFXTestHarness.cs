using UnityEngine;
using UnityEngine.InputSystem;

namespace Sentils.VFXJuice
{
    /// <summary>
    /// Alat tes: picu setiap VFX dengan keyboard di scene kosong, tanpa menunggu logika game.
    /// Arahkan mouse ke lantai, lalu tekan tombol (daftar di pojok kiri atas layar).
    /// </summary>
    public sealed class VFXTestHarness : MonoBehaviour
    {
        static readonly Plane Floor = new Plane(Vector3.up, 0f); // lantai arena di y = 0

        Camera _cam;
        Transform _dummy, _target;
        GameObject _sultanAura, _hantuAura, _magnetAura, _bekelAura, _mataKucingAura, _magnetBeam;
        bool _wind;

        void Start()
        {
            _cam = Camera.main;

            _dummy = MakeMarble("DummyMarble", Vector3.up * 0.5f);
            _target = MakeMarble("TargetMarble", new Vector3(4f, 0.5f, 0f)); // target diam untuk tes beam

        }

        static Transform MakeMarble(string name, Vector3 position)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere); // diameter 1.0, sesuai kontrak aset
            Destroy(sphere.GetComponent<Collider>());
            sphere.name = name;
            sphere.transform.position = position;
            return sphere.transform;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null || _cam == null) return;

            var ray = _cam.ScreenPointToRay(mouse.position.ReadValue());
            if (!Floor.Raycast(ray, out float t)) return;

            var p = ray.GetPoint(t) + Vector3.up * 0.5f;

            // Kelereng tiruan mengikuti mouse supaya jejak dan medan terlihat bergerak.
            _dummy.position = Vector3.MoveTowards(_dummy.position, p, 20f * Time.deltaTime);

            if (kb.digit1Key.wasPressedThisFrame) VFXDirector.PlayWallBounce(p, Vector3.back, Random.Range(3f, 14f));
            if (kb.digit2Key.wasPressedThisFrame) VFXDirector.PlayMarbleHit(p, Random.Range(2f, 14f));
            if (kb.digit3Key.wasPressedThisFrame) VFXDirector.PlayTargetKnockout(p);
            if (kb.digit4Key.wasPressedThisFrame) VFXDirector.PlayKarbitExplosion(p, 3f);

            if (kb.digit5Key.wasPressedThisFrame) Toggle(ref _sultanAura, MarbleAura.Sultan);
            if (kb.digit6Key.wasPressedThisFrame) Toggle(ref _hantuAura, MarbleAura.Hantu);

            if (kb.digit7Key.wasPressedThisFrame)
            {
                _wind = !_wind;
                if (_wind) VFXDirector.StartAnginPutingBeliung(Vector3.right); // angin ke sisi kanan arena
                else VFXDirector.StopAnginPutingBeliung();
            }

            // Interaksi antar kelereng
            if (kb.digit8Key.wasPressedThisFrame) VFXDirector.PlayRetakSplit(p, Vector3.forward);
            if (kb.digit9Key.wasPressedThisFrame) VFXDirector.PlayHantuPierce(p);
            if (kb.digit0Key.wasPressedThisFrame) VFXDirector.PlayGotriHeavyHit(p, Random.Range(3f, 14f));
            if (kb.qKey.wasPressedThisFrame) VFXDirector.PlaySultanKnockout(p);
            if (kb.wKey.wasPressedThisFrame) Toggle(ref _magnetAura, MarbleAura.Magnet);

            // Bola Bekel & Mata Kucing
            if (kb.rKey.wasPressedThisFrame) Toggle(ref _bekelAura, MarbleAura.BolaBekel);
            if (kb.tKey.wasPressedThisFrame) VFXDirector.PlayBekelBoing(p, Vector3.back, Random.Range(3f, 14f));
            if (kb.yKey.wasPressedThisFrame) Toggle(ref _mataKucingAura, MarbleAura.MataKucing);

            if (kb.eKey.wasPressedThisFrame)
            {
                if (_magnetBeam == null) _magnetBeam = VFXDirector.AttachMagnetBeam(_dummy, _target);
                else
                {
                    VFXDirector.DetachMagnetBeam(_magnetBeam);
                    _magnetBeam = null;
                }
            }
        }

        void Toggle(ref GameObject handle, MarbleAura style)
        {
            if (handle == null) handle = VFXDirector.AttachMarbleAura(_dummy, style);
            else
            {
                VFXDirector.DetachMarbleAura(handle);
                handle = null;
            }
        }

        void OnGUI()
        {
            GUI.Label(new Rect(12, 10, 1000, 24),
                "Mouse ke lantai | 1 Pantul | 2 Benturan | 3 Target Knockout | 4 Ledakan Karbit | 5 Aura Sultan | 6 Aura Hantu | 7 Angin Puting Beliung");
            GUI.Label(new Rect(12, 30, 1000, 24),
                "8 Retak (Belah) | 9 Hantu menembus | 0 Gotri Besi | Q Sultan Knockout | W Aura Magnet | E Magnet Beam");
            GUI.Label(new Rect(12, 50, 1000, 24),
                "R Aura Bola Bekel | T Boing Bola Bekel | Y Aura Mata Kucing");
        }
    }
}
