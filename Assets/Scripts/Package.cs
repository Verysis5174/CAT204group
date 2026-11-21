using UnityEngine;
using System.Collections;

public class Package : MonoBehaviour
{
    public string targetSlotID;
    private Rigidbody rb;
    private bool isPlaced = false;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    public void FreezeOnShelf(Vector3 slotCenterPos)
    {
        if (isPlaced) return;
        isPlaced = true;

        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true; // 关闭物理
        }

        // 开始平滑扶正并轻轻拉向格子中心
        StartCoroutine(SnapToShelfRoutine(slotCenterPos));
    }

    private IEnumerator SnapToShelfRoutine(Vector3 slotCenterPos)
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;

        // 目标位置：只往格子中心靠拢 30% 的距离，保留玩家扔包裹时的随机性
        Vector3 targetPos = Vector3.Lerp(startPos, slotCenterPos, 0.3f);

        // 目标旋转：强制 X 和 Z 归零（平放），只保留 Y 轴原本的朝向
        Quaternion targetRot = Quaternion.Euler(0, transform.eulerAngles.y, 0);

        float t = 0;
        float duration = 0.15f; // 0.15秒的平滑过渡，肉眼看不出突兀

        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            // 用 SmoothStep 让过渡更丝滑
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            transform.position = Vector3.Lerp(startPos, targetPos, smoothT);
            transform.rotation = Quaternion.Slerp(startRot, targetRot, smoothT);

            yield return null;
        }

        // 确保最后绝对精准
        transform.position = targetPos;
        transform.rotation = targetRot;
    }
}