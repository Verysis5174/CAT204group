using UnityEngine;

public class ScannerPickup : MonoBehaviour
{
    [SerializeField] private Color highlightColor = Color.yellow;

    private Material pickupMaterial;
    private Color originalColor;
    private string colorProperty;

    private void Awake()
    {
        Renderer targetRenderer = GetComponentInChildren<Renderer>();
        if (targetRenderer == null)
            return;

        // 创建这个拾取物自己的材质实例，避免改到项目里的共享材质。
        pickupMaterial = targetRenderer.material;

        if (pickupMaterial.HasProperty("_BaseColor"))
            colorProperty = "_BaseColor";
        else if (pickupMaterial.HasProperty("_Color"))
            colorProperty = "_Color";

        if (!string.IsNullOrEmpty(colorProperty))
            originalColor = pickupMaterial.GetColor(colorProperty);
    }

    public void SetHighlighted(bool highlighted)
    {
        if (pickupMaterial == null || string.IsNullOrEmpty(colorProperty))
            return;

        pickupMaterial.SetColor(
            colorProperty,
            highlighted ? highlightColor : originalColor
        );
    }
}