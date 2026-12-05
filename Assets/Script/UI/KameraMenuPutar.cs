using UnityEngine;

namespace Sentils.UI
{
    // Kamera Main Menu mengayun pelan kiri-kanan mengitari arena (bagian depan tidak berpagar, jadi tidak muter penuh)
    public class KameraMenuPutar : MonoBehaviour
    {
        public Vector3 pusat = Vector3.zero;
        public float jarak = 13f;
        public float tinggi = 5.5f;
        public float lihatTinggi = 0.3f;
        public float lebarAyun = 35f;     // derajat ke kiri & kanan
        public float kecepatan = 0.05f;   // ayunan per detik (1 bolak-balik = 20 detik)
        public float ayunTinggi = 0.4f;   // naik-turun pelan

        float _awal;

        void Start() => _awal = transform.eulerAngles.y + 180f;

        void LateUpdate()
        {
            float sudut = _awal + Mathf.Sin(Time.unscaledTime * kecepatan * Mathf.PI * 2f) * lebarAyun;
            float rad = sudut * Mathf.Deg2Rad;
            float y = tinggi + Mathf.Sin(Time.unscaledTime * 0.3f) * ayunTinggi;
            transform.position = pusat + new Vector3(Mathf.Sin(rad) * jarak, y, Mathf.Cos(rad) * jarak);
            transform.LookAt(pusat + Vector3.up * lihatTinggi);
        }
    }
}
