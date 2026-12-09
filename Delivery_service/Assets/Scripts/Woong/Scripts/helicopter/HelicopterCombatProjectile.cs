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
        private static Material sharedEnemyMissileMat;
        private static Material sharedPlayerMissileMat;
        private static Material sharedTrailMat;
        private static Material sharedBurstCoreMat;
        private static Material sharedBurstFireMat;
        private static Material sharedBurstRingMat;
        private static Material sharedSparkMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry()
        {
            ActiveEnemyMissiles.Clear();
            DestroyCachedMaterial(ref sharedPlayerTracerMat);
            DestroyCachedMaterial(ref sharedEnemyTracerMat);
            DestroyCachedMaterial(ref sharedEnemyMissileMat);
            DestroyCachedMaterial(ref sharedPlayerMissileMat);
            DestroyCachedMaterial(ref sharedTrailMat);
            DestroyCachedMaterial(ref sharedBurstCoreMat);
            DestroyCachedMaterial(ref sharedBurstFireMat);
            DestroyCachedMaterial(ref sharedBurstRingMat);
            DestroyCachedMaterial(ref sharedSparkMat);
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
                if (byPlayer)
                {
                    if (sharedPlayerMissileMat == null)
                        sharedPlayerMissileMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(0.28f, 0.92f, 1f, 1f), "Heli_PlayerMissileMat");
                    return sharedPlayerMissileMat;
                }
                if (sharedEnemyMissileMat == null)
                    sharedEnemyMissileMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.22f, 0.10f, 1f), "Heli_EnemyMissileMat");
                return sharedEnemyMissileMat;
            }

            if (byPlayer)
            {
                if (sharedPlayerTracerMat == null)
                    sharedPlayerTracerMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.94f, 0.34f, 1f), "Heli_PlayerTracerMat");
                return sharedPlayerTracerMat;
            }

            if (sharedEnemyTracerMat == null)
                sharedEnemyTracerMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.36f, 0.08f, 1f), "Heli_EnemyTracerMat");
            return sharedEnemyTracerMat;
        }

        private static Material GetTrailMaterial()
        {
            if (sharedTrailMat == null)
                sharedTrailMat = Ch4SharedAssets.CreateSafeTrailMaterial("Heli_MissileTrailMat");
            return sharedTrailMat;
        }

        private static Material GetBurstCoreMaterial()
        {
            if (sharedBurstCoreMat == null)
                sharedBurstCoreMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.97f, 0.78f, 1f), "Heli_BurstCoreMat");
            return sharedBurstCoreMat;
        }

        private static Material GetBurstFireMaterial()
        {
            if (sharedBurstFireMat == null)
                sharedBurstFireMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.44f, 0.08f, 1f), "Heli_BurstFireMat");
            return sharedBurstFireMat;
        }

        private static Material GetBurstRingMaterial()
        {
            if (sharedBurstRingMat == null)
                sharedBurstRingMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.76f, 0.30f, 0.85f), "Heli_BurstRingMat");
            return sharedBurstRingMat;
        }

        private static Material GetSparkMaterial()
        {
            if (sharedSparkMat == null)
                sharedSparkMat = Ch4SharedAssets.CreateSafeUnlitMaterial(new Color(1f, 0.84f, 0.28f, 1f), "Heli_SparkMat");
            return sharedSparkMat;
        }

        public bool isMissile;
        public bool fromPlayer;
        public float speed = 150f;
        public float damage = 14f;
        public float lifeTime = 6.2f;
        public float missileTurnRate = 68f;
        public float missileHomingStopDist = 9f;
        public float missileMaxHomingDuration = 4.2f;
        public float hitRadius = 3.8f;
        public float missileInterceptRadius = 4.2f;

        public bool IsDiverted { get; private set; }
        public bool IsHighTracking { get; private set; }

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

            if (byPlayer && missile)
            {
                missileTurnRate = homingRate > 1f ? homingRate : 135f;
                missileHomingStopDist = 0f;
                missileMaxHomingDuration = 5.5f;
                hitRadius = 6.5f;
                lifeTime = 6.8f;
                IsHighTracking = true;
            }
            else if (!byPlayer && missile)
            {
                if (homingRate > 1f) missileTurnRate = homingRate;
                IsHighTracking = missileTurnRate >= 52f;
                lifeTime = 6.5f;
            }

            if (direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(direction.normalized);
            }

            if (!fromPlayer && isMissile && !ActiveEnemyMissiles.Contains(this))
            {
                ActiveEnemyMissiles.Add(this);
            }
        }

        public void ConfigureMissileHoming(float turnDegPerSec, float stopDist, float maxHomingSeconds)
        {
            missileTurnRate = Mathf.Max(10f, turnDegPerSec);
            missileHomingStopDist = Mathf.Max(0f, stopDist);
            missileMaxHomingDuration = Mathf.Max(0.5f, maxHomingSeconds);
            IsHighTracking = missileTurnRate >= 52f;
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
        /// 플레이어 플레어 전개 시 유도 락을 즉시 해제하고 플레어 방향으로 빗나가 공중 자폭하게 만든다.
        /// </summary>
        public void DivertByFlare(Vector3 decoyWorldPos)
        {
            if (IsDiverted || fromPlayer || !isMissile) return;
            IsDiverted = true;
            target = null;

            Vector3 toDecoy = decoyWorldPos - transform.position;
            if (toDecoy.sqrMagnitude < 1f) toDecoy = -transform.right + Vector3.down * 0.5f;
            divertDir = (toDecoy.normalized + Random.insideUnitSphere * 0.28f).normalized;
            divertEndTime = Time.time + Random.Range(0.72f, 1.18f);
        }

        /// <summary>
        /// 플레이어 기총 사격에 명중해 공중에서 미사일이 요격·파괴된다.
        /// </summary>
        public void InterceptAndDestroy()
        {
            ActiveEnemyMissiles.Remove(this);
            SpawnExplosionVfx(transform.position, 1.15f, playAudio: true);
            PlayerHelicopterController.Current?.NotifyMissileIntercepted();
            Destroy(gameObject);
        }

        private void Update()
        {
            float elapsed = Time.time - spawnTime;
            if (elapsed >= lifeTime || (IsDiverted && Time.time >= divertEndTime))
            {
                if (IsDiverted) SpawnExplosionVfx(transform.position, 1.25f, playAudio: true);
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
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, dRot, 210f * Time.deltaTime);
                    }
                }
                else if (elapsed < arcDuration && initialArcDir.sqrMagnitude > 0.001f)
                {
                    Quaternion arcRot = Quaternion.LookRotation(initialArcDir);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, arcRot, 160f * Time.deltaTime);
                }
                else if (target != null && elapsed < arcDuration + missileMaxHomingDuration)
                {
                    Vector3 toTarget = target.position - transform.position;
                    float distToTarget = toTarget.magnitude;
                    if (distToTarget > missileHomingStopDist && distToTarget > 0.1f)
                    {
                        // 리드 예측 유도로 고속 비행 중인 목표도 매끄럽게 추적
                        Vector3 leadPos = target.position;
                        if (fromPlayer && EnemyHelicopterAI.Current != null)
                        {
                            float tti = Mathf.Clamp(distToTarget / Mathf.Max(30f, speed), 0f, 0.65f);
                            leadPos += EnemyHelicopterAI.Current.CurrentVelocity * (tti * 0.55f);
                        }
                        Vector3 aimVec = leadPos - transform.position;
                        if (aimVec.sqrMagnitude > 0.01f)
                        {
                            Quaternion desiredRot = Quaternion.LookRotation(aimVec.normalized);
                            transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRot, missileTurnRate * Time.deltaTime);
                        }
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

            if (Physics.SphereCast(startPos, isMissile ? 1.15f : 0.65f, transform.forward, out RaycastHit hit, step + 0.65f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (TryApplyHit(hit.collider, hit.point))
                {
                    Destroy(gameObject);
                    return;
                }
            }

            if (fromPlayer && EnemyHelicopterAI.Current != null && !EnemyHelicopterAI.Current.IsDead)
            {
                float d = DistancePointToSegment(EnemyHelicopterAI.Current.transform.position, startPos, nextPos);
                if (d <= hitRadius)
                {
                    OnHitEnemy(EnemyHelicopterAI.Current, nextPos);
                    Destroy(gameObject);
                    return;
                }
            }
            else if (!fromPlayer && !IsDiverted && PlayerHelicopterController.Current != null && PlayerHelicopterController.Current.IsPiloting)
            {
                float pRadius = isMissile ? 3.4f : 3.0f;
                float d = DistancePointToSegment(PlayerHelicopterController.Current.transform.position, startPos, nextPos);
                if (d <= pRadius)
                {
                    PlayerHelicopterController.Current.TakeDamage(damage, isMissile);
                    if (isMissile) SpawnExplosionVfx(nextPos, 1.45f, playAudio: true);
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position = nextPos;
        }

        private void OnHitEnemy(EnemyHelicopterAI enemy, Vector3 hitPos)
        {
            enemy.TakeDamage(damage, hitPos, isMissile);
            PlayerHelicopterController.Current?.NotifyHitConfirmed(isMissile);
            if (isMissile)
            {
                SpawnExplosionVfx(hitPos, 2.25f, playAudio: true);
            }
            else
            {
                SpawnHitSpark(hitPos, 0.9f);
            }
        }

        private bool TryApplyHit(Collider col, Vector3 hitPoint)
        {
            if (fromPlayer)
            {
                var enemy = col.GetComponentInParent<EnemyHelicopterAI>();
                if (enemy != null)
                {
                    OnHitEnemy(enemy, hitPoint);
                    return true;
                }
                if (col.GetComponentInParent<PlayerHelicopterController>() != null) return false;
            }
            else
            {
                if (IsDiverted)
                {
                    if (!col.isTrigger) SpawnExplosionVfx(hitPoint, 1.1f, playAudio: false);
                    return !col.isTrigger;
                }
                var playerHeli = col.GetComponentInParent<PlayerHelicopterController>();
                if (playerHeli != null)
                {
                    playerHeli.TakeDamage(damage, isMissile);
                    if (isMissile) SpawnExplosionVfx(hitPoint, 1.45f, playAudio: true);
                    return true;
                }
                if (col.GetComponentInParent<EnemyHelicopterAI>() != null) return false;
            }

            if (!col.isTrigger && isMissile)
            {
                SpawnExplosionVfx(hitPoint, 1.2f, playAudio: true);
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

        /// <summary>
        /// 다층 화염구 + 중심 섬광 + 충격파 링 + 비산 스파크 파편으로 구성된 임팩트 있는 공중 폭발 연출.
        /// </summary>
        public static void SpawnExplosionVfx(Vector3 pos, float scale = 1.6f, bool playAudio = true)
        {
            var root = new GameObject("Heli_ExplosionVfx");
            root.transform.position = pos;

            // 1) 중심 백열 섬광
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.transform.SetParent(root.transform, false);
            Destroy(core.GetComponent<Collider>());
            ConfigureUnlitRenderer(core, GetBurstCoreMaterial());

            // 2) 외곽 주황 화염구
            var fire = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fire.transform.SetParent(root.transform, false);
            Destroy(fire.GetComponent<Collider>());
            ConfigureUnlitRenderer(fire, GetBurstFireMaterial());

            // 3) 수평 팽창 충격파 디스크
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(root.transform, false);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.localRotation = Quaternion.Euler(Random.Range(-22f, 22f), Random.Range(0f, 360f), Random.Range(-22f, 22f));
            ConfigureUnlitRenderer(ring, GetBurstRingMaterial());

            var anim = root.AddComponent<ExplosionVfxAnimator>();
            anim.core = core.transform;
            anim.fire = fire.transform;
            anim.ring = ring.transform;
            anim.baseScale = Mathf.Max(0.6f, scale);

            // 4) 사방으로 튀는 불꽃 파편
            int sparkCount = Mathf.Clamp(Mathf.RoundToInt(6 * scale), 5, 11);
            Material sparkMat = GetSparkMaterial();
            for (int i = 0; i < sparkCount; i++)
            {
                var sp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sp.name = "Heli_ExplosionSpark";
                Destroy(sp.GetComponent<Collider>());
                sp.transform.position = pos + Random.insideUnitSphere * (0.9f * scale);
                sp.transform.localScale = new Vector3(0.24f, 0.24f, 1.35f) * Mathf.Clamp(scale * 0.7f, 0.7f, 1.5f);
                ConfigureUnlitRenderer(sp, sparkMat);

                var mover = sp.AddComponent<SparkParticleMover>();
                Vector3 dir = Random.onUnitSphere;
                mover.velocity = dir * Random.Range(18f, 38f) * Mathf.Clamp(scale * 0.75f, 0.8f, 1.6f);
                mover.life = Random.Range(0.32f, 0.58f);
            }

            if (playAudio)
            {
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.GroundSlamClip, pos, Mathf.Clamp01(0.65f * scale * 0.6f), Random.Range(0.84f, 1.06f), false);
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.ShotgunBlastClip, pos, Mathf.Clamp01(0.50f * scale * 0.55f), Random.Range(0.76f, 0.96f), false);
            }

            // 플레이어 헬기가 폭발 근처라면 박진감 있는 카메라 충격 전달
            if (PlayerHelicopterController.Current != null)
            {
                float dist = Vector3.Distance(PlayerHelicopterController.Current.transform.position, pos);
                if (dist < 180f)
                {
                    float shake = Mathf.Lerp(0.62f * scale, 0.08f, dist / 180f);
                    PlayerHelicopterController.Current.AddCameraShake(shake);
                }
            }
        }

        public static void SpawnHitSpark(Vector3 pos, float scale = 1f)
        {
            var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sp.name = "Heli_HitSpark";
            Destroy(sp.GetComponent<Collider>());
            sp.transform.position = pos;
            sp.transform.localScale = Vector3.one * (0.65f * scale);
            ConfigureUnlitRenderer(sp, GetSparkMaterial());

            var fade = sp.AddComponent<QuickScaleFade>();
            fade.startScale = 0.65f * scale;
            fade.endScale = 2.4f * scale;
            fade.duration = 0.14f;
        }

        public static void SpawnMuzzleFlash(Vector3 pos, Quaternion rot, Color color, float scale = 1f)
        {
            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "Heli_MuzzleFlash";
            Destroy(flash.GetComponent<Collider>());
            flash.transform.SetPositionAndRotation(pos, rot);
            flash.transform.localScale = new Vector3(0.45f, 0.45f, 1.15f) * scale;
            ConfigureUnlitRenderer(flash, GetBurstCoreMaterial());

            var fade = flash.AddComponent<QuickScaleFade>();
            fade.startScale = 0.75f * scale;
            fade.endScale = 0.12f * scale;
            fade.duration = 0.055f;
        }

        private static void ConfigureUnlitRenderer(GameObject go, Material mat)
        {
            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) return;
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private sealed class ExplosionVfxAnimator : MonoBehaviour
        {
            public Transform core;
            public Transform fire;
            public Transform ring;
            public float baseScale = 1.6f;
            private float age;
            private const float Duration = 0.48f;

            private void Update()
            {
                age += Time.deltaTime;
                float t = Mathf.Clamp01(age / Duration);

                if (core != null)
                {
                    float coreT = Mathf.Clamp01(age / 0.18f);
                    float s = Mathf.Lerp(1.6f, 0.05f, coreT) * baseScale;
                    core.localScale = Vector3.one * s;
                    core.gameObject.SetActive(coreT < 1f);
                }
                if (fire != null)
                {
                    float grow = Mathf.Sin(t * Mathf.PI);
                    float s = Mathf.Lerp(1.1f, 4.6f, Mathf.Pow(t, 0.55f)) * baseScale * Mathf.Max(0.15f, grow);
                    fire.localScale = Vector3.one * s;
                }
                if (ring != null)
                {
                    float r = Mathf.Lerp(1.4f, 8.8f, Mathf.Pow(t, 0.48f)) * baseScale;
                    float h = Mathf.Lerp(0.32f, 0.02f, t) * baseScale;
                    ring.localScale = new Vector3(r, h, r);
                }

                if (age >= Duration) Destroy(gameObject);
            }
        }

        private sealed class SparkParticleMover : MonoBehaviour
        {
            public Vector3 velocity;
            public float life = 0.45f;
            private float age;

            private void Update()
            {
                age += Time.deltaTime;
                velocity += Vector3.down * (14f * Time.deltaTime);
                transform.position += velocity * Time.deltaTime;
                if (velocity.sqrMagnitude > 0.1f)
                {
                    transform.rotation = Quaternion.LookRotation(velocity.normalized);
                }
                float remain = Mathf.Clamp01(1f - age / Mathf.Max(0.05f, life));
                transform.localScale *= Mathf.Lerp(0.94f, 1f, remain);
                if (age >= life) Destroy(gameObject);
            }
        }

        private sealed class QuickScaleFade : MonoBehaviour
        {
            public float startScale = 0.8f;
            public float endScale = 2.0f;
            public float duration = 0.14f;
            private float age;

            private void Update()
            {
                age += Time.deltaTime;
                float t = Mathf.Clamp01(age / Mathf.Max(0.02f, duration));
                transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, t);
                if (age >= duration) Destroy(gameObject);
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
            go.name = missile ? (byPlayer ? "Heli_PlayerMissile" : "Heli_EnemyMissile") : "Heli_Tracer";
            Destroy(go.GetComponent<Collider>());

            go.transform.position = pos;
            if (dir.sqrMagnitude > 0.001f)
            {
                go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            }
            go.transform.localScale = missile
                ? (byPlayer ? new Vector3(0.68f, 0.68f, 2.95f) : new Vector3(0.76f, 0.76f, 2.85f))
                : (byPlayer ? new Vector3(0.20f, 0.20f, 4.2f) : new Vector3(0.22f, 0.22f, 3.8f));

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
                trail.time = byPlayer ? 1.15f : 1.05f;
                trail.startWidth = byPlayer ? 0.75f : 0.80f;
                trail.endWidth = 0.08f;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                Material tmat = GetTrailMaterial();
                if (tmat != null) trail.sharedMaterial = tmat;
                trail.startColor = byPlayer
                    ? new Color(0.32f, 0.94f, 1f, 0.96f)
                    : new Color(1f, 0.36f, 0.10f, 0.96f);
                trail.endColor = byPlayer
                    ? new Color(0.95f, 0.98f, 1f, 0f)
                    : new Color(0.75f, 0.72f, 0.70f, 0f);
            }

            var proj = go.AddComponent<HelicopterCombatProjectile>();
            proj.Launch(dir, byPlayer, missile, dmg, spd, homingTarget, homingRate, arcDir, arcTime);
            return proj;
        }
    }
}