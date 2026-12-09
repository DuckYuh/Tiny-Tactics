
using UnityEngine;
using UnityEngine.UI;
using TinyTactics.Audio;

namespace TinyTactics.UI
{
    /// <summary>
    /// Quản lý giao diện Settings:
    /// - Chuyển đổi tab Sound / Keybind.
    /// - Điều chỉnh âm thanh.
    /// - Điều chỉnh chế độ toàn màn hình.
    /// </summary>
    public sealed class SettingsController : MonoBehaviour
    {
        public enum SettingsTab
        {
            Sound,
            Keybind
        }

        [Header("Tab Buttons")]
        [SerializeField] private Button soundTabButton;
        [SerializeField] private Button keybindTabButton;

        [Header("Tab Contents")]
        [SerializeField] private GameObject soundContent;
        [SerializeField] private GameObject keybindContent;

        [Header("Audio Settings")]
        [SerializeField] private Slider masterSlider;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;

        [Header("Display Settings")]
        [SerializeField] private Toggle fullscreenToggle;

        private const string FullscreenKey = "Fullscreen";

        private SettingsTab _currentTab;

        private void OnEnable()
        {
            soundTabButton.onClick.AddListener(ShowSoundTab);
            keybindTabButton.onClick.AddListener(ShowKeybindTab);

            masterSlider.onValueChanged.AddListener(OnMasterChanged);
            musicSlider.onValueChanged.AddListener(OnMusicChanged);
            sfxSlider.onValueChanged.AddListener(OnSFXChanged);
            fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);

            LoadSettings();
            ShowSoundTab();
        }

        private void OnDisable()
        {
            soundTabButton.onClick.RemoveListener(ShowSoundTab);
            keybindTabButton.onClick.RemoveListener(ShowKeybindTab);

            masterSlider.onValueChanged.RemoveListener(OnMasterChanged);
            musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
            sfxSlider.onValueChanged.RemoveListener(OnSFXChanged);
            fullscreenToggle.onValueChanged.RemoveListener(OnFullscreenChanged);

            PlayerPrefs.Save();
        }

        /// <summary>
        /// Hiển thị tab Sound.
        /// </summary>
        public void ShowSoundTab()
        {
            SwitchTab(SettingsTab.Sound);
        }

        /// <summary>
        /// Hiển thị tab Keybind.
        /// </summary>
        public void ShowKeybindTab()
        {
            SwitchTab(SettingsTab.Keybind);
        }

        private void SwitchTab(SettingsTab tab)
        {
            _currentTab = tab;

            bool showSound = tab == SettingsTab.Sound;

            soundContent.SetActive(showSound);
            keybindContent.SetActive(!showSound);

            // Đánh dấu tab đang được chọn.
            soundTabButton.interactable = !showSound;
            keybindTabButton.interactable = showSound;
        }

        private void LoadSettings()
        {
            AudioManager audio = AudioManager.Instance;

            if (audio != null)
            {
                masterSlider.SetValueWithoutNotify(
                    audio.GetMasterVolume());

                musicSlider.SetValueWithoutNotify(
                    audio.GetMusicVolume());

                sfxSlider.SetValueWithoutNotify(
                    audio.GetSFXVolume());
            }

            bool fullscreen = PlayerPrefs.GetInt(
                FullscreenKey,
                Screen.fullScreen ? 1 : 0
            ) == 1;

            fullscreenToggle.SetIsOnWithoutNotify(fullscreen);
            Screen.fullScreen = fullscreen;
        }

        private void OnMasterChanged(float value)
        {
            AudioManager.Instance?.SetMasterVolume(value);
        }

        private void OnMusicChanged(float value)
        {
            AudioManager.Instance?.SetMusicVolume(value);
        }

        private void OnSFXChanged(float value)
        {
            AudioManager.Instance?.SetSFXVolume(value);
        }

        private void OnFullscreenChanged(bool enabled)
        {
            Screen.fullScreen = enabled;

            PlayerPrefs.SetInt(
                FullscreenKey,
                enabled ? 1 : 0
            );

            PlayerPrefs.Save();
        }
    }
}
