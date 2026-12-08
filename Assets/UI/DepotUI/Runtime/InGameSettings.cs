using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DepotUI
{
    public sealed class InGameSettings : MonoBehaviour
    {
        public GameObject menu, volumePage, guideIndex;
        public Button resume, volumeButton, guideButton, home;
        public Button volumeBack, guideBack, controls, rules;
        public Slider volume;
        public Text percentage;
        public UnityEvent resumeRequested = new UnityEvent();
        public UnityEvent homeRequested = new UnityEvent();
        public UnityEvent controlsRequested = new UnityEvent();
        public UnityEvent rulesRequested = new UnityEvent();

        void Awake()
        {
            resume.onClick.AddListener(resumeRequested.Invoke);
            home.onClick.AddListener(homeRequested.Invoke);
            volumeButton.onClick.AddListener(ShowVolume);
            guideButton.onClick.AddListener(ShowGuideIndex);
            volumeBack.onClick.AddListener(ShowMenu);
            guideBack.onClick.AddListener(ShowMenu);
            controls.onClick.AddListener(controlsRequested.Invoke);
            rules.onClick.AddListener(rulesRequested.Invoke);
            volume.onValueChanged.AddListener(value => DepotVolume.Change(value, percentage));
        }

        void Display(GameObject page)
        {
            menu.SetActive(page == menu);
            volumePage.SetActive(page == volumePage);
            guideIndex.SetActive(page == guideIndex);
        }
        public void ShowMenu() => Display(menu);
        public void ShowGuideIndex() => Display(guideIndex);
        public void ShowVolume()
        {
            Display(volumePage);
            DepotVolume.Refresh(volume, percentage);
        }
        public void Back()
        {
            if (menu.activeSelf) resumeRequested.Invoke();
            else ShowMenu();
        }
        void OnDisable() => PlayerPrefs.Save();
    }
}

