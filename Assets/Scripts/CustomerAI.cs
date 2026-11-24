using TMPro;
using UnityEngine;
using System.Collections;

public class CustomerAI : MonoBehaviour
{
    [Header("状态")]
    public CustomerType customerType;
    public string wantedSlotID;

    private Package targetPackage;
    private Transform checkoutZone;
    private Transform playerTransform;
    private TextMeshPro textBubble;
    private TextMeshPro patienceBubble;
    private float helpWaitTime;
    private bool leftBecauseOfWait;

    private const float HelpWaitLimit = 30f;
    private const float PatienceWarningTime = 10f;
    private const float AngryWarningTime = 20f;
    private Vector3 homePosition;
    private Transform entrancePoint;

    public enum AIState { MoveToEntrance, Wander, MoveToShelf, MoveToPlayer, WaitForPlayer, MoveToCheckout, ChasePlayer, Leave, Carried, Thrown }
    public AIState currentState;

    private float stareTimer = 5f;
    private bool isStaring = false;
    private float giveCooldown = 0f;
    private bool isKnockedBack = false;

    private Rigidbody rb;
    private Collider col;
    private float thrownTime = 0f;
    private AIState stateBeforeCarried;

    private float wanderTimer = 4f;
    private Vector3 wanderTargetPos;

    // ===== 侧步绕行相关（新增） =====
    private Vector3 lastCheckPos;
    private float stuckTimer = 0f;
    private float sideStepTimer = 0f;
    private Vector3 sideStepDir = Vector3.zero;

    public void Setup(CustomerType type, string slotID, Package pkg, Transform checkout, Transform player, Vector3 spawnPos, Transform entrance)
    {
        customerType = type;
        wantedSlotID = slotID;
        targetPackage = pkg;
        checkoutZone = checkout;
        playerTransform = player;
        homePosition = spawnPos;
        entrancePoint = entrance;

        rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        col = GetComponent<Collider>();
        if (col == null) col = gameObject.AddComponent<CapsuleCollider>();

        GameObject textObj = new GameObject("Bubble");
        textObj.transform.SetParent(transform);
        textObj.transform.localPosition = new Vector3(0, 2f, 0);
        textObj.transform.localRotation = Quaternion.identity;

        textBubble = textObj.AddComponent<TextMeshPro>();
        textBubble.alignment = TextAlignmentOptions.Center;
        textBubble.fontSize = 2;
        textBubble.color = Color.black;

        if (customerType == CustomerType.NeedsHelpAtDoor || customerType == CustomerType.FollowsPlayer)
        {
            GameObject patienceObject = new GameObject("PatienceBubble");
            patienceObject.transform.SetParent(transform, false);
            patienceObject.transform.localPosition = new Vector3(0f, 2.65f, 0f);

            patienceBubble = patienceObject.AddComponent<TextMeshPro>();
            patienceBubble.alignment = TextAlignmentOptions.Center;
            patienceBubble.fontSize = 2f;
            patienceObject.SetActive(false);
        }

        currentState = AIState.MoveToEntrance;
        lastCheckPos = spawnPos;   // ← 新增：初始化卡住检测基准点

        if (customerType == CustomerType.SelfService) textBubble.text = $"Self Pickup\n{wantedSlotID}";
        else if (customerType == CustomerType.NeedsHelpAtDoor) textBubble.text = $"Need Help\n{wantedSlotID}";
        else if (customerType == CustomerType.FollowsPlayer) textBubble.text = $"Help me!\n{wantedSlotID}";
        else if (customerType == CustomerType.Thief) textBubble.text = "";
    }

