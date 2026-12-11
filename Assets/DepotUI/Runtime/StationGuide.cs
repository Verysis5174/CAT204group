using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace DepotUI
{
    public sealed class StationGuide : MonoBehaviour
    {
        private KeyGuide guide;
        private RuleBook book;
        private BusinessNotice notice;
        private GameObject rulesButton;
        private bool open;
        private InGameSettings settings;
        private ResultScreen result;
        private Text resultDetails;
        private bool returnToSettings;
        private static StationGuide current;
        private System.Action afterReading;
        public static bool IsOpen { get; private set; }

        public static StationGuide Install(GameObject guidePrefab, GameObject bookPrefab, GameObject noticePrefab,
            GameObject settingsPrefab, GameObject resultPrefab)
        {
            if (guidePrefab == null || bookPrefab == null || noticePrefab == null)
                return null;

            var root = new GameObject("Station Guide UI", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);

            var ui = root.AddComponent<StationGuide>();
            ui.guide = Instantiate(guidePrefab, root.transform, false).GetComponent<KeyGuide>();
            ui.book = Instantiate(bookPrefab, root.transform, false).GetComponent<RuleBook>();
            ui.notice = Instantiate(noticePrefab, root.transform, false).GetComponent<BusinessNotice>();
            ui.guide.opened.AddListener(ui.OpenGuide);
            ui.guide.confirmed.AddListener(ui.Close);
            ui.book.finished.AddListener(ui.Close);
            ui.guide.gameObject.SetActive(false);
            ui.book.gameObject.SetActive(false);
            ui.notice.Hide();
            current = ui;
            DepotVolume.ApplySavedVolume();
            if (settingsPrefab != null)
            {
                ui.settings = Instantiate(settingsPrefab, root.transform, false).GetComponent<InGameSettings>();
                ui.settings.resumeRequested.AddListener(ui.Close);
                ui.settings.homeRequested.AddListener(() => SceneManager.LoadScene("MainMenu"));
                ui.settings.controlsRequested.AddListener(() =>
                {
                    ui.returnToSettings = true;
                    ui.OpenGuide();
                });
                ui.settings.rulesRequested.AddListener(() =>
                {
                    ui.returnToSettings = true;
                    ui.OpenRules();
                });
                ui.settings.gameObject.SetActive(false);
            }

            if (resultPrefab != null)
            {
                ui.result = Instantiate(resultPrefab, root.transform, false).GetComponent<ResultScreen>();
                ui.result.homeRequested.AddListener(() => SceneManager.LoadScene("MainMenu"));
                ui.AddResultDetails();
                ui.result.gameObject.SetActive(false);
            }

            ui.AddRulesButton();
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
                button.onClick.AddListener(PlayButtonSound);
            ui.UpdateScorecard();
            return ui;
        }

        private static void PlayButtonSound() => StationAudio.Play("button", 0.22f);

        private void Update()
        {
            if (StationShift.IsClosed || CustomerHelpUI.IsOpen)
                return;
            if (Input.GetKeyDown(KeyCode.F1))
            {
                PlayButtonSound();
                if (open) Close();
                else OpenGuide();
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                PlayButtonSound();
                if (open && settings != null && settings.gameObject.activeSelf)
                    settings.Back();
                else if (open)
                    Close();
                else if (settings != null)
                    OpenSettings(false);
            }
        }

        private void OpenGuide()
        {
            open = IsOpen = true;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (settings != null) settings.gameObject.SetActive(false);
            book.gameObject.SetActive(false);
            guide.gameObject.SetActive(true);
            guide.SetExpanded(true);
            rulesButton.SetActive(true);
        }

        private void Close()
        {
            if (returnToSettings)
            {
                returnToSettings = false;
                OpenSettings(true);
                return;
            }
            if (settings != null) settings.gameObject.SetActive(false);
            open = IsOpen = false;
            guide.gameObject.SetActive(false);
            book.gameObject.SetActive(false);
            rulesButton.SetActive(false);
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            System.Action completed = afterReading;
            afterReading = null;
            completed?.Invoke();
        }

        private void OnDestroy()
        {
            if (!open) return;
            IsOpen = false;
            Time.timeScale = 1f;
        }

        public void ShowBusiness() => notice.Show();

        private void AddRulesButton()
        {
            rulesButton = new GameObject("Station Rules", typeof(RectTransform), typeof(Image), typeof(Button));
            rulesButton.transform.SetParent(transform, false);
            var rect = rulesButton.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.anchoredPosition = new Vector2(0, -38);
            rect.sizeDelta = new Vector2(170, 34);
            rulesButton.GetComponent<Image>().color = new Color(0.83f, 0.48f, 0.24f);
            var text = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(rect, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.text = "Station Rules";
            text.color = Color.black;
            text.raycastTarget = false;
            rulesButton.GetComponent<Button>().onClick.AddListener(() =>
            {
                OpenRules();
            });
            rulesButton.SetActive(false);
        }

        public static bool ReadEmployeeRules(System.Action onClose)
        {
            if (current == null || current.book == null)
                return false;

            current.afterReading = onClose;
            current.open = IsOpen = true;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            current.OpenRules();
            return true;
        }

        private void OpenRules()
        {
            if (settings != null) settings.gameObject.SetActive(false);
            guide.gameObject.SetActive(false);
            rulesButton.SetActive(false);
            book.gameObject.SetActive(true);
            book.ShowPage(0);
        }

        private void OpenSettings(bool showGuideIndex)
        {
            open = IsOpen = true;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            guide.gameObject.SetActive(false);
            book.gameObject.SetActive(false);
            rulesButton.SetActive(false);
            settings.gameObject.SetActive(true);
            if (showGuideIndex) settings.ShowGuideIndex();
            else settings.ShowMenu();
        }

        public static bool ShowResult(int score, string details)
        {
            if (current == null || current.result == null)
                return false;
            current.result.gameObject.SetActive(true);
            current.result.SetScore(score);
            current.resultDetails.text = details;
            StationEffects.StartCelebration(current.result.transform);
            return true;
        }

        private void AddResultDetails()
        {
            var original = (RectTransform)result.returnHome.transform;
            var receipt = (RectTransform)original.parent;
            var clone = Instantiate(result.returnHome, receipt, false);
            clone.name = "Play Again";
            var replayRect = (RectTransform)clone.transform;
            original.sizeDelta = replayRect.sizeDelta = new Vector2(216f, 47f);
            original.anchoredPosition = new Vector2(296f, -466f);
            replayRect.anchoredPosition = new Vector2(528f, -466f);
            clone.onClick = new Button.ButtonClickedEvent();
            clone.onClick.AddListener(() => SceneManager.LoadScene(gameObject.scene.name));
            clone.GetComponentInChildren<Text>(true).text = "Play Again";

            resultDetails = new GameObject("Shift Details", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            resultDetails.transform.SetParent(receipt, false);
            var detailsRect = resultDetails.rectTransform;
            detailsRect.anchorMin = detailsRect.anchorMax = new Vector2(0f, 1f);
            detailsRect.pivot = new Vector2(0f, 1f);
            detailsRect.anchoredPosition = new Vector2(52f, -358f);
            detailsRect.sizeDelta = new Vector2(692f, 42f);
            resultDetails.font = result.score.font;
            resultDetails.fontSize = 16;
            resultDetails.color = result.score.color;
            resultDetails.alignment = TextAnchor.MiddleLeft;
            resultDetails.raycastTarget = false;
        }

        private void UpdateScorecard()
        {
            foreach (Text label in book.scorecard.GetComponentsInChildren<Text>(true))
            {
                switch (label.text.Trim())
                {
                    case "+3": break;
                    case "+5": break;
                    case "+10": label.text = "+5"; break;
                    case "Catch a thief": label.text = "Remove a thief"; break;
                    case "Help a customer": label.text = "Hand over the right parcel"; break;
                    case "Receive a complaint": label.text = "Miss a request for help"; break;
                    case "-5": label.text = "-3 / -4"; break;
                    case "Lose a parcel": label.text = "Thief escapes with a parcel"; break;
                }
            }
        }
    }
}
