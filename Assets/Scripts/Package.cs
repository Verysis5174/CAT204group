using UnityEngine;
using System.Collections;

public enum PackageState { InWarehouse, HeldByPlayer, OnShelf, HeldByCustomer, Delivered }

public class Package : MonoBehaviour
{
    public MonoBehaviour holder;
    public Transform holdPoint;
    public string targetSlotID;
    public bool isPlaced = false;
    public float snapCenterRatio = 0f;
    public PackageState currentState = PackageState.InWarehouse;

    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    public void OnPickedUp()
    {
        isPlaced = false;
        currentState = PackageState.HeldByPlayer;

        if (rb != null)
        {
            rb.isKinematic = false; // 👈 开启物理，允许修改速度
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true; // 👈 瞬间再锁死
        }
    }

    public void FreezeOnShelf(Vector3 slotCenterPos)
    {
        if (isPlaced) return;
        isPlaced = true;
        currentState = PackageState.OnShelf;

        if (rb != null)
        {
            rb.isKinematic = false;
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
        Vector3 targetPos = Vector3.Lerp(startPos, slotCenterPos, snapCenterRatio);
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

    public void HandOverTo(MonoBehaviour newHolder, Transform newHoldPoint)
    {
        holder = newHolder;
        holdPoint = newHoldPoint;
        if (newHoldPoint == null) return;
        transform.SetParent(newHoldPoint, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
    }
}