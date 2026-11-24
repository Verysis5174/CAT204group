using System.Collections.Generic;
using UnityEngine;

public class ShelfSlot : MonoBehaviour
{
    private const int MaxPackages = 4;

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
    private readonly List<GameObject> packagesOnSlot = new List<GameObject>();

    private void Update()
    {
        RefreshTrackedPackages();
    }

    private void OnTriggerEnter(Collider other)
    {
        Package pkg = other.GetComponent<Package>();
        if (pkg == null)
            return;

        // 不接收玩家手里拿着的包裹，或已经登记过的包裹。
        if (other.transform.parent != null || pkg.isPlaced)
            return;

        // 仍然只接收目标编号与这个货架层相同的包裹。
        if (pkg.targetSlotID != slotID)
            return;

        RefreshTrackedPackages();

        if (packagesOnSlot.Contains(pkg.gameObject))
            return;

        if (packagesOnSlot.Count >= MaxPackages)
        {
            Debug.Log($"货架层 {slotID} 已满，最多放 {MaxPackages} 个包裹。");
            return;
        }

        packagesOnSlot.Add(pkg.gameObject);
        isOccupied = true;

        if (currentPackage == null)
            currentPackage = pkg.gameObject;

        // 保留玩家放下包裹的位置，不将包裹挪到货架中心。
        pkg.FreezeOnShelf(transform.position);

        Debug.Log($"包裹已登记到货架层 {slotID}，当前数量：{packagesOnSlot.Count}/{MaxPackages}");
    }

    private void RefreshTrackedPackages()
    {
        for (int i = packagesOnSlot.Count - 1; i >= 0; i--)
        {
            GameObject packageObject = packagesOnSlot[i];

            if (packageObject == null)
            {
                packagesOnSlot.RemoveAt(i);
                continue;
            }

            Package pkg = packageObject.GetComponent<Package>();

            // 包裹被玩家拿走、被顾客拿走、送达或移出货架后，
            // 从这个货架层的登记列表中移除。
            bool isStillOnShelf =
                packageObject.activeInHierarchy &&
                packageObject.transform.parent == null &&
                pkg != null &&
                pkg.isPlaced &&
                pkg.currentState == PackageState.OnShelf;

            if (!isStillOnShelf)
                packagesOnSlot.RemoveAt(i);
        }

        if (currentPackage == null || !packagesOnSlot.Contains(currentPackage))
        {
            currentPackage = packagesOnSlot.Count > 0
                ? packagesOnSlot[0]
                : null;
        }

        isOccupied = packagesOnSlot.Count > 0;
    }
}