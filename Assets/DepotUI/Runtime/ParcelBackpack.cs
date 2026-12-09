using UnityEngine;
using UnityEngine.UI;

namespace DepotUI
{
    public sealed class ParcelBackpack : MonoBehaviour
    {
        public Button[] slots;
        public Text[] parcelCodes;
        public Image[] selectionBorders;
        public bool readLocalInput = true;
        public InventoryBar.SlotEvent selectionChanged = new InventoryBar.SlotEvent();
        public int SelectedSlot { get; private set; }

        void Awake()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i].onClick.AddListener(() => SelectSlot(slot));
            }
            DrawSelection();
        }

        void Update()
        {
            if (!readLocalInput) return;
            int slot = DepotKeys.PressedParcelSlot();
            if (slot >= 0) SelectSlot(slot);
        }

        public void SelectSlot(int slot)
        {
            if (slot < 0 || slot >= slots.Length || SelectedSlot == slot) return;
            SelectedSlot = slot;
            DrawSelection();
            selectionChanged.Invoke(slot);
        }

        void DrawSelection()
        {
            for (int i = 0; i < selectionBorders.Length; i++)
                selectionBorders[i].enabled = i == SelectedSlot;
        }

        public void SetParcel(int slot, string shelfAndLevel)
        {
            if (slot >= 0 && slot < parcelCodes.Length)
                parcelCodes[slot].text = shelfAndLevel ?? string.Empty;
        }

        public void Clear()
        {
            foreach (Text code in parcelCodes) code.text = string.Empty;
            SelectSlot(0);
        }
    }
}

