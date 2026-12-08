using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace DepotUI
{
    public sealed class DepotUIDemo : MonoBehaviour
    {
        public DepotUIFlow flow;
        [Range(0, 100)] public int sampleScore = 86;
        [Min(0)] public int remainingParcels = 12;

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
#if ENABLE_INPUT_SYSTEM
            bool pressed = Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame;
#else
            bool pressed = Input.GetKeyDown(KeyCode.F8);
#endif
            if (pressed && flow.inventory.gameObject.activeSelf) PreviewResult();
        }
        [ContextMenu("预览结算")]
        public void PreviewResult() { if (Application.isPlaying) flow.ShowResult(sampleScore); }
    }
}
