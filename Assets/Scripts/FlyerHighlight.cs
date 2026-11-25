using UnityEngine;

public class FlyerHighlight : MonoBehaviour
{
    [SerializeField] private Color highlightColor = Color.yellow;

    private Material flyerMaterial;
    private Color originalColor;
    private string colorProperty;

    private void Awake()
    {
        Renderer targetRenderer = GetComponentInChildren<Renderer>();
        if (targetRenderer == null)
            return;

        flyerMaterial = targetRenderer.material;

        if (flyerMaterial.HasProperty("_BaseColor"))
            colorProperty = "_BaseColor";
        else if (flyerMaterial.HasProperty("_Color"))
            colorProperty = "_Color";

        if (!string.IsNullOrEmpty(colorProperty))
            originalColor = flyerMaterial.GetColor(colorProperty);
    }

    public void SetHighlighted(bool highlighted)
    {
        if (flyerMaterial == null || string.IsNullOrEmpty(colorProperty))
            return;

        flyerMaterial.SetColor(
            colorProperty,
            highlighted ? highlightColor : originalColor
        );
    }
}