using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeliveryService.Mok
{
    /// <summary>
    /// 김정민 결투 전용 외형 보정 유틸리티.
    /// - 김정민의 왼팔 파란 완장을 어깨가 아닌 실제 상완(Shoulder_L -> Elbow_L 중앙)에 밀착 정렬한다.
    /// - 플레이어 1인칭 결투 주먹과 김정민 양손에 로우폴리 복싱 글러브를 착용·표시한다.
    /// - 씬에 미리 저장된 글러브 오브젝트가 있으면 중복 생성하지 않고 그대로 재사용한다.
    /// </summary>
    public static class PrisonDuelGear
    {
        public const string BossArmbandName = "김정민 파란 완장";
        public const string BossLeftGloveName = "김정민 왼손 복싱 글러브";
        public const string BossRightGloveName = "김정민 오른손 복싱 글러브";
        public const string PlayerLeftGloveName = "플레이어 왼손 복싱 글러브";
        public const string PlayerRightGloveName = "플레이어 오른손 복싱 글러브";

        static Mesh runtimeLeftGloveMesh;
        static Mesh runtimeRightGloveMesh;
        static Material runtimePlayerLeatherMat;
        static Material runtimeBossLeatherMat;
        static Material runtimeStrapMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRuntimeAssets()
        {
            DestroyObj(ref runtimeLeftGloveMesh);
            DestroyObj(ref runtimeRightGloveMesh);
            DestroyObj(ref runtimePlayerLeatherMat);
            DestroyObj(ref runtimeBossLeatherMat);
            DestroyObj(ref runtimeStrapMat);
        }

        static void DestroyObj<T>(ref T obj) where T : Object
        {
            if (obj != null)
            {
                Object.Destroy(obj);
                obj = null;
            }
        }

        /// <summary>
        /// 김정민 왼팔의 파란 완장을 Shoulder_L -> Elbow_L 실제 상완 뼈대 축 중앙으로 정확히 정렬한다.
        /// (기존 +0.13 X 오프셋은 Synty 왼팔 축(-X)과 반대여서 어깨/목 쪽으로 솟아 있던 문제 수정)
        /// </summary>
        public static Transform AlignBlueArmband(Transform bossRoot, Animator bossAnimator)
        {
            if (!bossAnimator || !bossAnimator.isHuman) return null;
            Transform upper = bossAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform lower = bossAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            if (!upper || !lower) return null;

            Transform band = upper.Find(BossArmbandName);
            if (!band && bossRoot)
            {
                foreach (var t in bossRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == BossArmbandName || t.name == "왼팔 파란 완장")
                    {
                        band = t;
                        break;
                    }
                }
            }
            if (!band) return null;

            if (band.parent != upper) band.SetParent(upper, false);
            Vector3 armVec = lower.localPosition;
            if (armVec.sqrMagnitude < 0.0001f) armVec = new Vector3(-0.34f, 0f, 0f);

            // 상완(어깨~팔꿈치)의 약 48% 지점: 반팔 소매 바로 아래 이두박근 중앙에 자연스럽게 안착
            band.localPosition = armVec * 0.48f;
            band.localRotation = Quaternion.FromToRotation(Vector3.up, armVec.normalized);
            band.localScale = new Vector3(0.142f, 0.055f, 0.142f);
            return band;
        }

        public static void EnsureBossGloves(Animator bossAnimator, bool visible, Mesh leftMesh = null, Mesh rightMesh = null, Material leatherMat = null, Material strapMat = null)
        {
            if (!bossAnimator || !bossAnimator.isHuman) return;
            Transform leftHand = bossAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rightHand = bossAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            if (!leftHand || !rightHand) return;

            Mesh lMesh = leftMesh ? leftMesh : GetRuntimeGloveMesh(true);
            Mesh rMesh = rightMesh ? rightMesh : GetRuntimeGloveMesh(false);
            Material lMat = leatherMat ? leatherMat : GetRuntimeLeatherMaterial(isPlayer: false);
            Material sMat = strapMat ? strapMat : GetRuntimeStrapMaterial();

            EnsureSingleGlove(leftHand, BossLeftGloveName, lMesh, lMat, sMat, visible);
            EnsureSingleGlove(rightHand, BossRightGloveName, rMesh, lMat, sMat, visible);
        }

        public static void SetBossGlovesVisible(Animator bossAnimator, bool visible)
        {
            if (!bossAnimator || !bossAnimator.isHuman) return;
            Transform leftHand = bossAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rightHand = bossAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            if (leftHand)
            {
                var g = leftHand.Find(BossLeftGloveName);
                if (g) g.gameObject.SetActive(visible);
            }
            if (rightHand)
            {
                var g = rightHand.Find(BossRightGloveName);
                if (g) g.gameObject.SetActive(visible);
            }
        }

        public static void EnsurePlayerGloves(PrisonTheftHands playerHands, bool visible, Mesh leftMesh = null, Mesh rightMesh = null, Material leatherMat = null, Material strapMat = null)
        {
            if (!playerHands || !playerHands.leftHand || !playerHands.rightHand) return;

            Mesh lMesh = leftMesh ? leftMesh : GetRuntimeGloveMesh(true);
            Mesh rMesh = rightMesh ? rightMesh : GetRuntimeGloveMesh(false);
            Material lMat = leatherMat ? leatherMat : GetRuntimeLeatherMaterial(isPlayer: true);
            Material sMat = strapMat ? strapMat : GetRuntimeStrapMaterial();

            EnsureSingleGlove(playerHands.leftHand, PlayerLeftGloveName, lMesh, lMat, sMat, visible);
            EnsureSingleGlove(playerHands.rightHand, PlayerRightGloveName, rMesh, lMat, sMat, visible);
        }

        static GameObject EnsureSingleGlove(Transform hand, string gloveName, Mesh mesh, Material leatherMat, Material strapMat, bool visible)
        {
            Transform existing = hand.Find(gloveName);
            GameObject go = existing ? existing.gameObject : new GameObject(gloveName);
            if (!existing) go.transform.SetParent(hand, false);

            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            // 손 뼈대의 첫 번째 자식(Finger_01)이 유지되도록 마지막 형제로 배치(PrisonDuelPresentation.Basis 호환)
            go.transform.SetAsLastSibling();

            var mf = go.GetComponent<MeshFilter>();
            if (!mf) mf = go.AddComponent<MeshFilter>();
            if (mf.sharedMesh == null || existing == null) mf.sharedMesh = mesh;

            var mr = go.GetComponent<MeshRenderer>();
            if (!mr) mr = go.AddComponent<MeshRenderer>();
            if (mr.sharedMaterials == null || mr.sharedMaterials.Length < 2 || existing == null)
            {
                mr.sharedMaterials = new[] { leatherMat, strapMat };
            }
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            go.SetActive(visible);
            return go;
        }

        static Mesh GetRuntimeGloveMesh(bool isLeft)
        {
            if (isLeft)
            {
                if (!runtimeLeftGloveMesh) runtimeLeftGloveMesh = BuildBoxingGloveMesh(true);
                return runtimeLeftGloveMesh;
            }
            if (!runtimeRightGloveMesh) runtimeRightGloveMesh = BuildBoxingGloveMesh(false);
            return runtimeRightGloveMesh;
        }

        static Material GetRuntimeLeatherMaterial(bool isPlayer)
        {
            if (isPlayer)
            {
                if (!runtimePlayerLeatherMat) runtimePlayerLeatherMat = CreateGloveMaterial(new Color(0.74f, 0.14f, 0.12f, 1f), 0.28f, "플레이어 복싱 글러브");
                return runtimePlayerLeatherMat;
            }
            if (!runtimeBossLeatherMat) runtimeBossLeatherMat = CreateGloveMaterial(new Color(0.11f, 0.28f, 0.62f, 1f), 0.26f, "김정민 복싱 글러브");
            return runtimeBossLeatherMat;
        }

        static Material GetRuntimeStrapMaterial()
        {
            if (!runtimeStrapMat) runtimeStrapMat = CreateGloveMaterial(new Color(0.92f, 0.89f, 0.82f, 1f), 0.16f, "복싱 글러브 스트랩");
            return runtimeStrapMat;
        }

        public static Material CreateGloveMaterial(Color color, float smoothness, string materialName)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit")
                     ?? Shader.Find("Universal Render Pipeline/Unlit")
                     ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = materialName };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        /// <summary>
        /// Synty 캐릭터 손 뼈대 좌표계에 정확히 맞는 로우폴리 복싱 글러브 메쉬(2서브메쉬: 0=가죽 본체·엄지, 1=손목 커프·스트랩)를 생성한다.
        /// - 오른손(isLeft=false): 손가락 방향 +X, 엄지 -Z, 손바닥 안쪽 +Y
        /// - 왼손(isLeft=true): Synty 왼손 뼈대 대칭에 맞춰 (-X, -Y, -Z) 미러링 + 삼각형 와인딩 반전
        /// </summary>
        public static Mesh BuildBoxingGloveMesh(bool isLeft)
        {
            var verts = new List<Vector3>(256);
            var sub0 = new List<int>(512); // 가죽 본체 + 엄지 패드
            var sub1 = new List<int>(256); // 손목 커프 + 스트랩 밴드
            float sign = isLeft ? -1f : 1f;

            Vector3 Map(Vector3 p) => new Vector3(p.x * sign, p.y * sign, p.z * sign);

            void AddFlatTri(List<int> tris, Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(Map(a));
                verts.Add(Map(b));
                verts.Add(Map(c));
                if (sign > 0f)
                {
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                }
                else
                {
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                }
            }

            void AddFlatQuad(List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                AddFlatTri(tris, a, b, c);
                AddFlatTri(tris, a, c, d);
            }

            // 링 배열을 따라 닫힌 로우폴리 로프트 튜브를 생성 (각 링: x, centerY, centerZ, radY, radZ)
            void BuildLoft(List<int> tris, (float x, float cy, float cz, float ry, float rz)[] rings, int sides, bool capStart, bool capEnd)
            {
                var ringPts = new Vector3[rings.Length][];
                for (int r = 0; r < rings.Length; r++)
                {
                    ringPts[r] = new Vector3[sides];
                    var cfg = rings[r];
                    for (int s = 0; s < sides; s++)
                    {
                        float ang = (s / (float)sides) * Mathf.PI * 2f;
                        float y = cfg.cy + Mathf.Sin(ang) * cfg.ry;
                        float z = cfg.cz + Mathf.Cos(ang) * cfg.rz;
                        ringPts[r][s] = new Vector3(cfg.x, y, z);
                    }
                }

                for (int r = 0; r < rings.Length - 1; r++)
                {
                    for (int s = 0; s < sides; s++)
                    {
                        int next = (s + 1) % sides;
                        AddFlatQuad(tris, ringPts[r][s], ringPts[r + 1][s], ringPts[r + 1][next], ringPts[r][next]);
                    }
                }

                if (capStart)
                {
                    var c0 = new Vector3(rings[0].x, rings[0].cy, rings[0].cz);
                    for (int s = 0; s < sides; s++)
                    {
                        int next = (s + 1) % sides;
                        AddFlatTri(tris, c0, ringPts[0][s], ringPts[0][next]);
                    }
                }

                if (capEnd)
                {
                    int last = rings.Length - 1;
                    var c1 = new Vector3(rings[last].x, rings[last].cy, rings[last].cz);
                    for (int s = 0; s < sides; s++)
                    {
                        int next = (s + 1) % sides;
                        AddFlatTri(tris, c1, ringPts[last][next], ringPts[last][s]);
                    }
                }
            }

            // 1. 손목 커프(Submesh 1): 소매 끝에서 손목 관절까지 단단히 감싸는 밴드
            BuildLoft(sub1, new[]
            {
                (-0.072f, 0.002f, 0.000f, 0.056f, 0.060f),
                (-0.048f, 0.003f, 0.000f, 0.062f, 0.066f),
                (-0.010f, 0.004f, 0.000f, 0.064f, 0.068f),
                ( 0.022f, 0.005f, 0.000f, 0.062f, 0.067f),
            }, sides: 10, capStart: true, capEnd: true);

            // 2. 손목 벨크로 스트랩 링(Submesh 0): 커프 위에 가죽 색상으로 한 겹 띠를 둘러 디테일 강화
            BuildLoft(sub0, new[]
            {
                (-0.056f, 0.003f, 0.000f, 0.065f, 0.069f),
                (-0.022f, 0.004f, 0.000f, 0.067f, 0.071f),
            }, sides: 10, capStart: true, capEnd: true);

            // 3. 복싱 글러브 본체 패드(Submesh 0): 주먹 전체(손가락 끝까지)를 완전히 감싸는 볼록한 타격부
            BuildLoft(sub0, new[]
            {
                ( 0.012f, 0.006f, 0.000f, 0.064f, 0.070f),
                ( 0.052f, 0.009f, 0.002f, 0.080f, 0.086f),
                ( 0.105f, 0.012f, 0.004f, 0.088f, 0.092f),
                ( 0.155f, 0.014f, 0.004f, 0.082f, 0.084f),
                ( 0.190f, 0.018f, 0.002f, 0.056f, 0.058f),
                ( 0.206f, 0.020f, 0.000f, 0.024f, 0.026f),
            }, sides: 10, capStart: true, capEnd: true);

            // 4. 엄지 가드 패드(Submesh 0): 오른손 기준 -Z(엄지 측), +Y(손바닥 안쪽)로 붙어 감싸는 구조
            BuildLoft(sub0, new[]
            {
                ( 0.024f, 0.018f, -0.056f, 0.030f, 0.028f),
                ( 0.064f, 0.028f, -0.086f, 0.036f, 0.034f),
                ( 0.106f, 0.036f, -0.092f, 0.035f, 0.033f),
                ( 0.138f, 0.042f, -0.072f, 0.027f, 0.026f),
                ( 0.152f, 0.040f, -0.048f, 0.015f, 0.016f),
            }, sides: 8, capStart: true, capEnd: true);

            var mesh = new Mesh
            {
                name = isLeft ? "PrisonBoxingGlove_L" : "PrisonBoxingGlove_R",
                subMeshCount = 2
            };
            mesh.SetVertices(verts);
            mesh.SetTriangles(sub0, 0);
            mesh.SetTriangles(sub1, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
