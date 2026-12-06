using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 중간 보스(박진웅의 오른팔) 스킬 전용 절차적 3D VFX 유틸리티.
    /// - URP 투명 가산(Additive) / 알파 블렌드 양면(Double-Sided) 머티리얼 및 초승달 검기·원형 베기 메쉬를 런타임 생성한다.
    /// - 모든 생성 메쉬/머티리얼은 컴포넌트 파괴 시 누수 없이 정리한다.
    /// </summary>
    internal static class Ch4BossVfxUtil
    {
        public static Material CreateGlowingMaterial(Color color, bool additive = true)
        {
            Shader shader = Ch4SharedAssets.FindSafeUnlitShader();
            if (shader == null) return null;
            var mat = new Material(shader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 65;
            SetMaterialColor(mat, color);
            return mat;
        }

        public static void SetMaterialColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        /// <summary>
        /// +Z 방향으로 볼록하게 휘어진 날카로운 3D 초승달 검기(Crescent Blade) 메쉬를 생성한다.
        /// 상/하 능선을 가진 다이아몬드 단면으로 정면·측면 어디서 봐도 뚜렷한 입체감을 유지한다.
        /// </summary>
        public static Mesh BuildCrescentBladeMesh(float radius, float maxWidth, float maxThickness, float arcDegrees = 128f, int segments = 22)
        {
            int seg = Mathf.Max(6, segments);
            var verts = new Vector3[(seg + 1) * 4];
            var tris = new List<int>(seg * 24);

            float halfRad = arcDegrees * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float angle = Mathf.Lerp(-halfRad, halfRad, u);
                // 양 끝은 날카롭게 0으로 수렴, 중앙은 두툼하게 볼록
                float taper = Mathf.Sin(u * Mathf.PI);
                float w = maxWidth * (0.08f + 0.92f * taper);
                float th = maxThickness * taper;

                float sinA = Mathf.Sin(angle);
                float cosA = Mathf.Cos(angle);
                Vector3 radial = new Vector3(sinA, 0f, cosA);

                float outerR = radius;
                float innerR = Mathf.Max(0.05f, radius - w);
                float midR = Mathf.Lerp(innerR, outerR, 0.58f);

                // 중심을 약간 뒤로 당겨 호의 중앙(+Z)이 원점 근처에 오도록 정렬
                Vector3 centerShift = new Vector3(0f, 0f, -radius * 0.62f);

                int idx = i * 4;
                verts[idx + 0] = radial * outerR + centerShift;                        // 날 끝 (앞쪽)
                verts[idx + 1] = radial * midR + Vector3.up * th + centerShift;        // 상단 능선
                verts[idx + 2] = radial * innerR + centerShift;                        // 뒷날
                verts[idx + 3] = radial * midR - Vector3.up * th + centerShift;        // 하단 능선

                if (i < seg)
                {
                    int next = (i + 1) * 4;
                    for (int k = 0; k < 4; k++)
                    {
                        int k2 = (k + 1) % 4;
                        tris.Add(idx + k);
                        tris.Add(next + k);
                        tris.Add(next + k2);
                        tris.Add(idx + k);
                        tris.Add(next + k2);
                        tris.Add(idx + k2);
                    }
                }
            }

            var mesh = new Mesh { name = "Ch4_CrescentBladeMesh" };
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 평면(XZ) 상의 원형 또는 부채꼴 검기 궤적(Slash Ring / Arc) 메쉬를 생성한다.
        /// </summary>
        public static Mesh BuildSlashRingMesh(float innerRadius, float outerRadius, float arcDegrees = 360f, int segments = 32)
        {
            int seg = Mathf.Max(8, segments);
            bool fullCircle = arcDegrees >= 359f;
            var verts = new Vector3[(seg + 1) * 2];
            var tris = new int[seg * 6];

            float halfRad = arcDegrees * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float angle = Mathf.Lerp(-halfRad, halfRad, u);
                float sinA = Mathf.Sin(angle);
                float cosA = Mathf.Cos(angle);

                float taper = fullCircle ? 1f : Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.65f);
                float rIn = Mathf.Lerp(outerRadius, innerRadius, taper);
                float rOut = outerRadius;

                verts[i * 2 + 0] = new Vector3(sinA * rIn, 0f, cosA * rIn);
                verts[i * 2 + 1] = new Vector3(sinA * rOut, 0f, cosA * rOut);

                if (i < seg)
                {
                    int t = i * 6;
                    int v = i * 2;
                    tris[t + 0] = v + 0;
                    tris[t + 1] = v + 1;
                    tris[t + 2] = v + 3;
                    tris[t + 3] = v + 0;
                    tris[t + 4] = v + 3;
                    tris[t + 5] = v + 2;
                }
            }

            var mesh = new Mesh { name = "Ch4_SlashRingMesh" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// 야구방망이 휘두르기로 날리는 원거리 초승달 검기(Sword-Qi) 투사체.
    /// - 2중 발광 메쉬(화이트 코어 + 컬러 오라) + 벽 차폐 충돌 + 플레이어 피격 판정.
    /// </summary>
    public sealed class Ch4SwordQiProjectile : MonoBehaviour
    {
        private Transform ownerRoot;
        private Vector3 moveDir;
        private float speed;
        private float maxDistance;
        private float traveled;
        private float hitRadius;
        private int damage;
        private float punchIntensity;
        private Color mainColor;
        private float nextTrailTime;
        private bool hitTriggered;

        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Material> ownedMaterials = new List<Material>();

        public static Ch4SwordQiProjectile Spawn(
            Transform owner,
            Vector3 origin,
            Vector3 direction,
            float speed,
            float maxDistance,
            int damage,
            Color auraColor,
            float scale = 1.0f,
            float slashRollDegrees = 0f,
            float hitRadius = 1.15f,
            float punchIntensity = 2.0f)
        {
            Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            var go = new GameObject("Ch4_SwordQiProjectile");
            go.transform.position = origin;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, slashRollDegrees);

            var proj = go.AddComponent<Ch4SwordQiProjectile>();
            proj.ownerRoot = owner;
            proj.moveDir = dir;
            proj.speed = Mathf.Max(6f, speed);
            proj.maxDistance = Mathf.Max(4f, maxDistance);
            proj.damage = Mathf.Max(1, damage);
            proj.hitRadius = Mathf.Max(0.45f, hitRadius);
            proj.punchIntensity = punchIntensity;
            proj.mainColor = auraColor;
            proj.BuildVisuals(scale, auraColor);
            return proj;
        }

        private void BuildVisuals(float scale, Color auraColor)
        {
            // 1) 선명한 백색 중심 날
            Mesh coreMesh = Ch4BossVfxUtil.BuildCrescentBladeMesh(1.35f * scale, 0.34f * scale, 0.06f * scale, 126f, 20);
            Material coreMat = Ch4BossVfxUtil.CreateGlowingMaterial(Color.Lerp(auraColor, Color.white, 0.72f), true);
            ownedMeshes.Add(coreMesh);
            ownedMaterials.Add(coreMat);
            CreateLayer("CoreBlade", coreMesh, coreMat);

            // 2) 넓게 퍼지는 컬러 검기 오라
            Mesh auraMesh = Ch4BossVfxUtil.BuildCrescentBladeMesh(1.52f * scale, 0.62f * scale, 0.14f * scale, 136f, 20);
            Color outer = new Color(auraColor.r, auraColor.g, auraColor.b, 0.58f);
            Material auraMat = Ch4BossVfxUtil.CreateGlowingMaterial(outer, true);
            ownedMeshes.Add(auraMesh);
            ownedMaterials.Add(auraMat);
            CreateLayer("AuraBlade", auraMesh, auraMat);
        }

        private void CreateLayer(string name, Mesh mesh, Material mat)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var mf = child.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = child.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            float step = speed * dt;

            // 벽·기둥 등 고체 장애물에 닿으면 관통하지 않고 소멸 폭발
            if (Physics.SphereCast(transform.position, 0.24f, moveDir, out RaycastHit wallHit, step + 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                bool isSelf = ownerRoot != null && wallHit.transform.IsChildOf(ownerRoot);
                var playerTf = Ch4CombatCoordinator.Instance?.PlayerTransform;
                bool isPlayer = playerTf != null && wallHit.transform.IsChildOf(playerTf);

                if (isPlayer)
                {
                    ApplyPlayerHit();
                    Destroy(gameObject);
                    return;
                }

                if (!isSelf && wallHit.collider.GetComponentInParent<Ch4EnemyUnit>() == null && wallHit.collider.GetComponentInParent<Ch4MidBossAI>() == null)
                {
                    Ch4SlashArcBurst.Spawn360Ring(wallHit.point + wallHit.normal * 0.08f, 0.25f, 1.15f, mainColor, 0.22f, 260f, 1.45f);
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position += moveDir * step;
            traveled += step;

            // 플레이어 근접 피격 검사 (몸통 중심 기준, 좌우 이동·슬라이드로 공정하게 회피 가능하도록 판정 보정)
            var coord = Ch4CombatCoordinator.Instance;
            if (!hitTriggered && coord != null && coord.PlayerTransform != null)
            {
                bool sliding = coord.PlayerMotor != null && coord.PlayerMotor.IsSliding;
                float effectiveRadius = sliding ? hitRadius * 0.65f : hitRadius;
                Vector3 playerCenter = coord.PlayerTransform.position + Vector3.up * (sliding ? 0.55f : 1.05f);
                if (Vector3.Distance(transform.position, playerCenter) <= effectiveRadius)
                {
                    ApplyPlayerHit();
                    Destroy(gameObject);
                    return;
                }
            }

            // 비행 중 잔상 스파크 링 주기 생성
            if (Time.time >= nextTrailTime)
            {
                nextTrailTime = Time.time + 0.065f;
                Ch4SlashArcBurst.SpawnSlashArc(
                    transform.position,
                    transform.rotation,
                    0.45f,
                    1.05f,
                    115f,
                    new Color(mainColor.r, mainColor.g, mainColor.b, 0.42f),
                    0.16f,
                    0f,
                    0.85f);
            }

            if (traveled >= maxDistance)
            {
                Destroy(gameObject);
            }
        }

        private void ApplyPlayerHit()
        {
            if (hitTriggered) return;
            hitTriggered = true;

            var coord = Ch4CombatCoordinator.Instance;
            if (coord != null)
            {
                coord.PlayerVitality?.ReceiveDamage(damage, moveDir, false);
                coord.PlayerMotor?.AddHitPunch(punchIntensity);
            }

            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.SwordQiSlashClip, transform.position, 0.72f, 1.25f);
            Ch4SlashArcBurst.Spawn360Ring(transform.position, 0.3f, 1.55f, mainColor, 0.24f, 420f, 1.6f);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedMeshes.Count; i++)
            {
                if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
            }
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            }
            ownedMeshes.Clear();
            ownedMaterials.Clear();
        }
    }

    /// <summary>
    /// 단발성 3D 검기 베기 호(환영검무 / 360도 짧은 검기 / 맹룡단공참 궤적 / 충격파 링) 이펙트.
    /// </summary>
    public sealed class Ch4SlashArcBurst : MonoBehaviour
    {
        private Mesh ownedMesh;
        private Material ownedMat;
        private Color baseColor;
        private float duration;
        private float elapsed;
        private float spinDegPerSec;
        private Vector3 startScale;
        private Vector3 endScale;

        public static Ch4SlashArcBurst SpawnSlashArc(
            Vector3 position,
            Quaternion rotation,
            float innerRadius,
            float outerRadius,
            float arcDegrees,
            Color color,
            float duration = 0.24f,
            float spinDegPerSec = 420f,
            float endScaleMultiplier = 1.25f)
        {
            var go = new GameObject("Ch4_SlashArcBurst");
            go.transform.SetPositionAndRotation(position, rotation);

            var fx = go.AddComponent<Ch4SlashArcBurst>();
            fx.ownedMesh = Ch4BossVfxUtil.BuildSlashRingMesh(innerRadius, outerRadius, arcDegrees, arcDegrees >= 359f ? 36 : 22);
            fx.ownedMat = Ch4BossVfxUtil.CreateGlowingMaterial(color, true);
            fx.baseColor = color;
            fx.duration = Mathf.Max(0.06f, duration);
            fx.spinDegPerSec = spinDegPerSec;
            fx.startScale = Vector3.one * 0.82f;
            fx.endScale = Vector3.one * Mathf.Max(0.2f, endScaleMultiplier);
            go.transform.localScale = fx.startScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = fx.ownedMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = fx.ownedMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return fx;
        }

        public static Ch4SlashArcBurst Spawn360Ring(
            Vector3 position,
            float innerRadius,
            float outerRadius,
            Color color,
            float duration = 0.28f,
            float spinDegPerSec = 520f,
            float endScaleMultiplier = 1.35f)
        {
            return SpawnSlashArc(position, Quaternion.identity, innerRadius, outerRadius, 360f, color, duration, spinDegPerSec, endScaleMultiplier);
        }

        /// <summary>
        /// 맹룡단공참 돌진 경로를 따라 공기를 가르는 입체 십자(+) 용의 검기 띠를 생성한다.
        /// </summary>
        public static void SpawnDragonSlashRibbon(Vector3 startPos, Vector3 endPos, Color color, float width = 1.25f, float duration = 0.72f)
        {
            Vector3 delta = endPos - startPos;
            float length = delta.magnitude;
            if (length < 0.3f) return;

            Quaternion baseRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
            SpawnSingleDragonRibbon(startPos, endPos, baseRot * Quaternion.Euler(0f, 0f, 18f), color, width, duration);
            SpawnSingleDragonRibbon(startPos, endPos, baseRot * Quaternion.Euler(0f, 0f, -72f), Color.Lerp(color, Color.white, 0.35f), width * 0.78f, duration * 0.9f);
        }

        private static void SpawnSingleDragonRibbon(Vector3 startPos, Vector3 endPos, Quaternion rot, Color color, float width, float duration)
        {
            float length = Vector3.Distance(startPos, endPos);
            var go = new GameObject("Ch4_DragonSlashRibbon");
            go.transform.position = (startPos + endPos) * 0.5f;
            go.transform.rotation = rot;

            var fx = go.AddComponent<Ch4SlashArcBurst>();
            var mesh = new Mesh { name = "Ch4_DragonRibbonMesh" };
            float halfL = length * 0.5f;
            float halfW = width * 0.5f;
            mesh.vertices = new[]
            {
                new Vector3(-halfW, 0f, -halfL),
                new Vector3( halfW, 0f, -halfL),
                new Vector3( halfW * 0.30f, 0f,  halfL),
                new Vector3(-halfW * 0.30f, 0f,  halfL)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();

            fx.ownedMesh = mesh;
            fx.ownedMat = Ch4BossVfxUtil.CreateGlowingMaterial(color, true);
            fx.baseColor = color;
            fx.duration = Mathf.Max(0.15f, duration);
            fx.spinDegPerSec = 0f;
            fx.startScale = new Vector3(1f, 1f, 1f);
            fx.endScale = new Vector3(0.22f, 1f, 1.05f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = fx.ownedMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - (1f - t) * (1f - t);

            transform.localScale = Vector3.Lerp(startScale, endScale, ease);
            if (Mathf.Abs(spinDegPerSec) > 0.1f)
            {
                transform.Rotate(Vector3.up, spinDegPerSec * Time.deltaTime, Space.Self);
            }

            if (ownedMat != null)
            {
                Color c = baseColor;
                c.a = baseColor.a * (1f - t) * (1f - t);
                Ch4BossVfxUtil.SetMaterialColor(ownedMat, c);
            }

            if (elapsed >= duration)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (ownedMesh != null) Destroy(ownedMesh);
            if (ownedMat != null) Destroy(ownedMat);
        }
    }

    /// <summary>
    /// 도약 지면 강타(Leap Ground Slam) 착지 예정 구역 예고 장판(붉은 외곽 링 + 차오르는 내부 원).
    /// </summary>
    public sealed class Ch4LeapSlamTelegraph : MonoBehaviour
    {
        private Mesh outerMesh;
        private Mesh innerMesh;
        private Material outerMat;
        private Material innerMat;
        private Transform innerFillTf;
        private float duration;
        private float elapsed;

        public static Ch4LeapSlamTelegraph Spawn(Vector3 groundPosition, float radius, float duration)
        {
            var go = new GameObject("Ch4_LeapSlamTelegraph");
            go.transform.position = groundPosition + Vector3.up * 0.08f;

            var comp = go.AddComponent<Ch4LeapSlamTelegraph>();
            comp.duration = Mathf.Max(0.15f, duration);

            comp.outerMesh = Ch4BossVfxUtil.BuildSlashRingMesh(Mathf.Max(0.2f, radius - 0.24f), radius, 360f, 40);
            comp.outerMat = Ch4BossVfxUtil.CreateGlowingMaterial(new Color(1f, 0.22f, 0.12f, 0.85f), true);
            var outerGo = new GameObject("OuterRing");
            outerGo.transform.SetParent(go.transform, false);
            outerGo.AddComponent<MeshFilter>().sharedMesh = comp.outerMesh;
            var outerMr = outerGo.AddComponent<MeshRenderer>();
            outerMr.sharedMaterial = comp.outerMat;
            outerMr.shadowCastingMode = ShadowCastingMode.Off;

            comp.innerMesh = Ch4BossVfxUtil.BuildSlashRingMesh(0.02f, radius, 360f, 36);
            comp.innerMat = Ch4BossVfxUtil.CreateGlowingMaterial(new Color(1f, 0.34f, 0.10f, 0.30f), false);
            var innerGo = new GameObject("InnerFill");
            innerGo.transform.SetParent(go.transform, false);
            innerGo.transform.localPosition = Vector3.up * 0.01f;
            innerGo.transform.localScale = Vector3.one * 0.06f;
            innerGo.AddComponent<MeshFilter>().sharedMesh = comp.innerMesh;
            var innerMr = innerGo.AddComponent<MeshRenderer>();
            innerMr.sharedMaterial = comp.innerMat;
            innerMr.shadowCastingMode = ShadowCastingMode.Off;
            comp.innerFillTf = innerGo.transform;

            return comp;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (innerFillTf != null)
            {
                float s = Mathf.Lerp(0.06f, 1.0f, t);
                innerFillTf.localScale = new Vector3(s, 1f, s);
            }
            if (outerMat != null)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 26f);
                Ch4BossVfxUtil.SetMaterialColor(outerMat, new Color(1f, 0.24f, 0.12f, 0.92f * pulse));
            }
            if (elapsed >= duration + 0.05f)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (outerMesh != null) Destroy(outerMesh);
            if (innerMesh != null) Destroy(innerMesh);
            if (outerMat != null) Destroy(outerMat);
            if (innerMat != null) Destroy(innerMat);
        }
    }

    /// <summary>
    /// 도약 지면 강타 착지 폭발 이펙트(이중 충격파 링 + 방사형 암석 파편 비산).
    /// </summary>
    public sealed class Ch4GroundSlamDebris : MonoBehaviour
    {
        private readonly List<(Transform tf, Vector3 vel, Vector3 rotAxis)> shards = new List<(Transform, Vector3, Vector3)>();
        private Material shardMat;
        private float elapsed;
        private const float Lifetime = 0.92f;

        public static void SpawnImpact(Vector3 groundPosition, float radius, Color energyColor)
        {
            // 이중 충격파 링 + 중앙 수직 섬광
            Ch4SlashArcBurst.Spawn360Ring(groundPosition + Vector3.up * 0.14f, radius * 0.18f, radius * 0.65f, energyColor, 0.42f, 220f, 1.85f);
            Ch4SlashArcBurst.Spawn360Ring(groundPosition + Vector3.up * 0.26f, radius * 0.35f, radius * 0.52f, Color.Lerp(energyColor, Color.white, 0.55f), 0.30f, -340f, 1.60f);

            var go = new GameObject("Ch4_GroundSlamDebris");
            go.transform.position = groundPosition;
            var fx = go.AddComponent<Ch4GroundSlamDebris>();
            fx.BuildShards(radius);
        }

        private void BuildShards(float radius)
        {
            Shader shader = Ch4SharedAssets.FindSafeLitShader();
            if (shader != null)
            {
                shardMat = new Material(shader);
                Ch4BossVfxUtil.SetMaterialColor(shardMat, new Color(0.28f, 0.25f, 0.22f, 1f));
            }

            int count = 12;
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(rock.GetComponent<Collider>());
                rock.transform.SetParent(transform, false);
                rock.transform.localPosition = dir * Random.Range(0.4f, radius * 0.38f) + Vector3.up * 0.2f;
                rock.transform.localScale = new Vector3(
                    Random.Range(0.22f, 0.46f),
                    Random.Range(0.18f, 0.38f),
                    Random.Range(0.22f, 0.46f));
                rock.transform.localRotation = Random.rotation;

                var mr = rock.GetComponent<MeshRenderer>();
                mr.sharedMaterial = shardMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;

                Vector3 vel = dir * Random.Range(4.5f, 9.5f) + Vector3.up * Random.Range(5.2f, 9.0f);
                shards.Add((rock.transform, vel, Random.onUnitSphere * Random.Range(240f, 520f)));
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float dt = Time.deltaTime;
            float shrink = 1f - Mathf.Clamp01((elapsed - 0.45f) / (Lifetime - 0.45f));

            for (int i = 0; i < shards.Count; i++)
            {
                var s = shards[i];
                if (s.tf == null) continue;
                s.vel += Vector3.down * (22f * dt);
                s.tf.position += s.vel * dt;
                if (s.tf.position.y < transform.position.y + 0.08f && s.vel.y < 0f)
                {
                    s.vel.y = -s.vel.y * 0.28f;
                    s.vel.x *= 0.65f;
                    s.vel.z *= 0.65f;
                }
                s.tf.Rotate(s.rotAxis * dt, Space.Self);
                if (shrink < 1f) s.tf.localScale *= Mathf.Clamp01(1f - dt * 2.5f);
                shards[i] = s;
            }

            if (elapsed >= Lifetime)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (shardMat != null) Destroy(shardMat);
        }
    }

    /// <summary>
    /// 롤 잭스 E(반격 / Counter Strike) 활성 중 보스 주위를 감싸는 황금·보라 회오리 방어 오라 + 탄환 도탄 스파크.
    /// </summary>
    public sealed class Ch4JaxCounterAura : MonoBehaviour
    {
        private Transform followTarget;
        private Transform topSpinRing;
        private Transform bodySwirlRing;
        private Transform groundRing;

        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private float flashBoost;

        public static Ch4JaxCounterAura Create(Transform target)
        {
            var go = new GameObject("Ch4_JaxCounterAura");
            go.transform.position = target.position;
            var aura = go.AddComponent<Ch4JaxCounterAura>();
            aura.followTarget = target;
            aura.BuildRings();
            return aura;
        }

        public void PulseDeflectFlash()
        {
            flashBoost = 1f;
        }

        public static void SpawnDeflectSpark(Vector3 hitPos, Vector3 hitNormal)
        {
            Quaternion rot = hitNormal.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(hitNormal) * Quaternion.Euler(90f, 0f, 0f)
                : Quaternion.identity;
            Ch4SlashArcBurst.SpawnSlashArc(hitPos, rot, 0.08f, 0.58f, 360f, new Color(1f, 0.90f, 0.35f, 0.95f), 0.18f, 720f, 1.65f);
            Ch4SlashArcBurst.SpawnSlashArc(hitPos, rot * Quaternion.Euler(0f, 0f, 45f), 0.05f, 0.72f, 150f, Color.white, 0.14f, 900f, 1.5f);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.MetallicClangClip, hitPos, 0.85f, Random.Range(0.92f, 1.18f));
        }

        public static void SpawnCounterStunBurst(Vector3 center, float radius)
        {
            Ch4SlashArcBurst.Spawn360Ring(center + Vector3.up * 0.95f, 0.25f, radius * 0.72f, new Color(1f, 0.82f, 0.24f, 0.95f), 0.36f, 540f, 1.55f);
            Ch4SlashArcBurst.Spawn360Ring(center + Vector3.up * 0.35f, 0.40f, radius * 0.82f, new Color(0.68f, 0.34f, 1f, 0.82f), 0.42f, -460f, 1.45f);
            Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.GroundSlamClip, center, 0.82f, 1.25f);
        }

        private void BuildRings()
        {
            // 1) 머리 위 회전 방망이 궤적 링 (황금빛)
            topSpinRing = AddRing("TopBatVortex", new Vector3(0f, 1.98f, 0f), 0.42f, 1.32f, 320f, new Color(1f, 0.84f, 0.26f, 0.72f));
            // 2) 몸통 보호 나선 오라 (보라·금빛)
            bodySwirlRing = AddRing("BodyCounterShield", new Vector3(0f, 1.15f, 0f), 0.78f, 1.18f, 260f, new Color(0.72f, 0.38f, 1f, 0.62f));
            bodySwirlRing.localRotation = Quaternion.Euler(22f, 0f, -14f);
            // 3) 지면 회오리 범위 표시 링
            groundRing = AddRing("GroundCounterRange", new Vector3(0f, 0.10f, 0f), 1.45f, 1.72f, 360f, new Color(1f, 0.78f, 0.20f, 0.55f));
        }

        private Transform AddRing(string name, Vector3 localPos, float innerR, float outerR, float arcDeg, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;

            Mesh mesh = Ch4BossVfxUtil.BuildSlashRingMesh(innerR, outerR, arcDeg, 32);
            Material mat = Ch4BossVfxUtil.CreateGlowingMaterial(color, true);
            ownedMeshes.Add(mesh);
            ownedMaterials.Add(mat);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (followTarget == null)
            {
                Destroy(gameObject);
                return;
            }

            transform.position = followTarget.position;
            float dt = Time.deltaTime;
            if (topSpinRing != null) topSpinRing.Rotate(Vector3.up, 1380f * dt, Space.Self);
            if (bodySwirlRing != null) bodySwirlRing.Rotate(Vector3.up, -760f * dt, Space.Self);
            if (groundRing != null) groundRing.Rotate(Vector3.up, 340f * dt, Space.Self);

            if (flashBoost > 0f)
            {
                flashBoost = Mathf.MoveTowards(flashBoost, 0f, dt * 4.5f);
                float scale = 1f + flashBoost * 0.18f;
                if (bodySwirlRing != null) bodySwirlRing.localScale = Vector3.one * scale;
            }
            else if (bodySwirlRing != null)
            {
                bodySwirlRing.localScale = Vector3.one;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedMeshes.Count; i++)
            {
                if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
            }
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            }
            ownedMeshes.Clear();
            ownedMaterials.Clear();
        }
    }
}

