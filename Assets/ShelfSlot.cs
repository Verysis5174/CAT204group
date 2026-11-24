using UnityEngine;

public class ShelfSlot : MonoBehaviour
{
    [Header("身份证")]
    public string slotID;

    [Header("状态")]
    public bool isOccupied = false;
    public bool isClaimed = false;   // 是否已被某个顾客认领
    public GameObject currentPackage;

    // 物理触发器：包裹掉进来就会触发
    void OnTriggerEnter(Collider other)
    {
        if (isOccupied) return;

        Package pkg = other.GetComponent<Package>();
        if (pkg == null) return;

        // 防呆：拿在手里时不触发；已经入库的不触发
        if (other.transform.parent != null || pkg.isPlaced) return;

        if (pkg.targetSlotID == slotID)
        {
            isOccupied = true;
            currentPackage = pkg.gameObject;
            pkg.FreezeOnShelf(transform.position);
            Debug.Log($"✅ 完美掉进货架层：{slotID}");
        }
    }
}