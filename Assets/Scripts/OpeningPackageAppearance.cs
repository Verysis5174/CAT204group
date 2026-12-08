using System;
using UnityEngine;

[Serializable]
public class OpeningPackageAppearance
{
    [SerializeField] private UnityEngine.Object model;
    [SerializeField] private Texture2D texture;
    [SerializeField] private string meshObject;
    [SerializeField] private Vector3 modelEulerAngles;
    [SerializeField] private Texture2D[] materialTextures;

    public void Apply(Package package)
    {
        if (!(model is GameObject prefab) || prefab == null || !package.TryGetComponent(out BoxCollider box))
            return;

        var visual = new GameObject("Package Appearance");
        visual.transform.SetParent(package.transform, false);
        var instance = UnityEngine.Object.Instantiate(prefab, visual.transform, false);

        // Imported props can carry the modeling tool's camera or lights.
        foreach (Camera importedCamera in instance.GetComponentsInChildren<Camera>(true))
            importedCamera.enabled = false;
        foreach (Light importedLight in instance.GetComponentsInChildren<Light>(true))
            importedLight.enabled = false;
        instance.transform.localRotation = Quaternion.Euler(modelEulerAngles) * instance.transform.localRotation;

        var bounds = new Bounds();
        bool hasBounds = false;
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
        {
            if (!string.IsNullOrEmpty(meshObject) && renderer.gameObject.name != meshObject)
            {
                renderer.enabled = false;
                continue;
            }

            IncludeBounds(visual.transform, renderer, ref bounds, ref hasBounds);
            if (materialTextures != null && materialTextures.Length > 0)
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length && i < materialTextures.Length; i++)
                {
                    if (materials[i] != null)
                        StationVisuals.ApplyTexture(renderer, materialTextures[i], materials[i].name);
                }
            }
            else if (texture != null)
            {
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                properties.SetTexture("_MainTex", texture);
                properties.SetTexture("_BaseMap", texture);
                properties.SetColor("_Color", Color.white);
                properties.SetColor("_BaseColor", Color.white);
                renderer.SetPropertyBlock(properties);
            }
        }

        if (!hasBounds || bounds.size.x <= 0f || bounds.size.y <= 0f || bounds.size.z <= 0f)
        {
            UnityEngine.Object.Destroy(visual);
            return;
        }

        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        float scale = Mathf.Min(box.size.x / bounds.size.x, box.size.y / bounds.size.y,
            box.size.z / bounds.size.z);
        visual.transform.localScale = Vector3.one * scale;
        // Keep the bottom resting on the collider and the front flush with the code label.
        visual.transform.localPosition = new Vector3(
            box.center.x - bounds.center.x * scale,
            box.center.y - box.size.y * 0.5f - bounds.min.y * scale,
            box.center.z - box.size.z * 0.5f - bounds.min.z * scale);

        package.SetLabelHeight(box.center.y - box.size.y * 0.5f + bounds.size.y * scale * 0.5f);
        if (package.TryGetComponent(out MeshRenderer original))
            original.enabled = false;
    }

    private static void IncludeBounds(Transform root, Renderer renderer, ref Bounds bounds, ref bool hasBounds)
    {
        Bounds local = renderer.localBounds;
        Matrix4x4 toRoot = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
        for (int corner = 0; corner < 8; corner++)
        {
            var point = new Vector3(
                (corner & 1) == 0 ? local.min.x : local.max.x,
                (corner & 2) == 0 ? local.min.y : local.max.y,
                (corner & 4) == 0 ? local.min.z : local.max.z);
            point = toRoot.MultiplyPoint3x4(point);
            if (hasBounds)
                bounds.Encapsulate(point);
            else
            {
                bounds = new Bounds(point, Vector3.zero);
                hasBounds = true;
            }
        }
    }
}