    void Update()
    {
        if (giveCooldown > 0) giveCooldown -= Time.deltaTime;
        if (isKnockedBack) return;

        if (currentState == AIState.Thrown)
        {
            if (Time.time - thrownTime > 2.5f || (transform.position.y <= 1.5f && rb.velocity.magnitude < 1.0f))
            {
                StopBeingThrown();
            }
            return;
        }

        if (currentState == AIState.Carried) return;

        switch (currentState)
        {
            case AIState.MoveToEntrance:
                if (entrancePoint != null)
                {
                    MoveTowards(entrancePoint.position);
                    if (Vector3.Distance(transform.position, entrancePoint.position) < 1.0f) EnterPostEntranceState();
                }
                else EnterPostEntranceState();
                break;

            case AIState.Wander:
                wanderTimer -= Time.deltaTime;
                if (wanderTargetPos == Vector3.zero || Vector3.Distance(transform.position, wanderTargetPos) < 0.5f)
                {
                    Vector3 randomDir = Random.insideUnitSphere * 3f;
                    randomDir.y = 0;
                    wanderTargetPos = transform.position + randomDir;
                }
                MoveTowards(wanderTargetPos, 1.5f);
                if (wanderTimer <= 0) currentState = AIState.MoveToShelf;
                break;

            case AIState.MoveToShelf:
                if (targetPackage != null)
                {
                    float speed = (customerType == CustomerType.Thief) ? 2f : 3f;
                    MoveTowards(targetPackage.transform.position, speed);

                    if (Vector3.Distance(transform.position, targetPackage.transform.position) < 1.5f)
                    {
                        TakePackage(targetPackage);
                        if (customerType == CustomerType.Thief)
                        {
                            textBubble.text = "Hehe...";
                            textBubble.color = Color.magenta;
                            currentState = AIState.Leave;
                        }
                        else
                        {
                            currentState = AIState.MoveToCheckout;
                            textBubble.text = "To Checkout...";
                        }
                    }
                }
                break;

            case AIState.MoveToPlayer:
            case AIState.WaitForPlayer:
                helpWaitTime += Time.deltaTime;
                if (helpWaitTime >= HelpWaitLimit)
                {
                    LeaveBecauseOfWait();
                    break;
                }

                HandleHelpStates();
                break;

            case AIState.MoveToCheckout:
                if (targetPackage == null || targetPackage.holder != this)
                {
                    if (targetPackage != null && targetPackage.holder is PlayerController)
                    {
                        textBubble.text = "GIVE IT BACK!";
                        textBubble.color = Color.red;
                        currentState = AIState.ChasePlayer;
                    }
                    else
                    {
                        textBubble.text = "My package...";
                        currentState = AIState.Leave;
                    }
                    break;
                }

                if (checkoutZone != null)
                {
                    MoveTowards(checkoutZone.position);
                    if (Vector3.Distance(transform.position, checkoutZone.position) < 1.5f)
                    {
                        if (targetPackage != null)
                        {
                            targetPackage.currentState = PackageState.Delivered;
                            targetPackage.gameObject.SetActive(false);
                        }
                        textBubble.text = "Done!";
                        currentState = AIState.Leave;
                    }
                }
                break;

            case AIState.ChasePlayer:
                HandleChasePlayer();
                break;

            case AIState.Leave:
                Vector3 leaveTarget = (customerType == CustomerType.Thief) ? entrancePoint.position : homePosition;
                MoveTowards(leaveTarget, 3.5f);
                if (Vector3.Distance(transform.position, leaveTarget) < 1.5f) Destroy(gameObject);
                break;
        }
    }

    private void LeaveBecauseOfWait()
    {
        leftBecauseOfWait = true;
        currentState = AIState.Leave;
        textBubble.text = string.Empty;

        if (targetPackage == null)
            return;

        foreach (ShelfSlot slot in FindObjectsOfType<ShelfSlot>())
        {
            if (slot.currentPackage == targetPackage.gameObject)
            {
                slot.isClaimed = false;
                break;
            }
        }
    }

    private void LateUpdate()
    {
        // Keep the existing request text facing the camera, like the patience text.
        Camera view = Camera.main;
        if (view != null && textBubble != null)
            textBubble.transform.rotation = view.transform.rotation;

        if (patienceBubble == null)
            return;

        bool isWaitingForHelp = currentState == AIState.MoveToPlayer
            || currentState == AIState.WaitForPlayer;
        bool showPatience = leftBecauseOfWait
            || (isWaitingForHelp && helpWaitTime >= PatienceWarningTime);

        patienceBubble.gameObject.SetActive(showPatience);
        if (!showPatience)
            return;

        if (leftBecauseOfWait)
        {
            patienceBubble.text = "I waited too long!";
            patienceBubble.color = Color.red;
        }
        else
        {
            int secondsLeft = Mathf.CeilToInt(HelpWaitLimit - helpWaitTime);
            bool isAngry = helpWaitTime >= AngryWarningTime;
            patienceBubble.text = isAngry
                ? $"Angry: {secondsLeft}s"
                : $"Getting impatient: {secondsLeft}s";
            patienceBubble.color = isAngry ? Color.red : new Color(1f, 0.55f, 0f);
        }

        if (view != null)
            patienceBubble.transform.rotation = view.transform.rotation;
    }

