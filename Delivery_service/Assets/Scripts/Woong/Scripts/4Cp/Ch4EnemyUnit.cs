using System.Collections;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 일반 적(경비원 및 파트 1~3 박진웅 부하) 통합 전투 AI 컴포넌트.
    /// 사용자가 씬에 미리 배치한 적 프리팹(SM_Chr_Male_SuitVest_01 / SM_Gen_Chr_Business_Male_01)에 부착하고
    /// 인스펙터에서 combatPart와 weaponType(야구방망이/권총/라이플/샷건/저격소총)만 고르면 즉시 동작한다.
    /// </summary>
    public sealed class Ch4EnemyUnit : MonoBehaviour, ICh4Damageable
    {
        private enum CombatState
        {
            Idle,
            MoveToCover,
            CrouchInCover,
            PeekAndFire,
            StandAndFire,
            RepositionForSight,
            MeleeChase,
            MeleeSwing,
            SniperAim
        }

        [Header("배치 소속 및 무기 선택 (인스펙터에서 지정)")]
        [Tooltip("어느 파트에 속한 적인지 지정 (EntranceGuard: 입구 경비 3명, Part1/2/3: 각 전투 파트)")]
        public Ch4CombatPart combatPart = Ch4CombatPart.Part1;
        [Tooltip("이 적이 사용할 무기 종류 (야구방망이 / 권총 / 라이플 / 샷건 / 저격소총)")]
        public Ch4EnemyWeaponType weaponType = Ch4EnemyWeaponType.Rifle;
        [Tooltip("Auto: 무기별 기본 전술 자동 적용 / 또는 은엄폐·서서 사격·고지대 스나이퍼·근접 돌진 강제 지정")]
        public Ch4EnemyBehaviorMode behaviorMode = Ch4EnemyBehaviorMode.Auto;
        [Tooltip("비워두면 Ch4WeaponPrefabLibrary의 프리팹을 자동 생성한다.")]
        public GameObject weaponPrefabOverride;
        [Tooltip("특정 엄폐물(Ch4CoverObject)을 고정 지정하고 싶을 때 연결 (비우면 근처 엄폐물 자동 탐색)")]
        public Ch4CoverObject assignedCover;

        [Header("개별 능력치 (0이면 무기별 기본값 자동 사용)")]
        public int customMaxHealth = 0;
        [Min(1f)] public float moveSpeed = 4.2f;
        [Min(5f)] public float detectionRange = 45f;
        [Tooltip("켜면 파트 1·2 적들이 플레이어를 시야로 직접 확인(또는 피격)한 뒤에야 공격·추격을 시작한다.")]
        public bool requireVisualDetection = true;

        [Header("저격수(Sniper) 레이저 포인트 설정")]
        [Min(0.6f)] public float sniperLockSeconds = 1.85f;
        [Min(1f)] public float sniperTrackSpeed = 5.5f;
        [Min(0.005f)] public float sniperLaserWidth = 0.022f;

        public bool IsAlive { get; private set; } = true;
        public int CurrentHealth { get; private set; }
        public int MaxHealth { get; private set; }
        public bool CombatActive { get; private set; }
        public bool HasDetectedPlayer { get; private set; }
        public bool IsAmbushVulnerable { get; private set; }
        public Transform AimTarget => headTarget != null ? headTarget : transform;

        public float EffectiveCombatRange
        {
            get
            {
                switch (weaponType)
                {
                    case Ch4EnemyWeaponType.BaseballBat: return 2.1f;
                    case Ch4EnemyWeaponType.Pistol: return 38f;
                    case Ch4EnemyWeaponType.Rifle: return 52f;
                    case Ch4EnemyWeaponType.Shotgun: return 26f;
                    case Ch4EnemyWeaponType.Sniper: return 85f;
                    default: return 35f;
                }
            }
        }

        private float MinRangedStandoffDistance
        {
            get
            {
                switch (weaponType)
                {
                    case Ch4EnemyWeaponType.Pistol: return 12f;
                    case Ch4EnemyWeaponType.Rifle: return 16f;
                    case Ch4EnemyWeaponType.Shotgun: return 9f;
                    case Ch4EnemyWeaponType.Sniper: return 20f;
                    default: return 0f;
                }
            }
        }

        private Ch4EnemyPoseAndRig rig;
        private NavMeshAgent agent;
        private CapsuleCollider bodyCapsule;
        private GameObject weaponInstance;
        private Transform muzzlePoint;
        private Transform headTarget;
        private Ch4CoverObject activeCover;
        private LineRenderer sniperLaser;
        private Material sniperLaserMat;

        private CombatState state = CombatState.Idle;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private float stateTimer;
        private float lostSightTimer;
        private float nextShotTime;
        private float nextPathUpdateTime;
        private int burstShotsLeft;
        private float peekSide = 1f;
        private float flankSideSign = 1f;
        private float wallSlideSign = 1f;
        private float nextWallSlideFlipTime;
        private float suppressBeforeFlankSeconds = 2.4f;
        private float repositionTimer;
        private Vector3 repositionTarget;
        private Vector3 lastKnownPlayerPos;
        private Vector3 lastKnownAimPoint;
        private bool hasLastKnownPlayerPos;
        private NavMeshPath flankQueryPath;
        private Vector3 coverHidePos;
        private Vector3 coverPeekPos;
        private Vector3 sniperAimPoint;
        private float sniperLockProgress;
        private float meleeSwingTimer;
        private bool meleeDamageApplied;
        private bool isSlideKnockedDown;
        private Coroutine slideRecoverRoutine;
        private Coroutine cleanupRoutine;

        private void Awake()
        {
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            wallSlideSign = Random.value > 0.5f ? 1f : -1f;
            flankSideSign = Random.value > 0.5f ? 1f : -1f;
            suppressBeforeFlankSeconds = Random.Range(1.8f, 3.0f);
            flankQueryPath = new NavMeshPath();

            rig = GetComponent<Ch4EnemyPoseAndRig>();
            if (rig == null) rig = gameObject.AddComponent<Ch4EnemyPoseAndRig>();
            rig.InitializeRig();
            bodyCapsule = GetComponent<CapsuleCollider>();

            agent = GetComponent<NavMeshAgent>();
            if (agent == null && ResolveBehavior() != Ch4EnemyBehaviorMode.HighGroundSniper)
            {
                agent = gameObject.AddComponent<NavMeshAgent>();
                agent.radius = 0.38f;
                agent.height = 1.8f;
                agent.speed = moveSpeed;
                agent.acceleration = 14f;
                agent.angularSpeed = 360f;
            }
            if (agent != null)
            {
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
                agent.autoBraking = true;
                // 전투 개시 전(대기/컷신 중)에는 NavMesh 경고를 피하고 위치를 고정한다.
                agent.enabled = false;
            }

            if (rig.Animator != null && rig.Animator.isHuman)
            {
                headTarget = rig.Animator.GetBoneTransform(HumanBodyBones.Head);
            }

            MaxHealth = customMaxHealth > 0 ? customMaxHealth : GetDefaultHealthForWeapon(weaponType);
            CurrentHealth = MaxHealth;

            EquipAssignedWeapon();
            if (weaponType == Ch4EnemyWeaponType.Sniper)
            {
                SetupSniperLaser();
            }
        }

        private static int GetDefaultHealthForWeapon(Ch4EnemyWeaponType type)
        {
            switch (type)
            {
                case Ch4EnemyWeaponType.BaseballBat: return 210;
                case Ch4EnemyWeaponType.Pistol: return 150;
                case Ch4EnemyWeaponType.Rifle: return 180;
                case Ch4EnemyWeaponType.Shotgun: return 230;
                case Ch4EnemyWeaponType.Sniper: return 120;
                default: return 150;
            }
        }

        private Ch4EnemyBehaviorMode ResolveBehavior()
        {
            if (behaviorMode != Ch4EnemyBehaviorMode.Auto) return behaviorMode;
            switch (weaponType)
            {
                case Ch4EnemyWeaponType.BaseballBat: return Ch4EnemyBehaviorMode.MeleeRush;
                case Ch4EnemyWeaponType.Sniper: return Ch4EnemyBehaviorMode.HighGroundSniper;
                case Ch4EnemyWeaponType.Rifle:
                case Ch4EnemyWeaponType.Pistol:
                case Ch4EnemyWeaponType.Shotgun:
                    return Ch4EnemyBehaviorMode.UseCover;
                default:
                    return Ch4EnemyBehaviorMode.StandAndShoot;
            }
        }

        private void EquipAssignedWeapon()
        {
            if (weaponInstance != null) Destroy(weaponInstance);

            var lib = Ch4WeaponPrefabLibrary.Instance != null
                ? Ch4WeaponPrefabLibrary.Instance
                : FindFirstObjectByType<Ch4WeaponPrefabLibrary>(FindObjectsInactive.Include);

            Ch4WeaponVisualConfig config;
            Transform leftGrip = null;
            if (lib != null)
            {
                weaponInstance = lib.InstantiateEnemyWeapon(weaponType, weaponPrefabOverride, transform, out muzzlePoint, out leftGrip, out config);
            }
            else
            {
                // 라이브러리가 씬에 없는 경우에도 최소 대체 무기 생성
                var tmp = new GameObject("Ch4Weapon_" + weaponType);
                tmp.transform.SetParent(transform, false);
                weaponInstance = tmp;
                muzzlePoint = tmp.transform;
                config = new Ch4WeaponVisualConfig { localScale = Vector3.one, twoHanded = true };
            }

            rig.ActiveWeaponType = weaponType;
            rig.WeaponTransform = weaponInstance.transform;
            rig.LeftHandGripTransform = leftGrip;
            rig.WeaponConfig = config;
        }

        private void SetupSniperLaser()
        {
            var go = new GameObject("Ch4SniperLaser");
            go.transform.SetParent(transform, false);
            sniperLaser = go.AddComponent<LineRenderer>();
            sniperLaser.positionCount = 2;
            sniperLaser.useWorldSpace = true;
            sniperLaser.startWidth = sniperLaserWidth;
            sniperLaser.endWidth = sniperLaserWidth * 0.65f;
            sniperLaser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sniperLaser.receiveShadows = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            sniperLaserMat = new Material(shader);
            sniperLaserMat.SetColor("_BaseColor", new Color(1f, 0.16f, 0.12f, 0.9f));
            sniperLaser.sharedMaterial = sniperLaserMat;
            sniperLaser.enabled = false;
        }

        public void SetCombatActive(bool active)
        {
            CombatActive = active;
            if (!active)
            {
                HasDetectedPlayer = false;
                hasLastKnownPlayerPos = false;
                lostSightTimer = 0f;
                state = CombatState.Idle;
                StopMoving();
                rig.IsAiming = false;
                rig.CrouchWeight = 0f;
                if (sniperLaser != null) sniperLaser.enabled = false;
                ReleaseCover();
                Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
            }
            else if (IsAlive)
            {
                rig.PanicWeight = 0f;
                lostSightTimer = 0f;
                EnableAgentOnNavMesh();

                bool waitForSight = requireVisualDetection
                                    && (combatPart == Ch4CombatPart.Part1 || combatPart == Ch4CombatPart.Part2);
                if (waitForSight)
                {
                    HasDetectedPlayer = false;
                    state = CombatState.Idle;
                    StopMoving();
                    rig.IsAiming = false;
                    if (sniperLaser != null) sniperLaser.enabled = false;
                }
                else
                {
                    AlertDetectPlayer();
                }
            }
        }

        public void AlertDetectPlayer()
        {
            if (!IsAlive || HasDetectedPlayer) return;
            HasDetectedPlayer = true;
            lostSightTimer = 0f;
            suppressBeforeFlankSeconds = Random.Range(1.8f, 3.0f);
            var coord = Ch4CombatCoordinator.Instance;
            if (coord != null && coord.PlayerTransform != null)
            {
                lastKnownPlayerPos = coord.PlayerTransform.position;
                lastKnownAimPoint = coord.GetPlayerAimPoint();
                hasLastKnownPlayerPos = true;
            }
            if (CombatActive)
            {
                ChooseInitialCombatState();
            }
        }

        public void SetEntranceGuardStandoff(Vector3 lookTarget)
        {
            CombatActive = false;
            IsAmbushVulnerable = false;
            rig.PanicWeight = 0f;
            rig.IsAiming = false;
            rig.CrouchWeight = 0f;
            StopMoving();
            FacePointImmediate(lookTarget);
        }

        public void TriggerStartledTurn(Vector3 conferenceHallDirectionPoint)
        {
            CombatActive = false;
            StopMoving();
            rig.IsAiming = false;
            rig.PanicWeight = 1f;
            StartCoroutine(TurnTowardHallRoutine(conferenceHallDirectionPoint));
        }

        public void SnapStartledTowardHall(Vector3 conferenceHallDirectionPoint)
        {
            CombatActive = false;
            StopMoving();
            rig.IsAiming = false;
            rig.PanicWeight = 1f;
            FacePointImmediate(conferenceHallDirectionPoint);
        }

        private IEnumerator TurnTowardHallRoutine(Vector3 hallPoint)
        {
            Vector3 flat = hallPoint - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = -transform.forward;
            Quaternion startRot = transform.rotation;
            Quaternion targetRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                transform.rotation = Quaternion.Slerp(startRot, targetRot, Mathf.SmoothStep(0f, 1f, t / 0.35f));
                yield return null;
            }
            transform.rotation = targetRot;
        }

        public void SetAmbushVulnerable(bool vulnerable)
        {
            IsAmbushVulnerable = vulnerable;
            Ch4HighlightOutline.SetOutline(gameObject, vulnerable && IsAlive, new Color(1f, 0.16f, 0.12f, 1f), 0.022f);
            if (vulnerable)
            {
                rig.PanicWeight = 1f;
                rig.IsAiming = false;
                CurrentHealth = Mathf.Min(CurrentHealth, 45);
            }
        }

        public void ResetUnitToInitialState()
        {
            if (cleanupRoutine != null)
            {
                StopCoroutine(cleanupRoutine);
                cleanupRoutine = null;
            }
            if (slideRecoverRoutine != null)
            {
                StopCoroutine(slideRecoverRoutine);
                slideRecoverRoutine = null;
            }
            isSlideKnockedDown = false;

            IsAlive = true;
            CurrentHealth = MaxHealth;
            IsAmbushVulnerable = false;
            HasDetectedPlayer = false;
            hasLastKnownPlayerPos = false;
            lostSightTimer = 0f;
            state = CombatState.Idle;
            sniperLockProgress = 0f;
            meleeSwingTimer = 0f;
            burstShotsLeft = 0;
            ReleaseCover();
            Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
            Ch4HighlightOutline.SetOutline(gameObject, false, Color.red);

            if (sniperLaser != null) sniperLaser.enabled = false;
            rig.ResetAlivePose(initialPosition, initialRotation);
            EnableAgentOnNavMesh();
        }

        private void EnableAgentOnNavMesh()
        {
            if (agent == null) return;
            if (ResolveBehavior() == Ch4EnemyBehaviorMode.HighGroundSniper)
            {
                agent.enabled = false;
                return;
            }

            // 먼저 바로 발밑 가까운 NavMesh를 찾고, 없을 때만 벽 너머 워프를 방지하며 넓게 탐색한다.
            bool foundValid = NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 1.25f, NavMesh.AllAreas);
            if (!foundValid && NavMesh.SamplePosition(transform.position, out NavMeshHit wideHit, 2.8f, NavMesh.AllAreas))
            {
                if (!HasWallObstacleBetween(transform.position, wideHit.position))
                {
                    hit = wideHit;
                    foundValid = true;
                }
            }

            if (foundValid)
            {
                agent.enabled = true;
                agent.speed = weaponType == Ch4EnemyWeaponType.BaseballBat ? moveSpeed * 1.25f : moveSpeed;
                agent.stoppingDistance = weaponType == Ch4EnemyWeaponType.BaseballBat ? 1.45f : 0.25f;
                agent.Warp(hit.position);
            }
            else
            {
                // NavMesh가 구워지지 않은 구역에서는 물리 충돌 체크 폴백 이동을 사용한다.
                agent.enabled = false;
            }
        }

        private void ChooseInitialCombatState()
        {
            Ch4EnemyBehaviorMode mode = ResolveBehavior();
            if (mode == Ch4EnemyBehaviorMode.MeleeRush)
            {
                state = CombatState.MeleeChase;
                return;
            }
            if (mode == Ch4EnemyBehaviorMode.HighGroundSniper)
            {
                state = CombatState.SniperAim;
                sniperLockProgress = 0f;
                sniperAimPoint = GetPlayerTargetPoint();
                return;
            }
            if (mode == Ch4EnemyBehaviorMode.UseCover && TryAcquireCover())
            {
                state = CombatState.MoveToCover;
                stateTimer = 6f;
                return;
            }

            state = CombatState.StandAndFire;
            stateTimer = Random.Range(2.4f, 4.0f);
            nextShotTime = Time.time + Random.Range(0.6f, 1.5f);
        }

        private bool TryAcquireCover()
        {
            var coord = Ch4CombatCoordinator.Instance;
            if (coord == null || coord.PlayerTransform == null) return false;

            Ch4CoverObject chosen = assignedCover;
            if (chosen != null && chosen.IsReservedByOther(this)) chosen = null;
            if (chosen == null)
            {
                chosen = coord.FindBestCoverFor(this, coord.PlayerTransform.position, 20f);
            }
            if (chosen == null) return false;

            ReleaseCover();
            activeCover = chosen;
            activeCover.Reserve(this);
            peekSide = Random.value > 0.5f ? 1f : -1f;
            coverHidePos = activeCover.GetCoverPositionOpposite(coord.PlayerTransform.position);
            coverPeekPos = activeCover.GetPeekPosition(coord.PlayerTransform.position, peekSide);
            return true;
        }

        private void ReleaseCover()
        {
            if (activeCover != null)
            {
                activeCover.Release(this);
                activeCover = null;
            }
        }

        private void Update()
        {
            if (!IsAlive || isSlideKnockedDown || Time.timeScale <= 0f) return;

            if (!CombatActive)
            {
                rig.CurrentMoveSpeed = 0f;
                if (sniperLaser != null) sniperLaser.enabled = false;
                return;
            }

            var coord = Ch4CombatCoordinator.Instance;
            if (coord == null || coord.PlayerTransform == null || (coord.PlayerVitality != null && coord.PlayerVitality.IsDead))
            {
                StopMoving();
                rig.IsAiming = false;
                if (sniperLaser != null) sniperLaser.enabled = false;
                return;
            }

            Vector3 playerPos = coord.PlayerTransform.position;
            Vector3 playerAim = coord.GetPlayerAimPoint();
            float distToPlayer = Vector3.Distance(transform.position, playerPos);

            // 시야 발각 전에는 플레이어가 실제로 보일 때까지 대기하며 공격/추격하지 않는다.
            if (!HasDetectedPlayer)
            {
                StopMoving();
                rig.IsAiming = false;
                rig.CrouchWeight = Mathf.MoveTowards(rig.CrouchWeight, 0f, Time.deltaTime * 5f);
                if (sniperLaser != null) sniperLaser.enabled = false;

                float sightRange = weaponType == Ch4EnemyWeaponType.Sniper
                    ? Mathf.Max(detectionRange, 80f)
                    : detectionRange;

                if (distToPlayer <= sightRange && HasLineOfSight(playerAim))
                {
                    AlertDetectPlayer();
                    FacePointSmooth(playerPos, 360f);
                }
                return;
            }

            float maxTrackRange = weaponType == Ch4EnemyWeaponType.Sniper ? 95f : Mathf.Max(detectionRange * 1.5f, EffectiveCombatRange * 1.35f);
            if (distToPlayer > maxTrackRange && state != CombatState.SniperAim)
            {
                StopMoving();
                rig.IsAiming = false;
                return;
            }

            if (HasLineOfSight(playerAim))
            {
                lastKnownPlayerPos = playerPos;
                lastKnownAimPoint = playerAim;
                hasLastKnownPlayerPos = true;
            }

            rig.AimWorldPoint = hasLastKnownPlayerPos && !HasLineOfSight(playerAim) ? lastKnownAimPoint : playerAim;

            switch (state)
            {
                case CombatState.MeleeChase:
                    TickMeleeChase(playerPos, distToPlayer);
                    break;
                case CombatState.MeleeSwing:
                    TickMeleeSwing(playerPos);
                    break;
                case CombatState.MoveToCover:
                    TickMoveToCover(playerPos);
                    break;
                case CombatState.CrouchInCover:
                    TickCrouchInCover(playerPos);
                    break;
                case CombatState.PeekAndFire:
                    TickPeekAndFire(playerPos, playerAim);
                    break;
                case CombatState.StandAndFire:
                    TickStandAndFire(playerPos, playerAim, distToPlayer);
                    break;
                case CombatState.RepositionForSight:
                    TickRepositionForSight(playerPos, playerAim, distToPlayer);
                    break;
                case CombatState.SniperAim:
                    TickSniperAim(playerAim);
                    break;
            }
        }

        private void TickMeleeChase(Vector3 playerPos, float distToPlayer)
        {
            rig.CrouchWeight = Mathf.MoveTowards(rig.CrouchWeight, 0f, Time.deltaTime * 6f);
            rig.IsAiming = false;
            rig.BatSwingPhase = 0f;

            if (distToPlayer <= 2.15f && HasLineOfSight(GetPlayerTargetPoint()))
            {
                StopMoving();
                state = CombatState.MeleeSwing;
                meleeSwingTimer = 0f;
                meleeDamageApplied = false;
                rig.BatOverheadSmash = Random.value > 0.45f;
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.BatSwingClip, transform.position, 0.65f, Random.Range(0.92f, 1.08f));
                return;
            }

            MoveToward(playerPos, moveSpeed * 1.25f);
        }

        private void TickMeleeSwing(Vector3 playerPos)
        {
            FacePointSmooth(playerPos, 480f);
            float swingDuration = rig.BatOverheadSmash ? 0.78f : 0.62f;
            meleeSwingTimer += Time.deltaTime;
            rig.BatSwingPhase = Mathf.Clamp01(meleeSwingTimer / swingDuration);

            float hitWindow = rig.BatOverheadSmash ? 0.46f : 0.38f;
            if (!meleeDamageApplied && rig.BatSwingPhase >= hitWindow)
            {
                meleeDamageApplied = true;
                float dist = Vector3.Distance(transform.position, playerPos);
                if (dist <= 2.55f && HasLineOfSight(GetPlayerTargetPoint()))
                {
                    var vit = Ch4CombatCoordinator.Instance?.PlayerVitality;
                    if (vit != null)
                    {
                        vit.ReceiveDamage(rig.BatOverheadSmash ? 24 : 16, (playerPos - transform.position).normalized, true);
                    }
                }
            }

            if (meleeSwingTimer >= swingDuration + 0.35f)
            {
                rig.BatSwingPhase = 0f;
                state = CombatState.MeleeChase;
            }
        }

        private void TickMoveToCover(Vector3 playerPos)
        {
            rig.CrouchWeight = Mathf.MoveTowards(rig.CrouchWeight, 0f, Time.deltaTime * 6f);
            rig.IsAiming = false;
            stateTimer -= Time.deltaTime;

            if (activeCover == null)
            {
                state = CombatState.StandAndFire;
                return;
            }

            coverHidePos = activeCover.GetCoverPositionOpposite(playerPos);
            MoveToward(coverHidePos, moveSpeed * 1.08f);

            float dist = Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(coverHidePos.x, 0f, coverHidePos.z));
            if (dist < 0.6f)
            {
                StopMoving();
                state = CombatState.CrouchInCover;
                stateTimer = Random.Range(1.2f, 2.2f);
            }
            else if (stateTimer <= 0f)
            {
                state = CombatState.StandAndFire;
                stateTimer = Random.Range(2.5f, 3.8f);
            }
        }

        private void TickCrouchInCover(Vector3 playerPos)
        {
            StopMoving();
            FacePointSmooth(playerPos, 240f);
            rig.CrouchWeight = Mathf.MoveTowards(rig.CrouchWeight, 1f, Time.deltaTime * 6.5f);
            rig.IsAiming = false;
            stateTimer -= Time.deltaTime;

            // 플레이어가 바로 코앞까지 접근한 경우에만 엄폐를 깨고 대응 사격한다.
            if (Vector3.Distance(transform.position, playerPos) < 4.0f)
            {
                ReleaseCover();
                state = CombatState.StandAndFire;
                stateTimer = 3f;
                return;
            }

            if (stateTimer <= 0f)
            {
                if (activeCover != null)
                {
                    peekSide = Random.value > 0.5f ? 1f : -1f;
                    coverPeekPos = activeCover.GetPeekPosition(playerPos, peekSide);
                }
                state = CombatState.PeekAndFire;
                stateTimer = Random.Range(2.2f, 3.4f);
                burstShotsLeft = GetBurstCountForWeapon(weaponType);
                nextShotTime = Time.time + 0.45f;
            }
        }

        private void TickPeekAndFire(Vector3 playerPos, Vector3 playerAim)
        {
            rig.CrouchWeight = Mathf.MoveTowards(rig.CrouchWeight, 0f, Time.deltaTime * 7f);
            stateTimer -= Time.deltaTime;

            float distToPeek = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(coverPeekPos.x, 0f, coverPeekPos.z));

            if (distToPeek > 0.5f && activeCover != null)
            {
                MoveToward(coverPeekPos, moveSpeed * 0.9f);
                rig.IsAiming = true;
            }
            else
            {
                StopMoving();
                bool hasSight = HasLineOfSight(playerAim);
                Vector3 aimTarget = hasSight || !hasLastKnownPlayerPos ? playerAim : lastKnownAimPoint;
                FacePointSmooth(aimTarget, 320f);
                rig.IsAiming = true;
                if (hasSight)
                {
                    lostSightTimer = 0f;
                    TryFireWeaponBurst(playerAim, allowSuppressive: false);
                }
                else
                {
                    lostSightTimer += Time.deltaTime;
                    TryFireWeaponBurst(aimTarget, allowSuppressive: true);
                }
            }

            if (stateTimer <= 0f || burstShotsLeft <= 0)
            {
                Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
                // 현재 엄폐 위치에서 플레이어가 계속 안 보이면 엄폐를 풀고 시야가 트이는 위치로 우회 이동
                if (!HasLineOfSight(playerAim) && lostSightTimer >= suppressBeforeFlankSeconds)
                {
                    ReleaseCover();
                    if (TryFindVantagePoint(playerPos, playerAim, out Vector3 vantage))
                    {
                        EnterRepositionState(vantage);
                        return;
                    }
                }

                if (activeCover != null)
                {
                    state = CombatState.MoveToCover;
                    stateTimer = 4f;
                }
                else
                {
                    state = CombatState.StandAndFire;
                    stateTimer = 2.8f;
                }
            }
        }

        private void TickStandAndFire(Vector3 playerPos, Vector3 playerAim, float distToPlayer)
        {
            rig.CrouchWeight = Mathf.MoveTowards(rig.CrouchWeight, 0f, Time.deltaTime * 6f);
            bool hasSight = HasLineOfSight(playerAim);
            float idealRange = EffectiveCombatRange;
            float standoff = MinRangedStandoffDistance;

            // 플레이어가 엄폐물·벽 뒤에 숨어 직접 보이지 않을 때:
            // 코앞까지 돌진하지 않고 안전 거리를 유지한 채 엄폐물 쪽으로 제압 사격을 가하다가,
            // 계속 안 보이면 플레이어가 보일 만한 측면/우회 자리로 이동해 사격한다.
            if (!hasSight)
            {
                lostSightTimer += Time.deltaTime;
                Vector3 coverAim = hasLastKnownPlayerPos ? lastKnownAimPoint : playerAim;
                Vector3 coverPos = hasLastKnownPlayerPos ? lastKnownPlayerPos : playerPos;

                FacePointSmooth(coverPos, 280f);
                rig.IsAiming = true;
                rig.AimWorldPoint = coverAim;

                // 1단계: 일정 시간 거리를 유지하며 엄폐물 쪽으로 제압 사격
                bool canSuppress = distToPlayer <= idealRange && HasClearMuzzleForSuppression(coverAim, coverPos);
                if (lostSightTimer < suppressBeforeFlankSeconds)
                {
                    StopMoving();
                    if (canSuppress)
                    {
                        if (burstShotsLeft <= 0) burstShotsLeft = GetBurstCountForWeapon(weaponType);
                        TryFireWeaponBurst(coverAim, allowSuppressive: true);
                    }
                    else
                    {
                        // 바로 앞에 큰 벽이 막고 있어 제압 사격조차 불가능하면 더 빨리 우회 자리를 찾는다.
                        lostSightTimer += Time.deltaTime * 1.4f;
                    }
                    return;
                }

                // 2단계: 엄폐물에 숨어 잘 안 보이면 안전 거리를 유지하면서 시야가 확보될 만한 측면 위치로 이동
                if (TryFindVantagePoint(playerPos, playerAim, out Vector3 vantagePos))
                {
                    EnterRepositionState(vantagePos);
                    return;
                }

                // 우회 자리를 못 찾더라도 절대 코앞까지 돌진하지 않고 제자리에서 엄폐물 제압 사격 유지
                StopMoving();
                flankSideSign = -flankSideSign;
                lostSightTimer = 0.5f;
                suppressBeforeFlankSeconds = Random.Range(2.0f, 3.2f);
                if (canSuppress)
                {
                    if (burstShotsLeft <= 0) burstShotsLeft = GetBurstCountForWeapon(weaponType);
                    TryFireWeaponBurst(coverAim, allowSuppressive: true);
                }
                return;
            }

            lostSightTimer = 0f;

            // 사거리 밖일 때만 사거리 안으로 들어올 정도로만 접근하고, 최소 안전 거리 안쪽으로는 절대 다가가지 않는다.
            if (distToPlayer > idealRange && distToPlayer > standoff + 1f)
            {
                rig.IsAiming = distToPlayer < idealRange * 1.25f;
                MoveToward(playerPos, moveSpeed * 0.85f);
                return;
            }

            StopMoving();
            FacePointSmooth(playerPos, 300f);
            rig.IsAiming = true;

            if (burstShotsLeft <= 0)
            {
                burstShotsLeft = GetBurstCountForWeapon(weaponType);
            }

            TryFireWeaponBurst(playerAim, allowSuppressive: false);

            // 엄폐 모드 적이라면 일정 주기 후 다시 주변 엄폐물 탐색
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0f && ResolveBehavior() == Ch4EnemyBehaviorMode.UseCover && TryAcquireCover())
            {
                Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
                state = CombatState.MoveToCover;
                stateTimer = 5f;
            }
        }

        private void EnterRepositionState(Vector3 targetPos)
        {
            Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
            repositionTarget = targetPos;
            repositionTimer = 4.8f;
            lostSightTimer = 0f;
            suppressBeforeFlankSeconds = Random.Range(2.0f, 3.2f);
            state = CombatState.RepositionForSight;
        }

        private void TickRepositionForSight(Vector3 playerPos, Vector3 playerAim, float distToPlayer)
        {
            rig.CrouchWeight = Mathf.MoveTowards(rig.CrouchWeight, 0f, Time.deltaTime * 6f);
            repositionTimer -= Time.deltaTime;

            // 이동 도중 플레이어 시야가 트이고 사거리 안이라면 즉시 멈춰서 그 자리에서 사격!
            if (HasLineOfSight(playerAim) && distToPlayer <= EffectiveCombatRange)
            {
                StopMoving();
                state = CombatState.StandAndFire;
                stateTimer = Random.Range(2.6f, 4.0f);
                burstShotsLeft = GetBurstCountForWeapon(weaponType);
                nextShotTime = Mathf.Min(nextShotTime, Time.time + 0.22f);
                return;
            }

            Vector3 flatToTarget = repositionTarget - transform.position;
            flatToTarget.y = 0f;
            if (flatToTarget.magnitude <= 0.75f || repositionTimer <= 0f)
            {
                StopMoving();
                flankSideSign = -flankSideSign;
                state = CombatState.StandAndFire;
                stateTimer = Random.Range(2.5f, 3.8f);
                burstShotsLeft = GetBurstCountForWeapon(weaponType);
                return;
            }

            rig.IsAiming = true;
            MoveToward(repositionTarget, moveSpeed * 0.92f);

            // 이동 중에도 엄폐물 쪽 사선이 열리면 가끔 제압 사격을 섞어 긴장감 유지
            if (hasLastKnownPlayerPos && distToPlayer <= EffectiveCombatRange && HasClearMuzzleForSuppression(lastKnownAimPoint, lastKnownPlayerPos))
            {
                if (burstShotsLeft <= 0) burstShotsLeft = Mathf.Max(1, GetBurstCountForWeapon(weaponType) - 1);
                TryFireWeaponBurst(lastKnownAimPoint, allowSuppressive: true);
            }
        }

        /// <summary>
        /// 플레이어와의 안전 거리(MinRangedStandoffDistance 이상)를 유지하면서,
        /// 엄폐물에 가린 플레이어를 측면/대각선에서 볼 수 있는 가장 좋은 이동 지점을 탐색한다.
        /// </summary>
        private bool TryFindVantagePoint(Vector3 playerPos, Vector3 playerAim, out Vector3 bestPos)
        {
            bestPos = transform.position;

            Vector3 fromPlayer = transform.position - playerPos;
            fromPlayer.y = 0f;
            float currentDist = fromPlayer.magnitude;
            if (currentDist < 0.1f) fromPlayer = -transform.forward;
            else fromPlayer /= currentDist;

            float minDist = Mathf.Max(MinRangedStandoffDistance, 7.5f);
            float maxDist = Mathf.Max(minDist + 4f, EffectiveCombatRange * 0.88f);
            float baseDist = Mathf.Clamp(currentDist, minDist + 1.5f, maxDist * 0.85f);

            float[] angles =
            {
                28f * flankSideSign, -28f * flankSideSign,
                50f * flankSideSign, -50f * flankSideSign,
                74f * flankSideSign, -74f * flankSideSign,
                98f * flankSideSign, -98f * flankSideSign
            };
            float[] distRings =
            {
                baseDist,
                Mathf.Clamp(baseDist * 0.85f, minDist + 0.5f, maxDist),
                Mathf.Clamp(baseDist * 1.18f, minDist + 0.5f, maxDist)
            };

            bool foundAny = false;
            float bestScore = float.MaxValue;

            // 1) 플레이어 주변 안전 거리 호(Arc) 상의 측면/대각선 우회 후보 평가
            for (int r = 0; r < distRings.Length; r++)
            {
                float ring = distRings[r];
                for (int a = 0; a < angles.Length; a++)
                {
                    Vector3 rotDir = Quaternion.Euler(0f, angles[a], 0f) * fromPlayer;
                    Vector3 rawCandidate = playerPos + rotDir * ring;
                    rawCandidate.y = transform.position.y;
                    EvaluateVantageCandidate(rawCandidate, playerPos, playerAim, minDist, maxDist, ref foundAny, ref bestScore, ref bestPos);
                }
            }

            // 2) 현재 위치에서 좌/우 직선 사이드스텝 후보 평가 (기둥·벽 모서리 바로 옆으로 빠지기)
            Vector3 rightPerp = Vector3.Cross(Vector3.up, -fromPlayer).normalized;
            float[] lateralSteps = { 3.5f * flankSideSign, -3.5f * flankSideSign, 6.2f * flankSideSign, -6.2f * flankSideSign, 9.0f * flankSideSign, -9.0f * flankSideSign };
            for (int i = 0; i < lateralSteps.Length; i++)
            {
                Vector3 rawCandidate = transform.position + rightPerp * lateralSteps[i];
                EvaluateVantageCandidate(rawCandidate, playerPos, playerAim, minDist, maxDist, ref foundAny, ref bestScore, ref bestPos);
            }

            return foundAny;
        }

        private void EvaluateVantageCandidate(
            Vector3 rawCandidate,
            Vector3 playerPos,
            Vector3 playerAim,
            float minDist,
            float maxDist,
            ref bool foundAny,
            ref float bestScore,
            ref Vector3 bestPos)
        {
            Vector3 validPos = rawCandidate;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                if (!NavMesh.SamplePosition(rawCandidate, out NavMeshHit navHit, 2.2f, NavMesh.AllAreas)) return;
                validPos = navHit.position;
                if (flankQueryPath == null) flankQueryPath = new NavMeshPath();
                if (!NavMesh.CalculatePath(transform.position, validPos, NavMesh.AllAreas, flankQueryPath)
                    || flankQueryPath.status != NavMeshPathStatus.PathComplete)
                {
                    return;
                }
            }
            else
            {
                validPos = SnapPositionToGround(rawCandidate);
                if (HasWallObstacleBetween(transform.position, validPos)) return;
            }

            float moveDist = Vector3.Distance(transform.position, validPos);
            if (moveDist < 2.0f || moveDist > 22f) return;

            float distToPlayer = Vector3.Distance(validPos, playerPos);
            // 코앞 근거리 위치 및 물가 위 위치는 절대 선택하지 않는다.
            if (distToPlayer < minDist || distToPlayer > maxDist) return;
            if (IsPointOverWater(validPos)) return;

            if (IsTooCloseToOtherEnemy(validPos, 2.2f)) return;

            bool seesPlayer = HasLineOfSightFrom(validPos, playerAim);
            bool seesCoverArea = seesPlayer || HasLineOfSightFrom(validPos, playerAim + Vector3.up * 0.45f);
            if (!seesCoverArea) return;

            // 직접 플레이어가 보이는 위치를 최우선으로 하고, 이동 거리가 짧고 적정 거리를 유지할수록 높은 점수(낮은 score)
            float score = moveDist * 0.65f + (seesPlayer ? -100f : 0f);
            if (score < bestScore)
            {
                bestScore = score;
                bestPos = validPos;
                foundAny = true;
            }
        }

        private bool IsTooCloseToOtherEnemy(Vector3 candidatePos, float minSpacing)
        {
            var coord = Ch4CombatCoordinator.Instance;
            if (coord == null) return false;
            var units = coord.AllUnits;
            float minSq = minSpacing * minSpacing;
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other == null || other == this || !other.IsAlive) continue;
                Vector3 d = other.transform.position - candidatePos;
                d.y = 0f;
                if (d.sqrMagnitude < minSq) return true;
            }
            return false;
        }

        private bool HasClearMuzzleForSuppression(Vector3 coverAimPoint, Vector3 coverGroundPos)
        {
            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : transform.position + Vector3.up * 1.4f;
            Vector3 delta = coverAimPoint - origin;
            float dist = delta.magnitude;
            if (dist < 2.2f) return false;

            if (TryRaycastIgnoringSelf(origin, delta / dist, dist + 1f, out RaycastHit hit))
            {
                // 바로 코앞 벽(2.2m 이내)에 총구가 막혀 있으면 헛사격 대신 이동 우선
                if (hit.distance < 2.2f) return false;
                // 맞은 장애물이 플레이어 엄폐물 주변(8m 이내)이어야 의미 있는 제압 사격으로 판단
                float hitToPlayer = Vector3.Distance(hit.point, coverGroundPos);
                return hitToPlayer <= 8.5f;
            }
            return true;
        }

        private void TickSniperAim(Vector3 playerAim)
        {
            StopMoving();
            FacePointSmooth(playerAim, 240f);
            rig.CrouchWeight = Mathf.MoveTowards(rig.CrouchWeight, 0.45f, Time.deltaTime * 5f);
            rig.IsAiming = true;

            // 플레이어가 달리기/슬라이드 중일 때는 추적 속도와 락온 속도를 낮춰 기동 회피가 가능하게 한다.
            var playerMotor = Ch4CombatCoordinator.Instance?.PlayerMotor;
            float trackMult = (playerMotor != null && playerMotor.IsSliding)
                ? 0.35f
                : (playerMotor != null && playerMotor.IsSprinting ? 0.50f : 1f);
            float lockMult = (playerMotor != null && playerMotor.IsSliding)
                ? 0.25f
                : (playerMotor != null && playerMotor.IsSprinting ? 0.45f : 1f);

            sniperAimPoint = Vector3.Lerp(sniperAimPoint, playerAim, 1f - Mathf.Exp(-sniperTrackSpeed * trackMult * Time.deltaTime));
            rig.AimWorldPoint = sniperAimPoint;

            Vector3 muzzlePos = muzzlePoint != null ? muzzlePoint.position : transform.position + Vector3.up * 1.45f;
            Vector3 dir = (sniperAimPoint - muzzlePos).normalized;
            float dist = Mathf.Min(EffectiveCombatRange, Vector3.Distance(muzzlePos, sniperAimPoint) + 12f);

            bool hitsPlayer = false;
            Vector3 laserEnd = muzzlePos + dir * dist;

            if (Physics.Raycast(muzzlePos, dir, out RaycastHit hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                laserEnd = hit.point;
                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (playerTf != null && hit.transform.IsChildOf(playerTf))
                {
                    hitsPlayer = true;
                }
            }

            // 엄폐물에 막히지 않고 플레이어를 조준할 때만 락온 게이지 누적
            bool directSight = HasLineOfSight(playerAim);
            if (directSight && Vector3.Distance(sniperAimPoint, playerAim) < 1.8f)
            {
                sniperLockProgress += (Time.deltaTime * lockMult) / Mathf.Max(0.5f, sniperLockSeconds);
            }
            else
            {
                sniperLockProgress = Mathf.MoveTowards(sniperLockProgress, 0f, Time.deltaTime * 0.9f);
            }

            if (sniperLaser != null)
            {
                sniperLaser.enabled = directSight || sniperLockProgress > 0.05f;
                sniperLaser.SetPosition(0, muzzlePos);
                sniperLaser.SetPosition(1, laserEnd);

                // 락온이 거의 완료되면 강렬하게 깜박이는 붉은 레이저로 위험 예고
                Color laserColor;
                if (sniperLockProgress > 0.72f)
                {
                    float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 42f);
                    laserColor = new Color(1f, 0.04f, 0.04f, pulse);
                    sniperLaser.startWidth = sniperLaserWidth * 1.45f;
                    sniperLaser.endWidth = sniperLaserWidth * 1.0f;
                }
                else
                {
                    laserColor = Color.Lerp(new Color(1f, 0.42f, 0.12f, 0.55f), new Color(1f, 0.1f, 0.08f, 0.9f), sniperLockProgress);
                    sniperLaser.startWidth = sniperLaserWidth;
                    sniperLaser.endWidth = sniperLaserWidth * 0.65f;
                }
                if (sniperLaserMat != null) sniperLaserMat.SetColor("_BaseColor", laserColor);
            }

            if (sniperLockProgress >= 1f && Time.time >= nextShotTime)
            {
                sniperLockProgress = 0f;
                // 저격소총: 기본보다 살짝 느린 발사속도 + 매우 강한 대미지
                nextShotTime = Time.time + 2.35f;
                FireSniperShot(muzzlePos, sniperAimPoint, hitsPlayer);
            }
        }

        private void FireSniperShot(Vector3 origin, Vector3 targetPoint, bool aimedOnPlayer)
        {
            rig.AddRecoilKick(1.4f);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SniperCrackClip, origin, 0.85f, Random.Range(0.96f, 1.04f));
            if (weaponInstance != null && muzzlePoint != null)
            {
                GunShotFeedback.Fire(weaponInstance.transform, muzzlePoint.localPosition, null);
            }

            Vector3 chestOrigin = transform.position + Vector3.up * 1.42f;
            Vector3 dir = (targetPoint - origin).normalized;
            Vector3 end = origin + dir * EffectiveCombatRange;
            bool hitPlayer = false;
            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;

            // 총구가 벽 안에 파묻혀 있거나 양방향 벽 차폐에 걸리면 즉시 벽에서 차단
            if (IsSegmentBlockedByWall(chestOrigin, origin, playerTf, out RaycastHit muzzleWall))
            {
                PrologueTracer.Spawn(chestOrigin, muzzleWall.point, new Color(1f, 0.22f, 0.12f));
                BulletImpactFeedback.Play(muzzleWall);
                return;
            }

            if (TryRaycastIgnoringSelf(origin, dir, EffectiveCombatRange, out RaycastHit hit))
            {
                end = hit.point;
                if (playerTf != null && hit.transform.IsChildOf(playerTf))
                {
                    // 단면 벽 뒷면 관통 방지용 역방향 재검증
                    if (!IsSegmentBlockedByWall(hit.point, origin, playerTf, out RaycastHit revWall))
                    {
                        hitPlayer = true;
                    }
                    else
                    {
                        end = revWall.point;
                        BulletImpactFeedback.Play(revWall);
                    }
                }
                else
                {
                    BulletImpactFeedback.Play(hit);
                }
            }

            PrologueTracer.Spawn(origin, end, new Color(1f, 0.22f, 0.12f));

            Vector3 currentPlayerAim = GetPlayerTargetPoint();
            bool verifiedClearToPlayer = playerTf != null
                                         && !IsSegmentBlockedByWall(chestOrigin, currentPlayerAim, playerTf, out _)
                                         && !IsSegmentBlockedByWall(origin, currentPlayerAim, playerTf, out _);

            if (verifiedClearToPlayer && (hitPlayer || (aimedOnPlayer && Vector3.Distance(targetPoint, currentPlayerAim) < 0.85f)))
            {
                Ch4CombatCoordinator.Instance?.PlayerVitality?.ReceiveDamage(24, dir, false);
            }
        }

        private void TryFireWeaponBurst(Vector3 targetAim, bool allowSuppressive = false)
        {
            if (Time.time < nextShotTime || burstShotsLeft <= 0) return;

            Vector3 flat = targetAim - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, flat) > 25f) return;
            if (!allowSuppressive && !HasLineOfSight(targetAim)) return;

            var coord = Ch4CombatCoordinator.Instance;
            if (coord != null && !coord.RequestShotPermission(this)) return;

            burstShotsLeft--;

            // 엄폐물 제압 사격 시에는 엄폐물 상단·측면 가장자리를 훑듯 조준해 피탄 효과와 압박감을 높인다.
            Vector3 fireAim = allowSuppressive
                ? targetAim + transform.right * Random.Range(-0.55f, 0.55f) + Vector3.up * Random.Range(-0.12f, 0.35f)
                : targetAim;

            switch (weaponType)
            {
                case Ch4EnemyWeaponType.Pistol:
                    // 권총: 기본 대미지(5, 기존 10의 절반), 기본 발사속도, 하향된 적 명중률(0.22)
                    FireProjectileTracer(fireAim, 5, 0.22f, 0.88f, new Color(1f, 0.72f, 0.25f), allowSuppressive);
                    GunshotSound.Play(gameObject, true);
                    rig.AddRecoilKick(0.85f);
                    nextShotTime = Time.time + (burstShotsLeft > 0 ? 0.38f : Random.Range(1.45f, 2.0f));
                    break;

                case Ch4EnemyWeaponType.Rifle:
                    // 라이플: 빠른 발사속도(0.13초 연사), 권총보다 살짝 높은 대미지(7, 기존 13의 절반), 하향된 적 명중률(0.17)
                    FireProjectileTracer(fireAim, 7, 0.17f, 0.95f, new Color(1f, 0.62f, 0.18f), allowSuppressive);
                    GunshotSound.Play(gameObject, true);
                    rig.AddRecoilKick(0.65f);
                    nextShotTime = Time.time + (burstShotsLeft > 0 ? 0.13f : Random.Range(1.10f, 1.55f));
                    break;

                case Ch4EnemyWeaponType.Shotgun:
                    // 샷건: 기본보다 살짝 느린 발사속도, 강한 대미지(13~15, 기존 26~30의 절반)
                    FireShotgunBlast(fireAim);
                    Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.ShotgunBlastClip, transform.position, 0.8f, Random.Range(0.94f, 1.06f));
                    rig.AddRecoilKick(1.45f);
                    nextShotTime = Time.time + Random.Range(2.15f, 2.65f);
                    break;
            }
        }

        private void FireShotgunBlast(Vector3 playerAim)
        {
            Vector3 chestOrigin = transform.position + Vector3.up * 1.4f;
            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : chestOrigin;
            if (weaponInstance != null && muzzlePoint != null)
            {
                GunShotFeedback.Fire(weaponInstance.transform, muzzlePoint.localPosition, null);
            }

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            if (IsSegmentBlockedByWall(chestOrigin, origin, playerTf, out RaycastHit muzzleWall))
            {
                PrologueTracer.Spawn(chestOrigin, muzzleWall.point, new Color(1f, 0.52f, 0.15f));
                BulletImpactFeedback.Play(muzzleWall);
                return;
            }

            int pellets = 6;
            bool damagedPlayer = false;
            float dist = Vector3.Distance(origin, playerAim);
            float maxRange = Mathf.Max(32f, EffectiveCombatRange + 6f);

            // 플레이어가 뛰거나 슬라이드 중이면 산탄 분산을 크게 넓혀 명중률을 낮춘다.
            var playerMotor = Ch4CombatCoordinator.Instance?.PlayerMotor;
            float spreadMult = (playerMotor != null && playerMotor.IsSliding)
                ? 1.85f
                : (playerMotor != null && playerMotor.IsSprinting ? 1.45f : 1.0f);

            bool intendedBlastHit = Random.value < Mathf.Lerp(0.55f, 0.25f, Mathf.InverseLerp(5f, 24f, dist)) / spreadMult;
            Vector3 blastAim = playerAim;
            if (!intendedBlastHit)
            {
                Vector3 side = Vector3.Cross(Vector3.up, (playerAim - origin).normalized).normalized;
                blastAim += side * (Random.value < 0.5f ? -1f : 1f) * (1.2f + 1.55f * spreadMult);
            }
            for (int i = 0; i < pellets; i++)
            {
                Vector3 spreadOffset = Random.insideUnitSphere * (Mathf.Lerp(0.45f, 1.55f, Mathf.Clamp01(dist / 24f)) * spreadMult);
                Vector3 dir = (blastAim + spreadOffset - origin).normalized;
                Vector3 end = origin + dir * maxRange;

                if (TryRaycastIgnoringSelf(origin, dir, maxRange, out RaycastHit hit))
                {
                    end = hit.point;
                    if (playerTf != null && hit.transform.IsChildOf(playerTf))
                    {
                        if (!IsSegmentBlockedByWall(hit.point, origin, playerTf, out RaycastHit revWall))
                        {
                            damagedPlayer = true;
                        }
                        else
                        {
                            end = revWall.point;
                            if (i == 0) BulletImpactFeedback.Play(revWall);
                        }
                    }
                    else if (i == 0)
                    {
                        BulletImpactFeedback.Play(hit);
                    }
                }

                PrologueTracer.Spawn(origin, end, new Color(1f, 0.52f, 0.15f));
            }

            if (intendedBlastHit && damagedPlayer && playerTf != null && !IsSegmentBlockedByWall(chestOrigin, GetPlayerTargetPoint(), playerTf, out _))
            {
                int dmg = dist < 9f ? 15 : 13;
                Ch4CombatCoordinator.Instance?.PlayerVitality?.ReceiveDamage(dmg, (playerAim - origin).normalized, false);
            }
        }

        private void FireProjectileTracer(Vector3 aimPos, int damage, float baseHitChance, float missRadius, Color tracerColor, bool isSuppressive)
        {
            Vector3 chestOrigin = transform.position + Vector3.up * 1.4f;
            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : chestOrigin;
            if (weaponInstance != null && muzzlePoint != null)
            {
                GunShotFeedback.Fire(weaponInstance.transform, muzzlePoint.localPosition, null);
            }

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            var playerMotor = Ch4CombatCoordinator.Instance?.PlayerMotor;

            // 총구가 벽 내부로 살짝 들어간 경우 벽을 뚫고 쏘지 못하도록 차단
            if (IsSegmentBlockedByWall(chestOrigin, origin, playerTf, out RaycastHit muzzleWall))
            {
                PrologueTracer.Spawn(chestOrigin, muzzleWall.point, tracerColor);
                BulletImpactFeedback.Play(muzzleWall);
                return;
            }

            Vector3 currentPlayerAim = GetPlayerTargetPoint();
            bool clearToLivePlayer = playerTf != null
                                     && !IsSegmentBlockedByWall(chestOrigin, currentPlayerAim, playerTf, out _)
                                     && !IsSegmentBlockedByWall(origin, currentPlayerAim, playerTf, out _);

            // 플레이어가 달리기(Shift) 또는 슬라이드(Z) 중일 때 적 명중률을 추가로 크게 낮춘다.
            float targetDistance = Vector3.Distance(origin, currentPlayerAim);
            float hitChance = baseHitChance * Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(8f, 40f, targetDistance));
            float effectiveMissRadius = missRadius;
            if (playerMotor != null)
            {
                if (playerMotor.IsSliding)
                {
                    hitChance *= 0.25f;
                    effectiveMissRadius *= 1.45f;
                }
                else if (playerMotor.IsSprinting)
                {
                    hitChance *= 0.45f;
                    effectiveMissRadius *= 1.30f;
                }
                else if (playerMotor.HorizontalSpeed > 1.2f)
                {
                    hitChance *= 0.78f;
                    effectiveMissRadius *= 1.12f;
                }
            }

            bool intendedHit = !isSuppressive && clearToLivePlayer && Random.value < hitChance;
            // Misses pass outside the player's body instead of rolling another accidental hit near the centre.
            Vector3 lateral = Vector3.Cross(Vector3.up, (currentPlayerAim - origin).normalized).normalized;
            float missSide = Random.value < 0.5f ? -1f : 1f;
            Vector3 targetPoint = intendedHit ? currentPlayerAim
                : currentPlayerAim + lateral * missSide * Random.Range(0.85f, Mathf.Max(1.2f, effectiveMissRadius * 1.5f))
                  + Vector3.up * Random.Range(-0.15f, 0.4f);

            Vector3 dir = (targetPoint - origin).normalized;
            float dist = Vector3.Distance(origin, targetPoint) + 2f;
            Vector3 end = targetPoint;
            bool actuallyHitPlayer = false;

            if (TryRaycastIgnoringSelf(origin, dir, dist, out RaycastHit hit))
            {
                // 단면 벽 뒷면(Backface) 관통 여부를 역방향 레이로 한 번 더 검사
                if (IsSegmentBlockedByWall(hit.point, origin, playerTf, out RaycastHit revWall))
                {
                    end = revWall.point;
                    BulletImpactFeedback.Play(revWall);
                }
                else
                {
                    end = hit.point;
                    if (playerTf != null && hit.transform.IsChildOf(playerTf))
                    {
                        actuallyHitPlayer = true;
                    }
                    else
                    {
                        BulletImpactFeedback.Play(hit);
                    }
                }
            }
            else if (intendedHit && clearToLivePlayer)
            {
                // Q/E 피킹 등으로 카메라(머리)만 살짝 내밀어 CharacterController를 살짝 비껴간 직접 조준탄인 경우에도
                // 사선상 양방향 벽 차폐가 0임을 재확인한 뒤에만 피격 인정 (벽/엄폐물 관통은 100% 차단)
                if (!IsSegmentBlockedByWall(origin, currentPlayerAim, playerTf, out RaycastHit wallCheck))
                {
                    actuallyHitPlayer = true;
                }
                else
                {
                    end = wallCheck.point;
                    BulletImpactFeedback.Play(wallCheck);
                }
            }

            PrologueTracer.Spawn(origin, end, tracerColor);

            // 오직 벽/엄폐물 차폐가 없는 상태에서 실제로 플레이어에 도달한 탄환만 대미지 적용
            if (intendedHit && actuallyHitPlayer && clearToLivePlayer)
            {
                Ch4CombatCoordinator.Instance?.PlayerVitality?.ReceiveDamage(damage, dir, false);
            }
        }

        private static int GetBurstCountForWeapon(Ch4EnemyWeaponType type)
        {
            switch (type)
            {
                case Ch4EnemyWeaponType.Pistol: return 3;
                case Ch4EnemyWeaponType.Rifle: return 5;
                case Ch4EnemyWeaponType.Shotgun: return 1;
                default: return 2;
            }
        }

        private bool HasLineOfSight(Vector3 targetPoint)
        {
            return HasLineOfSightFrom(transform.position, targetPoint, rig.CrouchWeight * 0.42f);
        }

        private bool HasLineOfSightFrom(Vector3 fromFeetPos, Vector3 targetPoint, float crouchDrop = 0f)
        {
            Vector3 origin = fromFeetPos + Vector3.up * (1.42f - crouchDrop);
            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            return !IsSegmentBlockedByWall(origin, targetPoint, playerTf, out _);
        }

        /// <summary>
        /// 두 지점 사이에 벽·엄폐물 등 장애물이 있는지 정방향 + 역방향 양방향 레이캐스트로 검사한다.
        /// (단면 MeshCollider 벽의 뒷면 통과까지 100% 차단한다.)
        /// </summary>
        private bool IsSegmentBlockedByWall(Vector3 from, Vector3 to, Transform ignorePlayerTf, out RaycastHit blockingHit)
        {
            blockingHit = default;
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.05f) return false;
            Vector3 dir = delta / dist;

            // 1) 정방향 검사 (from -> to)
            if (TryRaycastIgnoringSelfAndPlayer(from, dir, dist, ignorePlayerTf, out RaycastHit fwdHit))
            {
                blockingHit = fwdHit;
                return true;
            }

            // 2) 역방향 검사 (to -> from): 단면 메쉬 벽의 뒷면을 통과하는 경우까지 완전 차단
            if (TryRaycastIgnoringSelfAndPlayer(to, -dir, dist, ignorePlayerTf, out RaycastHit revHit))
            {
                blockingHit = revHit;
                return true;
            }

            return false;
        }

        private bool TryRaycastIgnoringSelfAndPlayer(Vector3 origin, Vector3 dir, float maxDistance, Transform playerTf, out RaycastHit nearestHit)
        {
            nearestHit = default;
            var hits = Physics.RaycastAll(origin, dir, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;

            float nearestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.transform.IsChildOf(transform)) continue;
                if (playerTf != null && h.transform.IsChildOf(playerTf)) continue;
                if (h.distance < nearestDist)
                {
                    nearestDist = h.distance;
                    nearestHit = h;
                    found = true;
                }
            }
            return found;
        }

        private bool TryRaycastIgnoringSelf(Vector3 origin, Vector3 dir, float maxDistance, out RaycastHit nearestHit)
        {
            nearestHit = default;
            var hits = Physics.RaycastAll(origin, dir, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;

            float nearestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.transform.IsChildOf(transform)) continue;
                if (h.distance < nearestDist)
                {
                    nearestDist = h.distance;
                    nearestHit = h;
                    found = true;
                }
            }
            return found;
        }

        private void MoveToward(Vector3 destination, float speed)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.speed = speed;
                agent.stoppingDistance = state == CombatState.MeleeChase ? 1.45f : 0.25f;
                agent.isStopped = false;
                if (Time.time >= nextPathUpdateTime)
                {
                    Vector3 targetOnNav = destination;
                    if (NavMesh.SamplePosition(destination, out NavMeshHit destHit, 3.0f, NavMesh.AllAreas))
                    {
                        targetOnNav = destHit.position;
                    }
                    agent.SetDestination(targetOnNav);
                    nextPathUpdateTime = Time.time + 0.22f;
                }
                rig.CurrentMoveSpeed = agent.velocity.magnitude;
            }
            else
            {
                MoveFallbackWithWallCollision(destination, speed);
            }
        }

        /// <summary>
        /// NavMesh가 구워지지 않았거나 끊긴 구역에서도 벽·건물 콜라이더를 절대 통과하지 않도록
        /// 캡슐 캐스트, 벽면 슬라이드, 터널링 방지 레이캐스트, 겹침 해제(Depenetration)를 적용한다.
        /// </summary>
        private void MoveFallbackWithWallCollision(Vector3 destination, float speed)
        {
            ResolveHorizontalWallDepenetration();

            Vector3 delta = destination - transform.position;
            delta.y = 0f;
            float remaining = delta.magnitude;
            if (remaining <= 0.22f)
            {
                rig.CurrentMoveSpeed = 0f;
                return;
            }

            Vector3 desiredDir = delta / remaining;
            float stepDist = Mathf.Min(speed * Time.deltaTime, remaining);
            if (stepDist <= 0.0001f)
            {
                rig.CurrentMoveSpeed = 0f;
                return;
            }

            const float castRadius = 0.36f;
            const float skinWidth = 0.12f;
            Vector3 moveDir = desiredDir;
            float allowedDist = stepDist;

            if (TryFindBlockingWall(transform.position, desiredDir, stepDist + skinWidth, castRadius, out RaycastHit wallHit))
            {
                Vector3 flatNormal = new Vector3(wallHit.normal.x, 0f, wallHit.normal.z);
                if (flatNormal.sqrMagnitude < 0.0001f) flatNormal = -desiredDir;
                flatNormal.Normalize();

                // 벽 정면으로 파고드는 성분을 제거하고 벽면을 따라 미끄러질 방향을 계산한다.
                Vector3 slideDir = Vector3.ProjectOnPlane(desiredDir, flatNormal);
                slideDir.y = 0f;

                if (slideDir.sqrMagnitude < 0.04f)
                {
                    // 벽과 거의 수직으로 마주한 경우 좌/우 접선 중 열려 있는 쪽을 선택한다.
                    Vector3 tangentA = Vector3.Cross(Vector3.up, flatNormal).normalized * wallSlideSign;
                    Vector3 tangentB = -tangentA;
                    bool aBlocked = TryFindBlockingWall(transform.position, tangentA, stepDist + skinWidth + 0.25f, castRadius, out _);
                    bool bBlocked = TryFindBlockingWall(transform.position, tangentB, stepDist + skinWidth + 0.25f, castRadius, out _);

                    if (!aBlocked)
                    {
                        slideDir = tangentA;
                    }
                    else if (!bBlocked)
                    {
                        if (Time.time >= nextWallSlideFlipTime)
                        {
                            wallSlideSign = -wallSlideSign;
                            nextWallSlideFlipTime = Time.time + 0.8f;
                        }
                        slideDir = tangentB;
                    }
                    else
                    {
                        FacePointSmooth(destination, 320f);
                        rig.CurrentMoveSpeed = 0f;
                        return;
                    }
                }
                else
                {
                    slideDir.Normalize();
                }

                // 슬라이드 방향에도 다른 벽/모서리가 있으면 전진하지 않고 안전하게 정지한다.
                if (TryFindBlockingWall(transform.position, slideDir, stepDist + skinWidth, castRadius, out RaycastHit slideHit))
                {
                    float safeSlide = Mathf.Max(0f, slideHit.distance - skinWidth);
                    if (safeSlide <= 0.01f)
                    {
                        FacePointSmooth(destination, 320f);
                        rig.CurrentMoveSpeed = 0f;
                        return;
                    }
                    allowedDist = Mathf.Min(stepDist * 0.85f, safeSlide);
                }
                else
                {
                    allowedDist = stepDist * 0.85f;
                }

                moveDir = slideDir;
            }

            Vector3 nextPos = transform.position + moveDir * allowedDist;

            // 얇은 단일 메쉬 벽 터널링 방지 + 물가 진입 방지 재검증
            if (HasWallObstacleBetween(transform.position, nextPos + moveDir * 0.15f) || IsPointOverWater(nextPos))
            {
                FacePointSmooth(destination, 320f);
                rig.CurrentMoveSpeed = 0f;
                return;
            }

            nextPos = SnapPositionToGround(nextPos);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), 320f * Time.deltaTime);
            transform.position = nextPos;
            rig.CurrentMoveSpeed = allowedDist / Mathf.Max(0.0001f, Time.deltaTime);
        }

        private bool TryFindBlockingWall(Vector3 fromPos, Vector3 direction, float maxDistance, float radius, out RaycastHit nearestHit)
        {
            nearestHit = default;
            Vector3 p1 = fromPos + Vector3.up * 0.48f;
            Vector3 p2 = fromPos + Vector3.up * 1.48f;

            var hits = Physics.CapsuleCastAll(p1, p2, radius, direction, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;

            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.transform.IsChildOf(transform)) continue;
                // 완만한 바닥 경사(약 50도 이하)는 벽으로 취급하지 않는다.
                if (h.normal.y > 0.65f) continue;

                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    nearestHit = h;
                    found = true;
                }
            }
            return found;
        }

        private bool HasWallObstacleBetween(Vector3 fromPos, Vector3 toPos)
        {
            Vector3 origin = fromPos + Vector3.up * 0.9f;
            Vector3 target = toPos + Vector3.up * 0.9f;
            Vector3 delta = target - origin;
            float dist = delta.magnitude;
            if (dist < 0.02f) return false;

            var hits = Physics.RaycastAll(origin, delta / dist, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.transform.IsChildOf(transform)) continue;
                if (h.normal.y > 0.7f) continue;
                return true;
            }
            return false;
        }

        private void ResolveHorizontalWallDepenetration()
        {
            if (bodyCapsule == null) bodyCapsule = GetComponent<CapsuleCollider>();
            if (bodyCapsule == null || !bodyCapsule.enabled) return;

            Vector3 p1 = transform.position + Vector3.up * 0.55f;
            Vector3 p2 = transform.position + Vector3.up * 1.45f;
            var overlaps = Physics.OverlapCapsule(p1, p2, bodyCapsule.radius + 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (overlaps == null || overlaps.Length == 0) return;

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            // 바닥과 겹치지 않도록 캡슐을 살짝 들어 올린 위치 기준으로 정적 벽과의 겹침만 수평으로 밀어낸다.
            Vector3 liftedPos = transform.position + Vector3.up * 0.2f;

            for (int i = 0; i < overlaps.Length; i++)
            {
                var col = overlaps[i];
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (playerTf != null && col.transform.IsChildOf(playerTf)) continue;
                if (col.GetComponentInParent<Ch4EnemyUnit>() != null || col.GetComponentInParent<Ch4MidBossAI>() != null) continue;

                if (Physics.ComputePenetration(
                    bodyCapsule, liftedPos, transform.rotation,
                    col, col.transform.position, col.transform.rotation,
                    out Vector3 penDir, out float penDist))
                {
                    if (Mathf.Abs(penDir.y) > 0.55f) continue;
                    Vector3 horizontalPush = new Vector3(penDir.x, 0f, penDir.z);
                    if (horizontalPush.sqrMagnitude > 0.0001f)
                    {
                        transform.position += horizontalPush.normalized * Mathf.Min(penDist + 0.02f, 0.45f);
                        liftedPos = transform.position + Vector3.up * 0.2f;
                    }
                }
            }
        }

        private Vector3 SnapPositionToGround(Vector3 candidatePos)
        {
            Vector3 rayOrigin = candidatePos + Vector3.up * 0.9f;
            var hits = Physics.RaycastAll(rayOrigin, Vector3.down, 2.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return candidatePos;

            float bestY = float.MinValue;
            bool found = false;
            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.transform.IsChildOf(transform)) continue;
                if (playerTf != null && h.transform.IsChildOf(playerTf)) continue;
                if (h.collider.GetComponentInParent<Ch4EnemyUnit>() != null || h.collider.GetComponentInParent<Ch4MidBossAI>() != null) continue;
                if (h.normal.y < 0.55f) continue;
                if (h.point.y > candidatePos.y + 0.55f) continue;
                if (IsWaterSurfaceCollider(h.collider)) continue;

                if (h.point.y > bestY)
                {
                    bestY = h.point.y;
                    found = true;
                }
            }

            if (found)
            {
                candidatePos.y = Mathf.MoveTowards(candidatePos.y, bestY, Time.deltaTime * 10f);
            }
            return candidatePos;
        }

        private void StopMoving()
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            rig.CurrentMoveSpeed = 0f;
        }

        private void FacePointSmooth(Vector3 worldPoint, float degPerSec)
        {
            Vector3 flat = worldPoint - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f) return;
            Quaternion target = Quaternion.LookRotation(flat.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degPerSec * Time.deltaTime);
        }

        private void FacePointImmediate(Vector3 worldPoint)
        {
            Vector3 flat = worldPoint - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            }
        }

        private Vector3 GetPlayerTargetPoint()
        {
            return Ch4CombatCoordinator.Instance != null
                ? Ch4CombatCoordinator.Instance.GetPlayerAimPoint()
                : transform.position + transform.forward * 10f;
        }

        public bool ReceiveCh4Damage(Ch4DamageInfo info)
        {
            if (!IsAlive) return false;
            if (!CombatActive && !IsAmbushVulnerable) return false;

            int dmg = IsAmbushVulnerable ? Mathf.Max(info.Damage, CurrentHealth) : info.Damage;
            CurrentHealth = Mathf.Max(0, CurrentHealth - dmg);
            if (!info.IsMelee && info.Damage > 0) Ch4CombatCoordinator.Instance?.FlashBulletHit(transform);

            if (CurrentHealth <= 0)
            {
                Die(info.Direction);
            }
            else
            {
                // 아직 미발각 상태였더라도 피격되면 즉시 플레이어 위치를 파악하고 반격 태세에 들어간다.
                if (CombatActive && !HasDetectedPlayer)
                {
                    AlertDetectPlayer();
                    var p = Ch4CombatCoordinator.Instance?.PlayerTransform;
                    if (p != null) FacePointImmediate(p.position);
                }
                rig.AddRecoilKick(0.65f);
                rig.TriggerHitFlinch(info.IsHeadshot ? 1.0f : 0.65f);
            }

            return true;
        }

        private bool IsPointOverWater(Vector3 worldPos)
        {
            Vector3 origin = worldPos + Vector3.up * 1.2f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0) return false;

            float highestY = float.MinValue;
            Collider highestCol = null;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<Ch4EnemyUnit>() != null || h.collider.GetComponentInParent<Ch4MidBossAI>() != null) continue;
                if (h.point.y > highestY)
                {
                    highestY = h.point.y;
                    highestCol = h.collider;
                }
            }
            return highestCol != null && IsWaterSurfaceCollider(highestCol);
        }

        private static bool IsWaterSurfaceCollider(Collider col)
        {
            if (col == null) return false;
            Transform cur = col.transform;
            for (int d = 0; d < 3 && cur != null; d++, cur = cur.parent)
            {
                string n = cur.name.ToLowerInvariant();
                if (n.Contains("water") || n.Contains("pond") || n.Contains("lake") || n.Contains("river") || n.Contains("ocean"))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 플레이어의 슬라이드(Z) 태클에 맞았을 때 일반 적 NPC를 래그돌 상태로 날려 넘어뜨린다.
        /// (중간 보스 Ch4MidBossAI에는 적용되지 않음)
        /// </summary>
        public bool ApplySlideRagdollKnockdown(Vector3 slideDirection, int impactDamage = 40, float knockdownSeconds = 2.6f)
        {
            if (!IsAlive || !CombatActive || isSlideKnockedDown || IsAmbushVulnerable) return false;

            if (!HasDetectedPlayer) AlertDetectPlayer();
            if (sniperLaser != null) sniperLaser.enabled = false;
            ReleaseCover();
            Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
            StopMoving();

            CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.Max(0, impactDamage));
            if (CurrentHealth <= 0)
            {
                Die(slideDirection);
                return true;
            }

            isSlideKnockedDown = true;
            rig.TriggerTemporaryRagdollKnockdown(slideDirection, 8.2f);
            if (slideRecoverRoutine != null) StopCoroutine(slideRecoverRoutine);
            slideRecoverRoutine = StartCoroutine(RecoverFromSlideKnockdownRoutine(knockdownSeconds));
            return true;
        }

        private IEnumerator RecoverFromSlideKnockdownRoutine(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            slideRecoverRoutine = null;
            if (!IsAlive)
            {
                isSlideKnockedDown = false;
                yield break;
            }

            rig.RecoverFromTemporaryRagdoll();
            isSlideKnockedDown = false;
            EnableAgentOnNavMesh();

            // 기상 직후 잠깐 비틀거린 뒤 전투 재개
            float getup = 0.45f;
            while (getup > 0f && IsAlive)
            {
                getup -= Time.deltaTime;
                rig.StaggerWeight = Mathf.Clamp01(getup / 0.45f) * 0.7f;
                yield return null;
            }
            rig.StaggerWeight = 0f;

            if (IsAlive && CombatActive)
            {
                ChooseInitialCombatState();
            }
        }

        private void Die(Vector3 hitDirection)
        {
            if (slideRecoverRoutine != null)
            {
                StopCoroutine(slideRecoverRoutine);
                slideRecoverRoutine = null;
            }
            isSlideKnockedDown = false;
            IsAlive = false;
            CombatActive = false;
            HasDetectedPlayer = false;
            IsAmbushVulnerable = false;
            if (sniperLaser != null) sniperLaser.enabled = false;
            Ch4HighlightOutline.SetOutline(gameObject, false, Color.red);
            ReleaseCover();
            Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);

            rig.TriggerDeathCollapse(hitDirection, 6f);
            cleanupRoutine = StartCoroutine(CleanupCorpseRoutine());
        }

        /// <summary>
        /// 테스트/전투 스킵 시 해당 적을 즉시 처치 완료 상태로 정리한다.
        /// </summary>
        public void ForceEliminateImmediate()
        {
            if (cleanupRoutine != null)
            {
                StopCoroutine(cleanupRoutine);
                cleanupRoutine = null;
            }
            if (slideRecoverRoutine != null)
            {
                StopCoroutine(slideRecoverRoutine);
                slideRecoverRoutine = null;
            }
            isSlideKnockedDown = false;
            IsAlive = false;
            CombatActive = false;
            HasDetectedPlayer = false;
            IsAmbushVulnerable = false;
            CurrentHealth = 0;
            StopMoving();
            if (sniperLaser != null) sniperLaser.enabled = false;
            Ch4HighlightOutline.SetOutline(gameObject, false, Color.red);
            ReleaseCover();
            Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
            gameObject.SetActive(false);
        }

        private IEnumerator CleanupCorpseRoutine()
        {
            yield return new WaitForSeconds(7.5f);
            if (!IsAlive)
            {
                gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            ReleaseCover();
            Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
            if (sniperLaserMat != null) Destroy(sniperLaserMat);
        }

        private void OnDrawGizmos()
        {
            Color c;
            switch (weaponType)
            {
                case Ch4EnemyWeaponType.BaseballBat: c = new Color(0.25f, 0.9f, 0.35f); break;
                case Ch4EnemyWeaponType.Pistol: c = new Color(1f, 0.88f, 0.2f); break;
                case Ch4EnemyWeaponType.Rifle: c = new Color(1f, 0.52f, 0.15f); break;
                case Ch4EnemyWeaponType.Shotgun: c = new Color(0.95f, 0.22f, 0.22f); break;
                case Ch4EnemyWeaponType.Sniper: c = new Color(0.85f, 0.2f, 1f); break;
                default: c = Color.white; break;
            }

            Gizmos.color = c;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 2.1f, 0.25f);
            Gizmos.DrawLine(transform.position + Vector3.up * 1.4f, transform.position + Vector3.up * 1.4f + transform.forward * (weaponType == Ch4EnemyWeaponType.Sniper ? 8f : 1.8f));
        }
    }
}
