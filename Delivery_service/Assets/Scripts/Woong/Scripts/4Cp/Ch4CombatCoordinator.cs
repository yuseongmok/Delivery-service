using System.Collections.Generic;
using UnityEngine;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 각 전투 파트별 적/중간보스 활성화, 생존 수 집계, 동시 사격 상한(페이싱), 엄폐물 배정을 담당한다.
    /// </summary>
    public sealed partial class Ch4CombatCoordinator : MonoBehaviour
    {
        public static Ch4CombatCoordinator Instance { get; private set; }

        [Header("전투 페이싱 (동시 사격 제한)")]
        [Tooltip("한 번에 집중 사격할 수 있는 최대 적 수 (엄폐·돌파 여유 보장)")]
        [Min(1)] public int maxSimultaneousShooters = 3;
        [Tooltip("적 전체 사격 간 최소 간격(초)")]
        [Min(0.05f)] public float minGlobalShotInterval = 0.28f;

        private readonly List<Ch4EnemyUnit> allUnits = new List<Ch4EnemyUnit>();
        private readonly HashSet<Ch4EnemyUnit> activeShooters = new HashSet<Ch4EnemyUnit>();
        private Ch4MidBossAI midBoss;
        private float lastGlobalShotTime = -10f;

        public Ch4MidBossAI MidBoss => midBoss;
        public IReadOnlyList<Ch4EnemyUnit> AllUnits => allUnits;
        public Transform PlayerTransform { get; private set; }
        public Ch4PlayerVitality PlayerVitality { get; private set; }
        public Ch4PlayerMotor PlayerMotor { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void BindPlayer(Transform playerRoot)
        {
            PlayerTransform = playerRoot;
            PlayerVitality = playerRoot != null ? playerRoot.GetComponent<Ch4PlayerVitality>() : null;
            PlayerMotor = playerRoot != null ? playerRoot.GetComponent<Ch4PlayerMotor>() : null;
        }

        public void DiscoverSceneUnits()
        {
            allUnits.Clear();
            activeShooters.Clear();

            var found = FindObjectsByType<Ch4EnemyUnit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var u in found)
            {
                if (u != null) allUnits.Add(u);
            }

            midBoss = FindFirstObjectByType<Ch4MidBossAI>(FindObjectsInactive.Include);
        }

        public void RegisterUnit(Ch4EnemyUnit unit)
        {
            if (unit != null && !allUnits.Contains(unit))
            {
                allUnits.Add(unit);
            }
        }

        public List<Ch4EnemyUnit> GetUnitsInPart(Ch4CombatPart part)
        {
            var result = new List<Ch4EnemyUnit>();
            for (int i = 0; i < allUnits.Count; i++)
            {
                var u = allUnits[i];
                if (u != null && u.combatPart == part) result.Add(u);
            }
            return result;
        }

        public void SetPartStandby(Ch4CombatPart part, bool visible)
        {
            var units = GetUnitsInPart(part);
            foreach (var u in units)
            {
                u.gameObject.SetActive(visible);
                u.SetCombatActive(false);
            }

            if (part == Ch4CombatPart.Part3 && midBoss != null)
            {
                midBoss.gameObject.SetActive(visible);
                midBoss.SetCombatActive(false);
            }
        }

        public void ActivatePart(Ch4CombatPart part)
        {
            var units = GetUnitsInPart(part);
            foreach (var u in units)
            {
                u.gameObject.SetActive(true);
                u.SetCombatActive(true);
            }

            if (part == Ch4CombatPart.Part3 && midBoss != null)
            {
                midBoss.gameObject.SetActive(true);
                midBoss.SetCombatActive(true);
            }
        }

        public void ResetPartForCheckpoint(Ch4CombatPart part)
        {
            activeShooters.Clear();
            var units = GetUnitsInPart(part);
            foreach (var u in units)
            {
                u.gameObject.SetActive(true);
                u.ResetUnitToInitialState();
                u.SetCombatActive(true);
            }

            if (part == Ch4CombatPart.Part3 && midBoss != null)
            {
                midBoss.gameObject.SetActive(true);
                midBoss.ResetBossToInitialState();
                midBoss.SetCombatActive(true);
            }
        }

        public int GetAliveCount(Ch4CombatPart part, bool includeMidBoss = true)
        {
            int count = 0;
            for (int i = 0; i < allUnits.Count; i++)
            {
                var u = allUnits[i];
                if (u != null && u.combatPart == part && u.IsAlive) count++;
            }

            if (includeMidBoss && part == Ch4CombatPart.Part3 && midBoss != null && midBoss.IsAlive)
            {
                count++;
            }

            return count;
        }

        /// <summary>
        /// 지정한 전투 파트의 생존 적을 모두 처치 처리한다 (전투 스킵용).
        /// </summary>
        public int ForceEliminatePart(Ch4CombatPart part, bool includeMidBoss = true)
        {
            int eliminated = 0;
            var units = GetUnitsInPart(part);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u != null && u.IsAlive)
                {
                    u.ForceEliminateImmediate();
                    eliminated++;
                }
            }

            if (includeMidBoss && part == Ch4CombatPart.Part3 && midBoss != null && midBoss.IsAlive)
            {
                midBoss.ForceEliminateImmediate();
                eliminated++;
            }

            return eliminated;
        }

        public bool RequestShotPermission(Ch4EnemyUnit unit)
        {
            if (unit == null) return false;
            activeShooters.RemoveWhere(u => u == null || !u.IsAlive);

            // 이미 사격 슬롯을 확보한 적의 연속 점사(예: 라이플 빠른 연사)는 글로벌 간격에 막히지 않도록 허용한다.
            if (activeShooters.Contains(unit)) return true;

            if (Time.time - lastGlobalShotTime < minGlobalShotInterval) return false;
            if (activeShooters.Count >= maxSimultaneousShooters) return false;

            activeShooters.Add(unit);
            lastGlobalShotTime = Time.time;
            return true;
        }

        public void ReleaseShotSlot(Ch4EnemyUnit unit)
        {
            if (unit != null) activeShooters.Remove(unit);
        }

        public Ch4CoverObject FindBestCoverFor(Ch4EnemyUnit unit, Vector3 threatPos, float maxSearchRadius = 18f)
        {
            Ch4CoverObject best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < Ch4CoverObject.All.Count; i++)
            {
                var cov = Ch4CoverObject.All[i];
                if (cov == null || !cov.allowEnemyCover || cov.IsReservedByOther(unit)) continue;

                Vector3 hidePos = cov.GetCoverPositionOpposite(threatPos);
                float distToEnemy = Vector3.Distance(unit.transform.position, hidePos);
                if (distToEnemy > maxSearchRadius) continue;

                float distToPlayer = Vector3.Distance(hidePos, threatPos);
                if (distToPlayer < 4.5f || distToPlayer > unit.EffectiveCombatRange * 1.15f) continue;

                float rangeDiff = Mathf.Abs(distToPlayer - unit.EffectiveCombatRange * 0.72f);
                float score = distToEnemy * 0.7f + rangeDiff * 0.5f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = cov;
                }
            }

            return best;
        }

        public Vector3 GetPlayerAimPoint()
        {
            if (PlayerMotor != null && PlayerMotor.PlayerCamera != null)
            {
                return PlayerMotor.PlayerCamera.transform.position - Vector3.up * 0.18f;
            }
            if (PlayerTransform != null)
            {
                return PlayerTransform.position + Vector3.up * 1.25f;
            }
            return Vector3.zero;
        }
    }
}

