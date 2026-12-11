using TMPro;
using UnityEngine;
using UnityEngine.AI;
using System.Collections;

public class CustomerAI : MonoBehaviour
{
    [Header("状态")]
    public CustomerType customerType;
    public string wantedSlotID;
    public string wantedPickupCode;

    private Package targetPackage;
    private ShelfSlot claimedSlot;
    private Transform checkoutZone;
    private Transform playerTransform;
    private TextMeshPro textBubble;
    private string textBeforeCarried;
    private Color textColorBeforeCarried;
    private string textBeforeThrown;
    private Color textColorBeforeThrown;
    private TextMeshPro patienceBubble;
    private float helpWaitTime;
    private bool leftBecauseOfWait;
    private bool thiefReachedEntrance;

    private float helpWaitLimit = 15f;
    private bool helpAccepted;
    private Vector3 waitingPosition;
    private bool thrownWhileStealing;
    private Vector2 assistedWait = new Vector2(20f, 30f);
    private float warningSeconds = 10f;
    private float angrySeconds = 5f;
    private float RemainingPatience => Mathf.Max(0f, helpWaitLimit - helpWaitTime);

    public void ConfigurePatience(float stationaryWait, float approachingWait, Vector2 afterHelp,
        float warningRemaining, float angryRemaining)
    {
        helpWaitLimit = Mathf.Max(1f, customerType == CustomerType.NeedsHelpAtDoor ? stationaryWait : approachingWait);
        assistedWait = new Vector2(Mathf.Max(1f, afterHelp.x), Mathf.Max(Mathf.Max(1f, afterHelp.x), afterHelp.y));
        warningSeconds = Mathf.Max(0f, warningRemaining);
        angrySeconds = Mathf.Clamp(angryRemaining, 0f, warningSeconds);
    }
    private Vector3 homePosition;
    private Transform entrancePoint;

    public enum AIState { MoveToEntrance, Wander, MoveToShelf, MoveToPlayer, WaitForPlayer, MoveToCheckout, ChasePlayer, Leave, Stunned, Carried, Thrown, FollowGuide, WaitForParcel, ReturnToWaiting }
    public AIState currentState;

    private float stareTimer;
    private bool isStaring = false;
    private Transform helpArrow;
    private PlayerController turningPlayer;
    private bool NeedsHelp => currentState == AIState.MoveToPlayer || currentState == AIState.WaitForPlayer;
    private float giveCooldown = 0f;
    private bool isKnockedBack = false;

    private Rigidbody rb;
    private Collider col;
    private NavMeshAgent navAgent;
    private Vector3 lastNavDestination;
    private bool hasNavDestination;
    private float thrownTime = 0f;
    private AIState stateBeforeCarried;

    private float wanderTimer = 4f;
    private Vector3 wanderTargetPos;
    private float packageStunTimer;
    private AIState stateBeforePackageStun;

    public bool IsEscapingThief
    {
        get
        {
            return customerType == CustomerType.Thief &&
                (currentState == AIState.Leave || currentState == AIState.Thrown ||
                 (currentState == AIState.Stunned && stateBeforePackageStun == AIState.Leave));
        }
    }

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
        wantedPickupCode = pkg != null ? pkg.DisplayPickupCode : string.Empty;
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
        navAgent = GetComponent<NavMeshAgent>();

