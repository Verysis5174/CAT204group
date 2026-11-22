using UnityEngine;
using System.Collections;

public class Package : MonoBehaviour
{
    public string targetSlotID;
    public bool isPlaced = false;

    // 👇 新增：控制往中心吸附的比例（0 = 原地停住，1 = 完全居中）
    public float snapCenterRatio = 0f;

    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    // 拿在手里时调用
    public void OnPickedUp()
    {
        isPlaced = false;
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    // 掉进货架时调用，瞬间冻结并平滑吸附
    public void FreezeOnShelf(Vector3 slotCenterPos)
    {
        if (isPlaced) return;
        isPlaced = true;

        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        StartCoroutine(SnapToShelfRoutine(slotCenterPos));
    }

    private IEnumerator SnapToShelfRoutine(Vector3 slotCenterPos)
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;

        // 👇 使用 snapCenterRatio 来控制目标位置
        Vector3 targetPos = Vector3.Lerp(startPos, slotCenterPos, snapCenterRatio);

        // 强制摆正（平放），只保留玩家丢下的朝向
        Quaternion targetRot = Quaternion.Euler(0, transform.eulerAngles.y, 0);

        float t = 0;
        float duration = 0.15f;

        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            transform.position = Vector3.Lerp(startPos, targetPos, smoothT);
            transform.rotation = Quaternion.Slerp(startRot, targetRot, smoothT);

            yield return null;
        }

        transform.position = targetPos;
        transform.rotation = targetRot;
    }
}