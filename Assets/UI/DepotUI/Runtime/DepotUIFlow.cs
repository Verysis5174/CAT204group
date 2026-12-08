using UnityEngine;
using UnityEngine.Events;

namespace DepotUI
{
    public sealed class DepotUIFlow : MonoBehaviour
    {
        enum Screen { Home, IntroControls, IntroRules, Play, QuickControls, Settings, ManualControls, ManualRules, Result }

        [System.Serializable] public class PauseEvent : UnityEvent<bool> { }

        public StartScreen startScreen;
        public ResultScreen resultScreen;
        public KeyGuide guide;
        public InventoryBar inventory;
        public ParcelBackpack backpack;
        public RuleBook rules;
        public InGameSettings settings;
        public BusinessNotice businessNotice;
        public bool readLocalInput = true;
        public UnityEvent firstLevelRequested = new UnityEvent();
        public UnityEvent homeRequested = new UnityEvent();
        public UnityEvent introductionFinished = new UnityEvent();
        public PauseEvent pauseChanged = new PauseEvent();

        Screen current, beforeSettings;
        int savedRulePage;
        public bool IsPlaying => current == Screen.Play;
        public bool SettingsOpen => current == Screen.Settings || current == Screen.ManualControls || current == Screen.ManualRules;

        void Awake()
        {
            startScreen.firstLevelRequested.AddListener(BeginFirstLevel);
            resultScreen.homeRequested.AddListener(ReturnHome);
            guide.confirmed.AddListener(FinishControls);
            guide.opened.AddListener(WhenGuideOpened);
            rules.finished.AddListener(FinishRules);
            settings.resumeRequested.AddListener(Resume);
            settings.homeRequested.AddListener(ReturnHome);
            settings.controlsRequested.AddListener(() => Display(Screen.ManualControls));
            settings.rulesRequested.AddListener(() => OpenRules(Screen.ManualRules));
        }

        void Update()
        {
            if (!readLocalInput) return;
            if (DepotKeys.Settings) ToggleSettings();
            else if (DepotKeys.Guide) ToggleControls();
        }

        void Display(Screen target)
        {
            bool wasPaused = SettingsOpen;
            current = target;
            bool controls = target == Screen.IntroControls || target == Screen.QuickControls || target == Screen.ManualControls;
            bool showRules = target == Screen.IntroRules || target == Screen.ManualRules;
            startScreen.gameObject.SetActive(target == Screen.Home);
            resultScreen.gameObject.SetActive(target == Screen.Result);
            inventory.gameObject.SetActive(IsPlaying);
            backpack.gameObject.SetActive(IsPlaying);
            guide.gameObject.SetActive(IsPlaying || controls);
            guide.SetExpanded(controls);
            rules.gameObject.SetActive(showRules);
            settings.gameObject.SetActive(target == Screen.Settings);
            if (!IsPlaying) businessNotice.Hide();
            if (wasPaused != SettingsOpen) pauseChanged.Invoke(SettingsOpen);
        }

        public void BeginFirstLevel()
        {
            inventory.SelectSlot(0);
            backpack.Clear();
            Display(Screen.IntroControls);
            firstLevelRequested.Invoke();
        }

        void OpenRules(Screen target)
        {
            Display(target);
            rules.ShowPage(0);
        }

        void FinishControls()
        {
            if (current == Screen.IntroControls) OpenRules(Screen.IntroRules);
            else if (current == Screen.ManualControls) ReturnToGuideIndex();
            else if (current == Screen.QuickControls) Display(Screen.Play);
        }

        void FinishRules()
        {
            if (current == Screen.ManualRules) ReturnToGuideIndex();
            else if (current == Screen.IntroRules)
            {
                Display(Screen.Play);
                introductionFinished.Invoke();
            }
        }

        void WhenGuideOpened()
        {
            if (IsPlaying) Display(Screen.QuickControls);
        }

        public void ToggleControls()
        {
            if (IsPlaying) Display(Screen.QuickControls);
            else if (current == Screen.QuickControls) guide.Collapse();
        }

        public void ToggleSettings()
        {
            if (current == Screen.Home || current == Screen.Result) return;
            if (current == Screen.Settings) { settings.Back(); return; }
            if (SettingsOpen) { ReturnToGuideIndex(); return; }
            beforeSettings = current;
            savedRulePage = rules.Page;
            Display(Screen.Settings);
            settings.ShowMenu();
        }

        void ReturnToGuideIndex()
        {
            Display(Screen.Settings);
            settings.ShowGuideIndex();
        }

        public void Resume()
        {
            if (!SettingsOpen) return;
            Display(beforeSettings);
            if (beforeSettings == Screen.IntroRules) rules.ShowPage(savedRulePage);
        }

        public void ShowBusinessNotice() => businessNotice.Show();

        public void ShowResult(int score)
        {
            Display(Screen.Result);
            resultScreen.SetScore(score);
        }

        public void ShowHome()
        {
            Display(Screen.Home);
            startScreen.ShowHome();
        }

        void ReturnHome()
        {
            ShowHome();
            homeRequested.Invoke();
        }
    }
}

