using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public Transform playerHoldPoint;
    public Package heldPackage;

    [Header("移动")]
    public float walkSpeed = 5f;
    public float runSpeed = 8f;
    public float jumpHeight = 1.2f;
    public float gravity = -20f;

    [Header("视角")]
    public Transform cameraHolder;
    public float mouseSensitivity = 2f;
    public float maxLookAngle = 85f;
    public bool holdToLook = false;

    [Header("交互")]
    public float interactDistance = 4f;
    public float aimRadius = 0.5f;

    [Header("投掷")]
    public float throwForce = 8f;

    [Header("下蹲")]
    public float crouchSpeed = 2.5f;
    public float standHeight = 2f;
    public float crouchHeight = 1f;
    public float crouchCamY = 0.8f;
    private float standCamY;

    [Header("攻击/推搡")]
    public float attackRange = 2.5f;
    public float attackRadius = 1.5f;
    public float attackCooldown = 0.5f;
    private float nextAttackTime = 0f;

    private CharacterController controller;
    private Camera cam;
    private Transform holdPoint;
    private Vector3 verticalVelocity;
    private float xRotation = 0f;

    private GameObject heldObject;
    private Rigidbody heldRb;
    private string rayDebug = "";

    private float pickupCooldown = 0f;

    // 举起的顾客
    private CustomerAI carriedCustomer;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        cam = GetComponentInChildren<Camera>();
        if (cam == null) cam = Camera.main;

        if (cameraHolder == null && cam != null)
            cameraHolder = cam.transform.parent;

        GameObject hp = new GameObject("HoldPoint");
        hp.transform.SetParent(cam.transform);
        hp.transform.localPosition = new Vector3(0, 0, 1.2f);
        holdPoint = hp.transform;
        playerHoldPoint = holdPoint;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (cameraHolder != null)
            standCamY = cameraHolder.localPosition.y;
    }

    void Update()
    {
        if (pickupCooldown > 0) pickupCooldown -= Time.deltaTime;

        Look(); // 【修复】补上了丢失的 Look 方法
        Move();
        HandleInteraction();

        if (Input.GetMouseButtonDown(0) && Time.time >= nextAttackTime && carriedCustomer == null)
        {
            Attack();
        }
    }

    // 【修复】补上了视角控制
    void Look()
    {
        if (holdToLook && !Input.GetMouseButton(0)) return;
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        transform.Rotate(Vector3.up * mouseX);

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);
        if (cameraHolder != null)
            cameraHolder.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }

    void Move()
    {
        bool isCrouching = Input.GetKey(KeyCode.LeftControl);

        float targetHeight = isCrouching ? crouchHeight : standHeight;
        controller.height = Mathf.Lerp(controller.height, targetHeight, Time.deltaTime * 10f);
        controller.center = new Vector3(0, controller.height / 2f, 0);

        if (cameraHolder != null)
        {
            float targetCamY = isCrouching ? crouchCamY : standCamY;
            Vector3 camLocalPos = cameraHolder.localPosition;
            camLocalPos.y = Mathf.Lerp(camLocalPos.y, targetCamY, Time.deltaTime * 10f);
            cameraHolder.localPosition = camLocalPos;
        }

        bool grounded = controller.isGrounded;
        if (grounded && verticalVelocity.y < 0f) verticalVelocity.y = -2f;

        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");
        Vector3 move = transform.right * h + transform.forward * v;
        if (move.magnitude > 1f) move.Normalize();

        float currentSpeed = isCrouching ? crouchSpeed : (Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed);

        // 如果举着顾客，速度减半
        if (carriedCustomer != null) currentSpeed *= 0.2f;

        controller.Move(move * currentSpeed * Time.deltaTime);

        if (Input.GetButtonDown("Jump") && grounded && !isCrouching && carriedCustomer == null)
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity.y += gravity * Time.deltaTime;
        controller.Move(verticalVelocity * Time.deltaTime);
    }

    void HandleInteraction()
    {
        if (cam == null) return;

        // 如果举着顾客，按E放下，按Q扔出
        if (carriedCustomer != null)
        {
            rayDebug = "举着顾客！← 按 E 放下 | 按 Q 扔出";
            if (Input.GetKeyDown(KeyCode.E))
            {
                carriedCustomer.StopBeingCarried();
                carriedCustomer = null;
            }
            else if (Input.GetKeyDown(KeyCode.Q))
            {
                carriedCustomer.BeThrown(cam.transform.forward * 4.5f + Vector3.up * 1f); // 抛物线扔出
                carriedCustomer = null;
            }
            return; // 举着人的时候，不执行捡快递逻辑
        }

        if (heldObject == null)
            HandlePickup();
        else
            HandleHoldState();
    }

    void HandlePickup()
    {
        GameObject target = FindPackageUnderAim();
        if (target != null)
        {
            rayDebug = "瞄准：" + target.name + "  ← 按 E 拾取";
            if (Input.GetKeyDown(KeyCode.E))
                Pickup(target);
        }
        else
        {
            // 没包裹，看看面前有没有人
            // 【修复】这里改为 RaycastHit[]
            RaycastHit[] hits = Physics.SphereCastAll(cam.transform.position, 1f, cam.transform.forward, 2.5f);
            foreach (var hit in hits)
            {
                // 【修复】改用 hit.transform 获取组件，避免过时警告
                CustomerAI ai = hit.transform.GetComponentInParent<CustomerAI>();
                if (ai != null && ai.currentState != CustomerAI.AIState.Carried && ai.currentState != CustomerAI.AIState.Thrown)
                {
                    rayDebug = "瞄准顾客：" + ai.name + " ← 按 E 举起";
                    if (Input.GetKeyDown(KeyCode.E))
                    {
                        carriedCustomer = ai;
                        ai.StartBeingCarried(playerHoldPoint);
                        break;
                    }
                    return;
                }
            }
            rayDebug = "准星附近空无一物";
        }
    }

    void HandleHoldState()
    {
        rayDebug = "手持中：" + heldObject.name + "  ← 按 E 放置/递交 | 按 Q 投掷";

        if (Input.GetKeyDown(KeyCode.E))
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, 3f);
            foreach (var hit in hits)
            {
                // 【修复】用 hit.transform
                CustomerAI ai = hit.transform.GetComponentInParent<CustomerAI>();
                if (ai != null && ai.TryReceiveFromPlayer(this))
                {
                    return;
                }
            }

            GameObject obj = heldObject;
            Package pkg = obj.GetComponent<Package>();

            obj.transform.SetParent(null, true);
            if (pkg != null)
            {
                pkg.isPlaced = false;
                pkg.holder = null;
            }

            obj.transform.position -= cam.transform.forward * 0.05f;

            if (heldRb != null)
            {
                heldRb.isKinematic = false;
                heldRb.velocity = Vector3.zero;
                heldRb.angularVelocity = Vector3.zero;
                heldRb.AddForce(cam.transform.forward * 1.5f, ForceMode.Impulse);
            }

            heldObject = null;
            heldRb = null;
            Debug.Log("包裹已放置（地面/货架）。");
        }
        else if (Input.GetKeyDown(KeyCode.Q))
        {
            Throw();
        }
    }

    void Attack()
    {
        nextAttackTime = Time.time + attackCooldown;
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        if (Physics.SphereCast(ray, 0.5f, out RaycastHit hit, attackRange))
        {
            // 【修复】用 hit.transform
            CustomerAI ai = hit.transform.GetComponentInParent<CustomerAI>();
            if (ai != null)
            {
                Vector3 pushDir = ai.transform.position - transform.position;
                pushDir.y = 0;
                pushDir.Normalize();
                ai.OnHit(pushDir, 0.6f);
                rayDebug = "推搡了顾客！";
            }
        }
    }

    GameObject FindPackageUnderAim()
    {
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            if (hit.collider.CompareTag("Package"))
                return hit.collider.gameObject;
        }

        RaycastHit[] hits = Physics.SphereCastAll(ray, aimRadius, interactDistance);
        GameObject nearest = null;
        float nearestDist = float.MaxValue;

        foreach (var h in hits)
        {
            if (h.collider.CompareTag("Package"))
            {
                if (h.distance < nearestDist)
                {
                    nearestDist = h.distance;
                    nearest = h.collider.gameObject;
                }
            }
        }
        return nearest;
    }

    void Pickup(GameObject obj)
    {
        heldObject = obj;
        heldRb = obj.GetComponent<Rigidbody>();

        ShelfSlot[] allSlots = FindObjectsOfType<ShelfSlot>();
        foreach (var slot in allSlots)
        {
            if (slot.currentPackage == obj)
            {
                slot.isOccupied = false;
                slot.currentPackage = null;
                break;
            }
        }

        Package pkg = obj.GetComponent<Package>();
        if (pkg != null) pkg.OnPickedUp();

        if (heldRb != null) heldRb.isKinematic = true;

        obj.transform.SetParent(holdPoint, true);
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localRotation = Quaternion.identity;

        if (pkg != null) pkg.HandOverTo(this, holdPoint);

        pickupCooldown = 0.5f;
    }

    public Package GetHeldPackage()
    {
        if (heldObject == null) return null;
        return heldObject.GetComponent<Package>();
    }

    public Package GivePackageToCustomer()
    {
        if (heldObject == null) return null;
        Package pkg = heldObject.GetComponent<Package>();
        heldObject.transform.SetParent(null, true);
        if (pkg != null) pkg.holder = null;
        heldObject = null;
        heldRb = null;
        return pkg;
    }

    public bool CanGiveToCustomer()
    {
        return pickupCooldown <= 0f;
    }

    void Throw()
    {
        GameObject obj = heldObject;
        Rigidbody rb = heldRb;
        obj.transform.SetParent(null);

        Package pkg = obj.GetComponent<Package>();
        if (pkg != null) pkg.holder = null;

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.AddForce(cam.transform.forward * throwForce, ForceMode.Impulse);
        }

        heldObject = null;
        heldRb = null;
    }

    void OnGUI()
    {
        GUI.color = Color.yellow;
        GUI.Label(new Rect(20, 20, 900, 40), rayDebug);
    }

    public bool HasPackage()
    {
        return heldObject != null;
    }

    public void PickUpPackage(Package pkg)
    {
        if (pkg == null) return;
        if (HasPackage()) return;
        heldPackage = pkg;
        pkg.HandOverTo(this, playerHoldPoint);
    }

    public void ClearHand()
    {
        heldPackage = null;
    }
}