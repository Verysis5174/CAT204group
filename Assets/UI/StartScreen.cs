using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DepotUI
{
    public sealed class StartScreen : MonoBehaviour
    {
        public GameObject home, levels, settings;
        public Button chooseLevel, openSettings, firstLevel, backFromLevels, backFromSettings;
        public Slider volume;
        public Text percentage;
        public UnityEvent firstLevelRequested = new UnityEvent();
        const string VolumeKey = "DepotUI.MasterVolume";

        void Awake()
        {
            chooseLevel.onClick.AddListener(() => Display(levels));
            openSettings.onClick.AddListener(() => Display(settings));
            backFromLevels.onClick.AddListener(ShowHome);
            backFromSettings.onClick.AddListener(ShowHome);
            firstLevel.onClick.AddListener(firstLevelRequested.Invoke);
            volume.onValueChanged.AddListener(SetVolume);
            float saved = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, AudioListener.volume));
            volume.SetValueWithoutNotify(saved);
            ApplyVolume(saved);
        }

        void ApplyVolume(float value)
        {
            AudioListener.volume = value;
            percentage.text = Mathf.RoundToInt(value * 100f) + "%";
        }
        void SetVolume(float value)
        {
            ApplyVolume(value);
            PlayerPrefs.SetFloat(VolumeKey, value);
        }
        void OnDisable() { PlayerPrefs.Save(); }
        void Display(GameObject target)
        {
            home.SetActive(target == home);
            levels.SetActive(target == levels);
            settings.SetActive(target == settings);
            if (target != settings) PlayerPrefs.Save();
        }
        public void ShowHome() { Display(home); }
    }
}
