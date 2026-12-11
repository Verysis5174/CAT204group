using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class ShelfWayfinding
{
    public static void AddLabels(Transform warehouse)
    {
        var markedRacks = new System.Collections.Generic.HashSet<Transform>();
        foreach (ShelfSlot slot in Object.FindObjectsOfType<ShelfSlot>())
        {
            if (!slot.isActiveAndEnabled ||
                (warehouse != null && slot.transform.IsChildOf(warehouse)))
                continue;

            Match id = Regex.Match(slot.slotID ?? "", @"^([0-9]{2})-([0-9]{2})-([LR])$");
            Transform face = slot.transform.parent;
            if (!id.Success || face == null || face.parent == null ||
                !face.TryGetComponent(out MeshCollider shelfMesh) ||
                !slot.TryGetComponent(out BoxCollider volume))
                continue;

            Vector3 outward = GetOutward(slot, volume);
            string rack = id.Groups[1].Value + id.Groups[3].Value;
            int level = int.Parse(id.Groups[2].Value);
            Bounds shelfBounds = shelfMesh.bounds;
            Vector3 board = volume.bounds.center;
            board.y = volume.bounds.min.y + 0.018f;
            float front = Vector3.Dot(shelfBounds.center, outward) +
                Vector3.Dot(shelfBounds.extents, new Vector3(Mathf.Abs(outward.x), 0f, Mathf.Abs(outward.z)));
            board += outward * (front - Vector3.Dot(board, outward) + 0.008f);

            AddPaper(face, $"Level {level}", level.ToString(), board,
                Quaternion.LookRotation(-outward, Vector3.up), new Vector2(0.20f, 0.11f));

            if (level == 3 && markedRacks.Add(face.parent))
            {
                Bounds rackBounds = shelfBounds;
                foreach (Transform sibling in face.parent)
                    if (sibling.TryGetComponent(out MeshCollider sideMesh))
                        rackBounds.Encapsulate(sideMesh.bounds);

                Vector3 edgeNormal = Vector3.Cross(Vector3.up, outward);
                float edgeOffset = Vector3.Dot(rackBounds.extents,
                    new Vector3(Mathf.Abs(edgeNormal.x), 0, Mathf.Abs(edgeNormal.z))) + 0.025f;
                float width = 2f * Vector3.Dot(rackBounds.extents,
                    new Vector3(Mathf.Abs(outward.x), 0, Mathf.Abs(outward.z)));
                float height = Mathf.Max(0.20f, rackBounds.max.y - board.y);
                Vector3 center = rackBounds.center;
                center.y = board.y + height * 0.5f;
                string number = id.Groups[1].Value;
                var size = new Vector2(width * 0.94f, height * 0.90f);
                var yellow = new Color32(255, 217, 43, 255);
                AddPaper(face.parent, $"Side {number} A", number, center + edgeNormal * edgeOffset,
                    Quaternion.LookRotation(-edgeNormal, Vector3.up), size, yellow);
                AddPaper(face.parent, $"Side {number} B", number, center - edgeNormal * edgeOffset,
                    Quaternion.LookRotation(edgeNormal, Vector3.up), size, yellow);
            }

            if (level != 1)
                continue;

            Vector3 floor = board + outward * 0.52f;
            floor.y = shelfBounds.min.y + 0.25f;
            if (Physics.Raycast(floor, Vector3.down, out RaycastHit hit, 0.65f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.normal.y > 0.75f && hit.collider.GetComponentInParent<Package>() == null)
            {
                floor = hit.point;
            }
            else
            {
                floor.y = shelfBounds.min.y;
            }

            AddPaper(face, $"Floor {rack}", rack, floor + Vector3.up * 0.008f,
                Quaternion.LookRotation(Vector3.down, -outward), new Vector2(0.62f, 0.34f));
        }
    }

    public static Vector3 GetOutward(ShelfSlot slot, BoxCollider volume)
    {
        Transform face = slot.transform.parent;
        Vector3 outward = Vector3.ProjectOnPlane(face != null ? face.right : slot.transform.right, Vector3.up);
        outward = outward.sqrMagnitude > 0.001f ? outward.normalized : Vector3.forward;
        if (face == null || !face.TryGetComponent(out MeshCollider shelfMesh))
            return outward;

        Vector3 probe = volume.bounds.center + Vector3.up * 0.17f;
        bool blockedOutside = shelfMesh.Raycast(new Ray(probe + outward * 0.8f, -outward), out _, 0.8f);
        bool blockedInside = shelfMesh.Raycast(new Ray(probe - outward * 0.8f, outward), out _, 0.8f);
        return blockedOutside && !blockedInside ? -outward : outward;
    }

    private static void AddPaper(Transform parent, string name, string label, Vector3 position,
        Quaternion rotation, Vector2 size, Color32? paperColor = null)
    {
        GameObject paper = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(Image));
        RectTransform rect = paper.GetComponent<RectTransform>();
        rect.sizeDelta = size * 1000f;
        rect.localScale = Vector3.one * 0.001f;
        rect.SetPositionAndRotation(position, rotation);
        rect.SetParent(parent, true);

        paper.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        Image background = paper.GetComponent<Image>();
        background.color = paperColor ?? new Color32(255, 245, 212, 255);
        background.raycastTarget = false;

        var textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        var textRect = textObject.GetComponent<RectTransform>();
        textRect.SetParent(rect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        var text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = label;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = size.y * 620f;
        text.fontStyle = FontStyles.Bold;
        text.color = new Color32(30, 24, 18, 255);
        text.raycastTarget = false;
    }
}
