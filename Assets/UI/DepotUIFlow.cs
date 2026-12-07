using UnityEngine;
using UnityEngine.Events;

namespace DepotUI
{
    public sealed class DepotUIFlow : MonoBehaviour
    {
        public StartScreen startScreen;
        public ResultScreen resultScreen;
        public KeyGuide guide;
        public InventoryBar inventory;
        public UnityEvent firstLevelRequested = new UnityEvent();
        public UnityEvent homeRequested = new UnityEvent();

        void Awake()
        {
            startScreen.firstLevelRequested.AddListener(BeginFirstLevel);
            resultScreen.homeRequested.AddListener(ReturnHome);
        }
        public void BeginFirstLevel()
        {
            startScreen.gameObject.SetActive(false);
            resultScreen.gameObject.SetActive(false);
            inventory.gameObject.SetActive(true);
            inventory.SelectSlot(0);
            guide.gameObject.SetActive(true);
            guide.ShowFull();
            firstLevelRequested.Invoke();
        }
        public void ShowResult(int score)
        {
            guide.gameObject.SetActive(false);
            inventory.gameObject.SetActive(false);
            startScreen.gameObject.SetActive(false);
            resultScreen.gameObject.SetActive(true);
            resultScreen.SetScore(score);
        }
        public void ShowHome()
        {
            guide.gameObject.SetActive(false);
            inventory.gameObject.SetActive(false);
            resultScreen.gameObject.SetActive(false);
            startScreen.gameObject.SetActive(true);
            startScreen.ShowHome();
        }
        void ReturnHome()
        {
            ShowHome();
            homeRequested.Invoke();
        }
    }
}
