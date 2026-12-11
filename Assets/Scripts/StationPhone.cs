using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class StationPhone : MonoBehaviour
{
    private static StationPhone current;
    private readonly HashSet<Package> collected = new HashSet<Package>();
    private TextMeshPro screen;
    private MeshRenderer bodyRenderer;
    private Material pickupGlow;
    private Transform pickupArrow;
    private bool aimedAt;
    private Material[] originalMaterials;
    private float nextRefresh;
    public bool Owned { get; private set; }
    public bool IsShown => Owned && gameObject.activeSelf;

    public static StationPhone Install()
    {
        var counter = GameObject.Find("OutboundTable");
        if (counter == null || !counter.TryGetComponent(out BoxCollider surface))
            return null;

        var body = GameObject.Find("ScannerPickup");
        if (body == null)
            body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        else
        {
            var old = body.GetComponent<ScannerPickup>();
            if (old != null) Destroy(old);
        }
        body.name = "Inventory Phone";
        body.transform.position = surface.bounds.center + new Vector3(0f, surface.bounds.extents.y + 0.13f, 0f);
        body.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        body.transform.localScale = new Vector3(0.19f, 0.25f, 0.025f);
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(0.035f, 0.055f, 0.07f));
        var renderer = body.GetComponentInChildren<MeshRenderer>();
        if (renderer != null) renderer.SetPropertyBlock(tint);

        var phone = body.AddComponent<StationPhone>();
        current = phone;
        var text = new GameObject("Inventory Display").AddComponent<TextMeshPro>();
        text.transform.SetParent(body.transform, false);
        text.transform.localPosition = new Vector3(0f, 0f, -0.51f);
        text.transform.localScale = new Vector3(1f, 0.76f, 7.6f);
        text.rectTransform.sizeDelta = new Vector2(0.92f, 0.94f);
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 1.55f;
        text.color = new Color(0.65f, 1f, 0.89f);
        phone.screen = text;
        if (renderer != null && Shader.Find("Unlit/Color") is Shader shader)
        {
            phone.bodyRenderer = renderer;
            phone.originalMaterials = renderer.sharedMaterials;
            phone.pickupGlow = new Material(shader) { color = new Color(1f, 0.85f, 0.20f) };
            var surfaces = new Material[phone.originalMaterials.Length];
            for (int i = 0; i < surfaces.Length; i++) surfaces[i] = phone.pickupGlow;
            renderer.SetPropertyBlock(null);
            renderer.sharedMaterials = surfaces;
        }
        if (renderer != null) phone.pickupArrow = CustomerHelpUI.CreatePickupArrow(renderer);
        return phone;
    }

    public bool TryPickup(Camera camera)
    {
        if (Owned || camera == null ||
            !Physics.Raycast(camera.transform.position, camera.transform.forward, out RaycastHit hit, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !hit.collider.transform.IsChildOf(transform))
            return false;

        Owned = true;
        if (pickupArrow != null) pickupArrow.gameObject.SetActive(false);
        if (bodyRenderer != null && originalMaterials != null)
        {
            bodyRenderer.sharedMaterials = originalMaterials;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Color", new Color(0.035f, 0.055f, 0.07f));
            bodyRenderer.SetPropertyBlock(tint);
        }
        foreach (Collider shape in GetComponentsInChildren<Collider>()) shape.enabled = false;
        transform.SetParent(camera.transform, false);
        transform.SetLocalPositionAndRotation(new Vector3(0.18f, -0.13f, 0.48f), Quaternion.identity);
        gameObject.SetActive(false);
        StationAudio.Play("pickup");
        return true;
    }

    public void SetShown(bool shown)
    {
        if (gameObject.activeSelf == shown)
            return;

        gameObject.SetActive(shown);
        StationAudio.Play(shown ? "pickup" : "drop", 0.25f);
    }

    public bool HighlightUnderAim(Camera camera)
    {
        bool aimed = camera != null && Physics.Raycast(camera.transform.position, camera.transform.forward,
            out RaycastHit hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.collider.transform.IsChildOf(transform);
        aimedAt = aimed;
        return aimed;
    }

    public static void RecordCollection(Package package)
    {
        if (current != null)
            current.collected.Add(package);
    }

    private void OnDestroy()
    {
        if (pickupGlow != null) Destroy(pickupGlow);
    }

    private void Update()
    {
        if (!Owned && pickupGlow != null)
        {
            pickupGlow.color = CustomerHelpUI.PickupPulse(aimedAt);
            if (pickupArrow != null)
                pickupArrow.rotation = Quaternion.Euler(0f, Time.unscaledTime * 80f, 0f);
        }
        if (Time.unscaledTime < nextRefresh)
            return;
        nextRefresh = Time.unscaledTime + 0.25f;
        int total = 0, remaining = 0;
        foreach (Package package in FindObjectsOfType<Package>(true))
        {
            if (string.IsNullOrEmpty(package.pickupCode)) continue;
            total++;
            if (package.currentState == PackageState.InWarehouse || package.currentState == PackageState.HeldByPlayer)
                remaining++;
        }
        screen.text = $"<size=75%>Warehouse</size>\n<size=155%>{remaining}</size><color=#909A99><size=72%>/{total}</size></color>";
    }
}
