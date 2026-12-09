using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DepotUI
{
    public sealed class RuleBook : MonoBehaviour
    {
        public GameObject managerMemo, scorecard;
        public Button previous, next, done;
        public UnityEvent finished = new UnityEvent();
        public int Page { get; private set; }

        void Awake()
        {
            previous.onClick.AddListener(() => ShowPage(0));
            next.onClick.AddListener(() => ShowPage(1));
            done.onClick.AddListener(finished.Invoke);
        }

        public void ShowPage(int page)
        {
            Page = Mathf.Clamp(page, 0, 1);
            bool first = Page == 0;
            managerMemo.SetActive(first);
            scorecard.SetActive(!first);
            previous.gameObject.SetActive(!first);
            next.gameObject.SetActive(first);
            done.gameObject.SetActive(!first);
        }
    }
}

