using System.Collections;
using UnityEngine;

namespace DepotUI
{
    public sealed class BusinessNotice : MonoBehaviour
    {
        [Min(0)] public float displaySeconds = 2.5f;
        Coroutine timer;

        public void Show()
        {
            gameObject.SetActive(true);
            if (timer != null) StopCoroutine(timer);
            timer = displaySeconds > 0f ? StartCoroutine(HideAfterDelay()) : null;
        }

        IEnumerator HideAfterDelay()
        {
            yield return new WaitForSecondsRealtime(displaySeconds);
            Hide();
        }

        public void Hide() => gameObject.SetActive(false);
        void OnDisable() { timer = null; }
    }
}

