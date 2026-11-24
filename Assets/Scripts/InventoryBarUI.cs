using UnityEngine;
using UnityEngine.UI;

public class InventoryBarUI : MonoBehaviour
{
    public PlayerController playerController;
    public GameObject inventoryBar;
    public Image emptyHandSlot;
    public Image scannerSlot;

    public Color selectedColor = new Color(1f, 0.75f, 0.15f, 1f);
    public Color normalColor = new Color(0.25f, 0.25f, 0.25f, 0.85f);

    private void Update()
    {
        if (playerController == null ||
            inventoryBar == null ||
            emptyHandSlot == null ||
            scannerSlot == null)
        {
            return;
        }

        bool showBar = Input.GetKey(KeyCode.Tab);

        if (inventoryBar.activeSelf != showBar)
            inventoryBar.SetActive(showBar);

        emptyHandSlot.color =
            playerController.SelectedSlot == 0 ? selectedColor : normalColor;

        scannerSlot.color =
            playerController.SelectedSlot == 1 ? selectedColor : normalColor;
    }
}