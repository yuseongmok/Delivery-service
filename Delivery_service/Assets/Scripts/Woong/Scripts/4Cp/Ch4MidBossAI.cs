using System;
using System.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전투 파트 3 중간 보스: 박진웅의 오른팔 (Transaction contact 프리팹에 부착).
    /// - 총기를 사용하지 않는 순수 야구방망이 근접·검기 특화 초고속 액션 보스.
    /// - 핵심 패턴:
    ///   1. 광폭 배트 연격 (고속 근접 압박 + 교차 3연타)
    ///   2. 고속 잔상 돌진 (1페이즈: 직선 돌진 / 2페이즈: 3단 지그재그 돌진)
    ///   3. 배트 검기 날리기 (원거리 초승달 검기 / 2페이즈 3갈래 부채꼴 검기)
    ///   4. 360도 짧은 검기 형성 (시전자 주위 360도 회전 검기 폭풍)
    ///   5. 환영검무 (분신 잔상 + 초고속 교차 난무 베기 → 막타 대형 검기 발사)
    ///   6. 맹룡단공참 (초고속 관통·지그재그 연속 용참 돌진 베기)
    ///   7. 도약 지면 강타 (예고 장판 + 높은 포물선 점프 → 지면 강타 충격파 & 암석 파편)
    ///   8. 반격 · 롤 잭스 E (머리 위 방망이 고속 회전 + 황금 보호막: 시전 중 총기 피해 완전 무효화 → 360도 스턴 폭발)
    ///   9. 주기적 잔상 측방 회피 + 즉시 재돌진 압박
    /// </summary>
    public sealed class Ch4MidBossAI : MonoBehaviour, ICh4Damageable
    {
        public enum BossState
        {
            Inactive,
            ApproachBat,
            BatCombo,
            StraightAfterimageRush,
            ZigZagAfterimageRush,
            SwordQiWave,
            Ring360SwordQi,
            IllusionSwordDance,
            FierceDragonSlash,
            LeapGroundSlam,
            JaxCounterStrike,
            Phase2Awakening,
            Dodging,
            Staggered,
            Dead
        }

        [Header("중간 보스 기본 설정")]
        public string bossDisplayName = "김평오";
        [Min(200)] public int maxHealth = 2800;
        [Range(0.25f, 0.75f)] public float phase2HealthRatio = 0.55f;
        [Min(3f)] public float rushSpeed = 7.2f;

        [Header("보스 방어 / 게틀링 밸런스")]
        [Tooltip("게틀링건 연사 폭딜에 지나치게 빨리 쓰러지지 않도록 보스 피해 배율 적용")]
        [Range(0.35f, 1.0f)] public float gatlingDamageScale = 0.72f;
        [Tooltip("고속 돌진·도약·환영검무·맹룡단공참 시전 중 슈퍼아머 피해 감경 배율")]
        [Range(0.25f, 1.0f)] public float rushArmorDamageScale = 0.55f;

        [Header("고속 잔상 돌진 (1페이즈 직선 / 2페이즈 지그재그)")]
        [Min(10f)] public float straightRushSpeed = 18.0f;
        [Min(12f)] public float zigZagRushSpeed = 20.5f;
        public Color phase1RushAfterimageColor = new Color(0.22f, 0.88f, 1f, 0.64f);
        public Color phase2RushAfterimageColor = new Color(1f, 0.28f, 0.16f, 0.68f);

        [Header("검기 / 특수 스킬 설정")]
        [Tooltip("원거리 검기 비행 속도 (좌우 달리기·슬라이드로 회피 가능한 속도)")]
        [Min(10f)] public float swordQiSpeed = 17.5f;
        [Min(2f)] public float leapSlamRadius = 4.4f;
        [Min(2.5f)] public float leapSlamHeight = 5.6f;
        [Min(1f)] public float jaxCounterDuration = 2.25f;
        [Tooltip("롤 잭스 E(반격) 회전 중 추격 이동 속도 (플레이어가 달리기·슬라이드로 벗어날 수 있는 속도)")]
        [Min(2f)] public float jaxCounterChaseSpeed = 4.5f;
        [Min(2f)] public float jaxCounterBurstRadius = 4.2f;

        [Header("잔상 회피 설정")]
        [Tooltip("총기 피격 시 잔상을 남기며 회피할 수 있는 쿨다운(초)")]
        [Min(1f)] public float dodgeCooldown = 4.2f;
        [Min(1.5f)] public float dodgeDistance = 4.2f;
        [Min(0.12f)] public float dodgeDuration = 0.21f;
        public Color afterimageColor = new Color(0.28f, 0.82f, 1f, 0.62f);

        [Header("무기 프리팹 오버라이드 (비우면 Ch4WeaponPrefabLibrary의 Bat 자동 사용)")]
        public GameObject batPrefabOverride;

        [Header("포이즈 / 경직 설정")]
        [Min(80)] public int poiseBreakThreshold = 440;
        [Min(0.4f)] public float staggerDuration = 1.05f;

        [Header("지형 단차 · 끼임 방지 (NavMesh 자동 복구)")]
        [Tooltip("이 높이(m) 이하의 낮은 중앙 단차·돌턱은 벽으로 막지 않고 자연스럽게 오르내린다.")]
        [Range(0.25f, 0.85f)] public float maxStepClimbHeight = 0.58f;
        [Tooltip("이동 의도가 있는데 이 시간(초) 이상 제자리에 갇히면 잔상 도약으로 안전 NavMesh로 탈출한다.")]
        [Min(0.3f)] public float stuckDetectTime = 0.65f;
        [Min(0.6f)] public float stuckRecoveryCooldown = 1.6f;

        public bool IsAlive => State != BossState.Dead;
        public bool CombatActive { get; private set; }
        public bool HasDetectedPlayer => CombatActive && IsAlive;
        public BossState State { get; private set; } = BossState.Inactive;
        public int CurrentHealth { get; private set; }
        public float HealthRatio => Mathf.Clamp01(CurrentHealth / (float)Mathf.Max(1, maxHealth));
        public bool IsPhase2 => HealthRatio <= phase2HealthRatio;
        public Transform AimTarget => headTarget != null ? headTarget : transform;

        /// <summary>0 = 회피 쿨다운 중, 1 = 회피 준비 완료</summary>
        public float DodgeReadyRatio => Mathf.Clamp01(1f - Mathf.Max(0f, nextDodgeAllowedTime - Time.time) / Mathf.Max(0.1f, ActiveDodgeCooldown));

        private float ActiveDodgeCooldown => IsPhase2 ? dodgeCooldown * 0.78f : dodgeCooldown;

        private bool IsInSuperArmorState =>
            State == BossState.StraightAfterimageRush
            || State == BossState.ZigZagAfterimageRush
            || State == BossState.Ring360SwordQi
            || State == BossState.IllusionSwordDance
            || State == BossState.FierceDragonSlash
            || State == BossState.LeapGroundSlam
            || State == BossState.JaxCounterStrike
            || State == BossState.Phase2Awakening;

        // 체력바에는 스킬명을 표시하지 않고 자세·선딜레이만으로 예측하게 한다.
        public string CurrentPatternLabel => "";

        public event Action OnBossDefeated;

        private Ch4EnemyPoseAndRig rig;
        private NavMeshAgent agent;
        private CapsuleCollider bodyCapsule;
        private Transform headTarget;

        private GameObject batInstance;
        private Transform batTip;
        private Transform batLeftGrip;
        private Ch4WeaponVisualConfig batConfig;

        private Ch4JaxCounterAura activeJaxAura;
        private int jaxAbsorbedHits;

        private Vector3 initialPos;
        private Quaternion initialRot;
        private float nextDodgeAllowedTime = -10f;
        private float nextPathUpdateTime;
        private int poiseDamageAccum;
        private int patternStepCounter;
        private int lastPatternId = -1;
        private bool phase2Awakened;
        private bool phase2DragonQueued;
        private readonly List<int> patternDeck = new List<int>(8);
        private Coroutine activePatternRoutine;
        private Vector3 stuckAnchorPos;
        private float stuckAccumTime;
        private float lastStuckRecoveryTime = -10f;
        private NavMeshPath scratchNavPath;

        private void Awake()
        {
            // 기존 씬에 구버전 기본값이 직렬화되어 있으면 밸런스 조정된 권장 수치와 이름으로 자동 보정
            if (string.IsNullOrWhiteSpace(bossDisplayName) || bossDisplayName.Contains("오른팔")) bossDisplayName = "김평오";
            if (maxHealth <= 700) maxHealth = 2800;
            if (poiseBreakThreshold <= 160) poiseBreakThreshold = 440;
            if (Mathf.Approximately(dodgeCooldown, 5.0f)) dodgeCooldown = 4.2f;
            if (Mathf.Approximately(rushSpeed, 6.2f) || Mathf.Approximately(rushSpeed, 8.4f)) rushSpeed = 7.2f;
            if (Mathf.Approximately(swordQiSpeed, 24f)) swordQiSpeed = 17.5f;

            initialPos = transform.position;
            initialRot = transform.rotation;
            stuckAnchorPos = initialPos;
            stuckAccumTime = 0f;
            scratchNavPath = new NavMeshPath();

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
                agent.acceleration = 24f;
                agent.angularSpeed = 540f;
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
            BuildBatWeapon();
            EquipBat();
        }

        private void OnDestroy()
        {
            CleanupTransientSkillVisuals();
        }

        private void BuildBatWeapon()
        {
            var lib = Ch4WeaponPrefabLibrary.Instance != null
                ? Ch4WeaponPrefabLibrary.Instance
                : FindFirstObjectByType<Ch4WeaponPrefabLibrary>(FindObjectsInactive.Include);

            if (lib != null)
            {
                batInstance = lib.InstantiateEnemyWeapon(Ch4EnemyWeaponType.BaseballBat, batPrefabOverride, transform, out batTip, out batLeftGrip, out batConfig);
            }
            else
            {
                batInstance = new GameObject("BossBat");
                batInstance.transform.SetParent(transform, false);
                batTip = batInstance.transform;
                batConfig = new Ch4WeaponVisualConfig { localScale = Vector3.one };
            }
        }

        private void EquipBat()
        {
            if (batInstance != null) batInstance.SetActive(true);
            if (rig == null) return;
            rig.ActiveWeaponType = Ch4EnemyWeaponType.BaseballBat;
            rig.WeaponTransform = batInstance != null ? batInstance.transform : null;
            rig.LeftHandGripTransform = batLeftGrip;
            rig.WeaponConfig = batConfig;
            rig.IsAiming = false;
            rig.BatSwingPhase = 0f;
            rig.BatReverseSlash = false;
            rig.BatOverheadSmash = false;
            rig.BatCounterSpinActive = false;
            rig.BatAirborneSlamPose = false;
            rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
            rig.BossStanceProgress = 0f;
            rig.BossStanceMirror = false;
        }

        private void CleanupTransientSkillVisuals()
        {
            if (activeJaxAura != null)
            {
                Destroy(activeJaxAura.gameObject);
                activeJaxAura = null;
            }
            if (rig != null)
            {
                rig.BatCounterSpinActive = false;
                rig.BatAirborneSlamPose = false;
                rig.BatReverseSlash = false;
                rig.BatSwingPhase = 0f;
                rig.BossStance = CombatActive && IsAlive ? Ch4BossSwordStance.SwordmasterReady : Ch4BossSwordStance.None;
                rig.BossStanceProgress = 0f;
                rig.BossStanceMirror = false;
            }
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
                StopAllCoroutines();
                State = BossState.Inactive;
                StopMoving();
                CleanupTransientSkillVisuals();
                if (rig != null) rig.IsAiming = false;
            }
            else if (IsAlive)
            {
                EquipBat();
                EnableAgentSafely();
                stuckAnchorPos = transform.position;
                stuckAccumTime = 0f;
                nextDodgeAllowedTime = Time.time + 1.4f;
                activePatternRoutine = StartCoroutine(BossBehaviorLoop());
            }
        }

        public void ResetBossToInitialState()
        {
            StopAllCoroutines();
            activePatternRoutine = null;
            CleanupTransientSkillVisuals();

            CurrentHealth = maxHealth;
            poiseDamageAccum = 0;
            patternStepCounter = 0;
            lastPatternId = -1;
            phase2Awakened = false;
            phase2DragonQueued = false;
            patternDeck.Clear();
            nextDodgeAllowedTime = -10f;
            State = BossState.Inactive;
            CombatActive = false;

            if (rig != null) rig.ResetAlivePose(initialPos, initialRot);
            EquipBat();
            EnableAgentSafely();
            stuckAnchorPos = transform.position;
            stuckAccumTime = 0f;
        }

        private void EnableAgentSafely()
        {
            if (agent == null) return;

            bool foundValid = NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas);
            if (!foundValid && NavMesh.SamplePosition(transform.position, out NavMeshHit wideHit, 4.5f, NavMesh.AllAreas))
            {
                if (!HasWallObstacleBetween(transform.position, wideHit.position))
                {
                    hit = wideHit;
                    foundValid = true;
                }
            }

            if (foundValid)
            {
                // 중앙 맵 돌출 단차 위의 고립된 작은 NavMesh 조각에 걸린 경우 플레이어와 연결된 본바닥 NavMesh를 우선 선택
                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (playerTf != null && !IsConnectedToNavPoint(hit.position, playerTf.position)
                    && TryFindConnectedSafeNavPosition(playerTf.position, out Vector3 connectedPos))
                {
                    hit.position = connectedPos;
                }

                agent.enabled = true;
                agent.stoppingDistance = 1.4f;
                agent.Warp(hit.position);
            }
            else
            {
                agent.enabled = false;
            }
        }

        private IEnumerator BossBehaviorLoop()
        {
            yield return new WaitForSeconds(0.25f);

            while (CombatActive && IsAlive)
            {
                var coord = Ch4CombatCoordinator.Instance;
                if (coord == null || coord.PlayerTransform == null || (coord.PlayerVitality != null && coord.PlayerVitality.IsDead))
                {
                    StopMoving();
                    yield return null;
                    continue;
                }

                if (State == BossState.Dodging || State == BossState.Staggered)
                {
                    yield return null;
                    continue;
                }

                // 패턴 시작 전 중앙 돌출 단차·고립 NavMesh 조각에 갇혀 있다면 즉시 잔상 도약으로 탈출
                EnsureBossNotIsolatedOnNavMesh(coord.PlayerTransform.position);

                // 2페이즈 최초 진입 시 강렬한 각성 연출 + 지그재그 잔상 돌진 개시, 다음 차례에 4단 맹룡단공참 예약!
                if (IsPhase2 && !phase2Awakened)
                {
                    phase2Awakened = true;
                    phase2DragonQueued = true;
                    yield return StartCoroutine(PatternPhase2Awakening());
                    if (!IsAlive || State == BossState.Dodging || State == BossState.Staggered) continue;
                    yield return StartCoroutine(PatternZigZagAfterimageRush());
                    lastPatternId = 1;
                    yield return new WaitForSeconds(0.42f);
                    continue;
                }

                float dist = Vector3.Distance(transform.position, coord.PlayerTransform.position);
                patternStepCounter++;

                int chosen = ChooseNextPattern(dist);
                lastPatternId = chosen;

                switch (chosen)
                {
                    case 0: // 고속 근접 압박 + 광폭 배트 3연격
                        yield return StartCoroutine(PatternAggressiveBatCombo());
                        break;

                    case 1: // 1페이즈: 직선 잔상 돌진 / 2페이즈: 3단 지그재그 잔상 돌진
                        if (IsPhase2)
                            yield return StartCoroutine(PatternZigZagAfterimageRush());
                        else
                            yield return StartCoroutine(PatternStraightAfterimageRush());
                        break;

                    case 2: // 야구방망이 원거리 검기 날리기
                        yield return StartCoroutine(PatternSwordQiWave());
                        break;

                    case 3: // 던파: 시전자 주위 360도 짧은 검기 형성
                        yield return StartCoroutine(Pattern360SwordQiRing());
                        break;

                    case 4: // 던파: 환영검무 (분신 잔상 난무 → 막타 대형 검기)
                        yield return StartCoroutine(PatternIllusionSwordDance());
                        break;

                    case 5: // 던파: 맹룡단공참 (초고속 관통 용참 연격)
                        yield return StartCoroutine(PatternFierceDragonSlash());
                        break;

                    case 6: // 도약 지면 강타 (점프 → 예고 장판 → 지면 강타 충격파 & 암석 파편)
                        yield return StartCoroutine(PatternLeapGroundSlam());
                        break;

                    case 7: // 롤 잭스 E: 반격 (방망이 회전 + 총기 피해 무효화 돌진 → 360도 스턴 폭발)
                        yield return StartCoroutine(PatternJaxCounterStrike());
                        break;
                }

                // 플레이어가 반격·재장전·냉각할 수 있는 공정한 호흡 여유
                yield return new WaitForSeconds(IsPhase2 ? 0.38f : 0.56f);
            }
        }

        private int ChooseNextPattern(float dist)
        {
            // 2페이즈 각성 직후 다음 턴에는 4단 지그재그 맹룡단공참을 확정 전개!
            if (phase2DragonQueued)
            {
                phase2DragonQueued = false;
                return 5;
            }

            // 초반 4패턴은 핵심 시그니처 스킬(잔상 돌진 → 맹룡단공참 → 잭스 E → 환영검무)을 빠짐없이 선보인다.
            if (patternStepCounter == 1) return dist >= 4.2f ? 1 : 0;
            if (patternStepCounter == 2) return 5; // 맹룡단공참 확정 등장!
            if (patternStepCounter == 3) return 7; // 롤 잭스 E 반격
            if (patternStepCounter == 4) return 4; // 환영검무

            // 이후에는 8종 패턴 셔플 덱에서 뽑아 모든 스킬이 고르게 등장하도록 보장한다.
            if (patternDeck.Count == 0)
            {
                RefillPatternDeck();
            }

            // 현재 거리에 어울리는 패턴을 덱 앞에서 우선 선택 (360도 검기는 근거리 우선, 원거리 검기는 중·원거리 우선)
            for (int i = 0; i < patternDeck.Count; i++)
            {
                int id = patternDeck[i];
                if (id == lastPatternId && patternDeck.Count > 1) continue;
                if (id == 3 && dist > 7.5f && patternDeck.Count > 1) continue;
                if (id == 2 && dist < 4.0f && patternDeck.Count > 1) continue;

                patternDeck.RemoveAt(i);
                return id;
            }

            int fallback = patternDeck[0];
            patternDeck.RemoveAt(0);
            return fallback;
        }

        private void RefillPatternDeck()
        {
            patternDeck.Clear();
            // 모든 8종 스킬을 1회씩 포함 (2페이즈에서는 지그재그 돌진/맹룡단공참 1장씩 추가)
            int[] basePool = IsPhase2
                ? new[] { 0, 1, 1, 2, 3, 4, 5, 5, 6, 7 }
                : new[] { 0, 1, 2, 3, 4, 5, 6, 7 };

            patternDeck.AddRange(basePool);
            for (int i = patternDeck.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                int tmp = patternDeck[i];
                patternDeck[i] = patternDeck[j];
                patternDeck[j] = tmp;
            }
        }

        // =========================================================================
        // 0. 2페이즈 각성 연출
        // =========================================================================
        private IEnumerator PatternPhase2Awakening()
        {
            State = BossState.Phase2Awakening;
            EquipBat();
            StopMoving();

            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SwordQiSlashClip, transform.position, 0.95f, 0.72f);
            Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 0.95f, 0.4f, 3.8f, phase2RushAfterimageColor, 0.56f, 480f, 1.45f);

            // 텍스트 배너 대신 강렬한 각성 포효 자세와 파동으로 2페이즈 돌입을 체감시킨다.
            rig.BossStance = Ch4BossSwordStance.AwakeningBurst;

            float elapsed = 0f;
            float nextPulse = 0f;
            while (elapsed < 0.62f && IsAlive && State == BossState.Phase2Awakening)
            {
                var p = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (p != null) FaceSmooth(p.position, 720f);
                rig.BossStanceProgress = Mathf.Clamp01(elapsed / 0.62f);

                if (elapsed >= nextPulse)
                {
                    nextPulse = elapsed + 0.14f;
                    Ch4AfterimageEffect.Spawn(gameObject, phase2RushAfterimageColor, 0.52f);
                }

                elapsed += Time.deltaTime;
                yield return null;
            }
            rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
            rig.BossStanceProgress = 0f;
            rig.BatSwingPhase = 0f;
        }

        // =========================================================================
        // 1. 광폭 배트 근접 압박 & 3연격
        // =========================================================================
        private IEnumerator PatternAggressiveBatCombo()
        {
            State = BossState.ApproachBat;
            EquipBat();

            float chaseLimit = 3.2f;
            float elapsed = 0f;
            float speed = IsPhase2 ? rushSpeed * 1.24f : rushSpeed;
            float nextGhost = 0.14f;

            while (elapsed < chaseLimit && IsAlive && CombatActive)
            {
                if (State != BossState.ApproachBat) yield break;
                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (playerTf == null) yield break;

                float dist = Vector3.Distance(transform.position, playerTf.position);
                if (dist <= 2.45f && HasClearLineToPlayer(playerTf)) break;

                MoveToward(playerTf.position, speed);

                // 고속 압박 추격 중 은은한 잔상
                if (elapsed >= nextGhost)
                {
                    nextGhost = elapsed + (IsPhase2 ? 0.14f : 0.20f);
                    Color c = IsPhase2 ? phase2RushAfterimageColor : phase1RushAfterimageColor;
                    Ch4AfterimageEffect.Spawn(gameObject, new Color(c.r, c.g, c.b, 0.30f), 0.26f);
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            StopMoving();
            if (!IsAlive || State != BossState.ApproachBat) yield break;

            State = BossState.BatCombo;
            Color slashCol = IsPhase2 ? phase2RushAfterimageColor : phase1RushAfterimageColor;

            // 1타: 오른→왼 가로 베기
            yield return StartCoroutine(ExecuteBatSwing(false, false, 18, IsPhase2 ? 0.40f : 0.48f, slashCol));
            if (!IsAlive || State != BossState.BatCombo) yield break;
            StepTowardPlayer(1.35f);

            // 2타: 왼→오른 역방향 가로 베기
            yield return StartCoroutine(ExecuteBatSwing(false, true, 20, IsPhase2 ? 0.38f : 0.45f, slashCol));
            if (!IsAlive || State != BossState.BatCombo) yield break;
            StepTowardPlayer(1.45f);
            Ch4AfterimageEffect.Spawn(gameObject, slashCol, 0.32f);

            // 3타: 강력한 오버헤드 내려찍기
            yield return StartCoroutine(ExecuteBatSwing(true, false, IsPhase2 ? 28 : 24, IsPhase2 ? 0.54f : 0.62f, slashCol));
        }

        // =========================================================================
        // 2. 고속 잔상 돌진 (1페이즈 직선 / 2페이즈 3단 지그재그)
        // =========================================================================
        private IEnumerator PatternStraightAfterimageRush()
        {
            State = BossState.StraightAfterimageRush;
            EquipBat();
            StopMoving();

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            if (playerTf == null) yield break;

            // 명확한 발도 웅크림 선딜레이 (0.46초): 상체를 깊게 숙이고 배트를 허리 뒤로 뺀 자세로 돌진 예고!
            float telegraphDur = 0.46f;
            float telegraph = 0f;
            rig.BossStance = Ch4BossSwordStance.IaidoDragonCoil;
            rig.BossStanceMirror = false;
            Ch4AfterimageEffect.Spawn(gameObject, phase1RushAfterimageColor, 0.46f);
            while (telegraph < telegraphDur && IsAlive && State == BossState.StraightAfterimageRush)
            {
                FaceSmooth(playerTf.position, 680f);
                rig.BossStanceProgress = Mathf.Clamp01(telegraph / telegraphDur);
                telegraph += Time.deltaTime;
                yield return null;
            }

            if (!IsAlive || State != BossState.StraightAfterimageRush) yield break;

            Vector3 lockDir = playerTf.position - transform.position;
            lockDir.y = 0f;
            if (lockDir.sqrMagnitude < 0.01f) lockDir = transform.forward;
            lockDir.Normalize();

            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.95f, 1.05f);
            float maxDashTime = 0.62f;
            float elapsed = 0f;
            float nextGhost = 0f;
            rig.BossStance = Ch4BossSwordStance.DragonDashCut;

            while (elapsed < maxDashTime && IsAlive && State == BossState.StraightAfterimageRush)
            {
                Vector3 toPlayer = playerTf.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.magnitude <= 2.35f) break;

                if (elapsed < 0.14f && toPlayer.sqrMagnitude > 0.04f)
                {
                    lockDir = Vector3.Slerp(lockDir, toPlayer.normalized, 6.5f * Time.deltaTime).normalized;
                }

                FaceSmooth(transform.position + lockDir * 4f, 840f);
                float moved = TrySlideStep(lockDir * (straightRushSpeed * Time.deltaTime));
                rig.CurrentMoveSpeed = straightRushSpeed;
                rig.BossStanceProgress = Mathf.Clamp01(elapsed / maxDashTime);

                if (elapsed >= nextGhost)
                {
                    nextGhost = elapsed + 0.048f;
                    Ch4AfterimageEffect.Spawn(gameObject, phase1RushAfterimageColor, 0.44f);
                }

                if (elapsed > 0.08f && moved < 0.02f) break;

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (rig != null)
            {
                rig.CurrentMoveSpeed = 0f;
                rig.BossStance = Ch4BossSwordStance.SwordQiDraw;
            }

            if (IsAlive && State == BossState.StraightAfterimageRush)
            {
                yield return StartCoroutine(ExecuteBatSwing(true, false, 26, 0.56f, phase1RushAfterimageColor));
            }
            if (rig != null) rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
        }

        private IEnumerator PatternZigZagAfterimageRush()
        {
            State = BossState.ZigZagAfterimageRush;
            EquipBat();
            StopMoving();

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            if (playerTf == null) yield break;

            // 2페이즈 지그재그 발도 웅크림 선딜레이 (0.40초)
            float telegraphDur = 0.40f;
            float telegraph = 0f;
            rig.BossStance = Ch4BossSwordStance.IaidoDragonCoil;
            rig.BossStanceMirror = false;
            Ch4AfterimageEffect.Spawn(gameObject, phase2RushAfterimageColor, 0.45f);
            while (telegraph < telegraphDur && IsAlive && State == BossState.ZigZagAfterimageRush)
            {
                FaceSmooth(playerTf.position, 760f);
                rig.BossStanceProgress = Mathf.Clamp01(telegraph / telegraphDur);
                telegraph += Time.deltaTime;
                yield return null;
            }

            if (!IsAlive || State != BossState.ZigZagAfterimageRush) yield break;

            Vector3 initToPlayer = playerTf.position - transform.position;
            initToPlayer.y = 0f;
            if (initToPlayer.sqrMagnitude < 0.01f) initToPlayer = transform.forward;
            Vector3 initRight = Vector3.Cross(Vector3.up, initToPlayer.normalized).normalized;
            float zigSign = MeasureOpenDistance(initRight, 4.5f) >= MeasureOpenDistance(-initRight, 4.5f) ? 1f : -1f;

            float[] legDurations = { 0.21f, 0.24f, 0.27f };
            float[] lateralBiases = { 0.94f, 1.00f, 0.0f };

            for (int leg = 0; leg < 3; leg++)
            {
                if (!IsAlive || State != BossState.ZigZagAfterimageRush) yield break;

                Vector3 toPlayer = playerTf.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.magnitude <= 2.35f) break;

                Vector3 fwd = toPlayer.normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                float bias = lateralBiases[leg];

                Vector3 legDir;
                if (bias > 0.01f)
                {
                    Vector3 candidate = (fwd + right * (zigSign * bias)).normalized;
                    if (MeasureOpenDistance(candidate, 2.2f) < 1.3f)
                    {
                        zigSign = -zigSign;
                        candidate = (fwd + right * (zigSign * bias)).normalized;
                        if (MeasureOpenDistance(candidate, 2.2f) < 1.2f) candidate = fwd;
                    }
                    legDir = candidate;
                }
                else
                {
                    legDir = fwd;
                }

                Color cornerColor = (leg % 2 == 0) ? phase2RushAfterimageColor : phase1RushAfterimageColor;
                Ch4AfterimageEffect.Spawn(gameObject, cornerColor, 0.50f);
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.94f, 1.02f + leg * 0.14f);

                float legElapsed = 0f;
                float nextGhost = 0.044f;
                float legDur = legDurations[leg];
                rig.BossStance = Ch4BossSwordStance.DragonDashCut;
                rig.BossStanceMirror = (leg % 2 == 1);

                while (legElapsed < legDur && IsAlive && State == BossState.ZigZagAfterimageRush)
                {
                    Vector3 curToPlayer = playerTf.position - transform.position;
                    curToPlayer.y = 0f;
                    if (curToPlayer.magnitude <= 2.3f) break;

                    if (leg == 2 && curToPlayer.sqrMagnitude > 0.04f)
                    {
                        legDir = Vector3.Slerp(legDir, curToPlayer.normalized, 11f * Time.deltaTime).normalized;
                    }

                    FaceSmooth(playerTf.position, 940f);
                    float moved = TrySlideStep(legDir * (zigZagRushSpeed * Time.deltaTime));
                    rig.CurrentMoveSpeed = zigZagRushSpeed;
                    rig.BossStanceProgress = Mathf.Clamp01(legElapsed / legDur);

                    if (legElapsed >= nextGhost)
                    {
                        nextGhost = legElapsed + 0.044f;
                        Ch4AfterimageEffect.Spawn(gameObject, cornerColor, 0.44f);
                    }

                    if (legElapsed > 0.06f && moved < 0.015f) break;

                    legElapsed += Time.deltaTime;
                    yield return null;
                }

                zigSign = -zigSign;
            }

            if (rig != null) rig.CurrentMoveSpeed = 0f;

            if (IsAlive && State == BossState.ZigZagAfterimageRush)
            {
                yield return StartCoroutine(ExecuteBatSwing(false, false, 20, 0.40f, phase2RushAfterimageColor));
                if (!IsAlive || State != BossState.ZigZagAfterimageRush) yield break;
                StepTowardPlayer(1.2f);
                yield return StartCoroutine(ExecuteBatSwing(true, false, 28, 0.56f, phase2RushAfterimageColor));
            }
        }

        // =========================================================================
        // 3. 야구방망이 원거리 검기 날리기 (Sword-Qi Wave)
        // =========================================================================
        private IEnumerator PatternSwordQiWave()
        {
            State = BossState.SwordQiWave;
            EquipBat();
            StopMoving();

            var coord = Ch4CombatCoordinator.Instance;
            if (coord == null || coord.PlayerTransform == null) yield break;

            Color qiColor = IsPhase2 ? new Color(1f, 0.34f, 0.18f, 0.95f) : new Color(0.24f, 0.88f, 1f, 0.95f);

            if (!IsPhase2)
            {
                // 1페이즈: 가로 검기 → 대각선 역베기 검기 2연발
                for (int i = 0; i < 2; i++)
                {
                    if (!IsAlive || State != BossState.SwordQiWave) yield break;
                    bool reverse = i == 1;
                    float roll = reverse ? 28f : -12f;
                    yield return StartCoroutine(SwingAndLaunchSwordQi(reverse, false, 1, 0f, roll, 1.05f, 20, qiColor, 0.44f));
                    yield return new WaitForSeconds(0.14f);
                }
            }
            else
            {
                // 2페이즈: 3갈래 부채꼴 검기 → 즉각 정면 대형 종베기 검기!
                yield return StartCoroutine(SwingAndLaunchSwordQi(false, false, 3, 15f, -6f, 1.05f, 20, qiColor, 0.42f));
                if (!IsAlive || State != BossState.SwordQiWave) yield break;
                StepTowardPlayer(1.8f);
                yield return StartCoroutine(SwingAndLaunchSwordQi(false, true, 1, 0f, 90f, 1.38f, 26, new Color(1f, 0.65f, 0.18f, 0.95f), 0.50f));
            }
        }

        private IEnumerator SwingAndLaunchSwordQi(
            bool reverse,
            bool overhead,
            int projectileCount,
            float spreadAngleDeg,
            float slashRollDeg,
            float projScale,
            int damage,
            Color color,
            float swingDuration,
            float customSpeed = -1f,
            float customHitRadius = -1f)
        {
            rig.BatOverheadSmash = overhead;
            rig.BatReverseSlash = reverse;
            rig.BossStance = Ch4BossSwordStance.SwordQiDraw;
            rig.BossStanceMirror = reverse;
            float elapsed = 0f;
            bool fired = false;
            bool dirLocked = false;
            Vector3 lockedDir = transform.forward;
            float lockPhase = 0.28f;
            float releasePhase = 0.52f;

            while (elapsed < swingDuration && IsAlive && CombatActive)
            {
                if (State != BossState.SwordQiWave && State != BossState.IllusionSwordDance) yield break;

                var coord = Ch4CombatCoordinator.Instance;
                elapsed += Time.deltaTime;
                rig.BatSwingPhase = Mathf.Clamp01(elapsed / swingDuration);

                // 발사 직전에 조준 방향을 먼저 고정해 플레이어가 옆으로 걷기·달리기·슬라이드로 회피할 여지를 보장한다!
                if (!dirLocked)
                {
                    if (coord != null && coord.PlayerTransform != null)
                    {
                        FaceSmooth(coord.PlayerTransform.position, 680f);
                    }
                    if (rig.BatSwingPhase >= lockPhase)
                    {
                        dirLocked = true;
                        Vector3 aimOrigin = transform.position + Vector3.up * 1.22f;
                        Vector3 targetPoint = coord != null && coord.PlayerTransform != null
                            ? coord.PlayerTransform.position + Vector3.up * 1.05f
                            : aimOrigin + transform.forward * 15f;
                        Vector3 raw = targetPoint - aimOrigin;
                        raw.y = Mathf.Clamp(raw.y, -2.0f, 2.0f);
                        lockedDir = raw.sqrMagnitude > 0.01f ? raw.normalized : transform.forward;
                    }
                }

                if (!fired && rig.BatSwingPhase >= releasePhase)
                {
                    fired = true;
                    Vector3 spawnOrigin = transform.position + Vector3.up * 1.22f + lockedDir * 0.65f;
                    float projSpeed = customSpeed > 0f
                        ? customSpeed
                        : (IsPhase2 ? swordQiSpeed * 1.10f : swordQiSpeed);
                    float hitRad = customHitRadius > 0f
                        ? customHitRadius
                        : Mathf.Clamp(0.78f * Mathf.Sqrt(projScale), 0.72f, 1.15f);

                    Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SwordQiSlashClip, spawnOrigin, 0.92f, overhead ? 0.85f : 1.08f);
                    Vector3 flatDir = new Vector3(lockedDir.x, 0f, lockedDir.z);
                    if (flatDir.sqrMagnitude < 0.01f) flatDir = transform.forward;
                    Quaternion arcRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, slashRollDeg);
                    Ch4SlashArcBurst.SpawnSlashArc(spawnOrigin, arcRot, 0.48f, 1.85f * projScale, 140f, color, 0.22f, reverse ? -420f : 420f, 1.18f);

                    int half = projectileCount / 2;
                    for (int p = 0; p < projectileCount; p++)
                    {
                        float yawOffset = projectileCount == 1 ? 0f : (p - half) * spreadAngleDeg;
                        Vector3 dir = Quaternion.Euler(0f, yawOffset, 0f) * lockedDir;
                        Ch4SwordQiProjectile.Spawn(
                            transform,
                            spawnOrigin,
                            dir,
                            projSpeed,
                            34f,
                            damage,
                            color,
                            projScale,
                            slashRollDeg,
                            hitRad,
                            projScale > 1.3f ? 2.4f : 1.6f);
                    }
                }

                yield return null;
            }

            rig.BatSwingPhase = 0f;
            rig.BatReverseSlash = false;
            rig.BatOverheadSmash = false;
            rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
            rig.BossStanceMirror = false;
        }

        // =========================================================================
        // 4. 던전앤파이터: 시전자 주위 360도 짧은 검기 형성 (360° Short Sword-Qi Ring)
        // =========================================================================
        private IEnumerator Pattern360SwordQiRing()
        {
            State = BossState.Ring360SwordQi;
            EquipBat();
            StopMoving();

            float ringRadius = IsPhase2 ? 4.5f : 4.1f;
            Color ringColor = IsPhase2 ? new Color(1f, 0.30f, 0.22f, 0.92f) : new Color(0.28f, 0.92f, 1f, 0.92f);

            // 명확한 360도 검기폭풍 선딜레이 (0.48초): 중심을 낮추고 상체를 깊게 감으며 기를 응축!
            Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 0.14f, ringRadius - 0.35f, ringRadius, new Color(ringColor.r, ringColor.g, ringColor.b, 0.65f), 0.48f, 220f, 1.0f);
            Ch4AfterimageEffect.Spawn(gameObject, ringColor, 0.44f);
            rig.BossStance = Ch4BossSwordStance.Ring360Gather;

            float gatherDur = 0.48f;
            float gather = 0f;
            while (gather < gatherDur && IsAlive && State == BossState.Ring360SwordQi)
            {
                var p = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (p != null) FaceSmooth(p.position, 540f);
                rig.BossStanceProgress = Mathf.Clamp01(gather / gatherDur);
                gather += Time.deltaTime;
                yield return null;
            }

            if (!IsAlive || State != BossState.Ring360SwordQi) yield break;

            // 시전자 주위 360도로 짧은 칼날 검기 폭풍을 연속 전개!
            int waves = IsPhase2 ? 4 : 3;
            rig.BossStance = Ch4BossSwordStance.Ring360Whirlwind;
            for (int w = 0; w < waves; w++)
            {
                if (!IsAlive || State != BossState.Ring360SwordQi) yield break;

                float spinSign = (w % 2 == 0) ? 1f : -1f;
                rig.BossStanceMirror = (w % 2 == 1);
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SwordQiSlashClip, transform.position, 0.92f, 1.05f + w * 0.10f);

                // 다층 360도 짧은 검기 링 + 사선 교차 베기 6방향 동시 전개
                Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 1.05f, 1.15f, ringRadius * 0.86f, ringColor, 0.24f, spinSign * 860f, 1.18f);
                Ch4SlashArcBurst.SpawnSlashArc(
                    transform.position + Vector3.up * 1.15f,
                    Quaternion.Euler(UnityEngine.Random.Range(-18f, 18f), w * 60f, UnityEngine.Random.Range(-22f, 22f)),
                    0.95f,
                    ringRadius * 0.92f,
                    220f,
                    Color.Lerp(ringColor, Color.white, 0.45f),
                    0.20f,
                    -spinSign * 980f,
                    1.15f);

                // 회전 베기 동작 연출
                transform.Rotate(Vector3.up, spinSign * 140f, Space.World);
                rig.BatReverseSlash = (w % 2 == 1);
                rig.BatSwingPhase = 0.48f;

                // 360도 반경 내 플레이어 피격 판정
                var coord = Ch4CombatCoordinator.Instance;
                if (coord != null && coord.PlayerTransform != null)
                {
                    float dist = Vector3.Distance(transform.position, coord.PlayerTransform.position);
                    if (dist <= ringRadius && HasClearLineToPlayer(coord.PlayerTransform))
                    {
                        Vector3 pushDir = (coord.PlayerTransform.position - transform.position).normalized;
                        coord.PlayerVitality?.ReceiveDamage(IsPhase2 ? 15 : 13, pushDir, true);
                        coord.PlayerMotor?.AddHitPunch(1.5f);
                    }
                }

                yield return new WaitForSeconds(0.19f);
            }

            rig.BatSwingPhase = 0f;
            rig.BatReverseSlash = false;
            rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
            rig.BossStanceMirror = false;
        }

        // =========================================================================
        // 5. 던전앤파이터: 환영검무 (Illusion Sword Dance → 막타 대형 검기)
        // =========================================================================
        private IEnumerator PatternIllusionSwordDance()
        {
            State = BossState.IllusionSwordDance;
            EquipBat();
            StopMoving();

            var coord = Ch4CombatCoordinator.Instance;
            if (coord == null || coord.PlayerTransform == null) yield break;

            // 거리가 멀면 먼저 낮은 질주 자세로 중근거리(~5.5m)까지 바짝 접근
            float initialDist = Vector3.Distance(transform.position, coord.PlayerTransform.position);
            if (initialDist > 6.5f)
            {
                rig.BossStance = Ch4BossSwordStance.DragonDashCut;
                rig.BossStanceProgress = 0.35f;
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.88f, 1.18f);
                float approachTime = 0.30f;
                float nextG = 0f;
                while (approachTime > 0f && IsAlive && State == BossState.IllusionSwordDance)
                {
                    Vector3 toP = coord.PlayerTransform.position - transform.position;
                    toP.y = 0f;
                    if (toP.magnitude <= 5.0f) break;
                    FaceSmooth(coord.PlayerTransform.position, 820f);
                    TrySlideStep(toP.normalized * (20f * Time.deltaTime));
                    if (approachTime <= nextG || nextG <= 0f)
                    {
                        nextG = approachTime - 0.06f;
                        Ch4AfterimageEffect.Spawn(gameObject, phase1RushAfterimageColor, 0.35f);
                    }
                    approachTime -= Time.deltaTime;
                    yield return null;
                }
            }

            if (!IsAlive || State != BossState.IllusionSwordDance) yield break;

            // 환영검무 개시 선딜레이 (0.44초): 소드마스터 특유의 왼손 검지 가드 + 오른손 사선 거상 자세 + 좌우 환영 분신!
            Color mainCol = IsPhase2 ? new Color(1f, 0.32f, 0.24f, 0.95f) : new Color(0.26f, 0.90f, 1f, 0.95f);
            Color cloneCol = new Color(0.55f, 0.78f, 1f, 0.58f);

            FaceSmooth(coord.PlayerTransform.position, 999f);
            rig.BossStance = Ch4BossSwordStance.IllusionDancePrep;
            SpawnOffsetPhantomClone(transform.right * 1.15f - transform.forward * 0.35f, cloneCol, 0.78f);
            SpawnOffsetPhantomClone(-transform.right * 1.15f - transform.forward * 0.35f, cloneCol, 0.78f);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.95f, 0.88f);

            float prepDur = 0.44f;
            float prep = 0f;
            while (prep < prepDur && IsAlive && State == BossState.IllusionSwordDance)
            {
                FaceSmooth(coord.PlayerTransform.position, 720f);
                rig.BossStanceProgress = Mathf.Clamp01(prep / prepDur);
                prep += Time.deltaTime;
                yield return null;
            }

            // 8연타 초고속 환영 난무 베기! (타격마다 상체가 좌우로 강렬하게 교차 비틀림)
            int flurryHits = IsPhase2 ? 10 : 8;
            rig.BossStance = Ch4BossSwordStance.IllusionDanceFlurry;
            for (int i = 0; i < flurryHits; i++)
            {
                if (!IsAlive || State != BossState.IllusionSwordDance) yield break;
                FaceSmooth(coord.PlayerTransform.position, 900f);

                bool reverse = (i % 2 == 1);
                rig.BossStanceMirror = reverse;
                rig.BatOverheadSmash = false;
                rig.BatReverseSlash = reverse;
                rig.BatSwingPhase = 0.48f;

                // 좌우 잔상이 교차로 번쩍이며 다각도 3D 베기 검기 궤적 폭발
                Vector3 slashCenter = transform.position + Vector3.up * UnityEngine.Random.Range(0.95f, 1.55f) + transform.forward * 1.35f;
                Quaternion slashRot = transform.rotation * Quaternion.Euler(
                    UnityEngine.Random.Range(-34f, 34f),
                    UnityEngine.Random.Range(-18f, 18f),
                    reverse ? UnityEngine.Random.Range(18f, 52f) : UnityEngine.Random.Range(-52f, -18f));
                Color arcTint = (i % 2 == 0) ? mainCol : Color.Lerp(mainCol, Color.white, 0.55f);
                Ch4SlashArcBurst.SpawnSlashArc(slashCenter, slashRot, 0.45f, 2.55f, 155f, arcTint, 0.17f, reverse ? -780f : 780f, 1.28f);

                if (i % 2 == 0)
                {
                    float side = (i % 4 == 0) ? 1.1f : -1.1f;
                    SpawnOffsetPhantomClone(transform.right * side, cloneCol, 0.28f);
                }

                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SwordQiSlashClip, slashCenter, 0.72f, 1.05f + (i % 4) * 0.11f);
                // 너무 코앞까지 파고들어 막타 검기가 겹쳐 맞지 않도록 적정 거리(4.2m 이상일 때만) 유지
                Vector3 toP = coord.PlayerTransform.position - transform.position;
                toP.y = 0f;
                if (toP.magnitude > 4.2f)
                {
                    StepTowardPlayer(0.24f);
                }

                // 전방 근접 원뿔 범위 피격 판정
                if (toP.magnitude <= 4.1f && Vector3.Dot(transform.forward, toP.normalized) > 0.25f && HasClearLineToPlayer(coord.PlayerTransform))
                {
                    coord.PlayerVitality?.ReceiveDamage(IsPhase2 ? 8 : 6, toP.normalized, true);
                    coord.PlayerMotor?.AddHitPunch(0.75f);
                }

                yield return new WaitForSeconds(0.105f);
            }

            if (!IsAlive || State != BossState.IllusionSwordDance) yield break;

            // 막타 대형 검기 직전: 뒤로 살짝 도약해 거리를 벌리고 명확한 기 모으기 예고 → 플레이어가 보고 피할 수 있게!
            Vector3 hopAway = transform.position - coord.PlayerTransform.position;
            hopAway.y = 0f;
            if (hopAway.sqrMagnitude < 0.01f) hopAway = -transform.forward;
            hopAway.Normalize();
            Ch4AfterimageEffect.Spawn(gameObject, mainCol, 0.34f);

            float hopDur = 0.22f;
            float hopElapsed = 0f;
            while (hopElapsed < hopDur && IsAlive && State == BossState.IllusionSwordDance)
            {
                TrySlideStep(hopAway * (10.5f * Time.deltaTime));
                FaceSmooth(coord.PlayerTransform.position, 820f);
                hopElapsed += Time.deltaTime;
                yield return null;
            }

            if (!IsAlive || State != BossState.IllusionSwordDance) yield break;

            // 막타 예고 플래시 + 0.48초 양손 오버헤드 검기 응축 자세 (자세만으로 필살기 막타 예고!)
            Color finaleColor = IsPhase2 ? new Color(1f, 0.48f, 0.14f, 1f) : new Color(0.32f, 0.96f, 1f, 1f);
            Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 1.25f, 0.35f, 2.2f, finaleColor, 0.46f, 520f, 0.45f);
            rig.BossStance = Ch4BossSwordStance.IllusionFinaleGather;
            rig.BossStanceMirror = false;
            float chargeDur = 0.48f;
            float chargeHold = 0f;
            while (chargeHold < chargeDur && IsAlive && State == BossState.IllusionSwordDance)
            {
                FaceSmooth(coord.PlayerTransform.position, 520f);
                rig.BossStanceProgress = Mathf.Clamp01(chargeHold / chargeDur);
                chargeHold += Time.deltaTime;
                yield return null;
            }

            if (!IsAlive || State != BossState.IllusionSwordDance) yield break;

            // 환영검무 막타: 크고 화려하지만 회피 가능한 속도(16.5~18.5m/s)·공정한 판정(반경 1.12m)의 대형 검기 발사!
            yield return StartCoroutine(SwingAndLaunchSwordQi(
                false, true, 1, 0f, 0f, 1.65f,
                IsPhase2 ? 28 : 24,
                finaleColor,
                0.62f,
                IsPhase2 ? 18.5f : 16.5f,
                1.12f));
        }

        private void SpawnOffsetPhantomClone(Vector3 worldOffset, Color tint, float duration)
        {
            Vector3 orig = transform.position;
            transform.position = orig + worldOffset;
            Ch4AfterimageEffect.Spawn(gameObject, tint, duration);
            transform.position = orig;
        }

        // =========================================================================
        // 6. 던전앤파이터: 맹룡단공참 (Fierce Dragon Slash — 초고속 다단 관통 베기)
        // =========================================================================
        private IEnumerator PatternFierceDragonSlash()
        {
            State = BossState.FierceDragonSlash;
            EquipBat();
            StopMoving();

            var coord = Ch4CombatCoordinator.Instance;
            if (coord == null || coord.PlayerTransform == null) yield break;

            Color dragonPrimary = IsPhase2 ? new Color(1f, 0.30f, 0.14f, 0.94f) : new Color(0.22f, 0.88f, 1f, 0.94f);
            Color dragonGold = new Color(1f, 0.84f, 0.24f, 0.94f);

            // 텍스트 배너 대신 검신 특유의 극저자세 발도 웅크림(0.56초) + 이중 용기(龍氣) 차지로 맹룡단공참 예고!
            Ch4AfterimageEffect.Spawn(gameObject, dragonGold, 0.56f);
            Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 0.45f, 0.45f, 2.8f, dragonPrimary, 0.52f, 680f, 1.45f);
            Ch4SlashArcBurst.SpawnSlashArc(transform.position + Vector3.up * 1.2f, transform.rotation * Quaternion.Euler(0f, 0f, 90f), 0.35f, 2.4f, 360f, dragonGold, 0.50f, -640f, 1.3f);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.95f, 0.82f);

            rig.BossStance = Ch4BossSwordStance.IaidoDragonCoil;
            rig.BossStanceMirror = false;
            float prepDur = 0.56f;
            float prep = 0f;
            while (prep < prepDur && IsAlive && State == BossState.FierceDragonSlash)
            {
                FaceSmooth(coord.PlayerTransform.position, 820f);
                rig.BossStanceProgress = Mathf.Clamp01(prep / prepDur);
                prep += Time.deltaTime;
                yield return null;
            }

            // 1페이즈: 2단 초고속 관통 용참 / 2페이즈: 4단 지그재그 관통 용참
            int passes = IsPhase2 ? 4 : 2;
            float dashSpeed = IsPhase2 ? 25.5f : 22.5f;

            for (int pass = 0; pass < passes; pass++)
            {
                if (!IsAlive || State != BossState.FierceDragonSlash) yield break;
                var playerTf = coord.PlayerTransform;
                if (playerTf == null) yield break;

                // 각 용참 직전 짧은 방향 고정 예고 (플레이어가 직각으로 피할 타이밍 확보)
                Vector3 startPos = transform.position;
                Vector3 toPlayer = playerTf.position - startPos;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 0.04f) toPlayer = transform.forward;

                Vector3 dir = toPlayer.normalized;
                if (IsPhase2 && pass < passes - 1)
                {
                    float sideAngle = (pass % 2 == 0) ? 14f : -14f;
                    dir = Quaternion.Euler(0f, sideAngle, 0f) * dir;
                }

                // 플레이어를 통과해 약 3.8m 지나치는 목표 거리 계산
                float passDist = Mathf.Clamp(toPlayer.magnitude + 3.8f, 6.8f, 13.5f);
                float passDur = passDist / dashSpeed;
                float elapsed = 0f;
                float nextGhost = 0f;
                bool hitPlayerThisPass = false;

                Color passColor = (pass % 2 == 0) ? dragonPrimary : dragonGold;
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SwordQiSlashClip, transform.position, 0.96f, 0.96f + pass * 0.12f);
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.88f, 1.22f + pass * 0.08f);

                rig.BossStance = Ch4BossSwordStance.DragonDashCut;
                rig.BossStanceMirror = (pass % 2 == 1);

                while (elapsed < passDur && IsAlive && State == BossState.FierceDragonSlash)
                {
                    FaceSmooth(transform.position + dir * 5f, 1200f);
                    rig.BossStanceProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, passDur));

                    float moved = TrySlideStep(dir * (dashSpeed * Time.deltaTime));
                    rig.CurrentMoveSpeed = dashSpeed;

                    if (elapsed >= nextGhost)
                    {
                        nextGhost = elapsed + 0.036f;
                        Ch4AfterimageEffect.Spawn(gameObject, passColor, 0.52f);
                    }

                    // 돌진 경로상 플레이어를 베고 지나갈 때 피격 판정 (슬라이드/측면 회피 공정 적용)
                    if (!hitPlayerThisPass && playerTf != null)
                    {
                        bool sliding = coord.PlayerMotor != null && coord.PlayerMotor.IsSliding;
                        float hitRange = sliding ? 1.30f : 1.90f;
                        float d = Vector3.Distance(transform.position, playerTf.position);
                        if (d <= hitRange && HasClearLineToPlayer(playerTf))
                        {
                            hitPlayerThisPass = true;
                            coord.PlayerVitality?.ReceiveDamage(IsPhase2 ? 20 : 17, dir, true);
                            coord.PlayerMotor?.AddHitPunch(2.0f);
                            Ch4SlashArcBurst.SpawnSlashArc(
                                playerTf.position + Vector3.up * 1.1f,
                                Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, pass % 2 == 0 ? -32f : 32f),
                                0.35f, 2.3f, 150f, Color.white, 0.22f, 700f, 1.35f);
                        }
                    }

                    if (elapsed > 0.06f && moved < 0.015f) break;

                    elapsed += Time.deltaTime;
                    yield return null;
                }

                // 관통 지나간 궤적에 화려한 십자 용의 검기 띠 생성 (0.72초간 또렷이 잔류)
                Ch4SlashArcBurst.SpawnDragonSlashRibbon(startPos + Vector3.up * 1.15f, transform.position + Vector3.up * 1.15f, passColor, 1.35f, 0.74f);
                if (rig != null) rig.CurrentMoveSpeed = 0f;

                // 다음 용참 전환 전 짧은 재발도 웅크림 (플레이어가 자세를 보고 다음 궤적을 회피 가능)
                float turnWait = IsPhase2 ? 0.22f : 0.28f;
                float tElapsed = 0f;
                if (pass < passes - 1)
                {
                    rig.BossStance = Ch4BossSwordStance.IaidoDragonCoil;
                    rig.BossStanceMirror = ((pass + 1) % 2 == 1);
                }
                while (tElapsed < turnWait && IsAlive && State == BossState.FierceDragonSlash)
                {
                    if (playerTf != null) FaceSmooth(playerTf.position, 820f);
                    rig.BossStanceProgress = Mathf.Clamp01(tElapsed / turnWait);
                    tElapsed += Time.deltaTime;
                    yield return null;
                }
            }

            // 마지막 패스 종료 후 회전 마무리 베기
            if (IsAlive && State == BossState.FierceDragonSlash)
            {
                Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 1.0f, 0.6f, 3.2f, dragonGold, 0.28f, 720f, 1.25f);
                rig.BatSwingPhase = 0f;
                rig.BatReverseSlash = false;
                rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
                rig.BossStanceMirror = false;
            }
        }

        // =========================================================================
        // 7. 도약 지면 강타 (Leap Ground Slam — 포물선 점프 → 지면 강타 충격파)
        // =========================================================================
        private IEnumerator PatternLeapGroundSlam()
        {
            State = BossState.LeapGroundSlam;
            EquipBat();
            StopMoving();

            var coord = Ch4CombatCoordinator.Instance;
            if (coord == null || coord.PlayerTransform == null) yield break;

            // 도약 직전 깊은 웅크림 선딜레이 (0.42초): 무릎과 허리를 깊게 숙여 도약을 확실히 예고!
            rig.BossStance = Ch4BossSwordStance.LeapCrouchCoil;
            float crouchDur = 0.42f;
            float crouchPrep = 0f;
            while (crouchPrep < crouchDur && IsAlive && State == BossState.LeapGroundSlam)
            {
                FaceSmooth(coord.PlayerTransform.position, 720f);
                rig.BossStanceProgress = Mathf.Clamp01(crouchPrep / crouchDur);
                crouchPrep += Time.deltaTime;
                yield return null;
            }
            if (!IsAlive || State != BossState.LeapGroundSlam) yield break;

            // 착지 목표 지점 계산 (벽 관통 방지 + NavMesh 위 안전 지점 보정)
            Vector3 startPos = transform.position;
            Vector3 desiredTarget = coord.PlayerTransform.position;
            Vector3 flatDelta = desiredTarget - startPos;
            flatDelta.y = 0f;
            float maxJumpRange = IsPhase2 ? 15.5f : 13.0f;
            if (flatDelta.magnitude > maxJumpRange)
            {
                desiredTarget = startPos + flatDelta.normalized * maxJumpRange;
            }

            // 중간에 높은 벽이 있으면 벽 앞까지만 도약
            if (flatDelta.sqrMagnitude > 0.25f)
            {
                float openDist = MeasureOpenDistance(flatDelta.normalized, flatDelta.magnitude);
                if (openDist < flatDelta.magnitude - 0.5f)
                {
                    desiredTarget = startPos + flatDelta.normalized * Mathf.Max(1.0f, openDist - 0.65f);
                }
            }

            Vector3 landingPos = SnapPositionToGround(desiredTarget);
            if (NavMesh.SamplePosition(landingPos, out NavMeshHit navLand, 3.0f, NavMesh.AllAreas))
            {
                landingPos = navLand.position;
            }
            // 착지점이 벽 내부거나 플레이어와 끊긴 고립 단차(NavMesh 섬) 위라면 연결된 안전 NavMesh로 보정
            if (HasStandingWallOverlap(landingPos) || !IsConnectedToNavPoint(landingPos, coord.PlayerTransform.position))
            {
                if (TryFindConnectedSafeNavPosition(desiredTarget, out Vector3 safeLand))
                {
                    landingPos = safeLand;
                }
            }

            float airDuration = IsPhase2 ? 0.68f : 0.78f;

            // 착지 지점에 붉은 경고 장판(Ch4LeapSlamTelegraph) 표시!
            Ch4LeapSlamTelegraph.Spawn(landingPos, leapSlamRadius, airDuration);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, startPos, 0.95f, 0.78f);

            // 체공 중에는 NavMeshAgent를 잠깐 끄고 부드러운 포물선 점프 수행
            if (agent != null && agent.enabled) agent.enabled = false;
            rig.BatAirborneSlamPose = true;
            rig.BossStance = Ch4BossSwordStance.LeapAirborneArch;

            float elapsed = 0f;
            float nextGhost = 0.08f;
            Color leapColor = IsPhase2 ? phase2RushAfterimageColor : phase1RushAfterimageColor;

            while (elapsed < airDuration && IsAlive && State == BossState.LeapGroundSlam)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / airDuration);
                rig.BossStanceProgress = t;
                // 상승은 빠르고 정상에서 찰나 정지 후 강하게 낙하하는 호쾌한 아크 곡선
                float arc = 4f * t * (1f - t);
                Vector3 pos = Vector3.Lerp(startPos, landingPos, t) + Vector3.up * (leapSlamHeight * arc);
                transform.position = pos;
                FaceSmooth(landingPos, 720f);

                if (elapsed >= nextGhost)
                {
                    nextGhost = elapsed + 0.09f;
                    Ch4AfterimageEffect.Spawn(gameObject, new Color(leapColor.r, leapColor.g, leapColor.b, 0.45f), 0.34f);
                }

                yield return null;
            }

            // 착지 및 지면 강타!
            transform.position = landingPos;
            rig.BatAirborneSlamPose = false;
            EnableAgentSafely();

            if (!IsAlive || State != BossState.LeapGroundSlam) yield break;

            rig.BossStance = Ch4BossSwordStance.LeapImpactKneel;
            rig.BossStanceProgress = 0f;

            Color impactCol = IsPhase2 ? new Color(1f, 0.30f, 0.12f, 0.95f) : new Color(1f, 0.62f, 0.18f, 0.95f);
            Ch4GroundSlamDebris.SpawnImpact(landingPos, leapSlamRadius, impactCol);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.GroundSlamClip, landingPos, 1.0f, 0.95f);

            // 지면 강타 AoE 피해 및 지진 카메라 흔들림
            if (coord != null && coord.PlayerTransform != null)
            {
                float dist = Vector3.Distance(landingPos, coord.PlayerTransform.position);
                if (dist <= 16f)
                {
                    float shake = Mathf.Lerp(3.2f, 0.7f, dist / 16f);
                    coord.PlayerMotor?.AddHitPunch(shake);
                }
                if (dist <= leapSlamRadius && HasClearLineToPlayer(coord.PlayerTransform))
                {
                    int slamDmg = dist <= leapSlamRadius * 0.55f ? (IsPhase2 ? 36 : 30) : (IsPhase2 ? 22 : 18);
                    Vector3 pushDir = (coord.PlayerTransform.position - landingPos).normalized;
                    coord.PlayerVitality?.ReceiveDamage(slamDmg, pushDir, true);
                }
            }

            // 강타 후 잠시 딜타임(후딜 — 지면에 내리꽂은 자세에서 천천히 일어남)
            float recover = IsPhase2 ? 0.40f : 0.52f;
            float rElapsed = 0f;
            while (rElapsed < recover && IsAlive && State == BossState.LeapGroundSlam)
            {
                rElapsed += Time.deltaTime;
                rig.BossStanceProgress = Mathf.Clamp01(rElapsed / recover);
                yield return null;
            }
            rig.BatSwingPhase = 0f;
            rig.BatOverheadSmash = false;
            rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
            rig.BossStanceProgress = 0f;
        }

        // =========================================================================
        // 8. 롤 잭스 E: 반격 (Counter Strike — 시전 중 총기 피해 완전 무효화 → 스턴 폭발)
        // =========================================================================
        private IEnumerator PatternJaxCounterStrike()
        {
            State = BossState.JaxCounterStrike;
            EquipBat();
            StopMoving();

            jaxAbsorbedHits = 0;
            rig.BatCounterSpinActive = true;
            rig.BatCounterSpinAngle = 0f;
            rig.BossStance = Ch4BossSwordStance.JaxCounterStance;

            if (activeJaxAura != null) Destroy(activeJaxAura.gameObject);
            activeJaxAura = Ch4JaxCounterAura.Create(transform);

            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.90f, 1.35f);

            float duration = IsPhase2 ? jaxCounterDuration * 0.94f : jaxCounterDuration;
            float elapsed = 0f;
            float nextSpinWhoosh = 0.30f;
            // 게틀링건 달리기(약 5.18 m/s)·슬라이드(14.5 m/s)로 충분히 거리 조절·회피 가능한 추격 속도
            float chaseSpeed = IsPhase2 ? jaxCounterChaseSpeed * 1.14f : jaxCounterChaseSpeed;

            while (elapsed < duration && IsAlive && State == BossState.JaxCounterStrike)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                rig.BatCounterSpinAngle = (rig.BatCounterSpinAngle + 1520f * dt) % 360f;

                if (elapsed >= nextSpinWhoosh)
                {
                    nextSpinWhoosh = elapsed + 0.30f;
                    Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.BatSwingClip, transform.position + Vector3.up * 1.8f, 0.52f, 1.48f);
                }

                var coord = Ch4CombatCoordinator.Instance;
                if (coord != null && coord.PlayerTransform != null)
                {
                    float dist = Vector3.Distance(transform.position, coord.PlayerTransform.position);
                    MoveToward(coord.PlayerTransform.position, chaseSpeed);
                    FaceSmooth(coord.PlayerTransform.position, 560f);

                    // 최소 1.55초 이상 방어 회전 후 플레이어와 밀착했다면 폭발 예고 단계로 진입
                    if (elapsed >= 1.55f && dist <= 2.55f && HasClearLineToPlayer(coord.PlayerTransform))
                    {
                        break;
                    }
                }

                yield return null;
            }

            StopMoving();

            // 반격 폭발 직전 0.26초 경고 링 예고 (플레이어가 슬라이드·달리기로 폭발 반경 밖으로 빠질 여지 제공)
            if (IsAlive && State == BossState.JaxCounterStrike)
            {
                Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 0.16f, jaxCounterBurstRadius - 0.3f, jaxCounterBurstRadius, new Color(1f, 0.84f, 0.24f, 0.88f), 0.26f, 420f, 1.0f);
                float warn = 0.26f;
                while (warn > 0f && IsAlive && State == BossState.JaxCounterStrike)
                {
                    rig.BatCounterSpinAngle = (rig.BatCounterSpinAngle + 1800f * Time.deltaTime) % 360f;
                    warn -= Time.deltaTime;
                    yield return null;
                }
            }

            CleanupTransientSkillVisuals();

            if (!IsAlive || State != BossState.JaxCounterStrike) yield break;

            // 반격 종료 360도 황금·보라 스턴 충격파 폭발! (흡수한 탄환 수에 비례해 위력 강화)
            Ch4JaxCounterAura.SpawnCounterStunBurst(transform.position, jaxCounterBurstRadius);
            var endCoord = Ch4CombatCoordinator.Instance;
            if (endCoord != null && endCoord.PlayerTransform != null)
            {
                float dist = Vector3.Distance(transform.position, endCoord.PlayerTransform.position);
                if (dist <= jaxCounterBurstRadius && HasClearLineToPlayer(endCoord.PlayerTransform))
                {
                    int bonus = Mathf.Min(16, jaxAbsorbedHits * 2);
                    Vector3 pushDir = (endCoord.PlayerTransform.position - transform.position).normalized;
                    endCoord.PlayerVitality?.ReceiveDamage(20 + bonus, pushDir, true);
                    endCoord.PlayerMotor?.AddHitPunch(2.8f);
                }
            }

            yield return StartCoroutine(ExecuteBatSwing(false, false, 16, 0.44f, new Color(1f, 0.84f, 0.26f, 0.95f)));
        }

        // =========================================================================
        // 공용 배트 스윙 & 전진 스텝
        // =========================================================================
        private void StepTowardPlayer(float distance)
        {
            var p = Ch4CombatCoordinator.Instance?.PlayerTransform;
            if (p == null) return;
            Vector3 stepDir = p.position - transform.position;
            stepDir.y = 0f;
            if (stepDir.sqrMagnitude > 0.25f)
            {
                TrySlideStep(stepDir.normalized * distance);
            }
        }

        private IEnumerator ExecuteBatSwing(bool overhead, bool reverse, int damage, float duration, Color arcColor)
        {
            rig.BatOverheadSmash = overhead;
            rig.BatReverseSlash = reverse;
            rig.BossStance = Ch4BossSwordStance.SwordQiDraw;
            rig.BossStanceMirror = reverse;
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.BatSwingClip, transform.position, 0.80f, overhead ? 0.84f : (reverse ? 1.16f : 1.04f));

            float elapsed = 0f;
            bool hitChecked = false;
            float hitMoment = overhead ? 0.48f : 0.38f;

            while (elapsed < duration && IsAlive && CombatActive)
            {
                if (State != BossState.BatCombo
                    && State != BossState.StraightAfterimageRush
                    && State != BossState.ZigZagAfterimageRush
                    && State != BossState.JaxCounterStrike)
                {
                    yield break;
                }

                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (playerTf != null) FaceSmooth(playerTf.position, 620f);

                elapsed += Time.deltaTime;
                rig.BatSwingPhase = Mathf.Clamp01(elapsed / duration);

                if (!hitChecked && rig.BatSwingPhase >= hitMoment)
                {
                    hitChecked = true;
                    Quaternion arcRot = overhead
                        ? transform.rotation * Quaternion.Euler(0f, 0f, 90f)
                        : transform.rotation * Quaternion.Euler(0f, 0f, reverse ? 18f : -18f);
                    Ch4SlashArcBurst.SpawnSlashArc(
                        transform.position + Vector3.up * 1.18f + transform.forward * 1.0f,
                        arcRot,
                        0.45f,
                        2.15f,
                        140f,
                        arcColor,
                        0.18f,
                        reverse ? -560f : 560f,
                        1.18f);

                    if (playerTf != null && Vector3.Distance(transform.position, playerTf.position) <= 3.05f && HasClearLineToPlayer(playerTf))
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
            rig.BatReverseSlash = false;
            rig.BatOverheadSmash = false;
            rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
            rig.BossStanceMirror = false;
        }

        // =========================================================================
        // 피격 처리 (롤 잭스 E 총기 무효화 / 잔상 회피 / 슈퍼아머 / 포이즈 브레이크)
        // =========================================================================
        public bool ReceiveCh4Damage(Ch4DamageInfo info)
        {
            if (!IsAlive || !CombatActive) return false;

            // ★ 롤 잭스 E(반격) 시전 중: 모든 총기 탄환 피해 완전 무효화 + 황금 도탄 스파크 & 튕김음!
            if (State == BossState.JaxCounterStrike && !info.IsMelee)
            {
                jaxAbsorbedHits++;
                if (activeJaxAura != null) activeJaxAura.PulseDeflectFlash();
                Vector3 sparkPos = info.HitPoint.sqrMagnitude > 0.01f ? info.HitPoint : transform.position + Vector3.up * 1.4f;
                Vector3 sparkNormal = info.HitNormal.sqrMagnitude > 0.01f ? info.HitNormal : -info.Direction;
                Ch4JaxCounterAura.SpawnDeflectSpark(sparkPos, sparkNormal);
                return false;
            }

            // 총기 공격에 대한 주기적 잔상 회피 (경직·이미 회피·스킬 슈퍼아머 중에는 시전하지 않음)
            if (!info.IsMelee && !IsInSuperArmorState && State != BossState.Dodging && State != BossState.Staggered && Time.time >= nextDodgeAllowedTime)
            {
                nextDodgeAllowedTime = Time.time + ActiveDodgeCooldown;
                StartCoroutine(ExecuteAfterimageDodge(info.Direction));
                return false;
            }

            if (State == BossState.Dodging) return false;

            float dmgScale = 1f;
            if (info.WeaponKind == WeaponKind.Gatling)
            {
                dmgScale *= gatlingDamageScale;
            }
            if (IsInSuperArmorState)
            {
                dmgScale *= rushArmorDamageScale;
            }

            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(info.Damage * dmgScale));
            CurrentHealth = Mathf.Max(0, CurrentHealth - finalDamage);
            if (!info.IsMelee && info.Damage > 0) Ch4CombatCoordinator.Instance?.FlashBulletHit(transform);

            if (!IsInSuperArmorState)
            {
                poiseDamageAccum += info.IsHeadshot ? Mathf.RoundToInt(finalDamage * 1.45f) : finalDamage;
            }
            if (rig != null) rig.AddRecoilKick(IsInSuperArmorState ? 0.16f : 0.40f);

            if (CurrentHealth <= 0)
            {
                Die(info.Direction);
                return true;
            }

            if (!IsInSuperArmorState && poiseDamageAccum >= poiseBreakThreshold && State != BossState.Staggered)
            {
                poiseDamageAccum = 0;
                StartCoroutine(StaggerRoutine());
            }

            return true;
        }

        private IEnumerator ExecuteAfterimageDodge(Vector3 incomingShotDir)
        {
            if (activePatternRoutine != null)
            {
                StopCoroutine(activePatternRoutine);
                activePatternRoutine = null;
            }

            State = BossState.Dodging;
            StopMoving();
            CleanupTransientSkillVisuals();

            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.9f, UnityEngine.Random.Range(0.96f, 1.14f));

            Vector3 shotFlat = new Vector3(incomingShotDir.x, 0f, incomingShotDir.z);
            if (shotFlat.sqrMagnitude < 0.01f) shotFlat = -transform.forward;
            shotFlat.Normalize();

            // 총알을 피하면서 플레이어 쪽으로 살짝 대각선 파고들어 근접 압박 유지!
            Vector3 rightSide = Vector3.Cross(Vector3.up, shotFlat).normalized;
            Vector3 sideChoice = ChooseOpenDodgeDirection(rightSide);
            Vector3 dodgeDir = (sideChoice - shotFlat * 0.32f).normalized;

            int ghostCount = 4;
            int spawnedGhosts = 0;
            float elapsed = 0f;
            float speed = dodgeDistance / Mathf.Max(0.1f, dodgeDuration);

            Color dodgeTint = IsPhase2 ? phase2RushAfterimageColor : afterimageColor;
            if (rig != null)
            {
                rig.BossStance = Ch4BossSwordStance.DragonDashCut;
                rig.BossStanceMirror = Vector3.Dot(dodgeDir, transform.right) < 0f;
            }
            Ch4AfterimageEffect.Spawn(gameObject, dodgeTint, 0.50f);
            spawnedGhosts++;

            while (elapsed < dodgeDuration && IsAlive)
            {
                TrySlideStep(dodgeDir * (speed * Time.deltaTime));
                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (playerTf != null) FaceSmooth(playerTf.position, 900f);

                elapsed += Time.deltaTime;
                if (rig != null) rig.BossStanceProgress = Mathf.Clamp01(elapsed / dodgeDuration);
                int expectedGhosts = 1 + Mathf.FloorToInt((elapsed / dodgeDuration) * (ghostCount - 1));
                while (spawnedGhosts < expectedGhosts && spawnedGhosts < ghostCount)
                {
                    Ch4AfterimageEffect.Spawn(gameObject, dodgeTint, 0.44f);
                    spawnedGhosts++;
                }
                yield return null;
            }

            if (rig != null)
            {
                rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
                rig.BossStanceProgress = 0f;
                rig.BossStanceMirror = false;
            }
            if (IsAlive && CombatActive)
            {
                // 회피 직후 원거리라면 짧은 견제 검기 1발을 날리고 바로 근접 압박 루프 재개! (총기 사용 없음)
                var coord = Ch4CombatCoordinator.Instance;
                if (coord != null && coord.PlayerTransform != null)
                {
                    float dist = Vector3.Distance(transform.position, coord.PlayerTransform.position);
                    if (dist >= 7.5f)
                    {
                        Vector3 origin = transform.position + Vector3.up * 1.25f + transform.forward * 1.0f;
                        Vector3 dir = ((coord.PlayerTransform.position + Vector3.up * 1.05f) - origin).normalized;
                        Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SwordQiSlashClip, origin, 0.78f, 1.18f);
                        Ch4SwordQiProjectile.Spawn(transform, origin, dir, swordQiSpeed, 30f, 15, dodgeTint, 0.90f, -18f, 0.80f, 1.4f);
                    }
                }

                State = BossState.ApproachBat;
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
            Vector3 origin = transform.position + Vector3.up * Mathf.Max(0.95f, maxStepClimbHeight + 0.35f);
            var hits = Physics.RaycastAll(origin, dir, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger || h.transform.IsChildOf(transform)) continue;
                if (h.normal.y > 0.7f) continue;
                if (IsLowWalkableStep(h.collider, transform.position.y)) continue;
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
            CleanupTransientSkillVisuals();

            float elapsed = 0f;
            while (elapsed < staggerDuration && IsAlive)
            {
                elapsed += Time.deltaTime;
                if (rig != null) rig.StaggerWeight = Mathf.Sin(Mathf.Clamp01(elapsed / staggerDuration) * Mathf.PI);
                yield return null;
            }

            if (rig != null) rig.StaggerWeight = 0f;
            if (rig != null)
            {
                rig.BossStance = Ch4BossSwordStance.SwordmasterReady;
                rig.BossStanceProgress = 0f;
                rig.BossStanceMirror = false;
            }
            if (IsAlive && CombatActive)
            {
                State = BossState.ApproachBat;
                activePatternRoutine = StartCoroutine(BossBehaviorLoop());
            }
        }

        private void Die(Vector3 hitDirection)
        {
            StopAllCoroutines();
            activePatternRoutine = null;
            CleanupTransientSkillVisuals();

            State = BossState.Dead;
            CombatActive = false;
            if (rig != null)
            {
                rig.StaggerWeight = 0f;
                rig.TriggerDeathCollapse(hitDirection, 7f);
            }
            OnBossDefeated?.Invoke();
        }

        /// <summary>
        /// 테스트/전투 스킵 시 중간 보스를 즉시 처치 완료 상태로 정리한다.
        /// </summary>
        public void ForceEliminateImmediate()
        {
            StopAllCoroutines();
            activePatternRoutine = null;
            CleanupTransientSkillVisuals();

            State = BossState.Dead;
            CombatActive = false;
            CurrentHealth = 0;
            StopMoving();
            if (rig != null) rig.StaggerWeight = 0f;
            gameObject.SetActive(false);
            OnBossDefeated?.Invoke();
        }

        // =========================================================================
        // 이동 · 벽 충돌 방지 · 지형 단차/NavMesh 끼임 자동 복구 유틸리티
        // =========================================================================
        private bool IsLowWalkableStep(Collider col, float footY)
        {
            if (col == null) return false;
            return col.bounds.max.y <= footY + maxStepClimbHeight;
        }

        private bool HasStandingWallOverlap(Vector3 worldPos)
        {
            float rad = bodyCapsule != null ? Mathf.Max(0.32f, bodyCapsule.radius) : 0.38f;
            Vector3 p1 = worldPos + Vector3.up * (maxStepClimbHeight + rad);
            Vector3 p2 = worldPos + Vector3.up * 1.55f;
            var overlaps = Physics.OverlapCapsule(p1, p2, rad, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (overlaps == null || overlaps.Length == 0) return false;

            for (int i = 0; i < overlaps.Length; i++)
            {
                var col = overlaps[i];
                if (col == null || col.isTrigger) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col is CharacterController) continue;
                if (col.GetComponentInParent<Ch4EnemyUnit>() != null || col.GetComponentInParent<Ch4MidBossAI>() != null) continue;
                if (IsLowWalkableStep(col, worldPos.y)) continue;
                return true;
            }
            return false;
        }

        private bool IsConnectedToNavPoint(Vector3 fromWorldPos, Vector3 targetWorldPos)
        {
            if (scratchNavPath == null) scratchNavPath = new NavMeshPath();
            if (!NavMesh.SamplePosition(fromWorldPos, out NavMeshHit fromHit, 1.5f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(targetWorldPos, out NavMeshHit toHit, 3.5f, NavMesh.AllAreas)) return true;
            return NavMesh.CalculatePath(fromHit.position, toHit.position, NavMesh.AllAreas, scratchNavPath)
                   && scratchNavPath.status == NavMeshPathStatus.PathComplete;
        }

        private bool TryFindConnectedSafeNavPosition(Vector3 targetWorldPos, out Vector3 safePos)
        {
            if (scratchNavPath == null) scratchNavPath = new NavMeshPath();
            safePos = transform.position;
            bool hasTargetNav = NavMesh.SamplePosition(targetWorldPos, out NavMeshHit targetNavHit, 3.5f, NavMesh.AllAreas);
            Vector3 targetNavPos = hasTargetNav ? targetNavHit.position : targetWorldPos;

            Vector3 toTarget = targetNavPos - transform.position;
            toTarget.y = 0f;
            Vector3 baseDir = toTarget.sqrMagnitude > 0.04f ? toTarget.normalized : transform.forward;

            // 1순위: 현재 위치 주변(플레이어 방향 우선)에서 플레이어와 NavMesh가 완전히 이어진 안전 지점 탐색
            float[] radii = { 2.2f, 3.6f, 5.4f, 7.6f };
            float[] angles = { 0f, 35f, -35f, 75f, -75f, 115f, -115f, 155f, -155f, 180f };

            for (int r = 0; r < radii.Length; r++)
            {
                for (int a = 0; a < angles.Length; a++)
                {
                    Vector3 dir = Quaternion.Euler(0f, angles[a], 0f) * baseDir;
                    Vector3 probe = transform.position + dir * radii[r];
                    if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 1.8f, NavMesh.AllAreas)) continue;
                    if (Vector3.Distance(hit.position, transform.position) < 1.1f) continue;
                    if (HasStandingWallOverlap(hit.position)) continue;
                    if (hasTargetNav && (!NavMesh.CalculatePath(hit.position, targetNavPos, NavMesh.AllAreas, scratchNavPath)
                                         || scratchNavPath.status != NavMeshPathStatus.PathComplete))
                    {
                        continue;
                    }

                    safePos = hit.position;
                    return true;
                }
            }

            // 2순위: 플레이어 주변 중거리(4.2~6.5m) 개방된 연결 NavMesh 지점 탐색
            if (hasTargetNav)
            {
                for (int a = 0; a < angles.Length; a++)
                {
                    Vector3 dir = Quaternion.Euler(0f, angles[a], 0f) * (-baseDir);
                    Vector3 probe = targetNavPos + dir * 4.8f;
                    if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 2.0f, NavMesh.AllAreas)) continue;
                    if (HasStandingWallOverlap(hit.position)) continue;
                    if (NavMesh.CalculatePath(hit.position, targetNavPos, NavMesh.AllAreas, scratchNavPath)
                        && scratchNavPath.status == NavMeshPathStatus.PathComplete)
                    {
                        safePos = hit.position;
                        return true;
                    }
                }
            }

            // 3순위: 최초 스폰 위치가 연결되어 있으면 복귀
            if (NavMesh.SamplePosition(initialPos, out NavMeshHit initHit, 2.5f, NavMesh.AllAreas)
                && !HasStandingWallOverlap(initHit.position))
            {
                safePos = initHit.position;
                return true;
            }

            return false;
        }

        private void EnsureBossNotIsolatedOnNavMesh(Vector3 playerPos)
        {
            if (Time.time < lastStuckRecoveryTime + stuckRecoveryCooldown) return;
            bool offNav = agent == null || !agent.enabled || !agent.isOnNavMesh;
            bool isolated = !offNav && !IsConnectedToNavPoint(transform.position, playerPos);
            bool overlappedWall = HasStandingWallOverlap(transform.position);
            if (offNav || isolated || overlappedWall)
            {
                TryRecoverFromStuck(playerPos);
            }
        }

        private void TrackMovementProgressAndRecover(Vector3 targetPos, float dt)
        {
            float distToTarget = Vector3.Distance(transform.position, targetPos);
            if (distToTarget <= 2.4f)
            {
                stuckAnchorPos = transform.position;
                stuckAccumTime = 0f;
                return;
            }

            Vector3 movedFlat = transform.position - stuckAnchorPos;
            movedFlat.y = 0f;
            if (movedFlat.magnitude >= 0.45f)
            {
                stuckAnchorPos = transform.position;
                stuckAccumTime = 0f;
            }
            else
            {
                stuckAccumTime += dt;
            }

            // NavMesh에서 이탈했거나, 고립된 단차 끝자락에서 경로가 끊겼다면(PathPartial/PathInvalid) 더 빠르게 끼임 감지
            if (agent != null && agent.enabled)
            {
                if (!agent.isOnNavMesh)
                {
                    stuckAccumTime += dt * 1.8f;
                }
                else if (!agent.pathPending
                         && (agent.pathStatus == NavMeshPathStatus.PathPartial || agent.pathStatus == NavMeshPathStatus.PathInvalid)
                         && agent.remainingDistance <= 1.35f)
                {
                    stuckAccumTime += dt * 2.2f;
                }
            }

            if (stuckAccumTime >= stuckDetectTime && Time.time >= lastStuckRecoveryTime + stuckRecoveryCooldown)
            {
                TryRecoverFromStuck(targetPos);
            }
        }

        private bool TryRecoverFromStuck(Vector3 targetPos)
        {
            if (!TryFindConnectedSafeNavPosition(targetPos, out Vector3 safePos))
            {
                stuckAccumTime = 0f;
                return false;
            }

            lastStuckRecoveryTime = Time.time;
            stuckAccumTime = 0f;

            // 어색한 순간이동 대신 검신의 잔상 도약(Shadow-Step) 연출로 자연스럽게 탈출
            Color tint = IsPhase2 ? phase2RushAfterimageColor : afterimageColor;
            Ch4AfterimageEffect.Spawn(gameObject, tint, 0.42f);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.72f, 1.24f);

            if (agent != null)
            {
                if (!agent.enabled) agent.enabled = true;
                agent.Warp(safePos);
                agent.ResetPath();
            }
            transform.position = safePos;
            stuckAnchorPos = safePos;
            nextPathUpdateTime = 0f;

            Ch4AfterimageEffect.Spawn(gameObject, tint, 0.34f);
            Debug.Log("[Ch4MidBossAI] 중앙 단차/NavMesh 끼임 감지 → 잔상 도약으로 연결된 안전 지점으로 복귀했습니다.");
            return true;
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
                    nextPathUpdateTime = Time.time + 0.14f;
                }
                if (rig != null) rig.CurrentMoveSpeed = agent.velocity.magnitude;
            }
            else
            {
                Vector3 delta = destination - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.04f)
                {
                    Vector3 dir = delta.normalized;
                    FaceSmooth(destination, 540f);
                    float moved = TrySlideStep(dir * (speed * Time.deltaTime));
                    if (rig != null) rig.CurrentMoveSpeed = moved / Mathf.Max(0.0001f, Time.deltaTime);
                }
                else
                {
                    if (rig != null) rig.CurrentMoveSpeed = 0f;
                }
            }

            TrackMovementProgressAndRecover(destination, Time.deltaTime);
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
                Vector3 before = transform.position;
                agent.Move(finalMove);
                Vector3 actual = transform.position - before;
                actual.y = 0f;

                // 물리 벽은 없는데 중앙 돌출 단차의 미세한 NavMesh 틈새(seam)에서 agent.Move가 막혔을 때 자연스럽게 단차를 넘어감
                if (allowedDist > 0.02f && actual.magnitude < allowedDist * 0.22f)
                {
                    Vector3 acrossProbe = SnapPositionToGround(before + moveDir * Mathf.Max(allowedDist + 0.35f, 0.72f));
                    if (Mathf.Abs(acrossProbe.y - before.y) <= maxStepClimbHeight
                        && !HasWallObstacleBetween(before, acrossProbe)
                        && !HasStandingWallOverlap(acrossProbe)
                        && NavMesh.SamplePosition(acrossProbe, out NavMeshHit acrossHit, 0.85f, NavMesh.AllAreas)
                        && Mathf.Abs(acrossHit.position.y - before.y) <= maxStepClimbHeight)
                    {
                        Vector3 hopTarget = Vector3.MoveTowards(before, acrossHit.position, Mathf.Max(allowedDist * 1.4f, 0.35f));
                        if (NavMesh.SamplePosition(hopTarget, out NavMeshHit hopNav, 0.65f, NavMesh.AllAreas))
                        {
                            agent.Warp(hopNav.position);
                        }
                        else
                        {
                            agent.Warp(acrossHit.position);
                        }
                        actual = transform.position - before;
                        actual.y = 0f;
                    }
                }

                return actual.magnitude;
            }

            Vector3 nextPos = SnapPositionToGround(transform.position + finalMove);
            transform.position = nextPos;
            return allowedDist;
        }

        private bool TryFindBlockingWall(Vector3 fromPos, Vector3 direction, float maxDistance, float radius, out RaycastHit nearestHit)
        {
            nearestHit = default;
            // 캡슐 하단을 maxStepClimbHeight 위로 올려 중앙 맵의 낮은 돌출 단차가 벽으로 오인되지 않게 함
            Vector3 p1 = fromPos + Vector3.up * (maxStepClimbHeight + radius);
            Vector3 p2 = fromPos + Vector3.up * 1.58f;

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
                if (IsLowWalkableStep(h.collider, fromPos.y) || h.point.y <= fromPos.y + maxStepClimbHeight) continue;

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
            float rayHeight = Mathf.Max(0.95f, maxStepClimbHeight + 0.35f);
            float baseFootY = Mathf.Min(fromPos.y, toPos.y);
            Vector3 origin = fromPos + Vector3.up * rayHeight;
            Vector3 target = toPos + Vector3.up * rayHeight;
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
                if (IsLowWalkableStep(h.collider, baseFootY)) continue;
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
            return !IsSegmentBlockedByWall(origin, target, playerTf);
        }

        private bool IsSegmentBlockedByWall(Vector3 from, Vector3 to, Transform ignorePlayerTf)
        {
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.05f) return false;
            Vector3 dir = delta / dist;

            return TryRaycastWall(from, dir, dist, ignorePlayerTf)
                   || TryRaycastWall(to, -dir, dist, ignorePlayerTf);
        }

        private bool TryRaycastWall(Vector3 origin, Vector3 dir, float maxDist, Transform ignorePlayerTf)
        {
            var hits = Physics.RaycastAll(origin, dir, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.transform.IsChildOf(transform)) continue;
                if (ignorePlayerTf != null && h.transform.IsChildOf(ignorePlayerTf)) continue;
                if (h.collider.GetComponentInParent<Ch4EnemyUnit>() != null || h.collider.GetComponentInParent<Ch4MidBossAI>() != null) continue;
                return true;
            }
            return false;
        }

        private void ResolveHorizontalWallDepenetration()
        {
            if (bodyCapsule == null || !bodyCapsule.enabled) return;

            // 낮은 바닥 돌출 단차가 몸통 밀어내기(Depenetration)로 끼임을 유발하지 않도록 하단 높이를 maxStepClimbHeight 위로 유지
            float r = bodyCapsule.radius + 0.04f;
            Vector3 p1 = transform.position + Vector3.up * (maxStepClimbHeight + r);
            Vector3 p2 = transform.position + Vector3.up * 1.58f;
            var overlaps = Physics.OverlapCapsule(p1, p2, r, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (overlaps == null || overlaps.Length == 0) return;

            for (int i = 0; i < overlaps.Length; i++)
            {
                var other = overlaps[i];
                if (other == null || other.isTrigger) continue;
                if (other.transform.IsChildOf(transform)) continue;
                if (other is CharacterController) continue;
                if (other.GetComponentInParent<Ch4EnemyUnit>() != null || other.GetComponentInParent<Ch4MidBossAI>() != null) continue;
                if (IsLowWalkableStep(other, transform.position.y)) continue;

                if (Physics.ComputePenetration(
                    bodyCapsule, transform.position, transform.rotation,
                    other, other.transform.position, other.transform.rotation,
                    out Vector3 pushDir, out float pushDist))
                {
                    pushDir.y = 0f;
                    if (pushDir.sqrMagnitude > 0.0001f && pushDist > 0.001f)
                    {
                        Vector3 push = pushDir.normalized * Mathf.Min(pushDist + 0.02f, 0.35f);
                        if (agent != null && agent.enabled && agent.isOnNavMesh)
                        {
                            agent.Move(push);
                        }
                        else
                        {
                            transform.position += push;
                        }
                    }
                }
            }
        }

        private Vector3 SnapPositionToGround(Vector3 candidate)
        {
            Vector3 origin = candidate + Vector3.up * 1.4f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 4.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestY = candidate.y;
            float bestDiff = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.transform.IsChildOf(transform)) continue;
                if (h.normal.y < 0.55f) continue;
                float diff = Mathf.Abs(h.point.y - candidate.y);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    bestY = h.point.y;
                }
            }
            candidate.y = bestY;
            return candidate;
        }

        private void StopMoving()
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            if (rig != null) rig.CurrentMoveSpeed = 0f;
        }

        private void FaceSmooth(Vector3 worldPoint, float degPerSec)
        {
            Vector3 flat = worldPoint - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f) return;
            Quaternion target = Quaternion.LookRotation(flat.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degPerSec * Time.deltaTime);
        }
    }
}
