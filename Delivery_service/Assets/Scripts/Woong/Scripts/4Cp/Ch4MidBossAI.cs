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
        public string bossDisplayName = "박진웅의 오른팔";
        [Min(200)] public int maxHealth = 2800;
        [Range(0.25f, 0.75f)] public float phase2HealthRatio = 0.55f;
        [Min(3f)] public float rushSpeed = 8.4f;

        [Header("보스 방어 / 게틀링 밸런스")]
        [Tooltip("게틀링건 연사 폭딜에 지나치게 빨리 쓰러지지 않도록 보스 피해 배율 적용")]
        [Range(0.35f, 1.0f)] public float gatlingDamageScale = 0.72f;
        [Tooltip("고속 돌진·도약·환영검무·맹룡단공참 시전 중 슈퍼아머 피해 감경 배율")]
        [Range(0.25f, 1.0f)] public float rushArmorDamageScale = 0.55f;

        [Header("고속 잔상 돌진 (1페이즈 직선 / 2페이즈 지그재그)")]
        [Min(10f)] public float straightRushSpeed = 19.5f;
        [Min(12f)] public float zigZagRushSpeed = 22.0f;
        public Color phase1RushAfterimageColor = new Color(0.22f, 0.88f, 1f, 0.64f);
        public Color phase2RushAfterimageColor = new Color(1f, 0.28f, 0.16f, 0.68f);

        [Header("검기 / 특수 스킬 설정")]
        [Min(12f)] public float swordQiSpeed = 24f;
        [Min(2f)] public float leapSlamRadius = 4.6f;
        [Min(2.5f)] public float leapSlamHeight = 5.6f;
        [Min(1f)] public float jaxCounterDuration = 2.25f;
        [Min(2f)] public float jaxCounterBurstRadius = 4.6f;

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

        public string CurrentPatternLabel
        {
            get
            {
                switch (State)
                {
                    case BossState.ApproachBat:
                    case BossState.BatCombo: return IsPhase2 ? "광폭 배트 3연격" : "고속 배트 강습";
                    case BossState.StraightAfterimageRush: return "잔상 직선 돌진!";
                    case BossState.ZigZagAfterimageRush: return "지그재그 잔상 돌진!";
                    case BossState.SwordQiWave: return IsPhase2 ? "3연 배트 검기!" : "배트 검기 발사!";
                    case BossState.Ring360SwordQi: return "360도 검기 전개!";
                    case BossState.IllusionSwordDance: return "환영검무!";
                    case BossState.FierceDragonSlash: return "맹룡단공참!";
                    case BossState.LeapGroundSlam: return "도약 지면 강타!";
                    case BossState.JaxCounterStrike: return "반격! (사격 무효화)";
                    case BossState.Phase2Awakening: return "2페이즈 각성!";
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
        private Coroutine activePatternRoutine;

        private void Awake()
        {
            // 기존 씬에 구버전 기본값(HP 680 / 포이즈 155 / 이속 6.2)이 직렬화되어 있으면 새 근접 보스 수치로 자동 보정
            if (maxHealth <= 700) maxHealth = 2800;
            if (poiseBreakThreshold <= 160) poiseBreakThreshold = 440;
            if (Mathf.Approximately(dodgeCooldown, 5.0f)) dodgeCooldown = 4.2f;
            if (rushSpeed < 7.0f) rushSpeed = 8.4f;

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
            nextDodgeAllowedTime = -10f;
            State = BossState.Inactive;
            CombatActive = false;

            if (rig != null) rig.ResetAlivePose(initialPos, initialRot);
            EquipBat();
            EnableAgentSafely();
        }

        private void EnableAgentSafely()
        {
            if (agent == null) return;

            bool foundValid = NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas);
            if (!foundValid && NavMesh.SamplePosition(transform.position, out NavMeshHit wideHit, 4.0f, NavMesh.AllAreas))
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

                // 2페이즈 최초 진입 시 강렬한 각성 연출 + 맹룡단공참/지그재그 돌진 개시!
                if (IsPhase2 && !phase2Awakened)
                {
                    phase2Awakened = true;
                    yield return StartCoroutine(PatternPhase2Awakening());
                    if (!IsAlive || State == BossState.Dodging || State == BossState.Staggered) continue;
                    yield return StartCoroutine(PatternZigZagAfterimageRush());
                    lastPatternId = 1;
                    yield return new WaitForSeconds(0.22f);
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

                // 쉴 틈 없이 근접 압박을 유지하는 짧은 숨 고르기
                yield return new WaitForSeconds(IsPhase2 ? 0.20f : 0.36f);
            }
        }

        private int ChooseNextPattern(float dist)
        {
            // 첫 패턴은 곧바로 잔상 돌진으로 강렬하게 거리를 좁히며 개시
            if (patternStepCounter == 1) return dist >= 4.5f ? 1 : 0;
            // 초반에 롤 잭스 E 반격 또는 던파 스킬을 빠르게 체감할 수 있도록 3번째 패턴 가중
            if (patternStepCounter == 3) return 7;

            var candidates = new List<int>(10);

            if (dist <= 5.5f)
            {
                // 근접전: 360도 검기 / 광폭 배트 연격 / 환영검무 / 잭스 E 반격 / 맹룡단공참
                candidates.Add(0);
                candidates.Add(3);
                candidates.Add(3); // 근접 시 360도 짧은 검기 발동 빈도 강화
                candidates.Add(4);
                candidates.Add(5);
                candidates.Add(7);
                if (dist >= 3.2f) candidates.Add(6);
            }
            else if (dist <= 13.5f)
            {
                // 중거리: 직선·지그재그 잔상 돌진 / 맹룡단공참 / 도약 지면 강타 / 환영검무 / 잭스 E 돌진 / 원거리 검기
                candidates.Add(0);
                candidates.Add(1);
                if (IsPhase2) candidates.Add(1); // 2페이즈 지그재그 돌진 가중
                candidates.Add(2);
                candidates.Add(4);
                candidates.Add(5);
                candidates.Add(5);
                candidates.Add(6);
                candidates.Add(7);
            }
            else
            {
                // 원거리: 거리를 단숨에 좁히는 돌진·도약·맹룡단공참·원거리 검기·잭스 E 돌진
                candidates.Add(1);
                candidates.Add(1);
                candidates.Add(2);
                candidates.Add(2);
                candidates.Add(5);
                candidates.Add(6);
                candidates.Add(6);
                candidates.Add(7);
            }

            if (candidates.Count > 1 && lastPatternId >= 0)
            {
                candidates.RemoveAll(id => id == lastPatternId);
            }

            if (candidates.Count == 0) return dist >= 5f ? 1 : 0;
            return candidates[UnityEngine.Random.Range(0, candidates.Count)];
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
            Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 0.95f, 0.4f, 3.8f, phase2RushAfterimageColor, 0.48f, 480f, 1.45f);

            var hud = FindFirstObjectByType<Ch4HudUI>();
            if (hud != null)
            {
                hud.ShowCenterBanner("박진웅의 오른팔 · 2페이즈 각성!", 2.2f);
            }

            float elapsed = 0f;
            float nextPulse = 0f;
            while (elapsed < 0.50f && IsAlive && State == BossState.Phase2Awakening)
            {
                var p = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (p != null) FaceSmooth(p.position, 720f);
                rig.BatSwingPhase = Mathf.Lerp(0f, 0.24f, elapsed / 0.50f);

                if (elapsed >= nextPulse)
                {
                    nextPulse = elapsed + 0.13f;
                    Ch4AfterimageEffect.Spawn(gameObject, phase2RushAfterimageColor, 0.52f);
                }

                elapsed += Time.deltaTime;
                yield return null;
            }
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

            float telegraph = 0.36f;
            Ch4AfterimageEffect.Spawn(gameObject, phase1RushAfterimageColor, 0.44f);
            while (telegraph > 0f && IsAlive && State == BossState.StraightAfterimageRush)
            {
                FaceSmooth(playerTf.position, 680f);
                rig.BatOverheadSmash = false;
                rig.BatSwingPhase = 0.22f;
                telegraph -= Time.deltaTime;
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

                if (elapsed >= nextGhost)
                {
                    nextGhost = elapsed + 0.048f;
                    Ch4AfterimageEffect.Spawn(gameObject, phase1RushAfterimageColor, 0.44f);
                }

                if (elapsed > 0.08f && moved < 0.02f) break;

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (rig != null) rig.CurrentMoveSpeed = 0f;

            if (IsAlive && State == BossState.StraightAfterimageRush)
            {
                yield return StartCoroutine(ExecuteBatSwing(true, false, 26, 0.56f, phase1RushAfterimageColor));
            }
        }

        private IEnumerator PatternZigZagAfterimageRush()
        {
            State = BossState.ZigZagAfterimageRush;
            EquipBat();
            StopMoving();

            var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
            if (playerTf == null) yield break;

            float telegraph = 0.28f;
            Ch4AfterimageEffect.Spawn(gameObject, phase2RushAfterimageColor, 0.45f);
            while (telegraph > 0f && IsAlive && State == BossState.ZigZagAfterimageRush)
            {
                FaceSmooth(playerTf.position, 760f);
                rig.BatOverheadSmash = false;
                rig.BatSwingPhase = 0.24f;
                telegraph -= Time.deltaTime;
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
            float swingDuration)
        {
            rig.BatOverheadSmash = overhead;
            rig.BatReverseSlash = reverse;
            float elapsed = 0f;
            bool fired = false;
            float releasePhase = 0.42f;

            while (elapsed < swingDuration && IsAlive && CombatActive)
            {
                if (State != BossState.SwordQiWave && State != BossState.IllusionSwordDance) yield break;

                var coord = Ch4CombatCoordinator.Instance;
                if (coord != null && coord.PlayerTransform != null)
                {
                    FaceSmooth(coord.PlayerTransform.position, 720f);
                }

                elapsed += Time.deltaTime;
                rig.BatSwingPhase = Mathf.Clamp01(elapsed / swingDuration);

                if (!fired && rig.BatSwingPhase >= releasePhase)
                {
                    fired = true;
                    Vector3 spawnOrigin = transform.position + Vector3.up * 1.25f + transform.forward * 1.15f;
                    Vector3 targetPoint = coord != null && coord.PlayerTransform != null
                        ? coord.PlayerTransform.position + Vector3.up * 1.1f
                        : spawnOrigin + transform.forward * 15f;

                    Vector3 baseDir = targetPoint - spawnOrigin;
                    baseDir.y = Mathf.Clamp(baseDir.y, -2.5f, 2.5f);
                    if (baseDir.sqrMagnitude < 0.01f) baseDir = transform.forward;
                    baseDir.Normalize();

                    Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SwordQiSlashClip, spawnOrigin, 0.92f, overhead ? 0.85f : 1.08f);
                    Quaternion arcRot = Quaternion.LookRotation(new Vector3(baseDir.x, 0f, baseDir.z).normalized, Vector3.up) * Quaternion.Euler(0f, 0f, slashRollDeg);
                    Ch4SlashArcBurst.SpawnSlashArc(spawnOrigin, arcRot, 0.55f, 2.1f * projScale, 145f, color, 0.22f, reverse ? -420f : 420f, 1.2f);

                    int half = projectileCount / 2;
                    for (int p = 0; p < projectileCount; p++)
                    {
                        float yawOffset = projectileCount == 1 ? 0f : (p - half) * spreadAngleDeg;
                        Vector3 dir = Quaternion.Euler(0f, yawOffset, 0f) * baseDir;
                        Ch4SwordQiProjectile.Spawn(
                            transform,
                            spawnOrigin,
                            dir,
                            IsPhase2 ? swordQiSpeed * 1.14f : swordQiSpeed,
                            34f,
                            damage,
                            color,
                            projScale,
                            slashRollDeg,
                            1.12f * projScale,
                            projScale > 1.3f ? 2.8f : 1.8f);
                    }
                }

                yield return null;
            }

            rig.BatSwingPhase = 0f;
            rig.BatReverseSlash = false;
            rig.BatOverheadSmash = false;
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

            // 짧은 기 모으기 예고 (지면 원형 파동 예고)
            Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 0.14f, ringRadius - 0.35f, ringRadius, new Color(ringColor.r, ringColor.g, ringColor.b, 0.65f), 0.38f, 220f, 1.0f);
            Ch4AfterimageEffect.Spawn(gameObject, ringColor, 0.36f);

            float gather = 0.36f;
            while (gather > 0f && IsAlive && State == BossState.Ring360SwordQi)
            {
                var p = Ch4CombatCoordinator.Instance?.PlayerTransform;
                if (p != null) FaceSmooth(p.position, 540f);
                rig.BatSwingPhase = 0.20f;
                gather -= Time.deltaTime;
                yield return null;
            }

            if (!IsAlive || State != BossState.Ring360SwordQi) yield break;

            // 시전자 주위 360도로 짧은 칼날 검기 폭풍을 연속 전개!
            int waves = IsPhase2 ? 4 : 3;
            for (int w = 0; w < waves; w++)
            {
                if (!IsAlive || State != BossState.Ring360SwordQi) yield break;

                float spinSign = (w % 2 == 0) ? 1f : -1f;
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

            // 거리가 멀면 먼저 잔상 돌진으로 중근거리(~5.5m)까지 바짝 접근
            float initialDist = Vector3.Distance(transform.position, coord.PlayerTransform.position);
            if (initialDist > 6.5f)
            {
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

            // 환영검무 개시 예고 (좌우 환영 분신 생성)
            Color mainCol = IsPhase2 ? new Color(1f, 0.32f, 0.24f, 0.95f) : new Color(0.26f, 0.90f, 1f, 0.95f);
            Color cloneCol = new Color(0.55f, 0.78f, 1f, 0.58f);

            FaceSmooth(coord.PlayerTransform.position, 999f);
            SpawnOffsetPhantomClone(transform.right * 1.15f - transform.forward * 0.35f, cloneCol, 0.75f);
            SpawnOffsetPhantomClone(-transform.right * 1.15f - transform.forward * 0.35f, cloneCol, 0.75f);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.95f, 0.88f);

            float prep = 0.30f;
            while (prep > 0f && IsAlive && State == BossState.IllusionSwordDance)
            {
                FaceSmooth(coord.PlayerTransform.position, 720f);
                rig.BatSwingPhase = 0.24f;
                prep -= Time.deltaTime;
                yield return null;
            }

            // 8연타 초고속 환영 난무 베기!
            int flurryHits = IsPhase2 ? 10 : 8;
            for (int i = 0; i < flurryHits; i++)
            {
                if (!IsAlive || State != BossState.IllusionSwordDance) yield break;
                FaceSmooth(coord.PlayerTransform.position, 900f);

                bool reverse = (i % 2 == 1);
                rig.BatOverheadSmash = false;
                rig.BatReverseSlash = reverse;
                rig.BatSwingPhase = 0.45f;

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
                StepTowardPlayer(0.28f);

                // 전방 근접 원뿔 범위 피격 판정
                Vector3 toP = coord.PlayerTransform.position - transform.position;
                toP.y = 0f;
                if (toP.magnitude <= 4.3f && Vector3.Dot(transform.forward, toP.normalized) > 0.25f && HasClearLineToPlayer(coord.PlayerTransform))
                {
                    coord.PlayerVitality?.ReceiveDamage(IsPhase2 ? 9 : 7, toP.normalized, true);
                    coord.PlayerMotor?.AddHitPunch(0.9f);
                }

                yield return new WaitForSeconds(0.105f);
            }

            if (!IsAlive || State != BossState.IllusionSwordDance) yield break;

            // 환영검무 막타: 거대한 대형 검기 발사!
            Color finaleColor = IsPhase2 ? new Color(1f, 0.48f, 0.14f, 1f) : new Color(0.32f, 0.96f, 1f, 1f);
            yield return StartCoroutine(SwingAndLaunchSwordQi(false, true, 1, 0f, 0f, 1.85f, IsPhase2 ? 32 : 26, finaleColor, 0.52f));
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

            Color dragonPrimary = IsPhase2 ? new Color(1f, 0.30f, 0.14f, 0.92f) : new Color(0.22f, 0.88f, 1f, 0.92f);
            Color dragonGold = new Color(1f, 0.82f, 0.26f, 0.90f);

            // 낮은 자세 예고
            Ch4AfterimageEffect.Spawn(gameObject, dragonGold, 0.45f);
            Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 0.4f, 0.4f, 2.2f, dragonPrimary, 0.30f, 620f, 1.35f);
            float prep = 0.32f;
            while (prep > 0f && IsAlive && State == BossState.FierceDragonSlash)
            {
                FaceSmooth(coord.PlayerTransform.position, 840f);
                rig.BatSwingPhase = 0.24f;
                prep -= Time.deltaTime;
                yield return null;
            }

            // 1페이즈: 2단 초고속 관통 용참 / 2페이즈: 4단 지그재그 관통 용참
            int passes = IsPhase2 ? 4 : 2;
            float dashSpeed = IsPhase2 ? 28.5f : 25.0f;

            for (int pass = 0; pass < passes; pass++)
            {
                if (!IsAlive || State != BossState.FierceDragonSlash) yield break;
                var playerTf = coord.PlayerTransform;
                if (playerTf == null) yield break;

                Vector3 startPos = transform.position;
                Vector3 toPlayer = playerTf.position - startPos;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 0.04f) toPlayer = transform.forward;

                Vector3 dir = toPlayer.normalized;
                // 2페이즈 중간 패스는 살짝 측면 각도를 틀어 플레이어를 좌우 지그재그로 베고 지나간다
                if (IsPhase2 && pass < passes - 1)
                {
                    float sideAngle = (pass % 2 == 0) ? 14f : -14f;
                    dir = Quaternion.Euler(0f, sideAngle, 0f) * dir;
                }

                // 플레이어를 통과해 약 3.5m 지나치는 목표 거리 계산
                float passDist = Mathf.Clamp(toPlayer.magnitude + 3.6f, 6.5f, 14.0f);
                float passDur = passDist / dashSpeed;
                float elapsed = 0f;
                float nextGhost = 0f;
                bool hitPlayerThisPass = false;

                Color passColor = (pass % 2 == 0) ? dragonPrimary : dragonGold;
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SwordQiSlashClip, transform.position, 0.96f, 0.96f + pass * 0.12f);
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.85f, 1.25f + pass * 0.08f);

                rig.BatOverheadSmash = false;
                rig.BatReverseSlash = (pass % 2 == 1);

                while (elapsed < passDur && IsAlive && State == BossState.FierceDragonSlash)
                {
                    FaceSmooth(transform.position + dir * 5f, 1200f);
                    rig.BatSwingPhase = Mathf.Lerp(0.28f, 0.72f, elapsed / Mathf.Max(0.05f, passDur));

                    float moved = TrySlideStep(dir * (dashSpeed * Time.deltaTime));
                    rig.CurrentMoveSpeed = dashSpeed;

                    if (elapsed >= nextGhost)
                    {
                        nextGhost = elapsed + 0.038f;
                        Ch4AfterimageEffect.Spawn(gameObject, passColor, 0.42f);
                    }

                    // 돌진 경로상 플레이어를 베고 지나갈 때 피격 판정 (패스당 1회)
                    if (!hitPlayerThisPass && playerTf != null)
                    {
                        float d = Vector3.Distance(transform.position, playerTf.position);
                        if (d <= 2.35f && HasClearLineToPlayer(playerTf))
                        {
                            hitPlayerThisPass = true;
                            coord.PlayerVitality?.ReceiveDamage(IsPhase2 ? 22 : 19, dir, true);
                            coord.PlayerMotor?.AddHitPunch(2.2f);
                            Ch4SlashArcBurst.SpawnSlashArc(
                                playerTf.position + Vector3.up * 1.1f,
                                Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, pass % 2 == 0 ? -32f : 32f),
                                0.35f, 2.2f, 150f, Color.white, 0.18f, 700f, 1.3f);
                        }
                    }

                    if (elapsed > 0.06f && moved < 0.015f) break;

                    elapsed += Time.deltaTime;
                    yield return null;
                }

                // 관통 지나간 궤적에 용의 검기 띠 생성
                Ch4SlashArcBurst.SpawnDragonSlashRibbon(startPos + Vector3.up * 1.15f, transform.position + Vector3.up * 1.15f, passColor, 1.25f, 0.42f);
                if (rig != null) rig.CurrentMoveSpeed = 0f;

                // 다음 용참 전환을 위한 찰나의 턴
                yield return new WaitForSeconds(IsPhase2 ? 0.11f : 0.16f);
            }

            // 마지막 패스 종료 후 회전 마무리 베기
            if (IsAlive && State == BossState.FierceDragonSlash)
            {
                Ch4SlashArcBurst.Spawn360Ring(transform.position + Vector3.up * 1.0f, 0.6f, 3.2f, dragonGold, 0.28f, 720f, 1.25f);
                rig.BatSwingPhase = 0f;
                rig.BatReverseSlash = false;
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

            // 짧은 웅크림 도약 예고
            float crouchPrep = 0.28f;
            while (crouchPrep > 0f && IsAlive && State == BossState.LeapGroundSlam)
            {
                FaceSmooth(coord.PlayerTransform.position, 720f);
                rig.CrouchWeight = Mathf.Lerp(0f, 0.75f, 1f - crouchPrep / 0.28f);
                crouchPrep -= Time.deltaTime;
                yield return null;
            }
            rig.CrouchWeight = 0f;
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

            float airDuration = IsPhase2 ? 0.68f : 0.78f;

            // 착지 지점에 붉은 경고 장판(Ch4LeapSlamTelegraph) 표시!
            Ch4LeapSlamTelegraph.Spawn(landingPos, leapSlamRadius, airDuration);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, startPos, 0.95f, 0.78f);

            // 체공 중에는 NavMeshAgent를 잠깐 끄고 부드러운 포물선 점프 수행
            if (agent != null && agent.enabled) agent.enabled = false;
            rig.BatAirborneSlamPose = true;

            float elapsed = 0f;
            float nextGhost = 0.08f;
            Color leapColor = IsPhase2 ? phase2RushAfterimageColor : phase1RushAfterimageColor;

            while (elapsed < airDuration && IsAlive && State == BossState.LeapGroundSlam)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / airDuration);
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

            rig.BatOverheadSmash = true;
            rig.BatSwingPhase = 0.58f;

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

            // 강타 후 잠시 딜타임(후딜)
            float recover = IsPhase2 ? 0.36f : 0.48f;
            float rElapsed = 0f;
            while (rElapsed < recover && IsAlive && State == BossState.LeapGroundSlam)
            {
                rElapsed += Time.deltaTime;
                rig.BatSwingPhase = Mathf.Lerp(0.58f, 1.0f, rElapsed / recover);
                yield return null;
            }
            rig.BatSwingPhase = 0f;
            rig.BatOverheadSmash = false;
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

            if (activeJaxAura != null) Destroy(activeJaxAura.gameObject);
            activeJaxAura = Ch4JaxCounterAura.Create(transform);

            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.90f, 1.35f);

            float duration = IsPhase2 ? jaxCounterDuration * 0.92f : jaxCounterDuration;
            float elapsed = 0f;
            float nextSpinWhoosh = 0.30f;
            float chaseSpeed = IsPhase2 ? rushSpeed * 1.12f : rushSpeed * 0.96f;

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
                    FaceSmooth(coord.PlayerTransform.position, 640f);

                    // 최소 1.2초 이상 방어 회전 후 플레이어와 밀착했다면 즉시 반격 폭발 발동!
                    if (elapsed >= 1.25f && dist <= 2.75f && HasClearLineToPlayer(coord.PlayerTransform))
                    {
                        break;
                    }
                }

                yield return null;
            }

            StopMoving();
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
                    int bonus = Mathf.Min(18, jaxAbsorbedHits * 2);
                    Vector3 pushDir = (endCoord.PlayerTransform.position - transform.position).normalized;
                    endCoord.PlayerVitality?.ReceiveDamage(22 + bonus, pushDir, true);
                    endCoord.PlayerMotor?.AddHitPunch(3.3f);
                }
            }

            yield return StartCoroutine(ExecuteBatSwing(false, false, 18, 0.42f, new Color(1f, 0.84f, 0.26f, 0.95f)));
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
            Ch4AfterimageEffect.Spawn(gameObject, dodgeTint, 0.50f);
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
                    Ch4AfterimageEffect.Spawn(gameObject, dodgeTint, 0.44f);
                    spawnedGhosts++;
                }
                yield return null;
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
                        Ch4SwordQiProjectile.Spawn(transform, origin, dir, swordQiSpeed * 1.05f, 30f, 16, dodgeTint, 0.92f, -18f, 1.05f, 1.5f);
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
            CleanupTransientSkillVisuals();

            float elapsed = 0f;
            while (elapsed < staggerDuration && IsAlive)
            {
                elapsed += Time.deltaTime;
                if (rig != null) rig.StaggerWeight = Mathf.Sin(Mathf.Clamp01(elapsed / staggerDuration) * Mathf.PI);
                yield return null;
            }

            if (rig != null) rig.StaggerWeight = 0f;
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
        // 이동 · 벽 충돌 방지 · 지면 보정 유틸리티
        // =========================================================================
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

            Vector3 p1 = transform.position + Vector3.up * 0.45f;
            Vector3 p2 = transform.position + Vector3.up * 1.50f;
            var overlaps = Physics.OverlapCapsule(p1, p2, bodyCapsule.radius + 0.04f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (overlaps == null || overlaps.Length == 0) return;

            for (int i = 0; i < overlaps.Length; i++)
            {
                var other = overlaps[i];
                if (other == null || other.isTrigger) continue;
                if (other.transform.IsChildOf(transform)) continue;
                if (other is CharacterController) continue;
                if (other.GetComponentInParent<Ch4EnemyUnit>() != null || other.GetComponentInParent<Ch4MidBossAI>() != null) continue;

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
