using UnityEngine;
using UnityEngine.UI;

namespace DepotUI
{
    public sealed class StationInventoryView : MonoBehaviour
    {
        private PlayerController player;
        private ParcelBackpack backpack;
        private InventoryBar tools;
        private float nextCount;

        public static bool Install(PlayerController player, GameObject backpackPrefab, GameObject toolsPrefab)
        {
            if (backpackPrefab == null || toolsPrefab == null ||
                !backpackPrefab.TryGetComponent<ParcelBackpack>(out _) ||
                !toolsPrefab.TryGetComponent<InventoryBar>(out _))
                return false;

            var root = new GameObject("Station Inventory HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);

            var view = root.AddComponent<StationInventoryView>();
            view.player = player;
            view.backpack = Instantiate(backpackPrefab, root.transform, false).GetComponent<ParcelBackpack>();
            view.tools = Instantiate(toolsPrefab, root.transform, false).GetComponent<InventoryBar>();
            view.backpack.readLocalInput = false;
            view.tools.readLocalInput = false;
            var card = (RectTransform)view.backpack.transform.GetChild(0);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, -12f);
            var hint = new GameObject("Scroll Hint", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            hint.transform.SetParent(card, false);
            var hintRect = hint.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(1f, 0.5f);
            hintRect.pivot = new Vector2(0f, 0.5f);
            hintRect.anchoredPosition = new Vector2(12f, 0f);
            hintRect.sizeDelta = new Vector2(200f, 36f);
            hint.font = view.backpack.parcelCodes[0].font;
            hint.fontSize = 15;
            hint.color = Color.white;
            hint.alignment = TextAnchor.MiddleLeft;
            hint.raycastTarget = false;
            hint.text = "Scroll to switch parcels";
            AnchorCard(view.tools.transform, 0f, 16f, 72f);
            view.tools.gameObject.SetActive(false);

            foreach (InventoryBarUI old in FindObjectsOfType<InventoryBarUI>(true))
            {
                if (old.playerController != player)
                    continue;
                old.enabled = false;
                if (old.inventoryBar != null)
                    old.inventoryBar.SetActive(false);
            }
            return true;
        }

        private static void AnchorCard(Transform wrapper, float side, float x, float y)
        {
            var card = (RectTransform)wrapper.GetChild(0);
            card.anchorMin = card.anchorMax = new Vector2(side, 0f);
            card.pivot = new Vector2(side, 0f);
            card.anchoredPosition = new Vector2(x, y);
        }

        private void LateUpdate()
        {
            if (player == null)
                return;
            backpack.SelectSlot(player.BackpackSelection);
            for (int slot = 0; slot < 3; slot++)
            {
                backpack.SetParcel(slot, player.GetBackpackText(slot));
                backpack.selectionBorders[slot].enabled = slot == player.BackpackSelection && !player.IsScannerSelected;
            }

            bool showTools = false;
            tools.gameObject.SetActive(showTools);
            if (!showTools)
                return;

            tools.SelectSlot(player.SelectedSlot);
            if (Time.unscaledTime < nextCount)
                return;

            nextCount = Time.unscaledTime + 0.25f;
            int remaining = 0;
            foreach (Package package in FindObjectsOfType<Package>(true))
            {
                if (package.currentState == PackageState.InWarehouse || package.currentState == PackageState.HeldByPlayer)
                    remaining++;
            }
            tools.SetRemaining(remaining);
        }
    }
}
