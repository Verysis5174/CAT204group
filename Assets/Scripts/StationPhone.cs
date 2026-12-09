using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class StationPhone : MonoBehaviour
{
    private static StationPhone current;
    private readonly HashSet<Package> collected = new HashSet<Package>();
    private TextMeshPro screen;
    private float nextRefresh;
    public bool Owned { get; private set; }
    public bool IsShown => Owned && gameObject.activeSelf;

    public static StationPhone Install()
    {
        var counter = GameObject.Find("OutboundTable");
        if (counter == null || !counter.TryGetComponent(out BoxCollider surface))
            return null;

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Inventory Phone";
        body.transform.position = surface.bounds.center + new Vector3(0f, surface.bounds.extents.y + 0.13f, 0f);
        body.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        body.transform.localScale = new Vector3(0.19f, 0.25f, 0.025f);
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(0.035f, 0.055f, 0.07f));
        body.GetComponent<MeshRenderer>().SetPropertyBlock(tint);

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
        return phone;
    }

    public bool TryPickup(Camera camera)
    {
        if (Owned || camera == null ||
            !Physics.Raycast(camera.transform.position, camera.transform.forward, out RaycastHit hit, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider.gameObject != gameObject)
            return false;

        Owned = true;
        GetComponent<Collider>().enabled = false;
        transform.SetParent(camera.transform, false);
        transform.SetLocalPositionAndRotation(new Vector3(0.18f, -0.13f, 0.48f), Quaternion.identity);
        gameObject.SetActive(false);
        StationAudio.Play("pickup");
        return true;
    }

    public void Toggle()
    {
        gameObject.SetActive(!gameObject.activeSelf);
        nextRefresh = 0f;
    }

    public static void RecordCollection(Package package)
    {
        if (current != null)
            current.collected.Add(package);
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefresh)
            return;
        nextRefresh = Time.unscaledTime + 0.25f;
        int total = 0, warehouse = 0, shelved = 0, dispatched = 0;
        foreach (Package package in FindObjectsOfType<Package>(true))
        {
            if (string.IsNullOrEmpty(package.pickupCode))
                continue;
            total++;
            switch (package.currentState)
            {
                case PackageState.InWarehouse:
                    if (package.transform.position.z > 15.05f) warehouse++;
                    break;
                case PackageState.OnShelf: shelved++; break;
                case PackageState.Delivered: dispatched++; break;
            }
        }
        screen.text = $"INVENTORY  {total}\nWarehouse  {warehouse}\nOn shelves  {shelved}\nCollected  {collected.Count}\nChecked out  {dispatched}";
    }
}
