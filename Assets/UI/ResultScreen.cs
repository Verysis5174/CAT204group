using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace DepotUI
{
    public sealed class ResultScreen : MonoBehaviour
    {
        public Text score;
        public Image scoreBar;
        public Button returnHome;
        public UnityEvent homeRequested = new UnityEvent();
        void Awake() { returnHome.onClick.AddListener(homeRequested.Invoke); }
        public void SetScore(int value)
        {
            int bounded = Mathf.Clamp(value, 0, 100);
            score.text = bounded.ToString();
            scoreBar.fillAmount = bounded / 100f;
        }
    }
}
