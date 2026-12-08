using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace DepotUI
{
    public sealed class ResultScreen : MonoBehaviour
    {
        public Text score;
        public Image scoreBar;
        public Image[] earnedStars;
        public Button returnHome;
        public UnityEvent homeRequested = new UnityEvent();

        void Awake() => returnHome.onClick.AddListener(homeRequested.Invoke);

        public void SetScore(int value)
        {
            int bounded = Mathf.Clamp(value, 0, 100);
            score.text = bounded.ToString();
            scoreBar.fillAmount = bounded / 100f;
            int rating = bounded >= 80 ? 3 : bounded >= 60 ? 2 : bounded >= 40 ? 1 : 0;
            if (earnedStars == null) return;
            for (int i = 0; i < earnedStars.Length; i++)
                earnedStars[i].enabled = i < rating;
        }
    }
}

