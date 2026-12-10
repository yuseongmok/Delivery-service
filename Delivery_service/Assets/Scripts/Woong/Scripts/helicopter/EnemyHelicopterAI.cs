using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace DeliveryService.Mok
{
    public sealed class EnemyHelicopterAI : MonoBehaviour
    {
        public static EnemyHelicopterAI Current { get; private set; }

        public enum AIState
        {
            IdleWaiting,
            TakeoffEscape,
            Phase1_Combat,
            Phase2_RetreatToOcean,
            Phase2_OceanBoss,
            Crashing,
            Destroyed
        }

        [Header("모델")]
        public Transform visualBody;
        public Transform mainRotor;
        public Transform tailRotor;
        public Transform weaponMuzzle;
        public Transform leftMissilePod;
        public Transform rightMissilePod;
        public GameObject phase2SmokeEffect;

        [Header("구역")]
        public Transform domeCenter;
        public float domeMaxRadius = 400f;
        public Transform phase1Center;
        public float phase1Radius = 220f;
        public Transform oceanZoneCenter;
        public float oceanZoneRadius = 150f;

        [Header("비행")]
        public float targetCruiseAltitude = 150f;
        public float minAltitude = 85f;
        public float maxAltitude = 185f;
        public float baseFlySpeed = 21f;
        public float phase2RetreatSpeedMultiplier = 1.4f;
        public float steeringAcceleration = 14f;
        public float airDrag = 0.65f;
        public float turnResponsiveness = 1.45f;
        public float minDistanceFromPlayer = 34f;

        [Header("전투")]
        public float maxHealth = 1800f;
        public float phase2HealthRatio = 0.42f;
        public GameObject enemyBulletPrefab;
        public GameObject enemyMissilePrefab;
        public float minigunAttackCooldown = 3.6f;
        public float missileAttackCooldown = 5.4f;

        [Header("추락")]
        public float waterLevelY = 0f;
        public UnityEvent onShotDownInOcean;

        public AIState State { get; private set; } = AIState.IdleWaiting;
        public float CurrentHealth { get; private set; }
        public float HealthRatio => Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, maxHealth));
        public bool IsDead => State == AIState.Crashing || State == AIState.Destroyed;
        public Vector3 CurrentVelocity { get; private set; }

        private PlayerHelicopterController playerHeli;
        private Vector3 currentWaypoint;
        private Vector3 previousVelocity;
        private float previousYaw;
        private float nextWaypointTime;
        private float nextMinigunTime;
        private float nextMissileTime;
        private int lastMissilePatternIndex = -1;

        private Vector3 evadeOffsetVel;
        private float evadeTimer;
        private float nextEvadeCooldown;

        private float currentPitch;
        private float pitchVel;
        private float currentRoll;
        private float rollVel;
        private float rotorRpm;
        private bool isFiringPattern;
        private bool keepHoverRpmWhileIdle;
        private float nextDamageSmokeTime;
        private float nextCrashExplosionTime;
        private float hitStaggerRollTimer;

        private static Material sharedSmokeMat;
        private static Material sharedFireMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEnemyHeliMats()
        {
            if (sharedSmokeMat != null) { Destroy(sharedSmokeMat); sharedSmokeMat = null; }
            if (sharedFireMat != null) { Destroy(sharedFireMat); sharedFireMat = null; }
        }

        private void Awake()
        {
            Current = this;
            // 씬에 구버전 체력(1000)이 직렬화돼 있어도 유도 미사일 전투 밸런스에 맞춰 1800으로 보정
            if (maxHealth <= 1050f) maxHealth = 1800f;
            if (missileAttackCooldown >= 6.5f) missileAttackCooldown = 5.4f;
            if (minigunAttackCooldown >= 4.2f) minigunAttackCooldown = 3.6f;
            CurrentHealth = maxHealth;
            previousYaw = transform.eulerAngles.y;
            if (phase2SmokeEffect != null) phase2SmokeEffect.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public void StartEscapeSequence(PlayerHelicopterController player)
        {
            if (State != AIState.IdleWaiting) return;
            playerHeli = player;
            baseFlySpeed = Mathf.Clamp(player.maxForwardSpeed * 0.88f, 18f, 24f);
            State = AIState.TakeoffEscape;

            nextMinigunTime = Time.time + 5.5f;
            nextMissileTime = Time.time + 8.0f;
        }

        /// <summary>
        /// 튜토리얼 종료 직후 박진웅 헬기가 JJinCity 상공에 등장할 수 있도록 상공 위치·로터·체력을 준비한다.
        /// </summary>
        public void PrepareForAirborneArrival(Vector3 worldPos, Quaternion worldRot)
        {
            StopAllCoroutines();
            Current = this;
            transform.SetPositionAndRotation(worldPos, worldRot);
            CurrentHealth = maxHealth;
            State = AIState.IdleWaiting;
            CurrentVelocity = Vector3.zero;
            previousVelocity = Vector3.zero;
            previousYaw = worldRot.eulerAngles.y;
            currentPitch = 0f;
            pitchVel = 0f;
            currentRoll = 0f;
            rollVel = 0f;
            rotorRpm = 1f;
            keepHoverRpmWhileIdle = true;
            isFiringPattern = false;
            evadeTimer = 0f;
            evadeOffsetVel = Vector3.zero;
            if (phase2SmokeEffect != null) phase2SmokeEffect.SetActive(false);
        }

        public void ResetAndRestartCombat(Vector3 worldPos, Quaternion worldRot, PlayerHelicopterController player)
        {
            PrepareForAirborneArrival(worldPos, worldRot);
            StartEscapeSequence(player);
        }

        public void TakeDamage(float amount, Vector3 hitWorldPos, bool fromMissile = false)
        {
            if (State == AIState.IdleWaiting || IsDead) return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);

            Vector3 localHitDir = transform.InverseTransformPoint(hitWorldPos);
            float impulseScale = fromMissile ? 2.6f : 1.0f;
            rollVel += (localHitDir.x >= 0f ? 1f : -1f) * 44f * impulseScale;
            pitchVel += Random.Range(-24f, 24f) * impulseScale;
            if (fromMissile) hitStaggerRollTimer = 0.45f;

            if ((fromMissile || Time.time >= nextEvadeCooldown) && State != AIState.Phase2_RetreatToOcean)
            {
                nextEvadeCooldown = Time.time + (State == AIState.Phase2_OceanBoss ? 1.55f : 2.1f);
                evadeTimer = fromMissile ? 1.35f : 1.05f;
                float sideSign = Random.value > 0.5f ? 1f : -1f;
                float evadeSpd = fromMissile ? 16.5f : 12.0f;
                evadeOffsetVel = transform.right * (sideSign * evadeSpd) + Vector3.up * Random.Range(-4.5f, 5.5f);
            }

            if (State == AIState.Phase1_Combat && HealthRatio <= phase2HealthRatio)
            {
                State = AIState.Phase2_RetreatToOcean;
                if (phase2SmokeEffect != null) phase2SmokeEffect.SetActive(true);
                HelicopterCombatProjectile.SpawnExplosionVfx(transform.position - transform.forward * 2.5f, 2.2f, playAudio: true);
            }

            if (CurrentHealth <= 0f)
            {
                State = AIState.Crashing;
                nextCrashExplosionTime = Time.time;
                StopAllCoroutines();
                isFiringPattern = false;
                if (phase2SmokeEffect != null) phase2SmokeEffect.SetActive(true);
                HelicopterCombatProjectile.SpawnExplosionVfx(transform.position, 2.8f, playAudio: true);
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0) return;

            SpinRotors();

            if (State == AIState.IdleWaiting || State == AIState.Destroyed) return;

            if (State == AIState.Crashing)
            {
                UpdateCrashingIntoOcean();
                return;
            }

            if (evadeTimer > 0f) evadeTimer -= Time.deltaTime;
            else evadeOffsetVel = Vector3.Lerp(evadeOffsetVel, Vector3.zero, Time.deltaTime * 2.0f);
            if (hitStaggerRollTimer > 0f) hitStaggerRollTimer -= Time.deltaTime;

            UpdateProgressiveDamageSmoke();

            switch (State)
            {
                case AIState.TakeoffEscape:
                    UpdateTakeoffEscape();
                    break;
                case AIState.Phase1_Combat:
                    UpdatePhase1Combat();
                    break;
                case AIState.Phase2_RetreatToOcean:
                    UpdatePhase2Retreat();
                    break;
                case AIState.Phase2_OceanBoss:
                    UpdatePhase2OceanBoss();
                    break;
            }

            ApplyGtaSpringTilt();
        }

        private void SpinRotors()
        {
            float targetRpm = State == AIState.IdleWaiting
                ? (keepHoverRpmWhileIdle ? 1f : 0.15f)
                : (State == AIState.Destroyed ? 0f : 1f);
            rotorRpm = Mathf.MoveTowards(rotorRpm, targetRpm, Time.deltaTime * 0.8f);

            Transform refAxis = visualBody != null ? visualBody : transform;
            if (mainRotor != null)
                mainRotor.Rotate(refAxis.up, 1300f * rotorRpm * Time.deltaTime, Space.World);
            if (tailRotor != null)
                tailRotor.Rotate(refAxis.right, 1900f * rotorRpm * Time.deltaTime, Space.World);
        }

        private void UpdateTakeoffEscape()
        {
            Vector3 escapeDir = phase1Center != null
                ? (phase1Center.position - transform.position)
                : transform.forward * 80f;
            escapeDir.y = 0f;
            if (escapeDir.sqrMagnitude < 1f) escapeDir = transform.forward;
            escapeDir.Normalize();

            Vector3 targetPos = transform.position + escapeDir * 30f;
            targetPos.y = targetCruiseAltitude;

            MoveHelicopterWithInertia(targetPos, baseFlySpeed * 0.85f, false);

            if (Mathf.Abs(transform.position.y - targetCruiseAltitude) < 8f)
            {
                State = AIState.Phase1_Combat;
                PickRandomWaypointInZone(phase1Center, phase1Radius);
            }
        }

        private void UpdatePhase1Combat()
        {
            if (Time.time >= nextWaypointTime || Vector3.Distance(transform.position, currentWaypoint) < 26f)
            {
                PickRandomWaypointInZone(phase1Center, phase1Radius);
            }

            MoveHelicopterWithInertia(currentWaypoint, baseFlySpeed, false);
            TryExecuteAttacks(isPhase2: false);
        }

        private void UpdatePhase2Retreat()
        {
            Vector3 oceanPos = oceanZoneCenter != null ? oceanZoneCenter.position : (transform.position + transform.forward * 150f);
            oceanPos.y = targetCruiseAltitude;

            MoveHelicopterWithInertia(oceanPos, baseFlySpeed * phase2RetreatSpeedMultiplier, false);

            float flatDist = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(oceanPos.x, oceanPos.z));
            if (flatDist <= oceanZoneRadius * 0.65f)
            {
                State = AIState.Phase2_OceanBoss;
                PickRandomWaypointInZone(oceanZoneCenter, oceanZoneRadius);
                nextMinigunTime = Time.time + 1.5f;
                nextMissileTime = Time.time + 2.2f;
            }
        }

        private void UpdatePhase2OceanBoss()
        {
            if (Time.time >= nextWaypointTime || Vector3.Distance(transform.position, currentWaypoint) < 24f)
            {
                PickRandomWaypointInZone(oceanZoneCenter, oceanZoneRadius);
            }

            MoveHelicopterWithInertia(currentWaypoint, baseFlySpeed * 1.05f, facePlayerWhenClose: true);
            TryExecuteAttacks(isPhase2: true);
        }

        private void PickRandomWaypointInZone(Transform centerTransform, float radius)
        {
            Vector3 center = centerTransform != null ? centerTransform.position : Vector3.zero;
            Vector2 rnd = Random.insideUnitCircle * (radius * 0.85f);
            float y = Mathf.Clamp(targetCruiseAltitude + Random.Range(-22f, 18f), minAltitude, maxAltitude);

            Vector3 candidate = new Vector3(center.x + rnd.x, y, center.z + rnd.y);

            if (playerHeli != null && Vector3.Distance(candidate, playerHeli.transform.position) < minDistanceFromPlayer * 1.8f)
            {
                Vector3 away = (candidate - playerHeli.transform.position).normalized;
                candidate = center + away * (radius * 0.7f);
                candidate.y = y;
            }

            currentWaypoint = ClampInsideDome(candidate);
            nextWaypointTime = Time.time + Random.Range(4.5f, 7.0f);
        }

        private void MoveHelicopterWithInertia(Vector3 targetPos, float maxSpeed, bool facePlayerWhenClose)
        {
            float dt = Time.deltaTime;
            Vector3 toTarget = targetPos - transform.position;
            Vector3 desiredDir = toTarget.sqrMagnitude > 1f ? toTarget.normalized : transform.forward;
            Vector3 steerForce = desiredDir * steeringAcceleration;

            // 플레이어 충돌 회피
            if (playerHeli != null)
            {
                Vector3 fromPlayer = transform.position - playerHeli.transform.position;
                float distToPlayer = fromPlayer.magnitude;

                if (distToPlayer < minDistanceFromPlayer)
                {
                    float pushStrength = Mathf.InverseLerp(minDistanceFromPlayer, 10f, distToPlayer);
                    Vector3 pushDir = fromPlayer.sqrMagnitude > 0.01f ? fromPlayer.normalized : transform.right;
                    steerForce += (pushDir + Vector3.up * 0.35f).normalized * (steeringAcceleration * (1.2f + pushStrength * 1.4f));
                }
            }

            steerForce += evadeOffsetVel;

            previousVelocity = CurrentVelocity;
            Vector3 newVel = CurrentVelocity + steerForce * dt;
            newVel *= Mathf.Exp(-airDrag * dt);

            if (newVel.magnitude > maxSpeed * 1.25f)
            {
                newVel = Vector3.Lerp(newVel, newVel.normalized * (maxSpeed * 1.25f), dt * 3f);
            }

            CurrentVelocity = newVel;
            Vector3 nextPos = transform.position + CurrentVelocity * dt;

            if (State == AIState.Phase2_OceanBoss && oceanZoneCenter != null)
            {
                nextPos = ClampInsideZone(nextPos, oceanZoneCenter.position, oceanZoneRadius);
            }

            nextPos = ClampInsideDome(nextPos);
            nextPos.y = Mathf.Clamp(nextPos.y, minAltitude, maxAltitude);
            transform.position = nextPos;

            Vector3 lookDir = CurrentVelocity;
            if ((facePlayerWhenClose || isFiringPattern) && playerHeli != null)
            {
                lookDir = playerHeli.transform.position - transform.position;
            }
            lookDir.y = 0f;

            if (lookDir.sqrMagnitude > 0.5f)
            {
                Quaternion targetYawRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetYawRot, dt * turnResponsiveness);
            }
        }

        private void ApplyGtaSpringTilt()
        {
            if (visualBody == null) return;

            float dt = Mathf.Max(0.001f, Time.deltaTime);
            Vector3 localVel = transform.InverseTransformDirection(CurrentVelocity);
            Vector3 localAccel = transform.InverseTransformDirection((CurrentVelocity - previousVelocity) / dt);

            float curYaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(previousYaw, curYaw) / dt;
            previousYaw = curYaw;

            float normFwd = Mathf.Clamp(localVel.z / Mathf.Max(1f, baseFlySpeed), -1f, 1f);
            float normSide = Mathf.Clamp(localVel.x / Mathf.Max(1f, baseFlySpeed), -1f, 1f);

            float hoverPitch = Mathf.Sin(Time.time * 1.9f) * 1.8f;
            float hoverRoll = Mathf.Cos(Time.time * 1.6f) * 2.2f + (hitStaggerRollTimer > 0f ? Mathf.Sin(Time.time * 28f) * 10f * hitStaggerRollTimer : 0f);

            float targetPitch = Mathf.Clamp(normFwd * 24f + localAccel.z * 0.85f + hoverPitch, -34f, 34f);
            float targetRoll = Mathf.Clamp(-normSide * 30f - yawRate * 0.55f - localAccel.x * 0.9f + hoverRoll, -46f, 46f);

            pitchVel += (targetPitch - currentPitch) * 16f * dt;
            pitchVel *= Mathf.Exp(-4.0f * dt);
            currentPitch = Mathf.Clamp(currentPitch + pitchVel * dt, -38f, 38f);

            rollVel += (targetRoll - currentRoll) * 16f * dt;
            rollVel *= Mathf.Exp(-4.0f * dt);
            currentRoll = Mathf.Clamp(currentRoll + rollVel * dt, -48f, 48f);

            visualBody.localRotation = Quaternion.Euler(currentPitch, 0f, currentRoll);
        }

        private void TryExecuteAttacks(bool isPhase2)
        {
            if (playerHeli == null || !playerHeli.IsAirborne || playerHeli.IsChaseFailed || isFiringPattern) return;

            float dist = Vector3.Distance(transform.position, playerHeli.transform.position);
            if (dist > 310f) return;

            if (Time.time >= nextMissileTime)
            {
                nextMissileTime = Time.time + (isPhase2 ? missileAttackCooldown * 0.68f : missileAttackCooldown);
                StartCoroutine(ExecuteVariedMissilePattern(isPhase2));
                return;
            }

            if (Time.time >= nextMinigunTime)
            {
                nextMinigunTime = Time.time + (isPhase2 ? minigunAttackCooldown * 0.72f : minigunAttackCooldown);
                StartCoroutine(FireMinigunBurstRoutine(isPhase2 ? 12 : 7));
            }
        }

        private IEnumerator ExecuteVariedMissilePattern(bool isPhase2)
        {
            isFiringPattern = true;

            int patternCount = isPhase2 ? 4 : 3;
            int pattern = Random.Range(0, patternCount);
            if (pattern == lastMissilePatternIndex) pattern = (pattern + 1) % patternCount;
            lastMissilePatternIndex = pattern;

            string warningText = pattern switch
            {
                0 => isPhase2 ? "고속 추적 유도 미사일 4발 락온!" : "고속 추적 유도 미사일 3발 락온!",
                1 => isPhase2 ? "7발 부채꼴 로켓 포화!" : "5발 부채꼴 로켓 포화!",
                2 => isPhase2 ? "상공 급강하 유도 미사일 3발 접근!" : "상공 급강하 유도 미사일 2발 접근!",
                _ => "좌우 포위 협공 유도 미사일 4발 접근!"
            };

            playerHeli?.NotifyMissileIncoming(warningText);
            yield return new WaitForSeconds(0.85f);

            if (IsDead || playerHeli == null) { isFiringPattern = false; yield break; }

            float homingTurn = isPhase2 ? 86f : 68f;
            float missileSpd = isPhase2 ? 72f : 63f;

            switch (pattern)
            {
                case 0: // 고속 추적 유도 연사 (플레어 [F] 전개 핵심 패턴!)
                    {
                        int count = isPhase2 ? 4 : 3;
                        for (int i = 0; i < count; i++)
                        {
                            if (IsDead || playerHeli == null) break;
                            bool useLeft = (i % 2 == 0);
                            Vector3 podPos = GetMissilePodPosition(useLeft);
                            Vector3 toPlayer = (playerHeli.transform.position - podPos).normalized;
                            Vector3 sideArc = (toPlayer + (useLeft ? -transform.right : transform.right) * 0.34f).normalized;
                            SpawnMissile(podPos, sideArc, 34f, missileSpd, sideArc, 0.30f, homingTurn, 9f);
                            yield return new WaitForSeconds(0.30f);
                        }
                        break;
                    }
                case 1: // 부채꼴 로켓 포화
                    {
                        int count = isPhase2 ? 7 : 5;
                        Vector3 basePos = weaponMuzzle != null ? weaponMuzzle.position : (transform.position + transform.forward * 3.5f - Vector3.up);
                        Vector3 toPlayer = (playerHeli.transform.position - basePos).normalized;
                        float spreadStep = 11.5f;
                        float startAngle = -(count - 1) * 0.5f * spreadStep;

                        for (int i = 0; i < count; i++)
                        {
                            float yawOffset = startAngle + i * spreadStep;
                            Vector3 spreadDir = Quaternion.AngleAxis(yawOffset, Vector3.up) * toPlayer;
                            SpawnMissile(basePos, spreadDir, 28f, missileSpd - 4f, spreadDir, 0.38f, homingTurn * 0.65f, 14f);
                        }
                        yield return new WaitForSeconds(0.45f);
                        break;
                    }
                case 2: // 상공 곡사 급강하 유도 미사일
                    {
                        int count = isPhase2 ? 3 : 2;
                        for (int i = 0; i < count; i++)
                        {
                            if (IsDead || playerHeli == null) break;
                            Vector3 podPos = GetMissilePodPosition(i % 2 == 0);
                            Vector3 toPlayer = (playerHeli.transform.position - podPos).normalized;
                            Vector3 upArcDir = (toPlayer * 0.42f + Vector3.up * 0.92f).normalized;
                            SpawnMissile(podPos, upArcDir, 38f, missileSpd + 4f, upArcDir, 0.72f, homingTurn * 1.08f, 9f);
                            yield return new WaitForSeconds(0.36f);
                        }
                        break;
                    }
                case 3: // 포위 협공 유도 미사일 폭풍 (2페이즈 필살기!)
                    {
                        Vector3 leftPos = GetMissilePodPosition(true);
                        Vector3 rightPos = GetMissilePodPosition(false);
                        Vector3 toPlayer = (playerHeli.transform.position - transform.position).normalized;

                        Vector3 leftWide = (toPlayer * 0.4f - transform.right * 0.85f + Vector3.up * 0.25f).normalized;
                        Vector3 rightWide = (toPlayer * 0.4f + transform.right * 0.85f + Vector3.up * 0.25f).normalized;

                        SpawnMissile(leftPos, leftWide, 34f, missileSpd + 3f, leftWide, 0.62f, homingTurn * 1.12f, 8.5f);
                        SpawnMissile(rightPos, rightWide, 34f, missileSpd + 3f, rightWide, 0.62f, homingTurn * 1.12f, 8.5f);
                        yield return new WaitForSeconds(0.42f);

                        if (!IsDead && playerHeli != null)
                        {
                            Vector3 leftLow = (toPlayer * 0.5f - transform.right * 0.7f - Vector3.up * 0.25f).normalized;
                            Vector3 rightLow = (toPlayer * 0.5f + transform.right * 0.7f - Vector3.up * 0.25f).normalized;
                            SpawnMissile(leftPos, leftLow, 34f, missileSpd + 3f, leftLow, 0.62f, homingTurn * 1.12f, 8.5f);
                            SpawnMissile(rightPos, rightLow, 34f, missileSpd + 3f, rightLow, 0.62f, homingTurn * 1.12f, 8.5f);
                        }
                        break;
                    }
            }

            isFiringPattern = false;
        }

        private Vector3 GetMissilePodPosition(bool left)
        {
            if (left && leftMissilePod != null) return leftMissilePod.position;
            if (!left && rightMissilePod != null) return rightMissilePod.position;
            Vector3 basePos = weaponMuzzle != null ? weaponMuzzle.position : (transform.position + transform.forward * 2.5f - Vector3.up * 0.6f);
            return basePos + (left ? -transform.right : transform.right) * 2.2f;
        }

        private void SpawnMissile(Vector3 pos, Vector3 launchDir, float dmg, float spd, Vector3 arcDir, float arcTime, float turnRate = 68f, float stopDist = 9f)
        {
            HelicopterCombatProjectile proj;
            if (enemyMissilePrefab != null)
            {
                GameObject obj = Instantiate(enemyMissilePrefab, pos, Quaternion.LookRotation(launchDir));
                proj = obj.GetComponent<HelicopterCombatProjectile>() ?? obj.AddComponent<HelicopterCombatProjectile>();
                proj.Launch(launchDir, false, true, dmg, spd, playerHeli.transform, turnRate, arcDir, arcTime);
            }
            else
            {
                proj = HelicopterCombatProjectile.SpawnFallback(pos, launchDir, false, true, dmg, spd, playerHeli.transform, turnRate, arcDir, arcTime);
            }
            proj.ConfigureMissileHoming(turnRate, stopDist, 4.4f);
            HelicopterCombatProjectile.SpawnMuzzleFlash(pos, Quaternion.LookRotation(launchDir), new Color(1f, 0.42f, 0.12f), 1.65f);
            DeliveryService.Woong.Ch4.Ch4SharedAssets.PlayOneShotAt(
                DeliveryService.Woong.Ch4.Ch4SharedAssets.WhooshClip, pos, 0.85f, Random.Range(0.82f, 0.98f), false);
        }

        private IEnumerator FireMinigunBurstRoutine(int shotCount)
        {
            isFiringPattern = true;
            // 기총 소사 중 공격적인 측면 선회 기동 추가
            float strafeSign = Random.value > 0.5f ? 1f : -1f;
            evadeTimer = Mathf.Max(evadeTimer, shotCount * 0.095f);
            evadeOffsetVel = transform.right * (strafeSign * 11.5f);

            for (int i = 0; i < shotCount; i++)
            {
                if (IsDead || playerHeli == null) break;

                Vector3 spawnPos = weaponMuzzle != null ? weaponMuzzle.position : (transform.position + transform.forward * 3f - Vector3.up * 0.8f);
                Vector3 leadPos = playerHeli.transform.position + playerHeli.CurrentVelocity * 0.25f;
                Vector3 aimPos = leadPos + Random.insideUnitSphere * 3.8f;
                Vector3 dir = (aimPos - spawnPos).normalized;

                if (enemyBulletPrefab != null)
                {
                    GameObject obj = Instantiate(enemyBulletPrefab, spawnPos, Quaternion.LookRotation(dir));
                    var proj = obj.GetComponent<HelicopterCombatProjectile>() ?? obj.AddComponent<HelicopterCombatProjectile>();
                    proj.Launch(dir, false, false, 9f, 132f);
                }
                else
                {
                    HelicopterCombatProjectile.SpawnFallback(spawnPos, dir, false, false, 9f, 132f);
                }

                HelicopterCombatProjectile.SpawnMuzzleFlash(spawnPos, Quaternion.LookRotation(dir), new Color(1f, 0.52f, 0.16f), 0.95f);
                if (i % 2 == 0)
                {
                    DeliveryService.Woong.Ch4.Ch4SharedAssets.PlayOneShotAt(
                        DeliveryService.Woong.Ch4.Ch4SharedAssets.ShotgunBlastClip, spawnPos, 0.36f, Random.Range(1.22f, 1.38f), false);
                }

                yield return new WaitForSeconds(0.088f);
            }
            isFiringPattern = false;
        }

        private void UpdateProgressiveDamageSmoke()
        {
            if (GetComponent<DeliveryService.Yun.HelicopterBattleEffects>()) return;
            float hp = HealthRatio;
            if (hp > 0.72f) return;

            bool burning = hp <= phase2HealthRatio;
            float interval = burning ? 0.085f : 0.18f;
            if (Time.time < nextDamageSmokeTime) return;
            nextDamageSmokeTime = Time.time + interval;

            if (sharedSmokeMat == null)
                sharedSmokeMat = DeliveryService.Woong.Ch4.Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(0.16f, 0.16f, 0.18f, 0.82f), "Heli_DmgSmokeMat");
            if (sharedFireMat == null)
                sharedFireMat = DeliveryService.Woong.Ch4.Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.44f, 0.08f, 0.96f), "Heli_DmgFireMat");

            Vector3 tailOrigin = transform.position - transform.forward * 2.2f + Vector3.up * 0.6f + Random.insideUnitSphere * 0.9f;
            SpawnDamagePuff(tailOrigin, sharedSmokeMat, burning ? 1.55f : 1.05f, burning ? 3.8f : 2.6f, 1.0f);
            if (burning)
            {
                SpawnDamagePuff(tailOrigin + Random.insideUnitSphere * 0.5f, sharedFireMat, 0.85f, 1.65f, 0.32f);
            }
        }

        private static void SpawnDamagePuff(Vector3 pos, Material mat, float startSize, float endSize, float life)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Heli_DamagePuff";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * startSize;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            var puff = go.AddComponent<DamagePuffMover>();
            puff.startScale = startSize;
            puff.endScale = endSize;
            puff.duration = life;
        }

        private sealed class DamagePuffMover : MonoBehaviour
        {
            public float startScale = 1f;
            public float endScale = 3f;
            public float duration = 0.8f;
            private float age;

            private void Update()
            {
                age += Time.deltaTime;
                float t = Mathf.Clamp01(age / Mathf.Max(0.05f, duration));
                transform.position += Vector3.up * (3.2f * Time.deltaTime);
                transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, t) * (1f - t * 0.45f);
                if (age >= duration) Destroy(gameObject);
            }
        }

        private void UpdateCrashingIntoOcean()
        {
            transform.Rotate(Vector3.up, 285f * Time.deltaTime, Space.World);
            if (visualBody != null) visualBody.Rotate(new Vector3(42f, 0f, 105f) * Time.deltaTime, Space.Self);

            if (Time.time >= nextCrashExplosionTime)
            {
                nextCrashExplosionTime = Time.time + 0.42f;
                HelicopterCombatProjectile.SpawnExplosionVfx(transform.position + Random.insideUnitSphere * 2.2f, 1.65f, playAudio: true);
            }

            Vector3 crashTarget = oceanZoneCenter != null
                ? new Vector3(oceanZoneCenter.position.x, waterLevelY, oceanZoneCenter.position.z)
                : new Vector3(transform.position.x, waterLevelY, transform.position.z);

            Vector3 horizDir = crashTarget - transform.position;
            horizDir.y = 0f;
            Vector3 fallVel = horizDir.normalized * 18f + Vector3.down * 36f;
            transform.position += fallVel * Time.deltaTime;

            if (transform.position.y <= waterLevelY)
            {
                HelicopterCombatProjectile.SpawnExplosionVfx(transform.position + Vector3.up * 2f, 3.8f, playAudio: true);
                State = AIState.Destroyed;
                onShotDownInOcean?.Invoke();
            }
        }

        private Vector3 ClampInsideDome(Vector3 pos)
        {
            if (domeCenter == null) return pos;
            return ClampInsideZone(pos, domeCenter.position, domeMaxRadius);
        }

        private Vector3 ClampInsideZone(Vector3 pos, Vector3 center, float radius)
        {
            Vector2 offset = new Vector2(pos.x - center.x, pos.z - center.z);
            if (offset.magnitude > radius)
            {
                Vector2 clamped = offset.normalized * radius;
                pos.x = center.x + clamped.x;
                pos.z = center.z + clamped.y;
            }
            return pos;
        }

        private void OnDrawGizmos()
        {
            if (domeCenter != null)
            {
                Gizmos.color = new Color(0.2f, 0.7f, 1f, 0.6f);
                Gizmos.DrawWireSphere(new Vector3(domeCenter.position.x, targetCruiseAltitude, domeCenter.position.z), domeMaxRadius);
            }
            if (phase1Center != null)
            {
                Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
                Gizmos.DrawWireSphere(new Vector3(phase1Center.position.x, targetCruiseAltitude, phase1Center.position.z), phase1Radius);
            }
            if (oceanZoneCenter != null)
            {
                Gizmos.color = new Color(1f, 0.25f, 0.2f, 0.9f);
                Gizmos.DrawWireSphere(new Vector3(oceanZoneCenter.position.x, targetCruiseAltitude, oceanZoneCenter.position.z), oceanZoneRadius);
            }
        }
    }
}