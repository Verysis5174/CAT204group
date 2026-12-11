using System.Collections.Generic;
using UnityEngine;

public class CartGrab : MonoBehaviour
{
    [SerializeField] private Rigidbody cart;
    [SerializeField] private Transform cartHandle;
    [SerializeField] private Vector3 holdOffset = new Vector3(0f, -0.55f, 1.3f);
    [SerializeField] private float grabDistance = 3f;
    [SerializeField] private float maxFollowSpeed = 8f;

    [Header("Loose package pushing")]
    [SerializeField] private float packagePushForce = 8f;
    [SerializeField] private float maxPackagePushSpeed = 3f;

    private bool isHolding;
    public bool IsHoldingCart => isHolding;
    public Transform Grip => cartHandle;

    public bool IsAimedAt(Camera view) => view != null && cart != null &&
        Physics.Raycast(view.transform.position, view.transform.forward, out RaycastHit hit, grabDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.rigidbody == cart;

    private bool cartSetupValid;
    private Vector3 handleOffset;
    private Quaternion uprightRotationOffset;
    private float wheelOffset;
    private AudioSource wheels;

    private void SetWheelSound(bool moving)
    {
        if (wheels == null && moving)
        {
            if (cart.TryGetComponent(out wheels) && wheels.clip != null)
            {
                wheels.Play();
                return;
            }

            AudioClip clip = Resources.Load<AudioClip>("StationAudio/cart_wheels");
            if (clip == null) return;
            if (!cart.TryGetComponent(out wheels))
                wheels = cart.gameObject.AddComponent<AudioSource>();
            wheels.clip = clip;
            wheels.loop = true;
            wheels.spatialBlend = 1f;
            wheels.volume = 0.44f;
        }

        if (wheels == null) return;
        if (moving && !wheels.isPlaying) wheels.Play();
        else if (!moving && wheels.isPlaying) wheels.Stop();
    }
    private readonly RaycastHit[] floorHits = new RaycastHit[24];

    private readonly HashSet<Package> pushedPackagesThisStep =
        new HashSet<Package>();

    private void Awake()
    {
        if (cart == null || cartHandle == null)
            return;

        Vector3 cartForward =
            Vector3.ProjectOnPlane(cartHandle.forward, Vector3.up);

        if (cartForward.sqrMagnitude < 0.001f)
            return;

        Quaternion cartHeading =
            Quaternion.LookRotation(cartForward, Vector3.up);

        uprightRotationOffset = Quaternion.Inverse(cartHeading) * cart.rotation;
        handleOffset = Quaternion.Inverse(cart.rotation) *
                       (cartHandle.position - cart.position);

        cartSetupValid = true;
    }

    public bool TryTogglePush(Camera viewCamera)
    {
        if (isHolding)
        {
            Release();
            StationAudio.Play("cart");
            return true;
        }

        if (!cartSetupValid || cart == null || viewCamera == null ||
            cart.isKinematic)
            return false;

        Transform view = viewCamera.transform;

        if (!Physics.Raycast(
                view.position,
                view.forward,
                out RaycastHit hit,
                grabDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)
            || hit.rigidbody != cart)
            return false;

        float bottom = cart.position.y;
        foreach (MeshRenderer part in cart.GetComponentsInChildren<MeshRenderer>())
        {
            if (part.enabled && part.GetComponentInParent<Package>() == null)
                bottom = Mathf.Min(bottom, part.bounds.min.y);
        }
        wheelOffset = cart.position.y - bottom;

        cart.velocity = Vector3.zero;
        cart.angularVelocity = Vector3.zero;
        cart.isKinematic = true;
        isHolding = true;
        StationAudio.Play("cart");
        return true;
    }

    private void FixedUpdate()
    {
        if (!isHolding || cart == null)
            return;

        Quaternion heading =
            Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        Quaternion targetRotation = heading * uprightRotationOffset;

        Vector3 targetHandlePosition =
            transform.position + heading * holdOffset;

        Vector3 targetPosition =
            targetHandlePosition - targetRotation * handleOffset;

        targetPosition.y = cart.position.y;

        Vector3 movement = targetPosition - cart.position;
        float maxStepDistance = maxFollowSpeed * Time.fixedDeltaTime;

        if (movement.magnitude > maxStepDistance)
        {
            movement = movement.normalized * maxStepDistance;
            targetPosition = cart.position + movement;
        }

        float travelDistance = movement.magnitude;
        const float clearance = 0.03f;
        bool blocked = false;

        pushedPackagesThisStep.Clear();

        if (travelDistance > 0.001f)
        {
            Vector3 direction = movement / travelDistance;
            float allowedDistance = travelDistance;

            RaycastHit[] hits = cart.SweepTestAll(
                direction,
                travelDistance + clearance,
                QueryTriggerInteraction.Ignore);

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform))
                    continue;

                Package package =
                    hit.collider.GetComponentInParent<Package>();

                if (package != null)
                {
                    PushLoosePackage(package, direction, hit.normal);
                    continue;
                }

                if (Vector3.Dot(hit.normal, direction) >= -0.05f)
                    continue;

                allowedDistance = Mathf.Min(
                    allowedDistance,
                    Mathf.Max(0f, hit.distance - clearance));
            }

            blocked = allowedDistance < travelDistance;
            targetPosition = cart.position + direction * allowedDistance;
        }

        if (!TryFindGround(targetPosition, out float ground))
        {
            SetWheelSound(false);
            return;
        }

        targetPosition.y = ground + wheelOffset + 0.005f;
        if (!blocked)
            cart.MoveRotation(targetRotation);

        SetWheelSound((targetPosition - cart.position).sqrMagnitude > 0.0002f);
        cart.MovePosition(targetPosition);
    }

    private bool TryFindGround(Vector3 position, out float height)
    {
        Vector3 origin = new Vector3(position.x, cart.position.y - wheelOffset + 0.35f, position.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, floorHits, 0.55f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        height = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = floorHits[i];
            if (hit.normal.y < 0.7f || hit.rigidbody != null ||
                hit.collider.transform.IsChildOf(transform) ||
                hit.collider.transform.IsChildOf(cart.transform))
                continue;

            height = Mathf.Max(height, hit.point.y);
        }

        return !float.IsNegativeInfinity(height);
    }

    private void PushLoosePackage(
        Package package,
        Vector3 moveDirection,
        Vector3 hitNormal)
    {
        if (package == null || package.holder != null)
            return;

        // 已收纳进车篮的包裹跟车走，不参与推开逻辑。
        if (package.transform.IsChildOf(cart.transform))
            return;

        bool isLoosePackage =
            package.currentState == PackageState.InWarehouse ||
            package.currentState == PackageState.HeldByPlayer;

        if (!isLoosePackage)
            return;

        Rigidbody packageBody = package.GetComponent<Rigidbody>();

        if (packageBody == null || packageBody.isKinematic)
            return;

        if (!pushedPackagesThisStep.Add(package))
            return;

        Vector3 pushDirection =
            Vector3.ProjectOnPlane(-hitNormal, Vector3.up);

        if (pushDirection.sqrMagnitude < 0.001f)
        {
            pushDirection =
                Vector3.ProjectOnPlane(moveDirection, Vector3.up);
        }

        if (pushDirection.sqrMagnitude < 0.001f)
            return;

        pushDirection.Normalize();

        float speedAwayFromCart =
            Vector3.Dot(packageBody.velocity, pushDirection);

        if (speedAwayFromCart < maxPackagePushSpeed)
        {
            packageBody.AddForce(
                pushDirection * packagePushForce,
                ForceMode.Force);
        }
    }

    private void Release()
    {
        SetWheelSound(false);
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