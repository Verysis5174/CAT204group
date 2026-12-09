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

        void Awake()
        {
            chooseLevel.onClick.AddListener(() => Display(levels));
            openSettings.onClick.AddListener(() => Display(settings));
            backFromLevels.onClick.AddListener(ShowHome);
            backFromSettings.onClick.AddListener(ShowHome);
            firstLevel.onClick.AddListener(firstLevelRequested.Invoke);
            volume.onValueChanged.AddListener(value => DepotVolume.Change(value, percentage));
            DepotVolume.Refresh(volume, percentage);
        }

        void OnDisable() => PlayerPrefs.Save();

        void Display(GameObject target)
        {
            home.SetActive(target == home);
            levels.SetActive(target == levels);
            settings.SetActive(target == settings);
            if (target == settings) DepotVolume.Refresh(volume, percentage);
            else PlayerPrefs.Save();
        }
        public void ShowHome() => Display(home);
    }
}

