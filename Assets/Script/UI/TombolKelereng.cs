using UnityEngine;
using UnityEngine.EventSystems;

namespace Sentils.UI
{
    // Juice tombol kelereng Main Menu: diam -> goyang pelan | hover -> membesar & berputar | klik -> mengecil sesaat
    public class TombolKelereng : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] RectTransform kelereng;     // gambar kelereng (yang berputar)
        [SerializeField] float skalaHover = 1.15f;
        [SerializeField] float putarHover = 180f;    // derajat per detik saat disorot

        bool _hover, _tekan;
        float _skala = 1f, _fase;

        void Awake()
        {
            if (kelereng == null) kelereng = transform.Find("Kelereng") as RectTransform;
            _fase = Random.value * 10f;
        }

        void Update()
        {
            float target = _tekan ? 0.9f : (_hover ? skalaHover : 1f);
            _skala = Mathf.Lerp(_skala, target, Time.unscaledDeltaTime * 14f);
            transform.localScale = Vector3.one * _skala;

            if (kelereng == null) return;
            if (_hover) kelereng.Rotate(0f, 0f, -putarHover * Time.unscaledDeltaTime);
            else
            {
                // diam: goyang kecil seperti kelereng di lantai
                float z = Mathf.Sin((Time.unscaledTime + _fase) * 2f) * 6f;
                kelereng.localRotation = Quaternion.Lerp(kelereng.localRotation, Quaternion.Euler(0f, 0f, z), Time.unscaledDeltaTime * 6f);
            }
        }

        public void OnPointerEnter(PointerEventData e) => _hover = true;
        public void OnPointerExit(PointerEventData e) { _hover = false; _tekan = false; }
        public void OnPointerDown(PointerEventData e) => _tekan = true;
        public void OnPointerUp(PointerEventData e) => _tekan = false;
    }
}
