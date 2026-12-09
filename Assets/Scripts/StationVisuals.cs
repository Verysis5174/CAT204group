using System;
using UnityEngine;

public class StationVisuals : MonoBehaviour
{
    [Serializable]
    private class CharacterLook
    {
        public GameObject model;
        public Texture2D texture;
        public string materialName;
    }

    [SerializeField] private Texture2D shelfColor;
    [SerializeField] private Texture2D shelfNormal;
    [SerializeField] private Texture2D shelfMetallic;
    [SerializeField] private Texture2D shelfOcclusion;
    [SerializeField] private GameObject entranceDoor;
    [SerializeField] private GameObject warehouseDoor;
    [SerializeField] private Texture2D woodTexture;
    [SerializeField] private Vector3 entrancePosition = new Vector3(24.65f, 0f, -11.55f);
    [SerializeField] private Vector3 warehouseDoorPosition = new Vector3(17.21f, 0f, 14.97f);
    [SerializeField] private CharacterLook[] characterLooks;
    [SerializeField] private StationDoor automaticDoor;
    [SerializeField] private StationDoor manualDoor;
    private Material shelfMaterial;

    public void Initialize(Transform player, Camera view)
    {
        ApplyShelfMaterial();
        if (automaticDoor == null)
            automaticDoor = StationDoor.Install(entranceDoor, null, player, entrancePosition,
                90f, new Vector2(4.65f, 3.35f), true);
        if (manualDoor == null)
            manualDoor = StationDoor.Install(warehouseDoor, woodTexture, player, warehouseDoorPosition,
                0f, new Vector2(4.05f, 3.20f), false);
        if (player != null)
            ApplyCharacter(player, view, 1.77f);
    }

    public bool TryUseDoor(Transform view)
    {
        if (manualDoor == null || view == null)
            return false;

        if (manualDoor.TryToggle(view))
            return true;

        return false;
    }

    public void ApplyCustomer(GameObject customer)
    {
        ApplyCharacter(customer.transform, null, 1.76f);
    }

    private void ApplyCharacter(Transform actor, Camera view, float height)
    {
        if (characterLooks == null || characterLooks.Length == 0)
            return;

        int start = UnityEngine.Random.Range(0, characterLooks.Length);
        CharacterLook look = null;
        for (int i = 0; i < characterLooks.Length; i++)
        {
            var candidate = characterLooks[(start + i) % characterLooks.Length];
            if (candidate != null && candidate.model != null)
            {
                look = candidate;
                break;
            }
        }
        if (look == null)
            return;

        var visual = new GameObject("Character Appearance");
        visual.transform.SetParent(actor, false);
        var model = Instantiate(look.model, visual.transform, false);
        Bounds bounds = default;
        bool first = true;
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            if (first)
                bounds = renderer.bounds;
            else
                bounds.Encapsulate(renderer.bounds);
            first = false;
            ApplyTexture(renderer, look.texture, look.materialName);
            if (view != null)
                renderer.gameObject.layer = actor.gameObject.layer;
        }

        if (first || bounds.size.y <= 0.01f)
        {
            Destroy(visual);
            return;
        }

        Vector3 center = actor.InverseTransformPoint(bounds.center);
        float bottom = actor.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)).y;
        float scale = height / bounds.size.y;
        visual.transform.localScale = Vector3.one * scale;
        visual.transform.localPosition = new Vector3(-center.x * scale, -bottom * scale, -center.z * scale);

        foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        if (actor.TryGetComponent(out MeshRenderer original))
            original.enabled = false;
        if (view != null)
            view.cullingMask &= ~(1 << actor.gameObject.layer);
        else
            actor.gameObject.AddComponent<CustomerMotion>().Initialize(model.transform, look.texture, look.materialName);
    }

    private void ApplyShelfMaterial()
    {
        if (shelfColor == null)
            return;
        Shader shader = Shader.Find("Standard");
        if (shader == null)
            return;

        shelfMaterial = new Material(shader) { name = "Metal Shop Shelf", mainTexture = shelfColor };
        shelfMaterial.SetFloat("_Glossiness", 0.30f);
        shelfMaterial.SetFloat("_Metallic", 0.35f);
        if (shelfNormal != null)
        {
            shelfMaterial.SetTexture("_BumpMap", shelfNormal);
            shelfMaterial.EnableKeyword("_NORMALMAP");
        }
        if (shelfMetallic != null)
        {
            shelfMaterial.SetTexture("_MetallicGlossMap", shelfMetallic);
            shelfMaterial.EnableKeyword("_METALLICGLOSSMAP");
        }
        if (shelfOcclusion != null)
            shelfMaterial.SetTexture("_OcclusionMap", shelfOcclusion);

        foreach (MeshRenderer renderer in FindObjectsOfType<MeshRenderer>(true))
        {
            string name = renderer.name;
            bool numberedFace = name.Length == 4 && char.IsDigit(name[0]) && char.IsDigit(name[1]) &&
                name[2] == '-' && (name[3] == 'L' || name[3] == 'R');
            if (numberedFace || name.StartsWith("ShelfInWarehouse-", StringComparison.Ordinal) ||
                name.StartsWith("SM_ShopShelf", StringComparison.Ordinal))
                renderer.sharedMaterial = shelfMaterial;
        }
    }

    private void OnDestroy()
    {
        if (shelfMaterial != null)
            Destroy(shelfMaterial);
    }

    public static bool MatchesMaterial(Material material, string name)
    {
        return material != null && (material.name == name ||
            material.name.EndsWith("-" + name, StringComparison.Ordinal));
    }

    public static void ApplyTexture(Renderer renderer, Texture2D texture, string materialName = null)
    {
        if (texture == null)
            return;

        Material[] materials = renderer.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            if (!string.IsNullOrEmpty(materialName) &&
                !MatchesMaterial(materials[i], materialName))
                continue;

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block, i);
            block.SetTexture("_MainTex", texture);
            block.SetTexture("_BaseMap", texture);
            block.SetColor("_Color", Color.white);
            block.SetColor("_BaseColor", Color.white);
            renderer.SetPropertyBlock(block, i);
        }
    }
}
