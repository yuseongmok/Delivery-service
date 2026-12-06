using System;
using System.Collections;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전투 파트 3 중간 보스: 박진웅의 오른팔 (Transaction contact 프리팹에 부착).
    /// - 상단 보스 체력바 연동 (Ch4HudUI).
    /// - 패턴 1: 야구방망이(Bat) 근접 돌진 & 2연타 콤보.
    /// - 패턴 2: 후방 도약(백스텝) 후 권총(SM_Wep_PistolSwat_01) 연사 원거리 패턴.
    /// - 패턴 3: 플레이어가 총으로 사격할 때 5초 간격으로 반투명 잔상을 남기며 측방 회피 (Ch4AfterimageEffect).
    /// - 추가 패턴:
    ///   * 중거리 횡이동 견제 사격 (Strafe Pistol)
    ///   * 체력 55% 이하 2페이즈 각성 — 잔상 페이크 대시 강타(Feint Dash Strike) & 빠른 연계
    ///   * 집중 사격 / 헤드샷 누적 시 포이즈 브레이크 경직(잠시 회피 불가 딜타임 제공)
    /// </summary>
    public sealed class Ch4MidBossAI : MonoBehaviour, ICh4Damageable
    {
        public enum BossState
        {
            Inactive,
            ApproachBat,
            BatCombo,
            BackstepToPistol,
            PistolBarrage,
            StrafePistol,
            FeintDashStrike,
            Dodging,
            Staggered,
            Dead
        }

        [Header("중간 보스 기본 설정")]
        public string bossDisplayName = "박진웅의 오른팔";
        [Min(100)] public int maxHealth = 680;
        [Range(0.25f, 0.75f)] public float phase2HealthRatio = 0.55f;
        [Min(2f)] public float rushSpeed = 6.2f;
        [Min(2f)] public float strafeSpeed = 4.4f;

        [Header("5초 간격 잔상 회피 설정")]
        [Tooltip("총기 피격 시 잔상을 남기며 회피할 수 있는 쿨다운(초)")]
        [Min(1f)] public float dodgeCooldown = 5.0f;
        [Min(1.5f)] public float dodgeDistance = 3.6f;
        [Min(0.12f)] public float dodgeDuration = 0.24f;
        public Color afterimageColor = new Color(0.28f, 0.78f, 1f, 0.62f);

        [Header("무기 프리팹 오버라이드 (비우면 Ch4WeaponPrefabLibrary에서 자동 사용)")]
        public GameObject batPrefabOverride;
        public GameObject pistolPrefabOverride;

        [Header("포이즈 / 경직 설정")]
        [Min(40)] public int poiseBreakThreshold = 155;
        [Min(0.5f)] public float staggerDuration = 1.35f;

        public bool IsAlive => State != BossState.Dead;
        public bool CombatActive { get; private set; }
        public bool HasDetectedPlayer => CombatActive && IsAlive;
        public BossState State { get; private set; } = BossState.Inactive;
        public int CurrentHealth { get; private set; }
        public float HealthRatio => Mathf.Clamp01(CurrentHealth / (float)Mathf.Max(1, maxHealth));
        public bool IsPhase2 => HealthRatio <= phase2HealthRatio;
        public Transform AimTarget => headTarget != null ? headTarget : transform;

        /// <summary>0 = 회피 쿨다운 중, 1 = 회피 준비 완료</summary>
        public float DodgeReadyRatio => Mathf.Clamp01(1f - Mathf.Max(0f, nextDodgeAllowedTime - Time.time) / Mathf.Max(0.1f, dodgeCooldown));

        public string CurrentPatternLabel
        {
            get
            {
                switch (State)
                {
                    case BossState.ApproachBat:
                    case BossState.BatCombo: return "근접 배트 강습";
                    case BossState.BackstepToPistol:
                    case BossState.PistolBarrage: return "후퇴 권총 사격";
                    case BossState.StrafePistol: return "기동 견제 사격";
                    case BossState.FeintDashStrike: return "잔상 돌진 일격";
                    case BossState.Dodging: return "잔상 회피!";
                    case BossState.Staggered: return "자세 무너짐!";
                    default: return IsPhase2 ? "2페이즈 · 총력전" : "교전 중";
                }
            }
        }

        public event Action OnBossDefeated;

        private Ch4EnemyPoseAndRig rig;
        private NavMeshAgent agent;
        private CapsuleCollider bodyCapsule;
        private Transform headTarget;

        private GameObject batInstance;
        private Transform batTip;
        private Transform batLeftGrip;
        private Ch4WeaponVisualConfig batConfig;

        private GameObject pistolInstance;
        private Transform pistolMuzzle;
        private Transform pistolLeftGrip;
        private Ch4WeaponVisualConfig pistolConfig;

        private Vector3 initialPos;
        private Quaternion initialRot;
        private float nextDodgeAllowedTime = -10f;
        private float nextPathUpdateTime;
        private int poiseDamageAccum;
        private int patternStepCounter;
        private Coroutine activePatternRoutine;

        private void Awake()
        {
            initialPos = transform.position;
            initialRot = transform.rotation;

            rig = GetComponent<Ch4EnemyPoseAndRig>();
            if (rig == null) rig = gameObject.AddComponent<Ch4EnemyPoseAndRig>();
            rig.InitializeRig();
            bodyCapsule = GetComponent<CapsuleCollider>();

            agent = GetComponent<NavMeshAgent>();
            if (agent == null)
            {
                agent = gameObject.AddComponent<NavMeshAgent>();
                agent.radius = 0.4f;
                agent.height = 1.85f;
                agent.speed = rushSpeed;
                agent.acceleration = 18f;
                agent.angularSpeed = 480f;
            }
            if (agent != null)
            {
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
                agent.autoBraking = true;
                agent.enabled = false;
            }

            if (rig.Animator != null && rig.Animator.isHuman)
            {
                headTarget = rig.Animator.GetBoneTransform(HumanBodyBones.Head);
            }

            CurrentHealth = maxHealth;
            BuildDualWeapons();
            SwitchHeldWeapon(Ch4EnemyWeaponType.BaseballBat);
        }

        private void BuildDualWeapons()
        {
            var lib = Ch4WeaponPrefabLibrary.Instance != null
                ? Ch4WeaponPrefabLibrary.Instance
                : FindFirstObjectByType<Ch4WeaponPrefabLibrary>(FindObjectsInactive.Include);

            if (lib != null)
            {
                batInstance = lib.InstantiateEnemyWeapon(Ch4EnemyWeaponType.BaseballBat, batPrefabOverride, transform, out batTip, out batLeftGrip, out batConfig);
                pistolInstance = lib.InstantiateEnemyWeapon(Ch4EnemyWeaponType.Pistol, pistolPrefabOverride, transform, out pistolMuzzle, out pistolLeftGrip, out pistolConfig);
            }
            else
            {
                batInstance = new GameObject("BossBat");
                batInstance.transform.SetParent(transform, false);
                batTip = batInstance.transform;
                batConfig = new Ch4WeaponVisualConfig { localScale = Vector3.one };

                pistolInstance = new GameObject("BossPistol");
                pistolInstance.transform.SetParent(transform, false);
                pistolMuzzle = pistolInstance.transform;
                pistolConfig = new Ch4WeaponVisualConfig { localScale = Vector3.one, twoHanded = true };
            }
        }

        private void SwitchHeldWeapon(Ch4EnemyWeaponType type)
        {
            bool useBat = type == Ch4EnemyWeaponType.BaseballBat;
            if (batInstance != null) batInstance.SetActive(useBat);
            if (pistolInstance != null) pistolInstance.SetActive(!useBat);

            rig.ActiveWeaponType = type;
            rig.WeaponTransform = useBat ? (batInstance != null ? batInstance.transform : null) : (pistolInstance != null ? pistolInstance.transform : null);
            rig.LeftHandGripTransform = useBat ? batLeftGrip : pistolLeftGrip;
            rig.WeaponConfig = useBat ? batConfig : pistolConfig;
            rig.BatSwingPhase = 0f;
        }

        public void SetCombatActive(bool active)
        {
            CombatActive = active;
            if (activePatternRoutine != null)
            {
                StopCoroutine(activePatternRoutine);
                activePatternRoutine = null;
            }

            if (!active)
            {
                State = BossState.Inactive;
                StopMoving();
                rig.IsAiming = false;
            }
            else if (IsAlive)
            {
                EnableAgentSafely();
                nextDodgeAllowedTime = Time.time + 1.2f; // 시작 직후 첫 회피 대기
                activePatternRoutine = StartCoroutine(BossBehaviorLoop());
            }
        }

        public void ResetBossToInitialState()
        {
            if (activePatternRoutine != null)
            {
                StopCoroutine(activePatternRoutine);
                activePatternRoutine = null;
            }

            CurrentHealth = maxHealth;
            poiseDamageAccum = 0;
            patternStepCounter = 0;
            nextDodgeAllowedTime = -10f;
            State = BossState.Inactive;
            CombatActive = false;

            rig.ResetAlivePose(initialPos, initialRot);
            SwitchHeldWeapon(Ch4EnemyWeaponType.BaseballBat);
            EnableAgentSafely();
        }

        private void EnableAgentSafely()
        {
            if (agent == null) return;

            bool foundValid = NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 1.25f, NavMesh.AllAreas);
            if (!foundValid && NavMesh.SamplePosition(transform.position, out NavMeshHit wideHit, 3f, NavMesh.AllAreas))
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
                agent.stoppingDistance = 1.5f;
                agent.Warp(hit.position);
            }
            else
            {
                agent.enabled = false;
            }
        }

        private IEnumerator BossBehaviorLoop()
        {
            yield return new WaitForSeconds(0.4f);

            while (CombatActive && IsAlive)
            {
                var coord = Ch4CombatCoordinator.Instance;
                if (coord == null || coord.PlayerTransform == null || (coord.PlayerVitality != null && coord.PlayerVitality.IsDead))
                {
                    StopMoving();
                    yield return null;
                    continue;
                }

                // 회피 또는 경직 코루틴이 끝날 때까지 대기
                if (State == BossState.Dodging || State == BossState.Staggered)
                {
                    yield return null;
                    continue;
                }

                float dist = Vector3.Distance(transform.position, coord.PlayerTransform.position);
                patternStepCounter++;

                // 2페이즈 잔상 돌진 강타 패턴 (주기적으로 섞어 긴장감 부여)
                if (IsPhase2 && patternStepCounter % 3 == 0 && dist > 5.5f && dist < 24f)
                {
                    yield return StartCoroutine(PatternFeintDashStrike());
                    yield return StartCoroutine(PatternBackstepAndPistol());
                    continue;
                }

                // 기본 핵심 흐름: 배트 근접 강습 → 후방 빠지면서 권총 원거리 사격 → 중거리 횡이동 견제
                if (patternStepCounter % 2 == 1 || dist < 9f)
                {
                    yield return StartCoroutine(PatternBatRushCombo());
                    if (!IsAlive || State == BossState.Dodging || State == BossState.Staggered) continue;
                    yield return StartCoroutine(PatternBackstepAndPistol());
                }
                else
                {
                    yield return StartCoroutine(PatternStrafePistol());
                }

                yield return new WaitForSeconds(IsPhase2 ? 0.35f : 0.65f);
            }
        }

        private IEnumerator PatternBatRushCombo()
        {
            State = BossState.ApproachBat;
            SwitchHeldWeapon(Ch4EnemyWeaponType.BaseballBat);
            rig.IsAiming = false;

            float chaseLimit = 4.2f;
            float elapsed = 0f;
            float speed = IsPhase2 ? rushSpeed * 1.18f : rushSpeed;

            while (elapsed < chaseLimit && IsAlive && CombatActive)
            {
                if (State != BossState.ApproachBat) yield break;
                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (playerTf == null) yield break;

                float dist = Vector3.Distance(transform.position, playerTf.position);
                if (dist <= 2.35f && HasClearLineToPlayer(playerTf)) break;

                MoveToward(playerTf.position, speed);
                elapsed += Time.deltaTime;
                yield return null;
            }

            StopMoving();
            if (!IsAlive || State != BossState.ApproachBat) yield break;

            // 2연타 배트 콤보 (빠른 가로 베기 + 강한 오버헤드 내리치기)
            State = BossState.BatCombo;
            yield return StartCoroutine(ExecuteSingleBatSwing(false, 18, 0.56f));
            if (!IsAlive || State != BossState.BatCombo) yield break;

            // 플레이어 쪽으로 한 걸음 파고든 뒤 2타 강타
            var p = Ch4CombatCoordinator.Instance?.PlayerTransform;
            if (p != null)
            {
                Vector3 stepDir = (p.position - transform.position);
                stepDir.y = 0f;
                if (stepDir.sqrMagnitude > 0.25f)
                {
                    TrySlideStep(stepDir.normalized * 1.15f);
                }
            }

            yield return StartCoroutine(ExecuteSingleBatSwing(true, 26, 0.72f));
        }

        private IEnumerator ExecuteSingleBatSwing(bool overhead, int damage, float duration)
        {
            rig.BatOverheadSmash = overhead;
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.BatSwingClip, transform.position, 0.78f, overhead ? 0.85f : 1.08f);

            float elapsed = 0f;
            bool hitChecked = false;
            float hitMoment = overhead ? 0.48f : 0.38f;

            while (elapsed < duration && IsAlive && CombatActive)
            {
                if (State != BossState.BatCombo && State != BossState.FeintDashStrike) yield break;

                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (playerTf != null) FaceSmooth(playerTf.position, 540f);

                elapsed += Time.deltaTime;
                rig.BatSwingPhase = Mathf.Clamp01(elapsed / duration);

                if (!hitChecked && rig.BatSwingPhase >= hitMoment)
                {
                    hitChecked = true;
                    if (playerTf != null && Vector3.Distance(transform.position, playerTf.position) <= 2.85f && HasClearLineToPlayer(playerTf))
                    {
                        Ch4CombatCoordinator.Instance?.PlayerVitality?.ReceiveDamage(
                            damage,
                            (playerTf.position - transform.position).normalized,
                            true);
                    }
                }
                yield return null;
            }

            rig.BatSwingPhase = 0f;
        }

        private IEnumerator PatternBackstepAndPistol()
        {
            State = BossState.BackstepToPistol;
            SwitchHeldWeapon(Ch4EnemyWeaponType.Pistol);
            rig.IsAiming = true;

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            if (playerTf == null) yield break;

            // 뒤로 빠지면서 총을 겨눈다 (벽 체크 포함)
            Vector3 away = transform.position - playerTf.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            away.Normalize();

            Vector3 side = Vector3.Cross(Vector3.up, away) * (UnityEngine.Random.value > 0.5f ? 0.45f : -0.45f);
            Vector3 retreatDir = (away + side).normalized;
            float retreatTime = 0.55f;
            float elapsed = 0f;
            float ghostInterval = 0.16f;
            float nextGhost = 0f;

            StopMoving();
            while (elapsed < retreatTime && IsAlive && CombatActive)
            {
                if (State != BossState.BackstepToPistol) yield break;
                FaceSmooth(playerTf.position, 720f);
                rig.AimWorldPoint = Ch4CombatCoordinator.Instance.GetPlayerAimPoint();

                TrySlideStep(retreatDir * (9.2f * Time.deltaTime));

                if (elapsed >= nextGhost)
                {
                    nextGhost = elapsed + ghostInterval;
                    Ch4AfterimageEffect.Spawn(gameObject, new Color(afterimageColor.r, afterimageColor.g, afterimageColor.b, 0.32f), 0.28f);
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (!IsAlive || State != BossState.BackstepToPistol) yield break;

            // 원거리 권총 점사
            State = BossState.PistolBarrage;
            int shots = IsPhase2 ? 4 : 3;
            for (int i = 0; i < shots; i++)
            {
                if (!IsAlive || State != BossState.PistolBarrage) yield break;
                var coord = Ch4CombatCoordinator.Instance;
                if (coord == null || coord.PlayerTransform == null) yield break;

                float aimWait = i == 0 ? 0.32f : (IsPhase2 ? 0.24f : 0.30f);
                float t = 0f;
                while (t < aimWait)
                {
                    if (!IsAlive || State != BossState.PistolBarrage) yield break;
                    FaceSmooth(coord.PlayerTransform.position, 520f);
                    rig.AimWorldPoint = coord.GetPlayerAimPoint();
                    t += Time.deltaTime;
                    yield return null;
                }

                FireBossPistol(coord.GetPlayerAimPoint());
            }
        }

        private IEnumerator PatternStrafePistol()
        {
            State = BossState.StrafePistol;
            SwitchHeldWeapon(Ch4EnemyWeaponType.Pistol);
            rig.IsAiming = true;

            float duration = IsPhase2 ? 2.4f : 2.8f;
            float elapsed = 0f;
            float strafeSign = UnityEngine.Random.value > 0.5f ? 1f : -1f;
            float nextShot = 0.45f;

            StopMoving();
            while (elapsed < duration && IsAlive && CombatActive)
            {
                if (State != BossState.StrafePistol) yield break;
                var coord = Ch4CombatCoordinator.Instance;
                if (coord == null || coord.PlayerTransform == null) yield break;

                Vector3 toPlayer = coord.PlayerTransform.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 0.01f) toPlayer = transform.forward;
                Vector3 dirToPlayer = toPlayer.normalized;
                Vector3 right = Vector3.Cross(Vector3.up, dirToPlayer) * strafeSign;

                // 적정 거리(10m) 유지 + 횡이동
                float dist = toPlayer.magnitude;
                Vector3 moveDir = right;
                if (dist > 14f) moveDir = (right + dirToPlayer * 0.6f).normalized;
                else if (dist < 7f) moveDir = (right - dirToPlayer * 0.6f).normalized;

                TrySlideStep(moveDir * (strafeSpeed * Time.deltaTime));
                rig.CurrentMoveSpeed = strafeSpeed;
                FaceSmooth(coord.PlayerTransform.position, 540f);
                rig.AimWorldPoint = coord.GetPlayerAimPoint();

                if (elapsed >= nextShot)
                {
                    FireBossPistol(coord.GetPlayerAimPoint());
                    nextShot = elapsed + (IsPhase2 ? 0.52f : 0.68f);
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            rig.CurrentMoveSpeed = 0f;
        }

        private IEnumerator PatternFeintDashStrike()
        {
            State = BossState.FeintDashStrike;
            SwitchHeldWeapon(Ch4EnemyWeaponType.BaseballBat);
            rig.IsAiming = false;
            StopMoving();

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            if (playerTf == null) yield break;

            // 짧은 예고 포즈 (플레이어가 인지하고 대처할 시간)
            float telegraph = 0.38f;
            while (telegraph > 0f && IsAlive && State == BossState.FeintDashStrike)
            {
                FaceSmooth(playerTf.position, 600f);
                rig.BatSwingPhase = 0.22f;
                telegraph -= Time.deltaTime;
                yield return null;
            }

            if (!IsAlive || State != BossState.FeintDashStrike) yield break;

            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.85f, 1.15f);
            float dashTime = 0.32f;
            float elapsed = 0f;
            float nextGhost = 0f;

            while (elapsed < dashTime && IsAlive && State == BossState.FeintDashStrike)
            {
                Vector3 toPlayer = playerTf.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.magnitude <= 2.1f) break;

                Vector3 dir = toPlayer.normalized;
                FaceSmooth(playerTf.position, 720f);
                TrySlideStep(dir * (16f * Time.deltaTime));

                if (elapsed >= nextGhost)
                {
                    nextGhost = elapsed + 0.075f;
                    Ch4AfterimageEffect.Spawn(gameObject, new Color(1f, 0.42f, 0.18f, 0.55f), 0.38f);
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (IsAlive && State == BossState.FeintDashStrike)
            {
                yield return StartCoroutine(ExecuteSingleBatSwing(true, 28, 0.65f));
            }
        }

        private void FireBossPistol(Vector3 playerAim)
        {
            Vector3 chestOrigin = transform.position + Vector3.up * 1.45f;
            Vector3 origin = pistolMuzzle != null ? pistolMuzzle.position : chestOrigin;
            rig.AddRecoilKick(0.95f);
            GunshotSound.Play(gameObject, true);
            if (pistolInstance != null && pistolMuzzle != null)
            {
                GunShotFeedback.Fire(pistolInstance.transform, pistolMuzzle.localPosition, null);
            }

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            var playerMotor = Ch4CombatCoordinator.Instance?.PlayerMotor;

            if (IsSegmentBlockedByWall(chestOrigin, origin, playerTf, out RaycastHit muzzleWall))
            {
                PrologueTracer.Spawn(chestOrigin, muzzleWall.point, new Color(1f, 0.52f, 0.18f));
                BulletImpactFeedback.Play(muzzleWall);
                return;
            }

            bool clearToPlayer = playerTf != null
                                 && !IsSegmentBlockedByWall(chestOrigin, playerAim, playerTf, out _)
                                 && !IsSegmentBlockedByWall(origin, playerAim, playerTf, out _);

            float hitChance = 0.28f;
            float missSpread = 0.92f;
            if (playerMotor != null)
            {
                if (playerMotor.IsSliding) { hitChance *= 0.25f; missSpread *= 1.45f; }
                else if (playerMotor.IsSprinting) { hitChance *= 0.45f; missSpread *= 1.30f; }
                else if (playerMotor.HorizontalSpeed > 1.2f) { hitChance *= 0.78f; }
            }

            bool hitIntended = clearToPlayer && UnityEngine.Random.value < hitChance;
            Vector3 target = hitIntended
                ? playerAim
                : playerAim + transform.right * UnityEngine.Random.Range(-missSpread, missSpread) + Vector3.up * UnityEngine.Random.Range(-0.18f, 0.40f);

            Vector3 dir = (target - origin).normalized;
            float rayDist = Vector3.Distance(origin, target) + 3f;
            Vector3 end = target;
            bool actuallyHitPlayer = false;

            if (TryRaycastIgnoringSelf(origin, dir, rayDist, out RaycastHit hit))
            {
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
            else if (hitIntended && clearToPlayer)
            {
                if (!IsSegmentBlockedByWall(origin, playerAim, playerTf, out RaycastHit wallCheck))
                {
                    actuallyHitPlayer = true;
                }
                else
                {
                    end = wallCheck.point;
                    BulletImpactFeedback.Play(wallCheck);
                }
            }

            PrologueTracer.Spawn(origin, end, new Color(1f, 0.52f, 0.18f));

            if (actuallyHitPlayer && clearToPlayer)
            {
                Ch4CombatCoordinator.Instance?.PlayerVitality?.ReceiveDamage(14, dir, false);
            }
        }

        public bool ReceiveCh4Damage(Ch4DamageInfo info)
        {
            if (!IsAlive || !CombatActive) return false;

            // 총기 공격에 대한 5초 간격 잔상 회피! (경직 중이거나 이미 회피 중일 때는 불가)
            if (!info.IsMelee && State != BossState.Dodging && State != BossState.Staggered && Time.time >= nextDodgeAllowedTime)
            {
                nextDodgeAllowedTime = Time.time + dodgeCooldown;
                StartCoroutine(ExecuteAfterimageDodge(info.Direction));
                return false; // 총알을 회피함!
            }

            // 회피 중 잠깐 무적 프레임
            if (State == BossState.Dodging) return false;

            int finalDamage = info.Damage;
            CurrentHealth = Mathf.Max(0, CurrentHealth - finalDamage);
            poiseDamageAccum += info.IsHeadshot ? Mathf.RoundToInt(finalDamage * 1.5f) : finalDamage;
            rig.AddRecoilKick(0.45f);

            if (CurrentHealth <= 0)
            {
                Die(info.Direction);
                return true;
            }

            if (poiseDamageAccum >= poiseBreakThreshold && State != BossState.Staggered)
            {
                poiseDamageAccum = 0;
                StartCoroutine(StaggerRoutine());
            }

            return true;
        }

        private IEnumerator ExecuteAfterimageDodge(Vector3 incomingShotDir)
        {
            BossState previousState = State;
            State = BossState.Dodging;
            StopMoving();

            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.9f, UnityEngine.Random.Range(0.95f, 1.12f));

            // 사격선과 수직인 좌/우 중 벽이 없는 넓은 방향을 선택해 회피한다.
            Vector3 shotFlat = new Vector3(incomingShotDir.x, 0f, incomingShotDir.z);
            if (shotFlat.sqrMagnitude < 0.01f) shotFlat = -transform.forward;
            shotFlat.Normalize();

            Vector3 rightSide = Vector3.Cross(Vector3.up, shotFlat).normalized;
            Vector3 dodgeDir = ChooseOpenDodgeDirection(rightSide);

            int ghostCount = 4;
            int spawnedGhosts = 0;
            float elapsed = 0f;
            float speed = dodgeDistance / Mathf.Max(0.1f, dodgeDuration);

            // 시작 위치 잔상 1개 즉시 생성
            Ch4AfterimageEffect.Spawn(gameObject, afterimageColor, 0.52f);
            spawnedGhosts++;

            while (elapsed < dodgeDuration && IsAlive)
            {
                TrySlideStep(dodgeDir * (speed * Time.deltaTime));
                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (playerTf != null) FaceSmooth(playerTf.position, 900f);

                elapsed += Time.deltaTime;
                int expectedGhosts = 1 + Mathf.FloorToInt((elapsed / dodgeDuration) * (ghostCount - 1));
                while (spawnedGhosts < expectedGhosts && spawnedGhosts < ghostCount)
                {
                    Ch4AfterimageEffect.Spawn(gameObject, afterimageColor, 0.46f);
                    spawnedGhosts++;
                }
                yield return null;
            }

            if (IsAlive)
            {
                // 회피 직후 플레이어를 향해 권총 견제 1발 반격
                var coord = Ch4CombatCoordinator.Instance;
                if (coord != null && coord.PlayerTransform != null)
                {
                    SwitchHeldWeapon(Ch4EnemyWeaponType.Pistol);
                    rig.IsAiming = true;
                    rig.AimWorldPoint = coord.GetPlayerAimPoint();
                    FireBossPistol(coord.GetPlayerAimPoint());
                }

                // 기존 루프가 자연스럽게 새 패턴을 이어가도록 상태 해제
                State = previousState == BossState.Inactive ? BossState.Inactive : BossState.ApproachBat;
                if (activePatternRoutine != null) StopCoroutine(activePatternRoutine);
                activePatternRoutine = StartCoroutine(BossBehaviorLoop());
            }
        }

        private Vector3 ChooseOpenDodgeDirection(Vector3 rightDir)
        {
            float rightDist = MeasureOpenDistance(rightDir, dodgeDistance);
            float leftDist = MeasureOpenDistance(-rightDir, dodgeDistance);

            if (Mathf.Abs(rightDist - leftDist) < 0.6f)
            {
                return UnityEngine.Random.value > 0.5f ? rightDir : -rightDir;
            }
            return rightDist >= leftDist ? rightDir : -rightDir;
        }

        private float MeasureOpenDistance(Vector3 dir, float maxDist)
        {
            float best = maxDist;
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            var hits = Physics.RaycastAll(origin, dir, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger || h.transform.IsChildOf(transform)) continue;
                if (h.normal.y > 0.7f) continue;
                if (h.distance < best) best = h.distance;
            }

            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                if (NavMesh.Raycast(transform.position, transform.position + dir * maxDist, out NavMeshHit navHit, NavMesh.AllAreas))
                {
                    float navDist = Vector3.Distance(transform.position, navHit.position);
                    if (navDist < best) best = navDist;
                }
            }

            return best;
        }

        private IEnumerator StaggerRoutine()
        {
            if (activePatternRoutine != null)
            {
                StopCoroutine(activePatternRoutine);
                activePatternRoutine = null;
            }

            State = BossState.Staggered;
            StopMoving();
            rig.IsAiming = false;
            rig.BatSwingPhase = 0f;

            float elapsed = 0f;
            while (elapsed < staggerDuration && IsAlive)
            {
                elapsed += Time.deltaTime;
                rig.StaggerWeight = Mathf.Sin(Mathf.Clamp01(elapsed / staggerDuration) * Mathf.PI);
                yield return null;
            }

            rig.StaggerWeight = 0f;
            if (IsAlive && CombatActive)
            {
                State = BossState.ApproachBat;
                activePatternRoutine = StartCoroutine(BossBehaviorLoop());
            }
        }

        private void Die(Vector3 hitDirection)
        {
            if (activePatternRoutine != null)
            {
                StopCoroutine(activePatternRoutine);
                activePatternRoutine = null;
            }

            State = BossState.Dead;
            CombatActive = false;
            rig.StaggerWeight = 0f;
            rig.TriggerDeathCollapse(hitDirection, 7f);
            OnBossDefeated?.Invoke();
        }

        /// <summary>
        /// 테스트/전투 스킵 시 중간 보스를 즉시 처치 완료 상태로 정리한다.
        /// </summary>
        public void ForceEliminateImmediate()
        {
            if (!IsAlive) return;
            if (activePatternRoutine != null)
            {
                StopCoroutine(activePatternRoutine);
                activePatternRoutine = null;
            }
            State = BossState.Dead;
            CombatActive = false;
            CurrentHealth = 0;
            StopMoving();
            rig.StaggerWeight = 0f;
            gameObject.SetActive(false);
            OnBossDefeated?.Invoke();
        }

        private void MoveToward(Vector3 destination, float speed)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.speed = speed;
                agent.isStopped = false;
                if (Time.time >= nextPathUpdateTime)
                {
                    Vector3 targetOnNav = destination;
                    if (NavMesh.SamplePosition(destination, out NavMeshHit destHit, 3.0f, NavMesh.AllAreas))
                    {
                        targetOnNav = destHit.position;
                    }
                    agent.SetDestination(targetOnNav);
                    nextPathUpdateTime = Time.time + 0.16f;
                }
                rig.CurrentMoveSpeed = agent.velocity.magnitude;
            }
            else
            {
                Vector3 delta = destination - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.04f)
                {
                    Vector3 dir = delta.normalized;
                    FaceSmooth(destination, 480f);
                    float moved = TrySlideStep(dir * (speed * Time.deltaTime));
                    rig.CurrentMoveSpeed = moved / Mathf.Max(0.0001f, Time.deltaTime);
                }
                else
                {
                    rig.CurrentMoveSpeed = 0f;
                }
            }
        }

        private float TrySlideStep(Vector3 step)
        {
            ResolveHorizontalWallDepenetration();

            Vector3 flat = new Vector3(step.x, 0f, step.z);
            float dist = flat.magnitude;
            if (dist < 0.0001f) return 0f;

            Vector3 desiredDir = flat / dist;
            const float castRadius = 0.38f;
            const float skinWidth = 0.14f;
            Vector3 moveDir = desiredDir;
            float allowedDist = dist;

            if (TryFindBlockingWall(transform.position, desiredDir, dist + skinWidth, castRadius, out RaycastHit wall))
            {
                Vector3 flatNormal = new Vector3(wall.normal.x, 0f, wall.normal.z);
                if (flatNormal.sqrMagnitude < 0.0001f) flatNormal = -desiredDir;
                flatNormal.Normalize();

                Vector3 slideDir = Vector3.ProjectOnPlane(desiredDir, flatNormal);
                slideDir.y = 0f;
                if (slideDir.sqrMagnitude > 0.04f)
                {
                    slideDir.Normalize();
                    if (TryFindBlockingWall(transform.position, slideDir, dist + skinWidth, castRadius, out RaycastHit slideHit))
                    {
                        float safeSlide = Mathf.Max(0f, slideHit.distance - skinWidth);
                        if (safeSlide <= 0.005f) return 0f;
                        allowedDist = Mathf.Min(dist * 0.85f, safeSlide);
                    }
                    else
                    {
                        allowedDist = dist * 0.85f;
                    }
                    moveDir = slideDir;
                }
                else
                {
                    float safeDist = Mathf.Max(0f, wall.distance - skinWidth);
                    if (safeDist <= 0.005f) return 0f;
                    allowedDist = Mathf.Min(dist, safeDist);
                }
            }

            Vector3 finalMove = moveDir * allowedDist;
            if (HasWallObstacleBetween(transform.position, transform.position + finalMove + moveDir * 0.15f))
            {
                return 0f;
            }

            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                // agent.Warp 대신 agent.Move를 사용해 얇은 벽 반대편 NavMesh로 워프하는 현상을 원천 차단한다.
                Vector3 before = transform.position;
                agent.Move(finalMove);
                Vector3 actual = transform.position - before;
                actual.y = 0f;
                return actual.magnitude;
            }

            Vector3 nextPos = SnapPositionToGround(transform.position + finalMove);
            transform.position = nextPos;
            return allowedDist;
        }

        private bool TryFindBlockingWall(Vector3 fromPos, Vector3 direction, float maxDistance, float radius, out RaycastHit nearestHit)
        {
            nearestHit = default;
            Vector3 p1 = fromPos + Vector3.up * 0.48f;
            Vector3 p2 = fromPos + Vector3.up * 1.50f;

            var hits = Physics.CapsuleCastAll(p1, p2, radius, direction, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;

            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.transform.IsChildOf(transform)) continue;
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

        private bool HasClearLineToPlayer(Transform playerTf)
        {
            if (playerTf == null) return false;
            Vector3 origin = transform.position + Vector3.up * 1.25f;
            Vector3 target = Ch4CombatCoordinator.Instance != null
                ? Ch4CombatCoordinator.Instance.GetPlayerAimPoint()
                : playerTf.position + Vector3.up * 1.2f;
            return !IsSegmentBlockedByWall(origin, target, playerTf, out _);
        }

        private bool IsSegmentBlockedByWall(Vector3 from, Vector3 to, Transform ignorePlayerTf, out RaycastHit blockingHit)
        {
            blockingHit = default;
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.05f) return false;
            Vector3 dir = delta / dist;

            if (TryRaycastIgnoringSelfAndPlayer(from, dir, dist, ignorePlayerTf, out RaycastHit fwdHit))
            {
                blockingHit = fwdHit;
                return true;
            }
            if (TryRaycastIgnoringSelfAndPlayer(to, -dir, dist, ignorePlayerTf, out RaycastHit revHit))
            {
                blockingHit = revHit;
                return true;
            }
            return false;
        }

        private bool TryRaycastIgnoringSelf(Vector3 origin, Vector3 dir, float maxDist, out RaycastHit nearestHit)
        {
            nearestHit = default;
            var hits = Physics.RaycastAll(origin, dir, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger || h.transform.IsChildOf(transform)) continue;
                if (h.distance < nearestDist)
                {
                    nearestDist = h.distance;
                    nearestHit = h;
                    found = true;
                }
            }
            return found;
        }

        private bool TryRaycastIgnoringSelfAndPlayer(Vector3 origin, Vector3 dir, float maxDist, Transform playerTf, out RaycastHit nearestHit)
        {
            nearestHit = default;
            var hits = Physics.RaycastAll(origin, dir, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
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

        private void ResolveHorizontalWallDepenetration()
        {
            if (bodyCapsule == null) bodyCapsule = GetComponent<CapsuleCollider>();
            if (bodyCapsule == null || !bodyCapsule.enabled) return;

            Vector3 p1 = transform.position + Vector3.up * 0.55f;
            Vector3 p2 = transform.position + Vector3.up * 1.48f;
            var overlaps = Physics.OverlapCapsule(p1, p2, bodyCapsule.radius + 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (overlaps == null || overlaps.Length == 0) return;

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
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

        private void FaceSmooth(Vector3 worldPoint, float degPerSec)
        {
            Vector3 flat = worldPoint - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f) return;
            Quaternion target = Quaternion.LookRotation(flat.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degPerSec * Time.deltaTime);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.45f, 0.95f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 2.25f, 0.36f);
        }
    }
}

