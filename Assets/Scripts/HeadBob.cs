using UnityEngine;

public class HeadBob : MonoBehaviour
{
    [Header("幅度（越小越不晕）")]
    public float verticalAmplitude = 0.04f;
    public float horizontalAmplitude = 0.015f;

    [Header("节奏")]
    public float bobFrequency = 1.8f;
    public float runBoost = 1.4f;
    public float smoothTime = 0.1f;

    [Header("参考速度（与PlayerController对应）")]
    public float walkReferenceSpeed = 5f;
    public float runReferenceSpeed = 8f;

    private Vector3 basePos;
    private Vector3 offset;
    private Vector3 offsetVel;
    private Vector3 lastRootPos;
    private float cycle;
    private CharacterController cc;
    private CartGrab cartGrab;

    void Start()
    {
        cc = GetComponentInParent<CharacterController>();
        cartGrab = GetComponentInParent<CartGrab>();

        basePos = transform.localPosition;
        lastRootPos = transform.root.position;
    }

    void LateUpdate()
    {
        if (cc == null)
            return;

        Vector3 currentRootPos = transform.root.position;
        Vector3 deltaMove = currentRootPos - lastRootPos;
        deltaMove.y = 0f;
        lastRootPos = currentRootPos;

        float currentSpeed = deltaMove.magnitude / Mathf.Max(Time.deltaTime, 0.001f);
        bool isPushingCart = cartGrab != null && cartGrab.IsHoldingCart;
        bool shouldBob = !isPushingCart && cc.isGrounded && currentSpeed > 0.2f;

        // 推车时目标偏移为零，镜头会平滑回到原位。
        Vector3 targetOffset = Vector3.zero;

        if (shouldBob)
        {
            float refSpeed = Input.GetKey(KeyCode.LeftShift)
                ? runReferenceSpeed
                : walkReferenceSpeed;
            float speedFactor = Mathf.Clamp(currentSpeed / refSpeed, 0.5f, runBoost);

            cycle += Time.deltaTime * bobFrequency * speedFactor * Mathf.PI * 2f;
            if (cycle > Mathf.PI * 2f)
                cycle -= Mathf.PI * 2f;

            targetOffset.y = -Mathf.Sin(cycle * 2f) * verticalAmplitude * speedFactor;
            targetOffset.x = Mathf.Sin(cycle) * horizontalAmplitude * speedFactor;
        }

        offset = Vector3.SmoothDamp(offset, targetOffset, ref offsetVel, smoothTime);
        transform.localPosition = basePos + offset;
    }
}