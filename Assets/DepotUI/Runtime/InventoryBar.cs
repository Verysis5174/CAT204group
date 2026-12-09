using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DepotUI
{
    public sealed class InventoryBar : MonoBehaviour
    {
        [System.Serializable] public class SlotEvent : UnityEvent<int> { }
        public Image handStripe, readerStripe;
        public GameObject readerPanel;
        public Text remaining;
        public bool readLocalInput = true;
        public SlotEvent selectionChanged = new SlotEvent();
        public int SelectedSlot { get; private set; }
        public bool CanPushCart => SelectedSlot == 0;
        void Awake() { DrawSelection(); }
        public void SetRemaining(int count) { remaining.text = Mathf.Max(0, count).ToString(); }
        public void SelectSlot(int slot)
        {
            int next = Mathf.Clamp(slot, 0, 1);
            if (next == SelectedSlot) return;
            SelectedSlot = next;
            DrawSelection();
            selectionChanged.Invoke(next);
        }
        void DrawSelection()
        {
            handStripe.enabled = CanPushCart;
            readerStripe.enabled = !CanPushCart;
            readerPanel.SetActive(!CanPushCart);
        }
        void Update()
        {
            if (!readLocalInput) return;
#if ENABLE_INPUT_SYSTEM
            bool held = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
            float wheel = Mouse.current == null ? 0f : Mouse.current.scroll.ReadValue().y;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool held = Input.GetKey(KeyCode.Tab);
            float wheel = Input.mouseScrollDelta.y;
#else
            bool held = false;
            float wheel = 0f;
#endif
            if (held && Mathf.Abs(wheel) > 0.001f) SelectSlot(1 - SelectedSlot);
        }
    }
}
