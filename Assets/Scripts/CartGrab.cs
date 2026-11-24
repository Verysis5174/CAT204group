using UnityEngine;

public class CartGrab : MonoBehaviour
{
    [SerializeField] private Rigidbody cart;
    [SerializeField] private Transform cartHandle;
    [SerializeField] private Vector3 holdOffset = new Vector3(0f, -0.55f, 1.3f);
    [SerializeField] private float grabDistance = 3f;

    private Camera playerCamera;
    private bool isHolding;
    public bool IsHoldingCart => isHolding;
    private bool cartSetupValid;
    private Vector3 handleOffset;
    private Quaternion uprightRotationOffset;
    private float uprightCartHeight;

    private void Awake()
    {
        playerCamera = GetComponentInChildren<Camera>();

        if (cart == null || cartHandle == null)
            return;

        // 开始游戏时，车应当正着停在地上。
        Vector3 cartForward = Vector3.ProjectOnPlane(cartHandle.forward, Vector3.up);
        if (cartForward.sqrMagnitude < 0.001f)
            return;

        Quaternion cartHeading = Quaternion.LookRotation(cartForward, Vector3.up);
        uprightRotationOffset = Quaternion.Inverse(cartHeading) * cart.rotation;
        handleOffset = Quaternion.Inverse(cart.rotation) * (cartHandle.position - cart.position);
        uprightCartHeight = cart.position.y;
        cartSetupValid = true;
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.F))
            return;

        if (isHolding)
        {
            Release();
            return;
        }

        if (!cartSetupValid || cart == null || playerCamera == null || cart.isKinematic)
            return;

        Transform view = playerCamera.transform;
        if (!Physics.Raycast(view.position, view.forward, out RaycastHit hit,
                grabDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.rigidbody != cart)
            return;

        cart.velocity = Vector3.zero;
        cart.angularVelocity = Vector3.zero;
        cart.isKinematic = true;
        isHolding = true;
    }

    private void FixedUpdate()
    {
        if (!isHolding || cart == null)
            return;

        Quaternion heading = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Quaternion targetRotation = heading * uprightRotationOffset;

        Vector3 targetHandlePosition = playerCamera.transform.position + heading * holdOffset;
        Vector3 targetPosition = targetHandlePosition - targetRotation * handleOffset;
        targetPosition.y = uprightCartHeight;

        Vector3 movement = targetPosition - cart.position;
        float travelDistance = movement.magnitude;
        const float clearance = 0.03f;
        bool blocked = false;

        if (travelDistance > 0.001f)
        {
            Vector3 direction = movement / travelDistance;
            float allowedDistance = travelDistance;

            RaycastHit[] hits = cart.SweepTestAll(
                direction, travelDistance + clearance, QueryTriggerInteraction.Ignore);

            foreach (RaycastHit hit in hits)
            {
                // 忽略玩家、车里的快递和脚下的地面。
                if (hit.collider.transform.IsChildOf(transform)
                    || hit.collider.GetComponentInParent<Package>() != null
                    || Vector3.Dot(hit.normal, direction) >= -0.05f)
                    continue;

                allowedDistance = Mathf.Min(
                    allowedDistance, Mathf.Max(0f, hit.distance - clearance));
            }

            blocked = allowedDistance < travelDistance;
            targetPosition = cart.position + direction * allowedDistance;
        }

        if (!blocked)
            cart.MoveRotation(targetRotation);

        cart.MovePosition(targetPosition);
    }

    private void Release()
    {
        isHolding = false;

        if (cart != null)
            cart.isKinematic = false;
    }

    private void OnDisable()
    {
        if (isHolding)
            Release();
    }
}