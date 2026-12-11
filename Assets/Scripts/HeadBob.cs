using UnityEngine;

public class HeadBob : MonoBehaviour
{
    [Header("普通移动时的晃动幅度")]
    public float verticalAmplitude = 0.04f;
    public float horizontalAmplitude = 0.015f;

    [Header("普通移动时的晃动速度")]
    public float bobFrequency = 1.8f;
    public float runBoost = 1.4f;
    public float smoothTime = 0.1f;

    [Header("移动速度参考值")]
    public float walkReferenceSpeed = 5f;
    public float runReferenceSpeed = 8f;

    [Header("举起顾客时")]
    public float carryShakeMultiplier = 2.5f;
    public float carryFrequencyMultiplier = 1f;

    private Vector3 basePos;
    private Vector3 offset;
    private Vector3 offsetVel;
    private Vector3 lastRootPos;
    private float cycle;

    private CharacterController cc;
    private CartGrab cartGrab;
    private PlayerController playerController;

    void Start()
    {
        cc = GetComponentInParent<CharacterController>();
        cartGrab = GetComponentInParent<CartGrab>();
        playerController = GetComponentInParent<PlayerController>();

        basePos = transform.localPosition;
        lastRootPos = transform.root.position;
    }

    void LateUpdate()
    {
        if (cc == null || Time.deltaTime <= 0f)
            return;

        Vector3 currentRootPos = transform.root.position;
        Vector3 deltaMove = currentRootPos - lastRootPos;
        deltaMove.y = 0f;
        lastRootPos = currentRootPos;

        float currentSpeed = deltaMove.magnitude / Mathf.Max(Time.deltaTime, 0.001f);

        bool isPushingCart = cartGrab != null && cartGrab.IsHoldingCart;
        bool isCarryingCustomer =
            playerController != null && playerController.IsCarryingCustomer;

        bool shouldBob = cc.isGrounded && currentSpeed > 0.2f;

        float shakeMultiplier = isCarryingCustomer ? carryShakeMultiplier : 1f;
        if (isPushingCart)
            shakeMultiplier *= 0.4f;
        float frequencyMultiplier =
            isCarryingCustomer ? carryFrequencyMultiplier : 1f;

        Vector3 targetOffset = Vector3.zero;

        if (shouldBob)
        {
            float refSpeed = Input.GetKey(KeyCode.LeftShift)
                ? runReferenceSpeed
                : walkReferenceSpeed;

            float speedFactor = Mathf.Clamp(
                currentSpeed / refSpeed,
                0.5f,
                runBoost
            );

            cycle += Time.deltaTime
                * bobFrequency
                * frequencyMultiplier
                * speedFactor
                * Mathf.PI
                * 2f;

            if (cycle > Mathf.PI * 2f)
                cycle -= Mathf.PI * 2f;

            targetOffset.y =
                -Mathf.Sin(cycle * 2f)
                * verticalAmplitude
                * shakeMultiplier
                * speedFactor;

            targetOffset.x =
                Mathf.Sin(cycle)
                * horizontalAmplitude
                * shakeMultiplier
                * speedFactor;
        }

        offset = Vector3.SmoothDamp(
            offset,
            targetOffset,
            ref offsetVel,
            smoothTime
        );

        transform.localPosition = basePos + offset;
    }
}