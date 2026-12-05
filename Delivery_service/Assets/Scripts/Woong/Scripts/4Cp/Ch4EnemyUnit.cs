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

        [Header("저격수(Sniper) 레이저 포인트 설정")]
        [Min(0.6f)] public float sniperLockSeconds = 2.1f;
        [Min(1f)] public float sniperTrackSpeed = 5.5f;
        [Min(0.005f)] public float sniperLaserWidth = 0.022f;

        public bool IsAlive { get; private set; } = true;
        public int CurrentHealth { get; private set; }
        public int MaxHealth { get; private set; }
        public bool CombatActive { get; private set; }
        public bool IsAmbushVulnerable { get; private set; }
        public Transform AimTarget => headTarget != null ? headTarget : transform;

        public float EffectiveCombatRange
        {
            get
            {
                switch (weaponType)
                {
                    case Ch4EnemyWeaponType.BaseballBat: return 2.1f;
                    case Ch4EnemyWeaponType.Pistol: return 18f;
                    case Ch4EnemyWeaponType.Rifle: return 26f;
                    case Ch4EnemyWeaponType.Shotgun: return 13f;
                    case Ch4EnemyWeaponType.Sniper: return 75f;
                    default: return 20f;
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
        private float nextShotTime;
        private float nextPathUpdateTime;
        private int burstShotsLeft;
        private float peekSide = 1f;
        private float wallSlideSign = 1f;
        private float nextWallSlideFlipTime;
        private Vector3 coverHidePos;
        private Vector3 coverPeekPos;
        private Vector3 sniperAimPoint;
        private float sniperLockProgress;
        private float meleeSwingTimer;
        private bool meleeDamageApplied;
        private Coroutine cleanupRoutine;

        private void Awake()
        {
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            wallSlideSign = Random.value > 0.5f ? 1f : -1f;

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
                case Ch4EnemyWeaponType.BaseballBat: return 110;
                case Ch4EnemyWeaponType.Pistol: return 85;
                case Ch4EnemyWeaponType.Rifle: return 100;
                case Ch4EnemyWeaponType.Shotgun: return 120;
                case Ch4EnemyWeaponType.Sniper: return 75;
                default: return 90;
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
                EnableAgentOnNavMesh();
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

            IsAlive = true;
            CurrentHealth = MaxHealth;
            IsAmbushVulnerable = false;
            state = CombatState.Idle;
            sniperLockProgress = 0f;
            meleeSwingTimer = 0f;
            burstShotsLeft = 0;
            ReleaseCover();
            Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);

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
            if (!IsAlive || Time.timeScale <= 0f) return;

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

            if (distToPlayer > detectionRange * 1.4f && state != CombatState.SniperAim)
            {
                StopMoving();
                rig.IsAiming = false;
                return;
            }

            rig.AimWorldPoint = playerAim;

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

            // 플레이어가 너무 가까이 붙으면 엄폐를 깨고 대응 사격한다.
            if (Vector3.Distance(transform.position, playerPos) < 5.5f)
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
                FacePointSmooth(playerPos, 320f);
                rig.IsAiming = true;
                TryFireWeaponBurst(playerAim);
            }

            if (stateTimer <= 0f || burstShotsLeft <= 0)
            {
                Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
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

            if (!hasSight || distToPlayer > idealRange)
            {
                rig.IsAiming = hasSight && distToPlayer < idealRange * 1.25f;
                MoveToward(playerPos, moveSpeed);
                return;
            }

            StopMoving();
            FacePointSmooth(playerPos, 300f);
            rig.IsAiming = true;

            if (burstShotsLeft <= 0)
            {
                burstShotsLeft = GetBurstCountForWeapon(weaponType);
            }

            TryFireWeaponBurst(playerAim);

            // 엄폐 모드 적이라면 일정 주기 후 다시 주변 엄폐물 탐색
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0f && ResolveBehavior() == Ch4EnemyBehaviorMode.UseCover && TryAcquireCover())
            {
                Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);
                state = CombatState.MoveToCover;
                stateTimer = 5f;
            }
        }

        private void TickSniperAim(Vector3 playerAim)
        {
            StopMoving();
            FacePointSmooth(playerAim, 240f);
            rig.CrouchWeight = Mathf.MoveTowards(rig.CrouchWeight, 0.45f, Time.deltaTime * 5f);
            rig.IsAiming = true;

            // 플레이어를 약간의 관성으로 추적해 플레이어가 달리기·은엄폐로 회피할 수 있게 한다.
            sniperAimPoint = Vector3.Lerp(sniperAimPoint, playerAim, 1f - Mathf.Exp(-sniperTrackSpeed * Time.deltaTime));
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
                sniperLockProgress += Time.deltaTime / Mathf.Max(0.5f, sniperLockSeconds);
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
                nextShotTime = Time.time + 2.4f;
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

            Vector3 dir = (targetPoint - origin).normalized;
            Vector3 end = origin + dir * EffectiveCombatRange;
            bool hitPlayer = false;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, EffectiveCombatRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (playerTf != null && hit.transform.IsChildOf(playerTf))
                {
                    hitPlayer = true;
                }
                else
                {
                    BulletImpactFeedback.Play(hit);
                }
            }

            PrologueTracer.Spawn(origin, end, new Color(1f, 0.22f, 0.12f));

            if (hitPlayer || (aimedOnPlayer && HasLineOfSight(GetPlayerTargetPoint()) && Vector3.Distance(targetPoint, GetPlayerTargetPoint()) < 1.0f))
            {
                Ch4CombatCoordinator.Instance?.PlayerVitality?.ReceiveDamage(32, dir, false);
            }
        }

        private void TryFireWeaponBurst(Vector3 playerAim)
        {
            if (Time.time < nextShotTime || burstShotsLeft <= 0) return;

            Vector3 flat = playerAim - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, flat) > 22f) return;
            if (!HasLineOfSight(playerAim)) return;

            var coord = Ch4CombatCoordinator.Instance;
            if (coord != null && !coord.RequestShotPermission(this)) return;

            burstShotsLeft--;

            switch (weaponType)
            {
                case Ch4EnemyWeaponType.Pistol:
                    FireProjectileTracer(playerAim, 10, 0.36f, 0.65f, new Color(1f, 0.72f, 0.25f));
                    GunshotSound.Play(gameObject, true);
                    rig.AddRecoilKick(0.85f);
                    nextShotTime = Time.time + (burstShotsLeft > 0 ? 0.28f : Random.Range(1.6f, 2.4f));
                    break;

                case Ch4EnemyWeaponType.Rifle:
                    FireProjectileTracer(playerAim, 9, 0.30f, 0.78f, new Color(1f, 0.65f, 0.18f));
                    GunshotSound.Play(gameObject, true);
                    rig.AddRecoilKick(0.65f);
                    nextShotTime = Time.time + (burstShotsLeft > 0 ? 0.12f : Random.Range(1.8f, 2.7f));
                    break;

                case Ch4EnemyWeaponType.Shotgun:
                    FireShotgunBlast(playerAim);
                    Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.ShotgunBlastClip, transform.position, 0.8f, Random.Range(0.94f, 1.06f));
                    rig.AddRecoilKick(1.45f);
                    nextShotTime = Time.time + Random.Range(1.75f, 2.45f);
                    break;
            }
        }

        private void FireShotgunBlast(Vector3 playerAim)
        {
            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : transform.position + Vector3.up * 1.4f;
            if (weaponInstance != null && muzzlePoint != null)
            {
                GunShotFeedback.Fire(weaponInstance.transform, muzzlePoint.localPosition, null);
            }

            int pellets = 6;
            bool damagedPlayer = false;
            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            float dist = Vector3.Distance(origin, playerAim);

            for (int i = 0; i < pellets; i++)
            {
                Vector3 spreadOffset = Random.insideUnitSphere * Mathf.Lerp(0.35f, 1.4f, Mathf.Clamp01(dist / 14f));
                Vector3 dir = (playerAim + spreadOffset - origin).normalized;
                Vector3 end = origin + dir * 24f;

                if (Physics.Raycast(origin, dir, out RaycastHit hit, 24f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    if (playerTf != null && hit.transform.IsChildOf(playerTf))
                    {
                        damagedPlayer = true;
                    }
                    else if (i == 0)
                    {
                        BulletImpactFeedback.Play(hit);
                    }
                }

                PrologueTracer.Spawn(origin, end, new Color(1f, 0.52f, 0.15f));
            }

            if (damagedPlayer)
            {
                int dmg = dist < 7f ? 22 : 14;
                Ch4CombatCoordinator.Instance?.PlayerVitality?.ReceiveDamage(dmg, (playerAim - origin).normalized, false);
            }
        }

        private void FireProjectileTracer(Vector3 playerAim, int damage, float baseHitChance, float missRadius, Color tracerColor)
        {
            Vector3 origin = muzzlePoint != null ? muzzlePoint.position : transform.position + Vector3.up * 1.4f;
            if (weaponInstance != null && muzzlePoint != null)
            {
                GunShotFeedback.Fire(weaponInstance.transform, muzzlePoint.localPosition, null);
            }

            // 플레이어가 엄폐 중이고 피킹 중이 아니면 명중률 대폭 감소
            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            var playerCover = playerTf != null ? playerTf.GetComponent<Ch4PlayerCover>() : null;
            float hitChance = (playerCover != null && playerCover.IsInCover && !playerCover.IsPeeking)
                ? baseHitChance * 0.2f
                : baseHitChance;

            bool intendedHit = Random.value < hitChance;
            Vector3 targetPoint = intendedHit
                ? playerAim
                : playerAim + transform.right * Random.Range(-missRadius, missRadius) + Vector3.up * Random.Range(-0.2f, 0.45f);

            Vector3 dir = (targetPoint - origin).normalized;
            float dist = Vector3.Distance(origin, targetPoint) + 2f;
            Vector3 end = targetPoint;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform))
                {
                    end = hit.point;
                    bool hitPlayer = playerTf != null && hit.transform.IsChildOf(playerTf);
                    if (!hitPlayer)
                    {
                        intendedHit = false;
                        BulletImpactFeedback.Play(hit);
                    }
                }
            }

            PrologueTracer.Spawn(origin, end, tracerColor);

            if (intendedHit)
            {
                Ch4CombatCoordinator.Instance?.PlayerVitality?.ReceiveDamage(damage, dir, false);
            }
        }

        private static int GetBurstCountForWeapon(Ch4EnemyWeaponType type)
        {
            switch (type)
            {
                case Ch4EnemyWeaponType.Pistol: return 3;
                case Ch4EnemyWeaponType.Rifle: return 4;
                case Ch4EnemyWeaponType.Shotgun: return 1;
                default: return 2;
            }
        }

        private bool HasLineOfSight(Vector3 targetPoint)
        {
            Vector3 origin = transform.position + Vector3.up * (1.42f - rig.CrouchWeight * 0.42f);
            Vector3 delta = targetPoint - origin;
            float dist = delta.magnitude;
            if (dist < 0.2f) return true;

            var hits = Physics.RaycastAll(origin, delta / dist, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return true;

            float nearestDist = float.MaxValue;
            Transform nearestTf = null;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.transform.IsChildOf(transform)) continue;
                if (h.distance < nearestDist)
                {
                    nearestDist = h.distance;
                    nearestTf = h.transform;
                }
            }

            if (nearestTf == null) return true;
            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            return playerTf != null && nearestTf.IsChildOf(playerTf);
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

            // 얇은 단일 메쉬 벽 터널링 방지용 중앙 레이캐스트 재검증
            if (HasWallObstacleBetween(transform.position, nextPos + moveDir * 0.15f))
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

            if (CurrentHealth <= 0)
            {
                Die(info.Direction);
            }
            else
            {
                // 피격 반응: 엄폐 대기 중이었으면 즉시 대응
                rig.AddRecoilKick(0.7f);
            }

            return true;
        }

        private void Die(Vector3 hitDirection)
        {
            IsAlive = false;
            CombatActive = false;
            IsAmbushVulnerable = false;
            if (sniperLaser != null) sniperLaser.enabled = false;
            ReleaseCover();
            Ch4CombatCoordinator.Instance?.ReleaseShotSlot(this);

            rig.TriggerDeathCollapse(hitDirection, 6f);
            cleanupRoutine = StartCoroutine(CleanupCorpseRoutine());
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
