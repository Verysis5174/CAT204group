using UnityEngine;

public class ShelfSlot : MonoBehaviour
{
    [Header("身份证")]
    public string slotID;       // 例如 "01-03-L"

    [Header("状态")]
    public bool isOccupied = false;
    public GameObject currentPackage;

    void OnTriggerEnter(Collider other)
    {
        if (isOccupied) return;

        Package pkg = other.GetComponent<Package>();
        if (pkg == null) return;

        // 防呆：还在手里时不触发
        if (other.transform.parent != null && other.transform.parent.name == "HoldPoint")
            return;

        // 校验 ID
        if (pkg.targetSlotID == slotID)
        {
            isOccupied = true;
            currentPackage = pkg.gameObject;

            // 👇 把当前层（Trigger）的坐标传过去，让它轻微靠拢
            pkg.FreezeOnShelf(transform.position);

            Debug.Log($"✅ 完美放进层：{slotID}");
        }
        else
        {
            Debug.LogWarning($"❌ 放错了！这是 {pkg.targetSlotID} 的包裹，掉进了 {slotID}");
        }
    }
}