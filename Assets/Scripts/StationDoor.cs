using UnityEngine;

public class StationDoor : MonoBehaviour
{
    [SerializeField] private Transform movingPart;
    [SerializeField] private Vector3 closedScale;
    [SerializeField] private BoxCollider barrier;
    [SerializeField] private Transform player;
    [SerializeField] private bool automatic;
    [SerializeField] private Texture2D surfaceTexture;
    private bool open;
    private static StationDoor warehouseDoor;
    private bool highlighted;
    private bool openedOnce;

    public static void HighlightWarehouseDoor()
    {
        if (warehouseDoor != null && !warehouseDoor.openedOnce)
            warehouseDoor.Highlight(true);
    }

    public static bool AimingAtWarehouse(Camera cam)
    {
        return warehouseDoor != null && cam != null &&
            Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 3f) &&
            hit.collider == warehouseDoor.barrier;
    }

    private Material highlightMaterial;
    private readonly System.Collections.Generic.Dictionary<Renderer, (Material[] materials, MaterialPropertyBlock[] overrides)> originalSurfaces =
        new System.Collections.Generic.Dictionary<Renderer, (Material[], MaterialPropertyBlock[])>();

    private void Highlight(bool enabled)
    {
        if (highlighted == enabled)
            return;

        if (enabled)
        {
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null)
                return;

            highlightMaterial = new Material(shader) { color = Color.white };
            foreach (MeshRenderer renderer in GetComponentsInChildren<MeshRenderer>())
            {
                Material[] originals = renderer.sharedMaterials;
                var overrides = new MaterialPropertyBlock[originals.Length];
                var bright = new Material[originals.Length];
                for (int i = 0; i < bright.Length; i++)
                {
                    overrides[i] = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(overrides[i], i);
                    renderer.SetPropertyBlock(null, i);
                    bright[i] = highlightMaterial;
                }
                originalSurfaces.Add(renderer, (originals, overrides));
                renderer.sharedMaterials = bright;
            }
        }
        else
        {
            foreach (var surface in originalSurfaces)
            {
                if (surface.Key == null) continue;
                surface.Key.sharedMaterials = surface.Value.materials;
                for (int i = 0; i < surface.Value.overrides.Length; i++)
                    surface.Key.SetPropertyBlock(surface.Value.overrides[i], i);
            }
            originalSurfaces.Clear();
            Destroy(highlightMaterial);
        }
        highlighted = enabled;
    }

    private void OnDestroy()
    {
        if (highlightMaterial != null) Destroy(highlightMaterial);
    }
    private float progress;
    private float holdOpenUntil;
    [SerializeField] private Vector2 doorwaySize;
    private readonly Collider[] visitors = new Collider[16];

    public static StationDoor Install(GameObject model, Texture2D texture, Transform player,
        Vector3 position, float yaw, Vector2 size, bool automatic)
    {
        if (model == null)
            return null;

        var root = new GameObject(automatic ? "Station Automatic Door" : "Warehouse Manual Door");
        root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var visual = Instantiate(model, root.transform, false);
        string movingName = automatic ? "EntrancePanel" : "WoodLeaf";
        Renderer leaf = null;
        Bounds bounds = default;
        bool first = true;
        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>())
        {
            Bounds part = LocalBounds(root.transform, renderer);
            if (first)
                bounds = part;
            else
                bounds.Encapsulate(part);
            first = false;
            if (renderer.name == movingName)
                leaf = renderer;
            StationVisuals.ApplyTexture(renderer, texture);
        }

        if (leaf == null || bounds.size.x <= 0f || bounds.size.y <= 0f || bounds.size.z <= 0f)
        {
            Destroy(root);
            return null;
        }

        Vector3 fit = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, (automatic ? 0.24f : 0.58f) / bounds.size.z);
        var mount = new GameObject("Door Model Mount").transform;
        mount.SetParent(root.transform, false);
        visual.transform.SetParent(mount, false);
        mount.localScale = fit;
        mount.localPosition = new Vector3(-bounds.center.x * fit.x, -bounds.min.y * fit.y, -bounds.center.z * fit.z);
        Bounds leafBounds = LocalBounds(root.transform, leaf);
        var pivot = new GameObject("Door Motion").transform;
        pivot.SetParent(root.transform, false);
        pivot.localPosition = automatic
            ? new Vector3(leafBounds.center.x, leafBounds.max.y, leafBounds.center.z)
            : new Vector3(size.x * 0.41421717f, leafBounds.min.y, 0f);
        if (!automatic)
        {
            Vector3 leafHinge = new Vector3(leafBounds.max.x, leafBounds.min.y, leafBounds.center.z);
            leaf.transform.position += root.transform.TransformVector(pivot.localPosition - leafHinge);
            leafBounds = LocalBounds(root.transform, leaf);
        }
        leaf.transform.SetParent(pivot, true);

        var door = root.AddComponent<StationDoor>();
        door.movingPart = pivot;
        door.closedScale = pivot.localScale;
        door.player = player;
        door.automatic = automatic;
        if (!automatic) warehouseDoor = door;
        door.surfaceTexture = texture;
        door.doorwaySize = size;
        door.barrier = (automatic ? root : pivot.gameObject).AddComponent<BoxCollider>();
        door.barrier.center = automatic ? leafBounds.center : leafBounds.center - pivot.localPosition;
        door.barrier.size = leafBounds.size;
        return door;
    }

    private void Awake()
    {
        if (!automatic) warehouseDoor = this;
        if (surfaceTexture == null)
            return;

        foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
            StationVisuals.ApplyTexture(renderer, surfaceTexture);
    }

    public bool TryToggle(Transform view)
    {
        if (automatic || view == null)
            return false;

        var ray = new Ray(view.position, view.forward);
        bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, 3f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (!hitSomething || hit.collider != barrier)
        {
            var plane = new Plane(transform.forward, transform.position);
            if (!open || !plane.Raycast(ray, out float distance) || distance > 3f ||
                (hitSomething && hit.distance + 0.04f < distance))
                return false;

            Vector3 target = transform.InverseTransformPoint(ray.GetPoint(distance));
            if (Mathf.Abs(target.x) > doorwaySize.x * 0.5f ||
                target.y < 0f || target.y > doorwaySize.y)
                return false;
        }

        SetOpen(!open);
        return true;
    }

    private void Update()
    {
        if (highlighted)
            highlightMaterial.color = Color.Lerp(new Color(0.64f, 0.40f, 0.12f), Color.white,
                Mathf.SmoothStep(0f, 1f, Mathf.PingPong(Time.time * 2.2f, 1f)));
        if (automatic)
        {
            if (Near(player))
                holdOpenUntil = Time.time + 0.9f;
            int nearby = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, 3.8f, visitors,
                LayerMask.GetMask("Customer"), QueryTriggerInteraction.Collide);
            if (nearby > 0)
                holdOpenUntil = Time.time + 0.9f;

            SetOpen(Time.time < holdOpenUntil);
        }

        progress = Mathf.MoveTowards(progress, open ? 1f : 0f, Time.deltaTime * 2.1f);
        float travel = Mathf.SmoothStep(0f, 1f, progress);
        if (automatic)
        {
            movingPart.localScale = new Vector3(closedScale.x, Mathf.Lerp(closedScale.y, 0.035f, travel), closedScale.z);
            barrier.enabled = progress < 0.72f;
        }
        else
        {
            Quaternion closedRotation = Quaternion.identity;
            Quaternion openRotation = Quaternion.AngleAxis(92f, Vector3.up);
            movingPart.localRotation = Quaternion.Slerp(closedRotation, openRotation, travel);
        }
    }

    private void SetOpen(bool value)
    {
        if (open == value)
            return;

        open = value;
        if (!automatic && open)
        {
            openedOnce = true;
            if (highlighted) Highlight(false);
        }
        if (automatic && open) StationAudio.PlayAt("entrance_bell", transform, 0.65f);
        StationAudio.PlayAt(open ? "door_wood_open" : "door_wood_close", transform, 0.6f);
    }

    private bool Near(Transform target)
    {
        return target != null && Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up)
            .sqrMagnitude < 3.8f * 3.8f;
    }

    private static Bounds LocalBounds(Transform root, Renderer renderer)
    {
        Bounds bounds = renderer.localBounds;
        Matrix4x4 matrix = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
        var result = new Bounds(matrix.MultiplyPoint3x4(bounds.min), Vector3.zero);
        for (int i = 1; i < 8; i++)
        {
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(
                (i & 1) == 0 ? bounds.min.x : bounds.max.x,
                (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                (i & 4) == 0 ? bounds.min.z : bounds.max.z)));
        }

        return result;
    }
}
