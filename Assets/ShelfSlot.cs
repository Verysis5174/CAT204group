using UnityEngine;

public class ShelfSlot : MonoBehaviour
{
    public const int MaxPackages = 4;

    [Header("货架编号")]
    public string slotID;

    [Header("状态")]
    public bool isOccupied = false;
    public bool isClaimed = false;
    public CustomerAI claimedBy;

    // 现有顾客和玩家代码仍通过它读取当前包裹。
    // 一个货架层有多个包裹时，它指向列表中的第一个。
    public GameObject currentPackage;

    // 记录这个货架层实际登记的包裹。
    private readonly Package[] packagesOnSlot = new Package[MaxPackages];

    public static ShelfSlot FindAvailableSlot(out Package package)
    {
        ShelfSlot chosen = null;
        package = null;
        int eligibleCount = 0;

        foreach (ShelfSlot slot in FindObjectsOfType<ShelfSlot>())
        {
            if (!slot.isActiveAndEnabled || slot.isClaimed)
                continue;

            slot.RefreshTrackedPackages();
            foreach (Package candidate in slot.packagesOnSlot)
            {
                if (!slot.ContainsShelvedPackage(candidate))
                    continue;

                eligibleCount++;
                if (Random.Range(0, eligibleCount) == 0)
                {
                    chosen = slot;
                    package = candidate;
                }
            }
        }

        return chosen;
    }

    public void AddShelvedPackages(System.Collections.Generic.ISet<Package> result)
    {
        foreach (Package package in packagesOnSlot)
        {
            if (ContainsShelvedPackage(package))
                result.Add(package);
        }
    }

    public bool ContainsShelvedPackage(Package package)
    {
        return isActiveAndEnabled &&
            package != null &&
            package.gameObject.activeInHierarchy &&
            package.holder == null &&
            package.transform.parent == null &&
            package.isPlaced &&
            package.currentState == PackageState.OnShelf &&
            !string.IsNullOrEmpty(package.pickupCode) &&
            package.targetSlotID == slotID &&
            System.Array.IndexOf(packagesOnSlot, package) >= 0;
    }

    private void Update()
    {
        RefreshTrackedPackages();
    }

    private void OnTriggerEnter(Collider other)
    {
        TrySnapPackage(other);
    }

    private void OnTriggerStay(Collider other)
    {
        // A package may already overlap the shelf when the player releases it.
        TrySnapPackage(other);
    }

    public bool TryPlaceHeld(Package package) =>
        package != null && package.holder is PlayerController &&
        TrySnapPackage(package.GetComponent<BoxCollider>(), true);

    private bool TrySnapPackage(Collider other, bool held = false)
    {
        if (!isActiveAndEnabled || !(other is BoxCollider packageBox) || !other.TryGetComponent(out Package package) ||
            (!held && (package.transform.parent != null || package.holder != null)) ||
            package.isPlaced || string.IsNullOrEmpty(package.pickupCode) ||
            package.targetSlotID != slotID || !TryGetComponent(out BoxCollider shelf))
            return false;

        RefreshTrackedPackages();

        Vector3 row = Vector3.ProjectOnPlane(transform.TransformVector(Vector3.up), Vector3.up);
        float rowWidth = row.magnitude * shelf.size.y;
        if (rowWidth <= 0f)
            return false;

        row.Normalize();
        Quaternion rotation = Quaternion.LookRotation(-ShelfWayfinding.GetOutward(this, shelf), Vector3.up);
        Vector3 center = shelf.transform.TransformPoint(shelf.center);
        Vector3 packageScale = package.transform.lossyScale;
        Vector3 boxSize = Vector3.Scale(packageScale, packageBox.size);
        Vector3 boxCenter = rotation * Vector3.Scale(packageScale, packageBox.center);
        center.y = shelf.bounds.max.y + Mathf.Abs(boxSize.y) * 0.5f + 0.002f;
        center -= boxCenter;

        int best = -1;
        float bestDistance = float.PositiveInfinity;
        Vector3 bestPosition = center;
        for (int i = 0; i < packagesOnSlot.Length; i++)
        {
            if (packagesOnSlot[i] != null)
                continue;

            float offset = ((i + 0.5f) / MaxPackages - 0.5f) * rowWidth;
            Vector3 position = center + row * offset;
            float distance = (position - package.transform.position).sqrMagnitude;
            if (distance < bestDistance)
            {
                best = i;
                bestDistance = distance;
                bestPosition = position;
            }
        }

        if (best < 0)
            return false;

        package.transform.SetParent(null, true);
        package.holder = null;
        StationShift.ParcelStocked(package);
        package.FreezeOnShelf(bestPosition, rotation);
        StationAudio.PlayAt("snap", bestPosition);
        packagesOnSlot[best] = package;
        RefreshTrackedPackages();
        return true;
    }

    private void RefreshTrackedPackages()
    {
        currentPackage = null;
        for (int i = 0; i < packagesOnSlot.Length; i++)
        {
            Package package = packagesOnSlot[i];
            if (!ContainsShelvedPackage(package))
                packagesOnSlot[i] = null;
            else if (currentPackage == null)
                currentPackage = package.gameObject;
        }

        isOccupied = currentPackage != null;
    }
}
