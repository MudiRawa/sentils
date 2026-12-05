using Sentils.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sentils.UI
{
    // Main Menu -> Bermain (ke Gameplay) | Pengaturan (volume & layar penuh) | Keluar
    public class MainMenuController : MonoBehaviour
    {
        const string KeyVolume = "Sentils.Volume";

        [SerializeField] string gameplayScene = "Gameplay";

        GameObject _pengaturan;
        Slider _volume;
        TMP_Text _labelLayar;

        void Start()
        {
            // volume tersimpan -> berlaku juga di Gameplay (AudioListener global)
            AudioListener.volume = PlayerPrefs.GetFloat(KeyVolume, 1f);

            var p = transform.Find("Panel_Pengaturan");
            if (p != null)
            {
                _pengaturan = p.gameObject;
                _volume = p.GetComponentInChildren<Slider>(true);
                _labelLayar = p.Find("Kartu/Tombol_LayarPenuh/Label")?.GetComponent<TMP_Text>();
                if (_volume != null)
                {
                    _volume.SetValueWithoutNotify(AudioListener.volume);
                    _volume.onValueChanged.AddListener(AturVolume);
                }
                _pengaturan.SetActive(false);
            }
            UpdateLabelLayar();
        }

        // Tombol BERMAIN -> progres direset -> masuk Gameplay level 1
        public void Mulai()
        {
            Time.timeScale = 1f;
            PlayerProgress.Reset();
            SceneManager.LoadScene(gameplayScene);
        }

        // Tombol PENGATURAN -> buka/tutup panel
        public void BukaPengaturan() { if (_pengaturan != null) _pengaturan.SetActive(true); }
        public void TutupPengaturan()
        {
            if (_pengaturan != null) _pengaturan.SetActive(false);
            PlayerPrefs.Save();
        }

        public void AturVolume(float v)
        {
            AudioListener.volume = v;
            PlayerPrefs.SetFloat(KeyVolume, v);
        }

        public void GantiLayarPenuh()
        {
            Screen.fullScreen = !Screen.fullScreen;
            Invoke(nameof(UpdateLabelLayar), 0.1f);   // status layar berubah setelah 1 frame
        }

        void UpdateLabelLayar()
        {
            if (_labelLayar != null) _labelLayar.text = "LAYAR PENUH: " + (Screen.fullScreen ? "YA" : "TIDAK");
        }

        // Tombol KELUAR -> tutup game (di Editor: stop Play)
        public void Keluar()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
