using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace DepotUI
{
    public sealed class DepotUIDemo : MonoBehaviour
    {
        public DepotUIFlow flow;
        [Range(0, 100)] public int sampleScore = 86;
        [Min(0)] public int remainingParcels = 12;
        public string sampleShelfCode = "10-3";

        void Awake()
        {
            var events = GetComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            if (!events.GetComponent<InputSystemUIInputModule>()) events.gameObject.AddComponent<InputSystemUIInputModule>();
#else
            if (!events.GetComponent<StandaloneInputModule>()) events.gameObject.AddComponent<StandaloneInputModule>();
#endif
            flow.firstLevelRequested.AddListener(() => flow.inventory.SetRemaining(remainingParcels));
        }

        void Update()
        {
            if (!flow.IsPlaying) return;
            if (DepotKeys.DemoNotice) flow.ShowBusinessNotice();
            if (DepotKeys.DemoParcel) flow.backpack.SetParcel(flow.backpack.SelectedSlot, sampleShelfCode);
            if (DepotKeys.DemoResult) PreviewResult();
        }

        [ContextMenu("Preview Result")]
        public void PreviewResult() { if (Application.isPlaying) flow.ShowResult(sampleScore); }
    }
}

