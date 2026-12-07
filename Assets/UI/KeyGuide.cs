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
        void Awake()
        {
            confirm.onClick.AddListener(Collapse);
            expand.onClick.AddListener(ShowFull);
        }
        public void ShowFull()
        {
            full.SetActive(true);
            compact.SetActive(false);
        }
        public void Collapse()
        {
            full.SetActive(false);
            compact.SetActive(true);
            confirmed.Invoke();
        }
    }
}
