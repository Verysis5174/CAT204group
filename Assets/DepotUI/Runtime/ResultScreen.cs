using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace DepotUI
{
    public sealed class ResultScreen : MonoBehaviour
    {
        private static readonly int[] StarThresholds = { 30, 60, 100 };
        public Text score;
        public Image scoreBar;
        public Image[] earnedStars;
        public Button returnHome;
        public UnityEvent homeRequested = new UnityEvent();

        private Vector3[] starScales;
        private Coroutine reveal;

        void Awake()
        {
            returnHome.onClick.AddListener(homeRequested.Invoke);
            starScales = new Vector3[earnedStars == null ? 0 : earnedStars.Length];
            for (int i = 0; i < starScales.Length; i++)
                starScales[i] = earnedStars[i].rectTransform.localScale;
        }

        public static int GetStarRating(float points)
        {
            int rating = 0;
            while (rating < StarThresholds.Length && points >= StarThresholds[rating])
                rating++;
            return rating;
        }

        public void SetScore(int value)
        {
            if (reveal != null)
                StopCoroutine(reveal);
            reveal = StartCoroutine(RevealScore(Mathf.Clamp(value, 0, 100)));
        }

        private IEnumerator RevealScore(int finalScore)
        {
            const float growthSeconds = 1.4f;
            const float pulseSeconds = 0.28f;
            var litAt = new float[starScales.Length];
            for (int i = 0; i < litAt.Length; i++)
            {
                litAt[i] = -1f;
                earnedStars[i].enabled = false;
                earnedStars[i].rectTransform.localScale = starScales[i];
            }

            float elapsed = 0f;
            do
            {
                float points = finalScore * Mathf.Clamp01(elapsed / growthSeconds);
                int displayed = Mathf.FloorToInt(points);
                score.text = displayed.ToString();
                scoreBar.fillAmount = points / 100f;
                int rating = GetStarRating(points);
                for (int i = 0; i < litAt.Length && i < rating; i++)
                {
                    if (litAt[i] < 0f)
                    {
                        litAt[i] = elapsed;
                        earnedStars[i].enabled = true;
                    }

                    float pulse = Mathf.Clamp01((elapsed - litAt[i]) / pulseSeconds);
                    earnedStars[i].rectTransform.localScale =
                        starScales[i] * (1f + 0.26f * Mathf.Sin(Mathf.PI * pulse));
                }

                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            while (elapsed < growthSeconds + pulseSeconds);

            score.text = finalScore.ToString();
            scoreBar.fillAmount = finalScore / 100f;
            int finalRating = GetStarRating(finalScore);
            for (int i = 0; i < litAt.Length; i++)
            {
                earnedStars[i].enabled = i < finalRating;
                earnedStars[i].rectTransform.localScale = starScales[i];
            }
            reveal = null;
        }

        private void OnDisable()
        {
            if (reveal != null)
            {
                StopCoroutine(reveal);
                reveal = null;
            }
        }
    }
}
