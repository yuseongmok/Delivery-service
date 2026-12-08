using System;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class NPCControl : MonoBehaviour
{
    [Header("이동 속도")]
    [SerializeField] private float minSpeed = 0.2f;
    [SerializeField] private float maxSpeed = 0.3f;
    [SerializeField] private float baseSpeedForAnim = 1.5f;
    // 씬에 저장된 배회 속도(0.8~1m/s)가 걷기 애니메이션 보폭보다 느려 발이 미끄러졌다. 이동과 애니메이션 기준을 같은 비율로 올린다.
    private const float WalkScale = 1.5f;

    [Header("이동 설정")]
    [SerializeField] private float wanderRadius = 15f;
    [SerializeField] private float minWaitTime = 1f;
    [SerializeField] private float maxWaitTime = 3f;
    [Tooltip("한 번에 걸어갈 최대 거리. wanderRadius가 커도 이 거리 안에서만 목적지를 고른다.")]
    [SerializeField] private float maxWanderDistance = 25f;
    [Tooltip("일반 바닥(차도 포함) 이동 비용. 클수록 인도로 돌아가고 차도는 짧게 건넌다.")]
    [SerializeField] private float walkableAreaCost = 3f;
    [Tooltip("차도(Road) 이동 비용. 차도와 인도 비용이 같으면 동쪽 구역처럼 NPC가 차도를 따라 걸어 차에 계속 치인다.")]
    [SerializeField] private float roadAreaCost = 8f;
    public bool isCrossing = false;

    [Header("죽었을 때")]
    [SerializeField] private Transform mainBone;

    private NavMeshAgent agent;
    private Animator anim;
    private Collider mainCollider;
    private Rigidbody[] ragdollRig;
    private Collider[] ragdollCol;
    private float timer;
    // 실제로 움직인 속도. 막혀서 제자리걸음하거나 위치 보정으로 튀는 경우를 애니메이션·경로에 반영한다.
    private Vector3 lastFramePosition;
    private float actualSpeed, stuckTime;
    private float currentWaitTime;
    private bool isDead = false;

    // NPC 사망 시 매니저에 알릴 이벤트
    public event Action<NPCControl> OnNPCDeath;

    // 전투에서 사망·리스폰 이벤트 없이 기존 레그돌을 사용한다.
    public bool ExternalControl { get; set; }
    public void SetCombatRagdollCenter(Transform bone) { mainBone = bone; }
    public bool IsKnockedDown { get; private set; }
    public bool IsDead => isDead;
    public Transform RagdollCenter => mainBone != null ? mainBone : transform;
    Transform[] poseBones;
    Vector3[] restPositions;
    Quaternion[] restRotations;

    public void KnockDown(Vector3 direction, float velocity)
    {
        if (isDead || IsKnockedDown) return;
        IsKnockedDown = true;
        SetRagdollActive(true);
        foreach (var body in ragdollRig) if (body.gameObject != gameObject)
            {
                body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                body.AddForce((direction.normalized + Vector3.up * .45f) * velocity, ForceMode.VelocityChange);
            }
    }

    public bool RecoverFromKnockDown()
    {
        if (isDead || !IsKnockedDown) return false;
        var filter = new NavMeshQueryFilter { agentTypeID = agent != null ? agent.agentTypeID : 0, areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(RagdollCenter.position, out var hit, 5f, filter)) return false;
        foreach (var body in ragdollRig) if (body.gameObject != gameObject)
            {
                body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.isKinematic = true;
            }
        transform.position = hit.position;
        for (int i = 0; i < poseBones.Length; i++) { poseBones[i].localPosition = restPositions[i]; poseBones[i].localRotation = restRotations[i]; }
        SetRagdollActive(false);
        if (agent != null && agent.isOnNavMesh) agent.Warp(hit.position);
        if (anim != null) { anim.Rebind(); anim.Update(0); }
        IsKnockedDown = false;
        return true;
    }

    // 다음 날 전환 시 추격/적대/넉다운 상태 초기화
    public void ResetForNewDay()
    {
        if (isDead) return;

        // 넉다운 상태 복구
        if (IsKnockedDown)
        {
            RecoverFromKnockDown();
        }

        // 플레이어 타격 시 설정된 외부 제어(추격/전투) 해제
        ExternalControl = false;

        // 레그돌 비활성화 및 이동/애니메이션 복구
        SetRagdollActive(false);

        // 다시 일반 배회 목적지 설정
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            SetNewRandomDestination();
        }
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        anim = GetComponent<Animator>();
        // 프리팹 다수가 Root Motion이 켜져 있어 NavMeshAgent와 이동을 다투며 제자리걸음·순간이동이 생긴다. 이동은 에이전트만 담당한다.
        if (anim != null) anim.applyRootMotion = false;
        mainCollider = GetComponent<Collider>();
        ragdollRig = GetComponentsInChildren<Rigidbody>();
        ragdollCol = GetComponentsInChildren<Collider>();

        poseBones = System.Array.FindAll(GetComponentsInChildren<Transform>(), t => t != transform);
        restPositions = System.Array.ConvertAll(poseBones, t => t.localPosition);
        restRotations = System.Array.ConvertAll(poseBones, t => t.localRotation);
        SetRagdollActive(false);
    }

    private void Start()
    {
        if (agent != null && agent.isActiveAndEnabled)
        {
            defaultAreaMask = agent.areaMask; areaMaskCaptured = true;
            agent.SetAreaCost(0, Mathf.Max(1f, walkableAreaCost));
            int road = NavMesh.GetAreaFromName("Road");
            if (road >= 0) agent.SetAreaCost(road, Mathf.Max(1f, roadAreaCost));
        }
        SetNewRandomDestination();
    }

    private void Update()
    {
        // 다른 스크립트가 조종할 때는 원래 이동 영역으로 돌려준다(차도를 건너야 하는 연출·추격).
        if (ExternalControl && areaMaskCaptured && agent != null && agent.areaMask != defaultAreaMask) agent.areaMask = defaultAreaMask;
        if (isDead || IsKnockedDown || ExternalControl) return;

        TrackActualSpeed();
        UpdateAnimation();

        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            // 목적지가 남았는데 2초 넘게 거의 못 움직이면(다른 NPC·장애물에 막힘) 새 목적지를 잡는다.
            if (!agent.pathPending && agent.remainingDistance > agent.stoppingDistance + .5f && actualSpeed < .15f) stuckTime += Time.deltaTime; else stuckTime = 0f;
            if (stuckTime > 2f) { stuckTime = 0f; agent.ResetPath(); SetNewRandomDestination(); return; }
            if (!agent.pathPending)
            {
                if (agent.pathStatus == NavMeshPathStatus.PathInvalid || agent.pathStatus == NavMeshPathStatus.PathPartial)
                {
                    SetNewRandomDestination();
                    return;
                }

                if (agent.remainingDistance <= agent.stoppingDistance)
                {
                    timer += Time.deltaTime;
                    if (timer >= currentWaitTime)
                    {
                        SetNewRandomDestination();
                        timer = 0f;
                    }
                }
            }
        }
    }

    // 순간이동 방지: 길찾기 결과가 엉뚱한 시작점(타일 경계·다른 구역)에서 오면 NavMeshAgent가
    // 그 지점으로 NPC를 한 프레임에 옮긴다. 정상 걸음으로 갈 수 없는 거리면 직전 위치로 되돌리고 새 목적지를 고른다.
    private Vector3 lastSafePosition;
    private bool hasSafePosition;
    public int TeleportCorrections { get; private set; }
    // 마지막으로 되돌린 비정상 이동 위치(점검용).
    public Vector3 LastRejectedPosition { get; private set; }
    private int rejectedInRow;
    private NavMeshPath offRoadPath;
    // 차도를 빼고 걷는 동안에는 길 다듬기(코너 생략)가 차도로 지름길을 내지 않도록 에이전트 영역도 좁힌다.
    private int defaultAreaMask = NavMesh.AllAreas;
    private bool areaMaskCaptured;

    private void LateUpdate()
    {
        if (isDead || IsKnockedDown || ExternalControl || agent == null || !agent.isActiveAndEnabled)
        {
            hasSafePosition = false;
            return;
        }

        Vector3 current = transform.position;
        if (hasSafePosition)
        {
            // 한 프레임이라도 NavMesh를 벗어나거나 걸음으로 갈 수 없는 거리를 움직이면 마지막 정상 위치로 되돌린다.
            float allowed = Mathf.Max(1.5f, agent.speed * Time.deltaTime * 4f + .5f);
            if (!agent.isOnNavMesh || (current - lastSafePosition).sqrMagnitude > allowed * allowed)
            {
                // 같은 자리에서 매 프레임 되돌림이 반복되면 기준점이 NavMesh가 허용하지 않는 곳이다.
                // 그때는 NavMesh가 옮긴 위치를 받아들여 NPC가 제자리에 묶이지 않게 한다.
                if (agent.isOnNavMesh && ++rejectedInRow >= 4)
                {
                    rejectedInRow = 0;
                    lastSafePosition = current;
                    return;
                }
                TeleportCorrections++;
                LastRejectedPosition = current;
                agent.Warp(lastSafePosition);
                if (agent.isOnNavMesh)
                {
                    agent.ResetPath();
                    SetNewRandomDestination();
                }
                timer = 0f;
                return; // 되돌린 위치는 이미 안전한 위치이므로 기준점을 바꾸지 않는다.
            }
        }
        // 정상적으로 NavMesh 위에서 걸은 위치만 기준점으로 삼는다.
        if (agent.isOnNavMesh)
        {
            rejectedInRow = 0;
            lastSafePosition = current;
            hasSafePosition = true;
        }
    }

    private void TrackActualSpeed()
    {
        Vector3 position = transform.position;
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        // 순간 보정(Warp)으로 생긴 큰 이동은 걷기 속도로 치지 않는다.
        float measured = Mathf.Min((position - lastFramePosition).magnitude / dt, agent != null ? agent.speed * 1.5f : 3f);
        lastFramePosition = position;
        actualSpeed = Mathf.Lerp(actualSpeed, measured, 1f - Mathf.Exp(-dt * 8f));
    }

    private void UpdateAnimation()
    {
        if (anim == null) return;

        bool isMoving = false;
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            // 에이전트 속도가 아니라 실제 이동 속도로 걷기를 판단해야 막혔을 때 제자리걸음하지 않는다.
            isMoving = actualSpeed > 0.25f && agent.remainingDistance > agent.stoppingDistance;
            anim.speed = isMoving ? Mathf.Clamp(actualSpeed, 0.5f, agent.speed) / (baseSpeedForAnim * WalkScale) : 1f;
        }
        else
        {
            anim.speed = 1f;
        }

        anim.SetBool("IsWalking", isMoving);
    }

    private void SetRagdollActive(bool active)
    {
        foreach (var rb in ragdollRig)
        {
            if (rb.gameObject != gameObject)
            {
                rb.isKinematic = !active;
            }
        }

        foreach (var col in ragdollCol)
        {
            if (col != mainCollider)
            {
                col.enabled = active;
            }
        }

        if (anim != null) anim.enabled = !active;
        if (agent != null) agent.enabled = !active;
        if (mainCollider != null) mainCollider.enabled = !active;
    }

    private void SetNewRandomDestination()
    {
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) return;

        if (DeliveryService.Mok.EastJaywalking.TryDestination(this, agent))
        {
            currentWaitTime = UnityEngine.Random.Range(.4f, 1.5f);
            return;
        }

        Vector3 targetPoint = Vector3.zero;
        bool foundValidPoint = false;
        float minDistance = 3f;
        float reach = Mathf.Max(minDistance + 1f, Mathf.Min(wanderRadius, maxWanderDistance));
        int sideWalk = NavMesh.GetAreaFromName("SideWalk");
        int sideWalkMask = sideWalk >= 0 ? 1 << sideWalk : 0;
        int roadArea = NavMesh.GetAreaFromName("Road");
        int baseMask = areaMaskCaptured ? defaultAreaMask : agent.areaMask;
        int offRoadMask = roadArea >= 0 ? baseMask & ~(1 << roadArea) : baseMask;
        bool offRoadFound = false;
        // 지금 차도 위에 서 있으면 차도 제외 경로를 쓰지 않는다(시작점이 옆 인도로 스냅돼 매 프레임 끌려간다).
        bool standingOffRoad = roadArea >= 0 && NavMesh.SamplePosition(transform.position, out NavMeshHit here, .4f, baseMask) && (here.mask & (1 << roadArea)) == 0;
        if (offRoadPath == null) offRoadPath = new NavMeshPath();

        // 가까운 범위에서만 목적지를 고르고, 뽑은 점 바로 근처(2.5m)의 NavMesh만 인정한다.
        // 예전처럼 반경 전체로 스냅하면 바다·건물 안에서 뽑은 점이 맵 가장자리 몇 곳으로 몰려
        // NPC들이 같은 길로 줄지어 맵을 가로질렀다. 앞의 절반은 인도만, 나머지는 걸을 수 있는 곳 전체.
        // 차도 위(차에 치여 밀려났거나 인도 조각에서 벗어난 경우)라면 먼저 가장 가까운 인도로 올라간다.
        if (roadArea >= 0 && !standingOffRoad && sideWalkMask != 0 && NavMesh.SamplePosition(transform.position, out NavMeshHit curb, 8f, sideWalkMask))
        {
            targetPoint = curb.position;
            foundValidPoint = true;
        }
        for (int i = 0; i < 30 && !foundValidPoint; i++)
        {
            Vector2 direction = UnityEngine.Random.insideUnitCircle.normalized;
            Vector3 candidate = transform.position + new Vector3(direction.x, 0f, direction.y) * UnityEngine.Random.Range(minDistance, reach);
            // 앞의 절반은 인도, 그다음은 차도를 뺀 곳, 마지막에만 전체에서 고른다(차도 한가운데를 목적지로 잡지 않게).
            int mask = i < 15 && sideWalkMask != 0 ? sideWalkMask : i < 25 ? offRoadMask : baseMask;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, mask))
            {
                if (Vector3.Distance(transform.position, hit.position) >= minDistance)
                {
                    // 앞의 20번은 차도를 밟지 않고 갈 수 있는 곳만 고른다. 동쪽 구역처럼 인도가 블록마다 끊긴 곳에서
                    // 다른 블록의 인도를 목적지로 잡으면 차도를 따라 한참 걸어 차에 계속 치였다.
                    if (i < 20 && standingOffRoad)
                    {
                        if (!NavMesh.CalculatePath(transform.position, hit.position, offRoadMask, offRoadPath) || offRoadPath.status != NavMeshPathStatus.PathComplete) continue;
                        offRoadFound = true;
                    }
                    targetPoint = hit.position;
                    foundValidPoint = true;
                    break;
                }
            }
        }

        if (foundValidPoint)
        {
            float randomSpeed = UnityEngine.Random.Range(minSpeed, maxSpeed);
            agent.speed = randomSpeed * WalkScale;
            agent.areaMask = offRoadFound ? offRoadMask : baseMask;
            if (!offRoadFound || !agent.SetPath(offRoadPath)) { agent.areaMask = baseMask; agent.SetDestination(targetPoint); }
        }

        currentWaitTime = UnityEngine.Random.Range(minWaitTime, maxWaitTime);
    }

    public void Die(Vector3 hitDirection, float hitForce)
    {
        if (isDead) return;
        isDead = true;
        OnNPCDeath?.Invoke(this);

        SetRagdollActive(true);

        if (mainBone != null && mainBone.TryGetComponent<Rigidbody>(out var mainRb))
        {
            Vector3 finalForce = (hitDirection.normalized + Vector3.up * 0.5f) * hitForce;
            mainRb.AddForce(finalForce, ForceMode.Impulse);
        }

        Destroy(gameObject, 5f);
    }

    public void ClearInterest()
    {
        if (isDead) return;

        // 미션 전용 적 NPC는 수배가 풀려도 관심을 끄지 않음
        var combat = GetComponent("CitizenCombat");
        if (combat != null)
        {
            var missionField = combat.GetType().GetField("missionEnemy");
            if (missionField != null && missionField.FieldType == typeof(bool) && (bool)missionField.GetValue(combat))
            {
                return;
            }
        }

        ExternalControl = false;
        SendMessage("EndFight", SendMessageOptions.DontRequireReceiver);

        if (!IsKnockedDown && agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            SetNewRandomDestination();
        }
    }

    public void Die()
    {
        Die(transform.forward * -1f, 15f);
    }
}