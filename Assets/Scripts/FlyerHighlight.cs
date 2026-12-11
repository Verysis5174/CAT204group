using UnityEngine;

public class FlyerHighlight : MonoBehaviour
{
    private Transform pickupArrow;
    private bool aimedAt;
    private bool read;
    private Renderer flyerRenderer;
    private Material original;
    private Material glow;

    private void Awake()
    {
        flyerRenderer = GetComponentInChildren<MeshRenderer>();
        if (flyerRenderer == null)
            return;

        original = flyerRenderer.sharedMaterial;
        Shader shader = Shader.Find("Unlit/Color");
        if (shader != null)
            glow = new Material(shader);
        pickupArrow = CustomerHelpUI.CreatePickupArrow(flyerRenderer);
        SetHighlighted(false);
    }

    public void SetHighlighted(bool highlighted)
    {
        if (glow == null || flyerRenderer == null) return;
        aimedAt = highlighted;
        if (read || transform.parent != null)
        {
            flyerRenderer.sharedMaterial = original;
            return;
        }

        glow.color = CustomerHelpUI.PickupPulse(aimedAt);
        flyerRenderer.sharedMaterial = glow;
    }

    public void MarkRead()
    {
        read = true;
        if (pickupArrow != null) pickupArrow.gameObject.SetActive(false);
        SetHighlighted(false);
    }

    private void LateUpdate()
    {
        if (!read && transform.parent == null && glow != null)
        {
            glow.color = CustomerHelpUI.PickupPulse(aimedAt);
            if (pickupArrow != null)
                pickupArrow.rotation = Quaternion.Euler(0f, Time.unscaledTime * 80f, 0f);
        }
        if (flyerRenderer != null && transform.parent != null && flyerRenderer.sharedMaterial == glow)
            flyerRenderer.sharedMaterial = original;
    }

    private void OnDestroy()
    {
        if (glow != null) Destroy(glow);
    }
}
