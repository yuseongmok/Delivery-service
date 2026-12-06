using System.Collections.Generic;
using DeliveryService.Woong.Ch4;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeliveryService.Mok
{
    public sealed class HelicopterCombatProjectile : MonoBehaviour
    {
        public static readonly List<HelicopterCombatProjectile> ActiveEnemyMissiles = new List<HelicopterCombatProjectile>();

        private static Material sharedPlayerTracerMat;
        private static Material sharedEnemyTracerMat;
        private static Material sharedMissileMat;
        private static Material sharedTrailMat;
        private static Material sharedBurstMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry()
        {
            ActiveEnemyMissiles.Clear();
            DestroyCachedMaterial(ref sharedPlayerTracerMat);
            DestroyCachedMaterial(ref sharedEnemyTracerMat);
            DestroyCachedMaterial(ref sharedMissileMat);
            DestroyCachedMaterial(ref sharedTrailMat);
            DestroyCachedMaterial(ref sharedBurstMat);
        }

        private static void DestroyCachedMaterial(ref Material mat)
        {
            if (mat != null)
            {
                Destroy(mat);
                mat = null;
            }
        }

        private static Material GetProjectileMaterial(bool byPlayer, bool missile)
        {
            if (missile)
            {
                if (sharedMissileMat == null)
                    sharedMissileMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.26f, 0.12f, 1f), "Heli_MissileMat");
                return sharedMissileMat;
            }

            if (byPlayer)
            {
                if (sharedPlayerTracerMat == null)
                    sharedPlayerTracerMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.92f, 0.25f, 1f), "Heli_PlayerTracerMat");
                return sharedPlayerTracerMat;
            }

            if (sharedEnemyTracerMat == null)
                sharedEnemyTracerMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.48f, 0.10f, 1f), "Heli_EnemyTracerMat");
            return sharedEnemyTracerMat;
        }

        private static Material GetTrailMaterial()
        {
            if (sharedTrailMat == null)
                sharedTrailMat = Ch4SharedAssets.CreateSafeTrailMaterial("Heli_MissileTrailMat");
            return sharedTrailMat;
        }

        private static Material GetBurstMaterial()
        {
            if (sharedBurstMat == null)
                sharedBurstMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.62f, 0.16f, 1f), "Heli_BurstMat");
            return sharedBurstMat;
        }

        public bool isMissile;
        public bool fromPlayer;
        public float speed = 150f;
        public float damage = 14f;
        public float lifeTime = 5.5f;
        public float missileTurnRate = 25f;
        public float hitRadius = 3.2f;
        public float missileInterceptRadius = 3.6f;

        public bool IsDiverted { get; private set; }

        private Transform target;
        private float spawnTime;
        private float bulletHomingRate;
        private Vector3 initialArcDir;
        private float arcDuration;
        private Vector3 divertDir;
        private float divertEndTime;

        public void Launch(
            Vector3 direction,
            bool byPlayer,
            bool missile,
            float dmg,
            float spd,
            Transform homingTarget = null,
            float homingRate = 0f,
            Vector3 arcDir = default,
            float arcTime = 0f)
        {
            fromPlayer = byPlayer;
            isMissile = missile;
            damage = dmg;
            speed = spd;
            target = homingTarget;
            bulletHomingRate = homingRate;
            initialArcDir = arcDir.sqrMagnitude > 0.001f ? arcDir.normalized : Vector3.zero;
            arcDuration = arcTime;
            spawnTime = Time.time;
            IsDiverted = false;

            if (direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(direction.normalized);
            }

            if (!fromPlayer && isMissile && !ActiveEnemyMissiles.Contains(this))
            {
                ActiveEnemyMissiles.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveEnemyMissiles.Remove(this);
        }

        private void OnDestroy()
        {
            ActiveEnemyMissiles.Remove(this);
        }

        /// <summary>
        /// 플레이어 플레어 전개 시 유도 락을 즉시 해제하고 플레어 방향으로 빗나가게 만든다.
        /// </summary>
        public void DivertByFlare(Vector3 decoyWorldPos)
        {
            if (IsDiverted || fromPlayer || !isMissile) return;
            IsDiverted = true;
            target = null;

            Vector3 toDecoy = decoyWorldPos - transform.position;
            if (toDecoy.sqrMagnitude < 1f) toDecoy = -transform.right + Vector3.down * 0.5f;
            divertDir = (toDecoy.normalized + Random.insideUnitSphere * 0.25f).normalized;
            divertEndTime = Time.time + 1.1f;
        }

        /// <summary>
        /// 플레이어 기총 사격에 명중해 공중에서 미사일이 요격·파괴된다.
        /// </summary>
        public void InterceptAndDestroy()
        {
            ActiveEnemyMissiles.Remove(this);
            SpawnInterceptBurst(transform.position);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.ShotgunBlastClip, transform.position, 0.42f, 1.38f, false);
            PlayerHelicopterController.Current?.NotifyMissileIntercepted();
            Destroy(gameObject);
        }

        private void Update()
        {
            float elapsed = Time.time - spawnTime;
            if (elapsed >= lifeTime || (IsDiverted && Time.time >= divertEndTime))
            {
                if (IsDiverted) SpawnInterceptBurst(transform.position);
                Destroy(gameObject);
                return;
            }

            if (isMissile)
            {
                if (IsDiverted)
                {
                    if (divertDir.sqrMagnitude > 0.001f)
                    {
                        Quaternion dRot = Quaternion.LookRotation(divertDir);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, dRot, 185f * Time.deltaTime);
                    }
                }
                else if (elapsed < arcDuration && initialArcDir.sqrMagnitude > 0.001f)
                {
                    Quaternion arcRot = Quaternion.LookRotation(initialArcDir);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, arcRot, 140f * Time.deltaTime);
                }
                else if (target != null && elapsed < arcDuration + 1.55f)
                {
                    Vector3 toTarget = target.position - transform.position;
                    // 22m 이내 종말 구간에서는 유도를 풀어 급선회·고도 변경으로 확실히 회피할 수 있게 한다.
                    if (toTarget.magnitude > 22f)
                    {
                        Quaternion desiredRot = Quaternion.LookRotation(toTarget.normalized);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRot, missileTurnRate * Time.deltaTime);
                    }
                }
            }
            else if (fromPlayer && bulletHomingRate > 0f && target != null && elapsed < 1.6f)
            {
                Vector3 toTarget = (target.position - transform.position).normalized;
                Quaternion desiredRot = Quaternion.LookRotation(toTarget);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRot, bulletHomingRate * Time.deltaTime);
            }

            float step = speed * Time.deltaTime;
            Vector3 startPos = transform.position;
            Vector3 nextPos = startPos + transform.forward * step;

            // 플레이어 기총 탄환이 날아오는 적 미사일을 공중에서 요격·파괴할 수 있도록 선분 거리 판정
            if (fromPlayer && !isMissile && ActiveEnemyMissiles.Count > 0)
            {
                for (int i = ActiveEnemyMissiles.Count - 1; i >= 0; i--)
                {
                    var missile = ActiveEnemyMissiles[i];
                    if (missile == null || missile.IsDiverted) continue;
                    float segDist = DistancePointToSegment(missile.transform.position, startPos, nextPos);
                    if (segDist <= missile.missileInterceptRadius)
                    {
                        missile.InterceptAndDestroy();
                        Destroy(gameObject);
                        return;
                    }
                }
            }

            if (Physics.SphereCast(startPos, isMissile ? 1.0f : 0.65f, transform.forward, out RaycastHit hit, step + 0.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (TryApplyHit(hit.collider))
                {
                    Destroy(gameObject);
                    return;
                }
            }

            if (fromPlayer && EnemyHelicopterAI.Current != null && !EnemyHelicopterAI.Current.IsDead)
            {
                if (Vector3.Distance(nextPos, EnemyHelicopterAI.Current.transform.position) <= hitRadius)
                {
                    EnemyHelicopterAI.Current.TakeDamage(damage, transform.position);
                    PlayerHelicopterController.Current?.NotifyHitConfirmed();
                    Destroy(gameObject);
                    return;
                }
            }
            else if (!fromPlayer && !IsDiverted && PlayerHelicopterController.Current != null && PlayerHelicopterController.Current.IsPiloting)
            {
                float pRadius = isMissile ? 2.9f : 3.0f;
                if (Vector3.Distance(nextPos, PlayerHelicopterController.Current.transform.position) <= pRadius)
                {
                    PlayerHelicopterController.Current.TakeDamage(damage, isMissile);
                    if (isMissile) SpawnInterceptBurst(nextPos);
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position = nextPos;
        }

        private bool TryApplyHit(Collider col)
        {
            if (fromPlayer)
            {
                var enemy = col.GetComponentInParent<EnemyHelicopterAI>();
                if (enemy != null)
                {
                    enemy.TakeDamage(damage, transform.position);
                    PlayerHelicopterController.Current?.NotifyHitConfirmed();
                    return true;
                }
                if (col.GetComponentInParent<PlayerHelicopterController>() != null) return false;
            }
            else
            {
                if (IsDiverted) return !col.isTrigger;
                var playerHeli = col.GetComponentInParent<PlayerHelicopterController>();
                if (playerHeli != null)
                {
                    playerHeli.TakeDamage(damage, isMissile);
                    if (isMissile) SpawnInterceptBurst(transform.position);
                    return true;
                }
                if (col.GetComponentInParent<EnemyHelicopterAI>() != null) return false;
            }

            return !col.isTrigger;
        }

        private static float DistancePointToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
            return Vector3.Distance(p, a + ab * t);
        }

        private static void SpawnInterceptBurst(Vector3 pos)
        {
            var burst = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            burst.name = "Heli_MissileInterceptBurst";
            Destroy(burst.GetComponent<Collider>());
            burst.transform.position = pos;
            burst.transform.localScale = Vector3.one * 1.4f;

            var mr = burst.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Material mat = GetBurstMaterial();
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            burst.AddComponent<MissileBurstFader>();
        }

        private sealed class MissileBurstFader : MonoBehaviour
        {
            private float age;
            private const float Duration = 0.28f;

            private void Update()
            {
                age += Time.deltaTime;
                float t = Mathf.Clamp01(age / Duration);
                transform.localScale = Vector3.one * Mathf.Lerp(1.4f, 5.2f, t);
                if (age >= Duration) Destroy(gameObject);
            }
        }

        public static HelicopterCombatProjectile SpawnFallback(
            Vector3 pos,
            Vector3 dir,
            bool byPlayer,
            bool missile,
            float dmg,
            float spd,
            Transform homingTarget = null,
            float homingRate = 0f,
            Vector3 arcDir = default,
            float arcTime = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(missile ? PrimitiveType.Capsule : PrimitiveType.Cube);
            go.name = missile ? "Heli_Missile" : "Heli_Tracer";
            Destroy(go.GetComponent<Collider>());

            go.transform.position = pos;
            if (dir.sqrMagnitude > 0.001f)
            {
                go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            }
            go.transform.localScale = missile ? new Vector3(0.72f, 0.72f, 2.7f) : new Vector3(0.16f, 0.16f, 3.0f);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Material mat = GetProjectileMaterial(byPlayer, missile);
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            if (missile)
            {
                var trail = go.AddComponent<TrailRenderer>();
                trail.time = 0.85f;
                trail.startWidth = 0.65f;
                trail.endWidth = 0.06f;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                Material tmat = GetTrailMaterial();
                if (tmat != null) trail.sharedMaterial = tmat;
                trail.startColor = new Color(1f, 0.50f, 0.16f, 0.95f);
                trail.endColor = new Color(0.95f, 0.95f, 0.95f, 0f);
            }

            var proj = go.AddComponent<HelicopterCombatProjectile>();
            proj.Launch(dir, byPlayer, missile, dmg, spd, homingTarget, homingRate, arcDir, arcTime);
            return proj;
        }
    }
}