    private void EnterPostEntranceState()
    {
        if (customerType == CustomerType.SelfService) currentState = AIState.MoveToShelf;
        else if (customerType == CustomerType.NeedsHelpAtDoor) currentState = AIState.WaitForPlayer;
        else if (customerType == CustomerType.FollowsPlayer) currentState = AIState.MoveToPlayer;
        else if (customerType == CustomerType.Thief) currentState = AIState.Wander;
    }

    public void StartBeingCarried(Transform holdPoint)
    {
        stateBeforeCarried = currentState;
        currentState = AIState.Carried;

        if (rb != null) rb.isKinematic = true;
        if (col != null) col.enabled = false;

        transform.SetParent(holdPoint);
        transform.localPosition = new Vector3(0.6f, 1.0f, 1.0f);
        transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        textBubble.text = "Put me down!";
        textBubble.color = Color.red;
    }

    public void StopBeingCarried()
    {
        currentState = stateBeforeCarried;
        transform.SetParent(null);
        if (col != null) col.enabled = true;

        transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);

        if (customerType == CustomerType.Thief && textBubble.text == "Put me down!")
        {
            if (targetPackage != null && targetPackage.holder == this)
            {
                textBubble.text = "Hehe...";
                textBubble.color = Color.magenta;
            }
            else
            {
                textBubble.text = "";
                textBubble.color = Color.black;
            }
        }
        else
        {
            textBubble.text = "Let me go!";
            textBubble.color = Color.black;
        }
    }

    public void BeThrown(Vector3 force)
    {
        currentState = AIState.Thrown;
        thrownTime = Time.time;

        transform.SetParent(null);
        if (col != null) col.enabled = true;

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.velocity = Vector3.zero;
            rb.AddForce(force, ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * 15f, ForceMode.Impulse);
        }
        textBubble.text = "WAAAAH!";
        textBubble.color = Color.white;
    }

    public void StopBeingThrown()
    {
        currentState = stateBeforeCarried;

        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        if (transform.position.y > 2.0f)
        {
            transform.position = new Vector3(transform.position.x, 1.0f, transform.position.z);
        }

        transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);

        if (customerType == CustomerType.Thief && targetPackage != null && targetPackage.holder == this)
        {
            textBubble.text = "Hehe...";
            textBubble.color = Color.magenta;
        }
        else
        {
            textBubble.text = "Ouch...";
            textBubble.color = Color.black;
        }
    }

    public void DropPackageAndDestroy()
    {
        if (targetPackage != null)
        {
            targetPackage.transform.SetParent(null);
            targetPackage.holder = null;
            Rigidbody pkgRb = targetPackage.GetComponent<Rigidbody>();
            if (pkgRb != null)
            {
                pkgRb.isKinematic = false;
                pkgRb.velocity = Vector3.zero;
            }
        }
        Destroy(gameObject);
    }

    public void OnHit(Vector3 pushDirection, float pushDistance)
    {
        if (!isKnockedBack && currentState != AIState.Carried && currentState != AIState.Thrown)
        {
            StartCoroutine(KnockbackRoutine(pushDirection, pushDistance));
        }
    }

    IEnumerator KnockbackRoutine(Vector3 dir, float distance)
    {
        isKnockedBack = true;
        string originalText = textBubble.text;
        Color originalColor = textBubble.color;
        textBubble.text = "Ouch!";
        textBubble.color = new Color(1f, 0.5f, 0f);

        Vector3 startPos = transform.position;
        Vector3 targetPos = startPos + dir * distance;
        float duration = 0.25f;
        float t = 0;

        while (t < duration)
        {
            t += Time.deltaTime;
            float percent = t / duration;
            transform.position = Vector3.Lerp(startPos, targetPos, percent);
            yield return null;
        }

        yield return new WaitForSeconds(0.5f);
        textBubble.text = originalText;
        textBubble.color = originalColor;
        isKnockedBack = false;
    }

    private void HandleHelpStates()
    {
        if (playerTransform == null) return;
        float distToPlayer = Vector3.Distance(transform.position, playerTransform.position);

        if (customerType == CustomerType.FollowsPlayer)
        {
            if (distToPlayer > 1.5f) MoveTowards(playerTransform.position);
            else transform.LookAt(new Vector3(playerTransform.position.x, transform.position.y, playerTransform.position.z));

            if (distToPlayer < 3f && !isStaring)
            {
                stareTimer -= Time.deltaTime;
                if (stareTimer <= 0) StartCoroutine(ForcePlayerLook());
            }
        }

        if (distToPlayer < 2.5f && giveCooldown <= 0)
        {
            PlayerController pc = playerTransform.GetComponent<PlayerController>();
            if (pc == null) return;

            Package heldPkg = pc.GetHeldPackage();
            if (heldPkg != null && heldPkg.targetSlotID == wantedSlotID)
            {
                textBubble.text = "Press E to give!";
                textBubble.color = Color.green;
            }
            else if (heldPkg == null && textBubble.text == "Press E to give!")
            {
                if (customerType == CustomerType.FollowsPlayer) textBubble.text = $"Help me!\n{wantedSlotID}";
                else textBubble.text = $"Need Help\n{wantedSlotID}";
                textBubble.color = Color.black;
            }
        }
    }

    private void HandleChasePlayer()
    {
        if (playerTransform == null) return;
        float distToPlayer = Vector3.Distance(transform.position, playerTransform.position);
        PlayerController pc = playerTransform.GetComponent<PlayerController>();
        bool playerHasMyPackage = false;

        if (pc != null)
        {
            Package heldPkg = pc.GetHeldPackage();
            if (heldPkg != null && heldPkg.targetSlotID == wantedSlotID) playerHasMyPackage = true;
        }

        if (playerHasMyPackage)
        {
            if (distToPlayer > 1.2f) MoveTowards(playerTransform.position, 3.2f);
            else
            {
                Package pkg = pc.GivePackageToCustomer();
                if (pkg != null)
                {
                    TakePackage(pkg);
                    currentState = AIState.MoveToCheckout;
                    textBubble.text = "To Checkout...";
                    textBubble.color = Color.black;
                    giveCooldown = 1f;
                }
            }
        }
        else
        {
            if (targetPackage != null && targetPackage.gameObject.activeInHierarchy)
            {
                MoveTowards(targetPackage.transform.position, 3.2f);
                if (Vector3.Distance(transform.position, targetPackage.transform.position) < 1.5f)
                {
                    TakePackage(targetPackage);
                    currentState = AIState.MoveToCheckout;
                    textBubble.text = "To Checkout...";
                    textBubble.color = Color.black;
                }
            }
            else
            {
                textBubble.text = "My package...";
                currentState = AIState.Leave;
            }
        }
    }

    IEnumerator ForcePlayerLook()
    {
        isStaring = true;
        textBubble.text = "Look at me!";
        PlayerController pc = playerTransform.GetComponent<PlayerController>();

        if (pc != null && pc.cameraHolder != null)
        {
            Quaternion originalPlayerRot = playerTransform.rotation;
            Quaternion originalCamRot = pc.cameraHolder.localRotation;
            Vector3 dirToCustomer = (transform.position - playerTransform.position).normalized;
            dirToCustomer.y = 0;
            Quaternion targetPlayerRot = Quaternion.LookRotation(dirToCustomer);
            Vector3 localTargetDir = playerTransform.InverseTransformDirection(transform.position - pc.cameraHolder.position);
            float pitchAngle = -Mathf.Atan2(localTargetDir.y, new Vector2(localTargetDir.x, localTargetDir.z).magnitude) * Mathf.Rad2Deg;
            pitchAngle = Mathf.Clamp(pitchAngle, -60f, 60f);
            Quaternion targetCamRot = Quaternion.Euler(pitchAngle, 0, 0);

            float duration = 0.3f;
            float t = 0;
            while (t < duration)
            {
                t += Time.deltaTime;
                float percent = t / duration;
                playerTransform.rotation = Quaternion.Slerp(originalPlayerRot, targetPlayerRot, percent);
                pc.cameraHolder.localRotation = Quaternion.Slerp(originalCamRot, targetCamRot, percent);
                yield return null;
            }
            yield return new WaitForSeconds(1.4f);
            t = 0;
            while (t < duration)
            {
                t += Time.deltaTime;
                float percent = t / duration;
                Quaternion currentCamRot = pc.cameraHolder.localRotation;
                pc.cameraHolder.localRotation = Quaternion.Slerp(currentCamRot, originalCamRot, percent);
                yield return null;
            }
        }
        stareTimer = 6f;
        if (currentState == AIState.MoveToPlayer)
            textBubble.text = $"Help me!\n{wantedSlotID}";
        isStaring = false;
    }

    // ============================================================
    // MoveTowards：方案 A（Default 层）+ 沿墙滑 + 卡住检测 + 侧步绕行
    // ============================================================
    void MoveTowards(Vector3 targetPos, float speed = 3f)
    {
        Vector3 dir = (targetPos - transform.position).normalized;
        dir.y = 0;
        if (dir.sqrMagnitude < 0.0001f) return;

        Vector3 origin = transform.position + Vector3.up * 0.9f;
        float checkRadius = 0.35f;
        int obstacleMask = LayerMask.GetMask("Default");
        float frameMove = speed * Time.deltaTime;

        // ========== 阶段 1：侧步绕行中 ==========
        if (sideStepTimer > 0f)
        {
            sideStepTimer -= Time.deltaTime;

            float sideDist = 3f * Time.deltaTime + 0.05f;
            if (!Physics.SphereCast(origin, checkRadius, sideStepDir, out _, sideDist, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                transform.position += sideStepDir * 3f * Time.deltaTime;
            }
            else
            {
                sideStepDir = -sideStepDir;
                sideStepTimer = Mathf.Min(sideStepTimer, 0.3f);
            }

            transform.LookAt(new Vector3(targetPos.x, transform.position.y, targetPos.z));
            lastCheckPos = transform.position;
            return;
        }

        // ========== 阶段 2：常规前进 + 沿墙滑 ==========
        Vector3 moveDir = dir;
        float checkDist = frameMove + 0.05f;

        if (Physics.SphereCast(origin, checkRadius, dir, out RaycastHit hit, checkDist, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 slideDir = Vector3.ProjectOnPlane(dir, hit.normal).normalized;
            slideDir.y = 0;

            if (slideDir.sqrMagnitude < 0.01f ||
                Physics.SphereCast(origin, checkRadius, slideDir, out _, checkDist, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                moveDir = Vector3.zero;
            }
            else
            {
                moveDir = slideDir;
            }
        }

        transform.position += moveDir * frameMove;
        transform.LookAt(new Vector3(targetPos.x, transform.position.y, targetPos.z));

        // ========== 阶段 3：卡住检测 ==========
        float actual = (transform.position - lastCheckPos).magnitude;

        if (actual < frameMove * 0.3f)
        {
            stuckTimer += Time.deltaTime;

            if (stuckTimer > 0.4f)
            {
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                Vector3 left = -right;

                bool rightBlocked = Physics.SphereCast(origin, checkRadius, right, out _, 1.2f, obstacleMask, QueryTriggerInteraction.Ignore);

                sideStepDir = rightBlocked ? left : right;
                sideStepTimer = 0.6f;
                stuckTimer = 0f;
            }
        }
        else
        {
            stuckTimer = 0f;
        }

        lastCheckPos = transform.position;
    }

    void TakePackage(Package pkg)
    {
        pkg.currentState = PackageState.HeldByCustomer;
        pkg.holder = this;                     // ← 关键：标记包裹在本顾客身上

        Rigidbody rb = pkg.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        pkg.transform.SetParent(transform);
        pkg.transform.localPosition = new Vector3(0, 1f, 0.5f);

        ShelfSlot[] slots = FindObjectsOfType<ShelfSlot>();
        foreach (var slot in slots)
        {
            if (slot.currentPackage == pkg.gameObject)
            {
                slot.isOccupied = false;
                slot.currentPackage = null;
                slot.isClaimed = false;
                break;
            }
        }
    }

    public void ReceivePackageAndGo(Package pkg)
    {
        TakePackage(pkg);
        currentState = AIState.MoveToCheckout;
        textBubble.text = "Thanks!";
        textBubble.color = Color.black;
    }

    public bool TryReceiveFromPlayer(PlayerController pc)
    {
        if (giveCooldown > 0 || leftBecauseOfWait) return false;
        Package heldPkg = pc.GetHeldPackage();
        if (heldPkg != null && heldPkg.targetSlotID == wantedSlotID)
        {
            Package pkg = pc.GivePackageToCustomer();
            if (pkg != null)
            {
                TakePackage(pkg);
                currentState = AIState.MoveToCheckout;
                textBubble.text = "Thanks!";
                textBubble.color = Color.black;
                giveCooldown = 0.5f;
                return true;
            }
        }
        return false;
    }
}