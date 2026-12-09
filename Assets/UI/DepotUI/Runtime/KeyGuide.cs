using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DepotUI
{
    public sealed class KeyGuide : MonoBehaviour
    {
        public GameObject full, compact;
        public Button confirm, expand;
        public UnityEvent confirmed = new UnityEvent();
        public UnityEvent opened = new UnityEvent();

        void Awake()
        {
            confirm.onClick.AddListener(Collapse);
            expand.onClick.AddListener(ShowFull);
        }

        public void SetExpanded(bool visible)
        {
            full.SetActive(visible);
            compact.SetActive(!visible);
        }

        public void ShowFull()
        {
            SetExpanded(true);
            opened.Invoke();
        }

        public void Collapse()
        {
            SetExpanded(false);
            confirmed.Invoke();
        }
    }
}