        if (navAgent == null)
        {
            Debug.LogError($"{name} is missing a NavMeshAgent component. Add it to the Customer prefab root.", this);
        }
        else
        {
            navAgent.updatePosition = true;
            navAgent.updateRotation = true;
            hasNavDestination = false;

            if (!navAgent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(spawnPos, out NavMeshHit spawnHit, 3f, navAgent.areaMask))
                {
                    if (!navAgent.Warp(spawnHit.position))
                        Debug.LogWarning($"Could not place {name} on the NavMesh at spawn.", this);
                }
                else
                {
                    Debug.LogWarning($"No NavMesh found near {name}'s spawn position. Check the baked spawn route.", this);
                }
            }
        }

        GameObject textObj = new GameObject("Bubble");
        textObj.transform.SetParent(transform);
        textObj.transform.localPosition = new Vector3(0, 2.55f, 0);
        textObj.transform.localRotation = Quaternion.identity;

        textBubble = textObj.AddComponent<TextMeshPro>();
        textBubble.alignment = TextAlignmentOptions.Center;
        textBubble.fontSize = 2;
        textBubble.color = Color.black;

        if (customerType == CustomerType.NeedsHelpAtDoor || customerType == CustomerType.FollowsPlayer)
        {
            GameObject patienceObject = new GameObject("PatienceBubble");
            patienceObject.transform.SetParent(transform, false);
            patienceObject.transform.localPosition = new Vector3(0f, 3.10f, 0f);

            patienceBubble = patienceObject.AddComponent<TextMeshPro>();
            patienceBubble.alignment = TextAlignmentOptions.Center;
            patienceBubble.fontSize = 2f;
            patienceObject.SetActive(false);
        }

        currentState = AIState.MoveToEntrance;
        lastCheckPos = spawnPos;   // ← 新增：初始化卡住检测基准点

        if (customerType == CustomerType.SelfService) textBubble.text = $"Self Pickup\n{wantedPickupCode}";
        else if (customerType == CustomerType.NeedsHelpAtDoor) textBubble.text = "Need help";
        else if (customerType == CustomerType.FollowsPlayer) textBubble.text = "Need help";
        else if (customerType == CustomerType.Thief) textBubble.text = "";
    }

    public void SetClaimedSlot(ShelfSlot slot)
    {
        claimedSlot = slot;
        if (claimedSlot == null) return;

        claimedSlot.isClaimed = true;
        claimedSlot.claimedBy = this;
    }

    private void ReleaseClaim()
    {
        if (claimedSlot != null && claimedSlot.claimedBy == this)
        {
            claimedSlot.isClaimed = false;
            claimedSlot.claimedBy = null;
        }

        claimedSlot = null;
    }

    private void OnDisable()
    {
        CustomerHelpUI.Close(this);
        if (turningPlayer != null)
        {
            turningPlayer.FinishCustomerTurn();
            turningPlayer = null;
        }
    }

    private void OnDestroy()
    {
        ReleaseClaim();
    }

    void Update()
    {
        if (StationShift.IsClosed)
        {
            if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
                navAgent.isStopped = true;
            return;
        }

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

        // Stop any previous path while this state has no movement request.
        // MoveTowards resumes the agent for states that should move.
        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
            navAgent.isStopped = true;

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
                    wanderTargetPos = customerType == CustomerType.Thief
                        ? GetThiefPatrolPoint()
                        : GetNearbyWanderPoint();
                }
                MoveTowards(wanderTargetPos, customerType == CustomerType.Thief ? 2f : 1.5f);
                if (wanderTimer <= 0)
                {
                    if (customerType == CustomerType.Thief &&
                        (targetPackage == null || !targetPackage.gameObject.activeInHierarchy || targetPackage.holder != null))
                    {
                        if (!TryClaimAvailablePackage())
                        {
                            wanderTimer = Random.Range(3f, 5f);
                            wanderTargetPos = Vector3.zero;
                            break;
                        }
                    }

                    currentState = AIState.MoveToShelf;
                }
                break;

            case AIState.MoveToShelf:
                if (claimedSlot == null || !claimedSlot.ContainsShelvedPackage(targetPackage))
                {
                    ReleaseClaim();
                    if (customerType == CustomerType.Thief)
                        BeginThiefPatrol(true);
                    else
                        currentState = AIState.Leave;
                    break;
                }

                if (targetPackage != null)
                {
                    float speed = (customerType == CustomerType.Thief) ? 2f : 3f;
                    MoveTowards(targetPackage.transform.position, speed);

                    Vector3 packagePositionOnGround = targetPackage.transform.position;
                    packagePositionOnGround.y = transform.position.y;

                    if (Vector3.Distance(transform.position, packagePositionOnGround) < 1.5f)
                    {
                        TakePackage(targetPackage);
                        if (customerType == CustomerType.Thief)
                        {
                            thiefReachedEntrance = false;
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
                if (CustomerHelpUI.IsSpeaker(this) || isStaring)
                    break;

                helpWaitTime += Time.deltaTime;
                if (helpWaitTime >= helpWaitLimit)
                {
                    LeaveBecauseOfWait();
                    break;
                }

                HandleHelpStates();
                break;

            case AIState.ReturnToWaiting:
                if (Vector3.Distance(transform.position, waitingPosition) > 0.85f)
                    MoveTowards(waitingPosition);
                else
                    currentState = helpAccepted ? AIState.WaitForParcel : AIState.WaitForPlayer;
                break;

            case AIState.FollowGuide:
                if (WaitForHelpTimeout()) break;
                if (playerTransform != null &&
                    Vector3.Distance(transform.position, playerTransform.position) > 1.7f)
                {
                    MoveTowards(playerTransform.position);
                }
                break;

            case AIState.WaitForParcel:
                WaitForHelpTimeout();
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
                    MoveTowards(checkoutZone.position, GetSpeedWhileCarrying(3f));
                    if (Vector3.Distance(transform.position, checkoutZone.position) < 1.5f)
                    {
                        if (targetPackage != null)
                        {
                            targetPackage.currentState = PackageState.Delivered;
                            targetPackage.holder = null;
                            targetPackage.gameObject.SetActive(false);
                            targetPackage = null;
                        }
                        StationAudio.PlayAt("checkout", checkoutZone);
                        textBubble.text = "Done!";
                        currentState = AIState.Leave;
                    }
                }
                break;

            case AIState.ChasePlayer:
                HandleChasePlayer();
                break;

            case AIState.Leave:
                if (customerType == CustomerType.Thief)
                {
                    float fleeSpeed = GetSpeedWhileCarrying(3.5f);
                    if (!thiefReachedEntrance && entrancePoint != null &&
                        Vector3.Distance(transform.position, entrancePoint.position) >= 1f)
                    {
                        MoveTowards(entrancePoint.position, fleeSpeed);
                        break;
                    }

                    thiefReachedEntrance = true;
                    MoveTowards(homePosition, fleeSpeed);
                    if (Vector3.Distance(transform.position, homePosition) < 1.5f)
                    {
                        if (GetPackageHeldByCustomer() != null)
                            StationShift.ThiefResult(false);
                        Destroy(gameObject);
                    }
                }
                else
                {
                    MoveTowards(homePosition, 3.5f);
                    if (Vector3.Distance(transform.position, homePosition) < 1.5f) Destroy(gameObject);
                }
                break;

            case AIState.Stunned:
                packageStunTimer -= Time.deltaTime;
                if (packageStunTimer <= 0f)
                {
                    if (customerType == CustomerType.Thief)
                    {
                        textBubble.text = "";
                        textBubble.color = Color.black;
                        BeginThiefPatrol(true);
                    }
                    else
                    {
                        currentState = AIState.ChasePlayer;
                        textBubble.text = "GIVE IT BACK!";
                        textBubble.color = Color.red;
                    }
                }
                break;
        }
    }

    private bool WaitForHelpTimeout()
    {
        helpWaitTime += Time.deltaTime;
        if (helpWaitTime < helpWaitLimit)
            return false;
        LeaveBecauseOfWait();
        return true;
    }

    private void LeaveBecauseOfWait()
    {
        StationShift.MissedHelp(customerType);
        leftBecauseOfWait = true;
        currentState = AIState.Leave;
        textBubble.text = string.Empty;
        ReleaseClaim();
    }

    private void LateUpdate()
    {
        // Keep the existing request text facing the camera, like the patience text.
        Camera view = Camera.main;
        if (view != null && textBubble != null)
            textBubble.transform.rotation = view.transform.rotation;

        if (NeedsHelp && helpArrow == null)
            helpArrow = CustomerHelpUI.CreateArrow(transform);
        if (helpArrow != null)
        {
            helpArrow.gameObject.SetActive(NeedsHelp);
            if (NeedsHelp)
                helpArrow.Rotate(0f, 100f * Time.deltaTime, 0f, Space.World);
        }

        if (patienceBubble == null)
            return;

        bool isWaitingForHelp = currentState == AIState.MoveToPlayer
            || currentState == AIState.WaitForPlayer || currentState == AIState.WaitForParcel
            || currentState == AIState.FollowGuide;
        bool showPatience = leftBecauseOfWait
            || (isWaitingForHelp && RemainingPatience <= warningSeconds);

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
            int secondsLeft = Mathf.CeilToInt(helpWaitLimit - helpWaitTime);
            bool isAngry = RemainingPatience <= angrySeconds;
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
        if (customerType == CustomerType.Thief)
            StationAudio.PlayAt("thief_entrance", transform, 0.72f);
        if (customerType == CustomerType.SelfService) currentState = AIState.MoveToShelf;
        else if (customerType == CustomerType.NeedsHelpAtDoor)
        {
            waitingPosition = transform.position;
            currentState = AIState.WaitForPlayer;
        }
        else if (customerType == CustomerType.FollowsPlayer) currentState = AIState.MoveToPlayer;
        else if (customerType == CustomerType.Thief) BeginThiefPatrol(false);
    }

    private void BeginThiefPatrol(bool chooseNewTarget)
    {
        if (chooseNewTarget)
        {
            ReleaseClaim();
            targetPackage = null;
            wantedSlotID = string.Empty;
            wantedPickupCode = string.Empty;
        }
        wanderTimer = Random.Range(10f, 20f);
        wanderTargetPos = Vector3.zero;
        currentState = AIState.Wander;
    }

    private Vector3 GetNearbyWanderPoint()
    {
        Vector3 randomDir = Random.insideUnitSphere * 3f;
        randomDir.y = 0f;
        return transform.position + randomDir;
    }

    private Vector3 GetThiefPatrolPoint()
    {
        if (navAgent == null || !navAgent.enabled || !navAgent.isOnNavMesh)
            return transform.position;

        ShelfSlot[] slots = FindObjectsOfType<ShelfSlot>();

        // 先尝试找货架周围、并且有完整 NavMesh 路径可到达的位置。
        for (int attempt = 0; attempt < 10; attempt++)
        {
            Vector3 candidate;

            if (slots.Length > 0)
            {
                ShelfSlot slot = slots[Random.Range(0, slots.Length)];

                if (slot == null)
                    continue;

                Vector2 offset =
                    Random.insideUnitCircle.normalized * Random.Range(1.25f, 2f);

                candidate = new Vector3(
                    slot.transform.position.x + offset.x,
                    navAgent.nextPosition.y,
                    slot.transform.position.z + offset.y);
            }
            else
            {
                Vector2 offset =
                    Random.insideUnitCircle.normalized * Random.Range(2f, 4f);

                candidate = new Vector3(
                    transform.position.x + offset.x,
                    navAgent.nextPosition.y,
                    transform.position.z + offset.y);
            }

            if (NavMesh.SamplePosition(
                    candidate,
                    out NavMeshHit hit,
                    2f,
                    navAgent.areaMask))
            {
                NavMeshPath path = new NavMeshPath();

                if (navAgent.CalculatePath(hit.position, path) &&
                    path.status == NavMeshPathStatus.PathComplete)
                {
                    return hit.position;
                }
            }
        }

        // 货架附近没有合适路线时，尝试找小偷周围可到达的位置。
        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 offset =
                Random.insideUnitCircle.normalized * Random.Range(2f, 4f);

            Vector3 candidate = new Vector3(
                transform.position.x + offset.x,
                navAgent.nextPosition.y,
                transform.position.z + offset.y);

            if (NavMesh.SamplePosition(
                    candidate,
                    out NavMeshHit hit,
                    2f,
                    navAgent.areaMask))
            {
                NavMeshPath path = new NavMeshPath();

                if (navAgent.CalculatePath(hit.position, path) &&
                    path.status == NavMeshPathStatus.PathComplete)
                {
                    return hit.position;
                }
            }
        }

        return navAgent.nextPosition;
    }

    private bool TryClaimAvailablePackage()
    {
        ShelfSlot chosen = ShelfSlot.FindAvailableSlot(out Package package);
        if (chosen == null)
            return false;

        ReleaseClaim();
        targetPackage = package;
        wantedSlotID = chosen.slotID;
        wantedPickupCode = targetPackage != null ? targetPackage.DisplayPickupCode : string.Empty;
        SetClaimedSlot(chosen);
        return targetPackage != null;
    }

    private float GetSpeedWhileCarrying(float baseSpeed)
    {
        return targetPackage != null && targetPackage.holder == this
            ? baseSpeed * 0.9f
            : baseSpeed;
    }

    public void OnPackageStolen(Package package)
    {
        if (package == null ||
            !package.gameObject.activeInHierarchy ||
            package.currentState != PackageState.HeldByPlayer ||
            package != targetPackage ||
            currentState == AIState.Thrown ||
            currentState == AIState.Carried)
            return;

        if (customerType == CustomerType.Thief && currentState == AIState.Leave)
            StationShift.ThiefResult(true);

        stateBeforePackageStun = currentState;
        packageStunTimer = 0.5f;
        currentState = AIState.Stunned;
        textBubble.text = "Stunned!";
        textBubble.color = new Color(1f, 0.55f, 0f);

        if (customerType == CustomerType.Thief)
        {
            ReleaseClaim();
            targetPackage = null;
            wantedSlotID = string.Empty;
            wantedPickupCode = string.Empty;
        }
    }

    private void PauseNavAgent()
    {
        if (navAgent == null)
            return;

        if (navAgent.enabled)
        {
            if (navAgent.isOnNavMesh)
            {
                navAgent.isStopped = true;
                navAgent.ResetPath();
            }

            navAgent.enabled = false;
        }

        hasNavDestination = false;
    }

    private void ResumeNavAgent()
    {
        if (navAgent == null)
            return;

        Vector3 sampleOrigin = transform.position;
        if (!NavMesh.SamplePosition(sampleOrigin, out NavMeshHit hit, 3f, navAgent.areaMask))
        {
            navAgent.enabled = false;
            hasNavDestination = false;
            Debug.LogWarning($"No NavMesh found near {name} after being moved. The agent remains disabled.", this);
            return;
        }

        navAgent.enabled = true;
        if (!navAgent.Warp(hit.position))
        {
            navAgent.enabled = false;
            hasNavDestination = false;
            Debug.LogWarning($"Could not return {name} to the NavMesh after being moved.", this);
            return;
        }

        navAgent.isStopped = true;
        hasNavDestination = false;
    }

    public void StartBeingCarried(Transform holdPoint)
    {
        stateBeforeCarried = currentState;
        PauseNavAgent();
        currentState = AIState.Carried;

        if (rb != null) rb.isKinematic = true;
        if (col != null) col.enabled = false;

        transform.SetParent(holdPoint);
        transform.localPosition = new Vector3(0f, -0.14f, 0.66f);
        transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        textBeforeCarried = textBubble.text;
        textColorBeforeCarried = textBubble.color;
        textBubble.text = "Put me down!";
        textBubble.color = Color.red;
    }

    public void StopBeingCarried()
    {
        currentState = stateBeforeCarried;
        transform.SetParent(null);

        // 商店地面在 Y=0，顾客胶囊体中心放在 Y=1。
        Vector3 dropPosition = transform.position;
        dropPosition.y = 1f;
        transform.position = dropPosition;

        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.useGravity = false;
        }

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
            textBubble.text = textBeforeCarried;
            textBubble.color = textColorBeforeCarried;
        }

        ResumeNavAgent();
    }

    public void BeThrown(Vector3 force)
    {
        if (currentState != AIState.Carried)
            return;
        if (customerType != CustomerType.Thief)
            StationShift.AddReputation(-3, "Customer thrown");
        thrownWhileStealing = customerType == CustomerType.Thief && GetPackageHeldByCustomer() != null;
        PauseNavAgent();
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
        textBeforeThrown = textBeforeCarried;
        textColorBeforeThrown = textColorBeforeCarried;
        textBubble.text = "WAAAAH!";
        textBubble.color = Color.white;
    }

    public void StopBeingThrown()
    {
        bool wasWaiting = customerType == CustomerType.NeedsHelpAtDoor &&
            (stateBeforeCarried == AIState.WaitForPlayer || stateBeforeCarried == AIState.WaitForParcel ||
             stateBeforeCarried == AIState.ReturnToWaiting);
        currentState = wasWaiting ? AIState.ReturnToWaiting : stateBeforeCarried;

        if (customerType == CustomerType.Thief && entrancePoint != null &&
            transform.position.x > entrancePoint.position.x + 3.4f)
        {
            StationEffects.ThiefDispersal(transform.position);
            if (thrownWhileStealing)
                DropPackageAndDestroy();
            else
                Destroy(gameObject);
            StationShift.AddReputation(5, "Thief removed");
            return;
        }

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
            textBubble.text = textBeforeThrown;
            textBubble.color = textColorBeforeThrown;
        }

        ResumeNavAgent();
    }

    public void DropPackageAndDestroy()
    {
        if (targetPackage != null && targetPackage.holder == this)
        {
            targetPackage.transform.SetParent(null);
            targetPackage.holder = null;
            targetPackage.currentState = PackageState.InWarehouse;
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
            PauseNavAgent();
            if (customerType != CustomerType.Thief)
                StationShift.AddReputation(-1, "Customer hit");
            StationEffects.Hit(transform.position + Vector3.up * 1.15f, pushDirection);
            StationAudio.PlayAt("bump", transform, 0.65f);
            StartCoroutine(HitFlash());
            StartCoroutine(KnockbackRoutine(pushDirection, pushDistance));
        }
    }

    private IEnumerator HitFlash()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        var snapshots = new System.Collections.Generic.List<(Renderer renderer, int index, MaterialPropertyBlock block)>();
        foreach (Renderer renderer in renderers)
        {
            if (!(renderer is SkinnedMeshRenderer) && renderer.gameObject != gameObject) continue;
            for (int i = 0; i < renderer.sharedMaterials.Length; i++)
            {
                var original = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(original, i);
                snapshots.Add((renderer, i, original));
                var red = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(red, i);
                red.SetColor("_Color", new Color(1f, 0.13f, 0.13f));
                red.SetColor("_BaseColor", new Color(1f, 0.13f, 0.13f));
                renderer.SetPropertyBlock(red, i);
            }
        }
        yield return new WaitForSeconds(0.24f);
        foreach (var snapshot in snapshots)
            if (snapshot.renderer != null) snapshot.renderer.SetPropertyBlock(snapshot.block, snapshot.index);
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
        ResumeNavAgent();
    }

    private void HandleHelpStates()
    {
        if (playerTransform == null) return;
        float distToPlayer = Vector3.Distance(transform.position, playerTransform.position);

        if (customerType == CustomerType.FollowsPlayer)
        {
            if (distToPlayer > 1.5f) MoveTowards(playerTransform.position);
            else transform.LookAt(new Vector3(playerTransform.position.x, transform.position.y, playerTransform.position.z));

            if (distToPlayer < 1.8f && !isStaring && !CustomerHelpUI.IsOpen)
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
            if (heldPkg != null && heldPkg == targetPackage)
            {
                textBubble.text = "Press E to give!";
                textBubble.color = Color.green;
            }
            else
            {
                textBubble.text = currentState == AIState.WaitForPlayer ? "E - Talk" : "Need help";
                textBubble.color = Color.black;
            }
        }
        else if (currentState == AIState.WaitForPlayer)
        {
            textBubble.text = "Need help";
            textBubble.color = Color.black;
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
            if (heldPkg != null && heldPkg == targetPackage) playerHasMyPackage = true;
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

    public static bool TryTalkToWaitingCustomer(PlayerController player)
    {
        CustomerAI nearest = null;
        float bestDistance = 2.5f * 2.5f;
        foreach (CustomerAI customer in FindObjectsOfType<CustomerAI>())
        {
            if (customer.currentState != AIState.WaitForPlayer || customer.playerTransform != player.transform)
                continue;

            float distance = (customer.transform.position - player.transform.position).sqrMagnitude;
            if (distance < bestDistance)
            {
                nearest = customer;
                bestDistance = distance;
            }
        }

        return nearest != null && nearest.OpenHelpDialogue();
    }

    private bool OpenHelpDialogue()
    {
        if (!NeedsHelp || targetPackage == null)
            return false;

        string[] location = wantedSlotID.Split('-');
        string request = $"Customer: I need help finding parcel {wantedPickupCode}.";
        if (location.Length == 3 && int.TryParse(location[1], out int level))
        {
            string side = location[2] == "R" ? "right" : "left";
            request += $" It's on shelf {location[0]}, level {level}, {side} side.";
        }

        return CustomerHelpUI.Open(this, request);
    }

    public void AcceptHelpRequest()
    {
        if (!NeedsHelp)
            return;

        if (!helpAccepted)
        {
            helpAccepted = true;
            helpWaitTime = 0f;
            helpWaitLimit = Random.Range(assistedWait.x, assistedWait.y);
        }
        currentState = customerType == CustomerType.NeedsHelpAtDoor
            ? AIState.WaitForParcel
            : AIState.FollowGuide;
        string[] location = wantedSlotID.Split('-');
        textBubble.text = location.Length == 3 && int.TryParse(location[1], out int level)
            ? $"Shelf {location[0]}{location[2]} | Level {level}\n{wantedPickupCode}"
            : wantedPickupCode;
        textBubble.color = Color.black;
    }

    IEnumerator ForcePlayerLook()
    {
        isStaring = true;
        var player = playerTransform.GetComponent<PlayerController>();
        if (player != null && player.CanStartHelpDialogue)
        {
            Quaternion initialBody = playerTransform.rotation;
            Quaternion initialCamera = player.cameraHolder != null
                ? player.cameraHolder.localRotation : Quaternion.identity;
            Vector3 direction = textBubble.transform.position -
                (player.cameraHolder != null ? player.cameraHolder.position : playerTransform.position);
            Vector3 flatDirection = Vector3.ProjectOnPlane(direction, Vector3.up);
            Quaternion facing = flatDirection.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(flatDirection) : initialBody;
            float pitch = -Mathf.Atan2(direction.y, flatDirection.magnitude) * Mathf.Rad2Deg;
            turningPlayer = player;
            player.IsTurningToCustomer = true;
            for (float elapsed = 0; elapsed < 0.3f && NeedsHelp && turningPlayer != null; elapsed += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(elapsed / 0.3f);
                playerTransform.rotation = Quaternion.Slerp(initialBody, facing, progress);
                if (player.cameraHolder != null)
                    player.cameraHolder.localRotation =
                        Quaternion.Slerp(initialCamera, Quaternion.Euler(pitch, 0, 0), progress);
                yield return null;
            }

            if (turningPlayer != null)
            {
                if (NeedsHelp)
                {
                    playerTransform.rotation = facing;
                    if (player.cameraHolder != null)
                        player.cameraHolder.localRotation = Quaternion.Euler(pitch, 0, 0);
                }

                player.FinishCustomerTurn();
                turningPlayer = null;
                OpenHelpDialogue();
            }
        }

        stareTimer = 1f;
        isStaring = false;
    }

    void MoveTowards(Vector3 targetPos, float speed = 3f)
    {
        if (navAgent == null || !navAgent.enabled || !navAgent.isOnNavMesh)
            return;

        navAgent.speed = speed;

        Vector3 destination = targetPos;
        destination.y = navAgent.nextPosition.y;

        Vector3 flatDistance = destination - transform.position;
        flatDistance.y = 0f;

        if (flatDistance.sqrMagnitude < 0.25f)
        {
            navAgent.isStopped = true;
            return;
        }

        navAgent.isStopped = false;

        if (!hasNavDestination ||
            (destination - lastNavDestination).sqrMagnitude > 0.25f)
        {
            if (navAgent.SetDestination(destination))
            {
                lastNavDestination = destination;
                hasNavDestination = true;
            }
        }
    }

    void TakePackage(Package pkg)
    {
        if (customerType == CustomerType.Thief)
            StationAudio.PlayAt("thief_success", transform, 0.72f);
        else
            StationPhone.RecordCollection(pkg);
        pkg.currentState = PackageState.HeldByCustomer;
        pkg.holder = this;

        Rigidbody rb = pkg.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        pkg.transform.SetParent(transform);
        pkg.transform.SetLocalPositionAndRotation(new Vector3(0, 1f, 0.5f), Quaternion.identity);

        ShelfSlot[] slots = FindObjectsOfType<ShelfSlot>();
        foreach (var slot in slots)
        {
            if (slot.currentPackage == pkg.gameObject)
            {
                slot.isOccupied = false;
                slot.currentPackage = null;
                break;
            }
        }

        ReleaseClaim();
    }

    public float VisibleImpatience
    {
        get
        {
            if (leftBecauseOfWait) return 1f;
            bool waiting = NeedsHelp || currentState == AIState.WaitForParcel ||
                currentState == AIState.FollowGuide || currentState == AIState.ReturnToWaiting;
            if (!waiting || RemainingPatience > warningSeconds) return 0f;
            if (RemainingPatience <= angrySeconds) return 1f;
            return Mathf.Lerp(0.45f, 0.85f, Mathf.InverseLerp(warningSeconds, angrySeconds, RemainingPatience));
        }
    }

    public Package GetPackageHeldByCustomer()
    {
        if (targetPackage != null &&
            targetPackage.gameObject.activeInHierarchy &&
            targetPackage.currentState == PackageState.HeldByCustomer &&
            targetPackage.holder == this)
            return targetPackage;

        return null;
    }

    public void ReceivePackageAndGo(Package pkg)
    {
        TakePackage(pkg);
        currentState = AIState.MoveToCheckout;
        textBubble.text = "Thanks!";
        StationAudio.PlayAt("thanks", transform, 0.75f);
        textBubble.color = Color.black;
    }

    public bool TryReceiveFromPlayer(PlayerController pc)
    {
        if (customerType == CustomerType.Thief || giveCooldown > 0 || leftBecauseOfWait) return false;
        Package heldPkg = pc.GetHeldPackage();
        if (heldPkg != null && heldPkg == targetPackage)
        {
            Package pkg = pc.GivePackageToCustomer();
            if (pkg != null)
            {
                TakePackage(pkg);
                currentState = AIState.MoveToCheckout;
                textBubble.text = "Thanks!";
                StationAudio.PlayAt("thanks", transform, 0.75f);
                textBubble.color = Color.black;
                if (customerType == CustomerType.NeedsHelpAtDoor || customerType == CustomerType.FollowsPlayer)
                    StationShift.AddReputation(5, "Parcel handed to customer");
                StationAudio.Play("handoff");
                giveCooldown = 0.5f;
                return true;
            }
        }
        return false;
    }
}

