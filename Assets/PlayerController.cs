using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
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

    // 👇 新增：下蹲参数区
    [Header("下蹲")]
    public float crouchSpeed = 2.5f;       // 下蹲时的移动速度
    public float standHeight = 2f;         // 站立时胶囊体高度
    public float crouchHeight = 1f;        // 下蹲时胶囊体高度
    public float crouchCamY = 0.8f;        // 下蹲时相机的本地 Y 坐标
    private float standCamY;               // 记录站立时的相机 Y 坐标

    private CharacterController controller;
    private Camera cam;
    private Transform holdPoint;
    private Vector3 verticalVelocity;
    private float xRotation = 0f;

    private GameObject heldObject;
    private Rigidbody heldRb;
    private string rayDebug = "";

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

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // 👇 新增：记录初始站立时的相机高度
        if (cameraHolder != null)
            standCamY = cameraHolder.localPosition.y;
    }

    void Update()
    {
        Look();
        Move();
        HandleInteraction();
    }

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

    // 👇 替换：整个 Move 方法换成了包含下蹲逻辑的版本
    void Move()
    {
        // 1. 下蹲检测（按住左 Ctrl 下蹲）
        bool isCrouching = Input.GetKey(KeyCode.LeftControl);

        // 平滑修改 CharacterController 的高度
        float targetHeight = isCrouching ? crouchHeight : standHeight;
        controller.height = Mathf.Lerp(controller.height, targetHeight, Time.deltaTime * 10f);
        controller.center = new Vector3(0, controller.height / 2f, 0); // 保证胶囊体底部贴地

        // 平滑修改相机高度
        if (cameraHolder != null)
        {
            float targetCamY = isCrouching ? crouchCamY : standCamY;
            Vector3 camLocalPos = cameraHolder.localPosition;
            camLocalPos.y = Mathf.Lerp(camLocalPos.y, targetCamY, Time.deltaTime * 10f);
            cameraHolder.localPosition = camLocalPos;
        }

        // 2. 移动逻辑
        bool grounded = controller.isGrounded;
        if (grounded && verticalVelocity.y < 0f) verticalVelocity.y = -2f;

        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");
        Vector3 move = transform.right * h + transform.forward * v;
        if (move.magnitude > 1f) move.Normalize();

        // 下蹲时速度变慢
        float currentSpeed = isCrouching ? crouchSpeed : (Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed);
        controller.Move(move * currentSpeed * Time.deltaTime);

        if (Input.GetButtonDown("Jump") && grounded && !isCrouching) // 下蹲时不能跳
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity.y += gravity * Time.deltaTime;
        controller.Move(verticalVelocity * Time.deltaTime);
    }

    void HandleInteraction()
    {
        if (cam == null) return;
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
            rayDebug = "准星附近没有包裹";
        }
    }

    void HandleHoldState()
    {
        rayDebug = "手持中：" + heldObject.name + "  ← 按 E 放置 | 按 Q 投掷";

        if (Input.GetKeyDown(KeyCode.E))
        {
            GameObject obj = heldObject;
            Package pkg = obj.GetComponent<Package>();

            // 解除父子关系
            obj.transform.SetParent(null, true);
            if (pkg != null) pkg.isPlaced = false;

            obj.transform.position -= cam.transform.forward * 0.05f;

            if (heldRb != null)
            {
                heldRb.isKinematic = false; // 开启物理掉落
                heldRb.velocity = Vector3.zero;
                heldRb.angularVelocity = Vector3.zero;

                // 轻轻推出去（不管你是朝上还是朝下，它都会顺着视线掉落）
                heldRb.AddForce(cam.transform.forward * 1.5f, ForceMode.Impulse);
            }

            heldObject = null;
            heldRb = null;
            Debug.Log("包裹已递出！");
        }
        else if (Input.GetKeyDown(KeyCode.Q))
        {
            // 现在的 Q 键先用最基础的扔，不搞特殊判定
            GameObject obj = heldObject;
            Rigidbody rb = obj.GetComponent<Rigidbody>();
            obj.transform.SetParent(null, true);
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.AddForce(cam.transform.forward * throwForce, ForceMode.Impulse);
            }
            heldObject = null;
            heldRb = null;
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

        // 拿起包裹时，告诉货架：这层空了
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
    }

    void Drop()
    {
        heldObject.transform.SetParent(null);
        if (heldRb != null) heldRb.isKinematic = false;
        heldObject = null;
        heldRb = null;
    }

    void Throw()
    {
        GameObject obj = heldObject;
        Rigidbody rb = heldRb;

        obj.transform.SetParent(null);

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
}