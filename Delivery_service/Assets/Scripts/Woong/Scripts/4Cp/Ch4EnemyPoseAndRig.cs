using System.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 김평오(중간보스) 전용 던전앤파이터 소드마스터·검신 스타일 전신 검술 자세 상태.
    /// 스킬명 텍스트 없이도 자세와 선딜레이만으로 공격 패턴을 직관적으로 예측할 수 있게 한다.
    /// </summary>
    public enum Ch4BossSwordStance
    {
        None,
        SwordmasterReady,       // 검신 기본 발도·전투 대기 태세 (측면 상체 + 낮은 중심)
        IaidoDragonCoil,        // 맹룡단공참·고속돌진 선딜레이: 극저자세 발도 웅크림 (허리 뒤 수평 발도 + 왼손 칼집 조준)
        DragonDashCut,          // 맹룡단공참·잔상돌진 질주 중: 상체 34도 전방 기울임 + 측면 베기 자세
        SwordQiDraw,            // 검기 발검술: 상체를 크게 감아 뒤로 젖히는 선딜레이 → 폭발적 비틀기 발사
        Ring360Gather,          // 360도 검기폭풍 선딜레이: 중심을 낮추고 배트를 허리 앞 수평으로 감아 기 응축
        Ring360Whirlwind,       // 360도 검기폭풍 전개: 상체 전방 숙임 + 원심력 회전 가로 베기
        IllusionDancePrep,      // 환영검무 선딜레이: 왼손 가슴 앞 검지(劍指) 가드 + 오른손 대각선 상단 치켜세움
        IllusionDanceFlurry,    // 환영검무 난무: 매 타격마다 좌우로 강하게 꺾이는 고속 교차 검무
        IllusionFinaleGather,   // 환영검무 막타 선딜레이: 상체를 뒤로 크게 젖히며 양손 오버헤드 검기 응축
        LeapCrouchCoil,         // 도약 지면 강타 선딜레이: 무릎을 깊게 굽히고 상체를 숙여 도약 탄력 축적
        LeapAirborneArch,       // 도약 지면 강타 체공: 상승 시 활처럼 젖혔다 낙하 시 양손 오버헤드 강타
        LeapImpactKneel,        // 도약 지면 강타 착지: 깊게 내려앉아 바닥에 방망이를 내리꽂은 충격 자세
        JaxCounterStance,       // 반격(잭스 E): 낮은 방어 중심 + 왼팔 가슴 가드 + 머리 위 방망이 고속 회전
        AwakeningBurst          // 2페이즈 각성: 상체를 뒤로 젖히고 기를 개방하는 포효 자세
    }

    /// <summary>
    /// 챕터 4 적·보스·컷신 캐릭터 공용 휴머노이드 포즈/무기 파지/엄폐 웅크리기/사망 쓰러짐 처리기.
    /// - 모든 본 회전은 매 프레임 누적(compounding)되지 않도록 기준 자세(savedLocalRot) 기반으로 안전하게 적용한다.
    /// - 손목(RightHand/LeftHand)이 아닌 실제 손바닥 위치에 무기 손잡이를 정렬해 손가락이 총구 앞으로 튀어나오거나
    ///   일그러지는 현상을 방지한다.
    /// </summary>
    [DefaultExecutionOrder(2200)]
    public sealed class Ch4EnemyPoseAndRig : MonoBehaviour
    {
        public Animator Animator { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsRagdollKnockedDown { get; private set; }

        public Ch4EnemyWeaponType ActiveWeaponType { get; set; } = Ch4EnemyWeaponType.Pistol;
        public Transform WeaponTransform { get; set; }
        public Transform LeftHandGripTransform { get; set; }
        public Ch4WeaponVisualConfig WeaponConfig { get; set; }
        public Vector3 AimWorldPoint { get; set; }
        public bool IsAiming { get; set; }
        public bool OneHandedPistolAim { get; set; }
        public bool WeaponVisible { get; set; } = true;
        public float CrouchWeight { get; set; }
        public float PanicWeight { get; set; }
        public float SignalWeight { get; set; }
        public float BatSwingPhase { get; set; }
        public bool BatOverheadSmash { get; set; }
        public bool BatReverseSlash { get; set; }
        public bool BatCounterSpinActive { get; set; }
        public float BatCounterSpinAngle { get; set; }
        public bool BatAirborneSlamPose { get; set; }
        public Ch4BossSwordStance BossStance { get; set; } = Ch4BossSwordStance.None;
        public float BossStanceProgress { get; set; }
        public bool BossStanceMirror { get; set; }
        public float RecoilKick { get; set; }
        public float HitFlinchWeight { get; set; }
        public float CurrentMoveSpeed { get; set; }
        public float StaggerWeight { get; set; }

        // 검신·소드마스터 전신 자세 보간 상태 (매 프레임 부드럽고 절도 있는 동작 전환)
        private float curStancePelvisDrop;
        private float curStanceSpinePitch;
        private float curStanceSpineYaw;
        private float curStanceChestRoll;
        private float curStanceHeadPitch;
        private float curStanceHeadYaw;

        private bool hasMoveSpeedParam;
        private bool hasRunRateParam;
        private bool hasController;
        private float proceduralStridePhase;
        private float aimPoseBlend;

        private Rigidbody[] ragdollBodies;
        private Collider[] ragdollColliders;
        private Rigidbody ragdollPelvisBody;
        private Rigidbody ragdollChestBody;
        private Rigidbody ragdollHeadBody;
        private CapsuleCollider mainCapsule;
        private bool hasNativeRagdoll;
        private Coroutine collapseRoutine;

        // Generic_Characters.fbx처럼 HumanBodyBones.Hips가 바닥 Root(y≈0)에 매핑된 모델을 보정하기 위한 실제 골반 본 캐시
        private Transform pelvisBone;
        private bool isSyntyHandRig;
        private Transform rightSingleFinger;
        private Transform leftSingleFinger;
        private readonly List<(Transform bone, int fingerKind, int segmentIndex)> rightSyntyFingers
            = new List<(Transform, int, int)>();
        private readonly List<(Transform bone, int fingerKind, int segmentIndex)> leftSyntyFingers
            = new List<(Transform, int, int)>();

        private readonly List<(Transform bone, Vector3 localPos, Quaternion localRot)> savedBonePose
            = new List<(Transform, Vector3, Quaternion)>();
        private readonly Dictionary<Transform, Quaternion> savedLocalRotations
            = new Dictionary<Transform, Quaternion>();

        private void Awake()
        {
            InitializeRig();
        }

        private void Start()
        {
            // Awake 순서 차이로 Ch4WeaponPrefabLibrary가 나중에 초기화된 경우 Start에서 한 번 더 컨트롤러/리그 연결 보장
            if (savedBonePose.Count == 0 && Animator != null) CacheDefaultBones();
            if (pelvisBone == null && Animator != null) CacheHandAndPelvisRig();
            EnsureAnimatorControllerBound();
        }

        private void EnsureAnimatorControllerBound()
        {
            if (Animator == null) Animator = GetComponentInChildren<Animator>(true);
            if (Animator == null) return;

            if (Animator.runtimeAnimatorController == null)
            {
                var lib = Ch4WeaponPrefabLibrary.Instance != null
                    ? Ch4WeaponPrefabLibrary.Instance
                    : FindFirstObjectByType<Ch4WeaponPrefabLibrary>(FindObjectsInactive.Include);
                if (lib != null && lib.defaultEnemyAnimatorController != null)
                {
                    Animator.runtimeAnimatorController = lib.defaultEnemyAnimatorController;
                    if (Animator.isActiveAndEnabled)
                    {
                        Animator.Rebind();
                        Animator.Update(0f);
                    }
                }
            }

            hasController = Animator.runtimeAnimatorController != null;
            hasMoveSpeedParam = false;
            hasRunRateParam = false;
            if (hasController && Animator.isActiveAndEnabled && Animator.isInitialized)
            {
                foreach (var p in Animator.parameters)
                {
                    if (p.name == "MoveSpeed" && p.type == AnimatorControllerParameterType.Float) hasMoveSpeedParam = true;
                    else if (p.name == "RunRate" && p.type == AnimatorControllerParameterType.Float) hasRunRateParam = true;
                }
                if (hasRunRateParam) Animator.SetFloat("RunRate", 1.35f);
            }
        }

        public void InitializeRig()
        {
            if (!gameObject.scene.IsValid() || string.IsNullOrEmpty(gameObject.scene.name)) return;
#if UNITY_EDITOR
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject)) return;
#endif

            if (Animator == null)
            {
                Animator = GetComponentInChildren<Animator>(true);
            }

            mainCapsule = GetComponent<CapsuleCollider>();
            if (mainCapsule == null)
            {
                mainCapsule = gameObject.AddComponent<CapsuleCollider>();
                mainCapsule.height = 1.78f;
                mainCapsule.radius = 0.36f;
                mainCapsule.center = new Vector3(0f, 0.89f, 0f);
            }

            HeadHitbox.Attach(gameObject);

            if (Animator != null)
            {
                // 반드시 컨트롤러 Rebind/Update 이전에 원본 FBX 바인드 포즈를 한 번만 저장해 손가락·골반 기준 축을 정확히 보존한다.
                if (savedBonePose.Count == 0) CacheDefaultBones();
                if (pelvisBone == null) CacheHandAndPelvisRig();
                EnsureAnimatorControllerBound();
                if (ragdollBodies == null) CacheRagdollParts();
            }
        }

        private void CacheHandAndPelvisRig()
        {
            pelvisBone = null;
            isSyntyHandRig = false;
            rightSingleFinger = null;
            leftSingleFinger = null;
            rightSyntyFingers.Clear();
            leftSyntyFingers.Clear();

            if (Animator == null || !Animator.isHuman) return;

            pelvisBone = ResolvePelvisBone();

            var rHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            var lHand = Animator.GetBoneTransform(HumanBodyBones.LeftHand);

            if (rHand != null)
            {
                rightSingleFinger = rHand.Find("Finger.R");
                CollectSyntyFingerBones(rHand, rightSyntyFingers);
            }
            if (lHand != null)
            {
                leftSingleFinger = lHand.Find("Finger.L");
                CollectSyntyFingerBones(lHand, leftSyntyFingers);
            }

            isSyntyHandRig = rHand != null
                             && rightSingleFinger == null
                             && (string.Equals(rHand.name, "Hand_R", System.StringComparison.OrdinalIgnoreCase)
                                 || rightSyntyFingers.Count > 0);
        }

        private Transform ResolvePelvisBone()
        {
            if (Animator == null || !Animator.isHuman) return null;
            var hips = Animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return null;

            // Generic_Characters.fbx(SM_Gen_Chr_Business_Male_01 등)는 HumanBodyBones.Hips가 바닥 Root(y≈0.028m)에
            // 매핑되어 있고 실제 골반 본이 그 자식 "Hips"(y≈0.88m)에 따로 존재한다.
            bool looksLikeGroundRoot = hips.position.y < transform.position.y + 0.35f
                                       || string.Equals(hips.name, "Root", System.StringComparison.OrdinalIgnoreCase);
            if (looksLikeGroundRoot)
            {
                var directChild = hips.Find("Hips") ?? hips.Find("Pelvis") ?? hips.Find("mixamorig:Hips");
                if (directChild != null) return directChild;

                for (int i = 0; i < hips.childCount; i++)
                {
                    var child = hips.GetChild(i);
                    if (child.name.IndexOf("hips", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || child.name.IndexOf("pelvis", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return child;
                    }
                }
            }

            return hips;
        }

        private Transform GetPelvisBone()
        {
            if (pelvisBone == null) pelvisBone = ResolvePelvisBone();
            return pelvisBone;
        }

        private Vector3 GetPelvisWorldPosition()
        {
            var pelvis = GetPelvisBone();
            if (pelvis != null && pelvis.position.y >= transform.position.y + 0.35f)
            {
                return pelvis.position;
            }

            var chest = Animator != null
                ? (Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine))
                : null;
            if (chest != null)
            {
                return chest.position - Vector3.up * 0.28f;
            }

            return transform.position + Vector3.up * 0.90f;
        }

        private static void CollectSyntyFingerBones(Transform hand, List<(Transform bone, int fingerKind, int segmentIndex)> output)
        {
            output.Clear();
            if (hand == null) return;

            foreach (var child in hand.GetComponentsInChildren<Transform>(true))
            {
                if (child == hand) continue;
                string n = child.name;

                int kind = -1;
                int seg = 0;
                if (n.StartsWith("Thumb_01", System.StringComparison.OrdinalIgnoreCase)) { kind = 0; seg = 1; }
                else if (n.StartsWith("Thumb_02", System.StringComparison.OrdinalIgnoreCase)) { kind = 0; seg = 2; }
                else if (n.StartsWith("Thumb_03", System.StringComparison.OrdinalIgnoreCase)) { kind = 0; seg = 3; }
                else if (n.StartsWith("IndexFinger_01", System.StringComparison.OrdinalIgnoreCase)) { kind = 1; seg = 1; }
                else if (n.StartsWith("IndexFinger_02", System.StringComparison.OrdinalIgnoreCase)) { kind = 1; seg = 2; }
                else if (n.StartsWith("IndexFinger_03", System.StringComparison.OrdinalIgnoreCase)) { kind = 1; seg = 3; }
                else if (n.StartsWith("Finger_01", System.StringComparison.OrdinalIgnoreCase)) { kind = 2; seg = 1; }
                else if (n.StartsWith("Finger_02", System.StringComparison.OrdinalIgnoreCase)) { kind = 2; seg = 2; }
                else if (n.StartsWith("Finger_03", System.StringComparison.OrdinalIgnoreCase)) { kind = 2; seg = 3; }
                else if (n.StartsWith("IndexFinger_04", System.StringComparison.OrdinalIgnoreCase)
                         || n.StartsWith("Finger_04", System.StringComparison.OrdinalIgnoreCase))
                {
                    kind = 3; seg = 4; // 끝단(tip) 본은 항상 초기 회전 유지
                }

                if (kind >= 0)
                {
                    output.Add((child, kind, seg));
                }
            }
        }

        private void CacheRagdollParts()
        {
            var rbs = Animator.GetComponentsInChildren<Rigidbody>(true);
            var cols = new List<Collider>();
            var validRbs = new List<Rigidbody>();

            foreach (var rb in rbs)
            {
                if (rb.gameObject == gameObject) continue;
                validRbs.Add(rb);
                rb.isKinematic = true;
                var c = rb.GetComponent<Collider>();
                if (c != null)
                {
                    c.enabled = false;
                    cols.Add(c);
                    if (mainCapsule != null) Physics.IgnoreCollision(c, mainCapsule);
                }
            }

            if (validRbs.Count < 4 && Animator != null && Animator.isHuman)
            {
                BuildDynamicHumanoidRagdoll(validRbs, cols);
            }

            // 동일 캐릭터 내부 래그돌 파츠끼리 및 히트박스 콜라이더와의 자기 충돌을 모두 무시해 폭발 방지
            var ownHeadHitboxes = GetComponentsInChildren<HeadHitbox>(true);
            for (int i = 0; i < cols.Count; i++)
            {
                if (cols[i] == null) continue;
                if (mainCapsule != null) Physics.IgnoreCollision(cols[i], mainCapsule, true);
                for (int h = 0; h < ownHeadHitboxes.Length; h++)
                {
                    var hc = ownHeadHitboxes[h] != null ? ownHeadHitboxes[h].GetComponent<Collider>() : null;
                    if (hc != null && hc != cols[i]) Physics.IgnoreCollision(cols[i], hc, true);
                }
                for (int j = i + 1; j < cols.Count; j++)
                {
                    if (cols[j] != null) Physics.IgnoreCollision(cols[i], cols[j], true);
                }
            }

            ragdollBodies = validRbs.ToArray();
            ragdollColliders = cols.ToArray();
            hasNativeRagdoll = ragdollBodies.Length >= 4;
        }

        private void BuildDynamicHumanoidRagdoll(List<Rigidbody> validRbs, List<Collider> cols)
        {
            Transform pelvis = GetPelvisBone();
            Transform spine = Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine);
            Transform head = Animator.GetBoneTransform(HumanBodyBones.Head);
            Transform lUpLeg = Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform lLoLeg = Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform lFoot = Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rUpLeg = Animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform rLoLeg = Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform rFoot = Animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform lUpArm = Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform lLoArm = Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform lHand = Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rUpArm = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform rLoArm = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform rHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);

            if (pelvis == null || spine == null) return;

            ragdollPelvisBody = AddRagdollBoxPart(pelvis, null, new Vector3(0.30f, 0.22f, 0.20f), Vector3.zero, 16f, validRbs, cols, 0f, 0f, 0f);
            ragdollChestBody = AddRagdollBoxPart(spine, ragdollPelvisBody, new Vector3(0.34f, 0.34f, 0.22f), new Vector3(0f, 0.14f, 0f), 18f, validRbs, cols, -25f, 25f, 30f);

            if (head != null)
            {
                ragdollHeadBody = AddRagdollSpherePart(head, ragdollChestBody, 0.12f, new Vector3(0f, 0.08f, 0f), 5f, validRbs, cols, -35f, 35f, 35f);
            }

            if (lUpLeg != null)
            {
                var lUpLegRb = AddRagdollLimbCapsule(lUpLeg, lLoLeg, ragdollPelvisBody, 0.085f, 0.38f, 6f, validRbs, cols, -35f, 75f, 30f);
                if (lLoLeg != null) AddRagdollLimbCapsule(lLoLeg, lFoot, lUpLegRb, 0.068f, 0.38f, 4f, validRbs, cols, -85f, 5f, 12f);
            }
            if (rUpLeg != null)
            {
                var rUpLegRb = AddRagdollLimbCapsule(rUpLeg, rLoLeg, ragdollPelvisBody, 0.085f, 0.38f, 6f, validRbs, cols, -35f, 75f, 30f);
                if (rLoLeg != null) AddRagdollLimbCapsule(rLoLeg, rFoot, rUpLegRb, 0.068f, 0.38f, 4f, validRbs, cols, -85f, 5f, 12f);
            }
            if (lUpArm != null)
            {
                var lUpArmRb = AddRagdollLimbCapsule(lUpArm, lLoArm, ragdollChestBody, 0.062f, 0.28f, 3f, validRbs, cols, -60f, 60f, 65f);
                if (lLoArm != null) AddRagdollLimbCapsule(lLoArm, lHand, lUpArmRb, 0.052f, 0.26f, 2f, validRbs, cols, -85f, 10f, 20f);
            }
            if (rUpArm != null)
            {
                var rUpArmRb = AddRagdollLimbCapsule(rUpArm, rLoArm, ragdollChestBody, 0.062f, 0.28f, 3f, validRbs, cols, -60f, 60f, 65f);
                if (rLoArm != null) AddRagdollLimbCapsule(rLoArm, rHand, rUpArmRb, 0.052f, 0.26f, 2f, validRbs, cols, -85f, 10f, 20f);
            }
        }

        private static Vector3 WorldToBoneLocalSize(Transform bone, Vector3 worldSize)
        {
            Vector3 s = bone.lossyScale;
            return new Vector3(
                worldSize.x / Mathf.Max(0.0005f, Mathf.Abs(s.x)),
                worldSize.y / Mathf.Max(0.0005f, Mathf.Abs(s.y)),
                worldSize.z / Mathf.Max(0.0005f, Mathf.Abs(s.z)));
        }

        private static Rigidbody ConfigureRagdollBody(Transform bone, float mass, List<Rigidbody> validRbs)
        {
            var rb = bone.GetComponent<Rigidbody>();
            if (rb == null) rb = bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.25f;
            rb.angularDamping = 0.85f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.maxDepenetrationVelocity = 3.0f;
            rb.isKinematic = true;
            rb.useGravity = true;
            if (!validRbs.Contains(rb)) validRbs.Add(rb);
            return rb;
        }

        private static void ConfigureRagdollJoint(Transform bone, Rigidbody parentRb, float lowTwist, float highTwist, float swing)
        {
            if (parentRb == null) return;
            var joint = bone.GetComponent<CharacterJoint>();
            if (joint == null) joint = bone.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = parentRb;
            joint.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
            joint.highTwistLimit = new SoftJointLimit { limit = highTwist };
            joint.swing1Limit = new SoftJointLimit { limit = swing };
            joint.swing2Limit = new SoftJointLimit { limit = swing * 0.75f };
            joint.enableProjection = true;
            joint.projectionDistance = 0.05f;
            joint.projectionAngle = 15f;
            joint.enableCollision = false;
        }

        private static Rigidbody AddRagdollBoxPart(
            Transform bone, Rigidbody parentRb, Vector3 worldSize, Vector3 worldCenterOffset, float mass,
            List<Rigidbody> validRbs, List<Collider> cols, float lowTwist, float highTwist, float swing)
        {
            var rb = ConfigureRagdollBody(bone, mass, validRbs);
            var box = bone.GetComponent<BoxCollider>();
            if (box == null) box = bone.gameObject.AddComponent<BoxCollider>();
            box.size = WorldToBoneLocalSize(bone, worldSize);
            box.center = bone.InverseTransformVector(worldCenterOffset);
            box.enabled = false;
            if (!cols.Contains(box)) cols.Add(box);
            ConfigureRagdollJoint(bone, parentRb, lowTwist, highTwist, swing);
            return rb;
        }

        private static Rigidbody AddRagdollSpherePart(
            Transform bone, Rigidbody parentRb, float worldRadius, Vector3 worldCenterOffset, float mass,
            List<Rigidbody> validRbs, List<Collider> cols, float lowTwist, float highTwist, float swing)
        {
            var rb = ConfigureRagdollBody(bone, mass, validRbs);
            var sphere = bone.GetComponent<SphereCollider>();
            if (sphere == null) sphere = bone.gameObject.AddComponent<SphereCollider>();
            float avgScale = (Mathf.Abs(bone.lossyScale.x) + Mathf.Abs(bone.lossyScale.y) + Mathf.Abs(bone.lossyScale.z)) / 3f;
            sphere.radius = worldRadius / Mathf.Max(0.0005f, avgScale);
            sphere.center = bone.InverseTransformVector(worldCenterOffset);
            sphere.enabled = false;
            if (!cols.Contains(sphere)) cols.Add(sphere);
            ConfigureRagdollJoint(bone, parentRb, lowTwist, highTwist, swing);
            return rb;
        }

        private static Rigidbody AddRagdollLimbCapsule(
            Transform bone, Transform childBone, Rigidbody parentRb, float worldRadius, float fallbackWorldLength, float mass,
            List<Rigidbody> validRbs, List<Collider> cols, float lowTwist, float highTwist, float swing)
        {
            var rb = ConfigureRagdollBody(bone, mass, validRbs);
            var cap = bone.GetComponent<CapsuleCollider>();
            if (cap == null) cap = bone.gameObject.AddComponent<CapsuleCollider>();

            Vector3 s = bone.lossyScale;
            float avgScale = Mathf.Max(0.0005f, (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3f);

            if (childBone != null)
            {
                Vector3 localToChild = bone.InverseTransformPoint(childBone.position);
                float ax = Mathf.Abs(localToChild.x);
                float ay = Mathf.Abs(localToChild.y);
                float az = Mathf.Abs(localToChild.z);
                int dir = ay >= ax && ay >= az ? 1 : (ax >= az ? 0 : 2);
                cap.direction = dir;
                cap.center = localToChild * 0.5f;
                cap.radius = worldRadius / avgScale;
                cap.height = Mathf.Max(localToChild.magnitude, cap.radius * 2.2f);
            }
            else
            {
                cap.direction = 1;
                cap.radius = worldRadius / avgScale;
                cap.height = Mathf.Max(fallbackWorldLength / avgScale, cap.radius * 2.2f);
                cap.center = new Vector3(0f, cap.height * 0.45f, 0f);
            }

            cap.enabled = false;
            if (!cols.Contains(cap)) cols.Add(cap);
            ConfigureRagdollJoint(bone, parentRb, lowTwist, highTwist, swing);
            return rb;
        }

        private void CacheDefaultBones()
        {
            savedBonePose.Clear();
            savedLocalRotations.Clear();
            if (Animator == null) return;
            foreach (var tr in Animator.GetComponentsInChildren<Transform>(true))
            {
                savedBonePose.Add((tr, tr.localPosition, tr.localRotation));
                savedLocalRotations[tr] = tr.localRotation;
            }
        }

        public void AddRecoilKick(float amount = 1f)
        {
            RecoilKick = Mathf.Clamp(RecoilKick + amount, 0f, 1.8f);
        }

        public void TriggerHitFlinch(float amount = 1f)
        {
            HitFlinchWeight = Mathf.Clamp01(Mathf.Max(HitFlinchWeight, amount));
        }

        public void ResetAlivePose(Vector3 position, Quaternion rotation)
        {
            if (collapseRoutine != null)
            {
                StopCoroutine(collapseRoutine);
                collapseRoutine = null;
            }

            IsDead = false;
            IsRagdollKnockedDown = false;
            RecoilKick = 0f;
            HitFlinchWeight = 0f;
            BatSwingPhase = 0f;
            BatOverheadSmash = false;
            BatReverseSlash = false;
            BatCounterSpinActive = false;
            BatCounterSpinAngle = 0f;
            BatAirborneSlamPose = false;
            BossStance = Ch4BossSwordStance.None;
            BossStanceProgress = 0f;
            BossStanceMirror = false;
            curStancePelvisDrop = 0f;
            curStanceSpinePitch = 0f;
            curStanceSpineYaw = 0f;
            curStanceChestRoll = 0f;
            curStanceHeadPitch = 0f;
            curStanceHeadYaw = 0f;
            PanicWeight = 0f;
            SignalWeight = 0f;
            CrouchWeight = 0f;
            StaggerWeight = 0f;
            aimPoseBlend = 0f;

            if (hasNativeRagdoll)
            {
                foreach (var rb in ragdollBodies)
                {
                    if (rb == null) continue;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                }
                foreach (var c in ragdollColliders) if (c != null) c.enabled = false;
            }

            RestoreSavedBones();

            transform.SetPositionAndRotation(position, rotation);
            if (mainCapsule != null) mainCapsule.enabled = true;
            foreach (var hb in GetComponentsInChildren<HeadHitbox>(true))
            {
                var hc = hb != null ? hb.GetComponent<Collider>() : null;
                if (hc != null) hc.enabled = true;
            }
            if (Animator != null)
            {
                Animator.enabled = true;
                if (hasController && Animator.isInitialized) Animator.Rebind();
                Animator.Update(0f);
            }
        }

        private void RestoreSavedBones()
        {
            foreach (var item in savedBonePose)
            {
                if (item.bone != null)
                {
                    item.bone.localPosition = item.localPos;
                    item.bone.localRotation = item.localRot;
                }
            }
        }

        public void TriggerTemporaryRagdollKnockdown(Vector3 hitDirection, float impulse = 7.8f)
        {
            if (IsDead) return;
            IsRagdollKnockedDown = true;
            IsAiming = false;
            CurrentMoveSpeed = 0f;

            var agent = GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled) agent.enabled = false;
            if (mainCapsule != null) mainCapsule.enabled = false;

            if (SuppliedAudio.Current != null && SuppliedAudio.Current.bodyFall != null)
            {
                Ch4SharedAssets.PlayOneShotAt(SuppliedAudio.Current.bodyFall, transform.position, 0.58f, Random.Range(0.92f, 1.12f));
            }

            if (hasNativeRagdoll && Animator != null)
            {
                Animator.enabled = false;
                foreach (var j in Animator.GetComponentsInChildren<CharacterJoint>(true))
                {
                    if (j.connectedBody != null)
                    {
                        j.autoConfigureConnectedAnchor = false;
                        j.connectedAnchor = j.connectedBody.transform.InverseTransformPoint(j.transform.TransformPoint(j.anchor));
                    }
                }
                foreach (var c in ragdollColliders) if (c != null) c.enabled = true;
                Physics.SyncTransforms();

                Vector3 pushDir = new Vector3(hitDirection.x, 0f, hitDirection.z);
                if (pushDir.sqrMagnitude < 0.001f) pushDir = -transform.forward;
                pushDir.Normalize();

                foreach (var rb in ragdollBodies)
                {
                    if (rb == null) continue;
                    rb.isKinematic = false;
                    rb.useGravity = true;

                    float scale = 0.75f;
                    float upLift = 2.1f;
                    if (rb == ragdollPelvisBody)
                    {
                        scale = 1.0f;
                        upLift = 2.6f;
                    }
                    else if (rb == ragdollChestBody || rb == ragdollHeadBody)
                    {
                        scale = 1.15f;
                        upLift = 2.9f;
                    }
                    rb.linearVelocity = pushDir * (impulse * scale) + Vector3.up * upLift;
                }
            }
        }

        public Vector3 RecoverFromTemporaryRagdoll()
        {
            Vector3 landedPos = transform.position;
            if (ragdollPelvisBody != null)
            {
                landedPos = new Vector3(ragdollPelvisBody.position.x, transform.position.y, ragdollPelvisBody.position.z);
                Vector3 rayOrigin = new Vector3(ragdollPelvisBody.position.x, ragdollPelvisBody.position.y + 0.9f, ragdollPelvisBody.position.z);
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 3.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (!hit.transform.IsChildOf(transform))
                    {
                        landedPos = hit.point;
                    }
                }
            }

            IsRagdollKnockedDown = false;
            if (hasNativeRagdoll)
            {
                foreach (var rb in ragdollBodies)
                {
                    if (rb == null) continue;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                }
                foreach (var c in ragdollColliders) if (c != null) c.enabled = false;
            }

            RestoreSavedBones();
            transform.position = landedPos;

            if (mainCapsule != null) mainCapsule.enabled = true;
            foreach (var hb in GetComponentsInChildren<HeadHitbox>(true))
            {
                var hc = hb != null ? hb.GetComponent<Collider>() : null;
                if (hc != null) hc.enabled = true;
            }
            if (Animator != null)
            {
                Animator.enabled = true;
                if (hasController && Animator.isInitialized) Animator.Rebind();
                Animator.Update(0f);
            }

            return landedPos;
        }

        public void TriggerDeathCollapse(Vector3 hitDirection, float impulse = 5.5f)
        {
            if (IsDead) return;
            bool alreadyRagdolled = IsRagdollKnockedDown;
            IsDead = true;
            IsRagdollKnockedDown = false;
            IsAiming = false;
            CurrentMoveSpeed = 0f;

            var agent = GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled) agent.enabled = false;
            if (mainCapsule != null) mainCapsule.enabled = false;
            foreach (var hb in GetComponentsInChildren<HeadHitbox>(true))
            {
                var hc = hb != null ? hb.GetComponent<Collider>() : null;
                if (hc != null) hc.enabled = false;
            }

            if (SuppliedAudio.Current != null && SuppliedAudio.Current.bodyFall != null)
            {
                Ch4SharedAssets.PlayOneShotAt(SuppliedAudio.Current.bodyFall, transform.position, 0.45f, Random.Range(0.9f, 1.08f));
            }

            if (hasNativeRagdoll && Animator != null)
            {
                if (!alreadyRagdolled)
                {
                    Animator.enabled = false;
                    foreach (var j in Animator.GetComponentsInChildren<CharacterJoint>(true))
                    {
                        if (j.connectedBody != null)
                        {
                            j.autoConfigureConnectedAnchor = false;
                            j.connectedAnchor = j.connectedBody.transform.InverseTransformPoint(j.transform.TransformPoint(j.anchor));
                        }
                    }
                    foreach (var c in ragdollColliders) if (c != null) c.enabled = true;
                    Physics.SyncTransforms();
                }

                Vector3 pushDir = new Vector3(hitDirection.x, 0f, hitDirection.z);
                if (pushDir.sqrMagnitude < 0.001f) pushDir = -transform.forward;
                pushDir.Normalize();

                foreach (var rb in ragdollBodies)
                {
                    if (rb == null) continue;
                    rb.isKinematic = false;
                    rb.useGravity = true;

                    float scale = 0.55f;
                    float upLift = 0.45f;
                    if (rb == ragdollChestBody || rb == ragdollHeadBody)
                    {
                        scale = 1.15f;
                        upLift = 0.95f;
                    }
                    else if (rb == ragdollPelvisBody)
                    {
                        scale = 0.72f;
                        upLift = 0.55f;
                    }
                    rb.linearVelocity = pushDir * (impulse * scale) + Vector3.up * upLift;
                }
            }
            else
            {
                if (collapseRoutine != null) StopCoroutine(collapseRoutine);
                collapseRoutine = StartCoroutine(ProceduralCollapseRoutine(hitDirection));
            }
        }

        private IEnumerator ProceduralCollapseRoutine(Vector3 hitDirection)
        {
            if (Animator != null) Animator.enabled = false;

            Vector3 flatDir = new Vector3(hitDirection.x, 0f, hitDirection.z);
            if (flatDir.sqrMagnitude < 0.01f) flatDir = -transform.forward;
            flatDir.Normalize();

            Vector3 fallAxis = Vector3.Cross(Vector3.up, flatDir).normalized;
            Quaternion startRot = transform.rotation;
            Quaternion endRot = Quaternion.AngleAxis(86f, fallAxis) * startRot;
            Vector3 startPos = transform.position;
            Vector3 endPos = startPos + flatDir * 0.55f + Vector3.up * 0.14f;

            float duration = 0.48f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float ease = t * t * (2.2f - 1.2f * t);
                transform.position = Vector3.Lerp(startPos, endPos, ease);
                transform.rotation = Quaternion.Slerp(startRot, endRot, ease);
                yield return null;
            }

            transform.SetPositionAndRotation(endPos, endRot);
        }

        private void Update()
        {
            if (IsDead || IsRagdollKnockedDown || Time.timeScale <= 0f) return;

            RecoilKick = Mathf.MoveTowards(RecoilKick, 0f, Time.deltaTime * 8.5f);
            HitFlinchWeight = Mathf.MoveTowards(HitFlinchWeight, 0f, Time.deltaTime * 6.5f);
            aimPoseBlend = Mathf.MoveTowards(aimPoseBlend, IsAiming ? 1f : 0f, Time.deltaTime * 8f);

            if (Animator != null && hasController && Animator.isActiveAndEnabled && Animator.isInitialized)
            {
                if (!hasMoveSpeedParam && !hasRunRateParam)
                {
                    foreach (var p in Animator.parameters)
                    {
                        if (p.name == "MoveSpeed" && p.type == AnimatorControllerParameterType.Float) hasMoveSpeedParam = true;
                        else if (p.name == "RunRate" && p.type == AnimatorControllerParameterType.Float) hasRunRateParam = true;
                    }
                }
                if (hasMoveSpeedParam)
                {
                    Animator.SetFloat("MoveSpeed", CurrentMoveSpeed);
                    if (hasRunRateParam)
                    {
                        Animator.SetFloat("RunRate", Mathf.Clamp(CurrentMoveSpeed / 3.8f, 0.85f, 1.55f));
                    }
                }
            }

            if (CurrentMoveSpeed > 0.15f)
            {
                proceduralStridePhase += Time.deltaTime * Mathf.Clamp(CurrentMoveSpeed * 2.4f, 4f, 13f);
            }
        }

        private void LateUpdate()
        {
            if (Animator == null || !Animator.isHuman) return;

            if (WeaponTransform != null && WeaponTransform.gameObject.activeSelf != WeaponVisible)
            {
                WeaponTransform.gameObject.SetActive(WeaponVisible);
            }

            if (IsDead || IsRagdollKnockedDown)
            {
                if (WeaponTransform != null && WeaponVisible)
                {
                    var deadHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
                    if (deadHand != null)
                    {
                        WeaponTransform.SetPositionAndRotation(deadHand.position, deadHand.rotation);
                    }
                }
                return;
            }

            // 컨트롤러가 없는 모델은 매 프레임 기준 자세로 복원한 뒤 자연스럽게 양팔을 내린 기본 자세를 잡는다.
            if (!hasController || !Animator.isActiveAndEnabled)
            {
                RestoreSavedBones();
                ApplyRelaxedIdleArmsFallback();
                ApplyProceduralLegs();
            }

            if (CrouchWeight > 0.01f && BossStance == Ch4BossSwordStance.None)
            {
                ApplyCrouchIK(CrouchWeight);
            }

            if (BossStance != Ch4BossSwordStance.None)
            {
                ApplyBossSwordBodyPosture();
            }

            if (StaggerWeight > 0.01f || HitFlinchWeight > 0.01f)
            {
                var spine = Animator.GetBoneTransform(HumanBodyBones.Spine);
                if (spine != null)
                {
                    float tilt = 22f * StaggerWeight - 12f * HitFlinchWeight;
                    spine.rotation = Quaternion.AngleAxis(tilt, transform.right) * spine.rotation;
                }
            }

            // 박진웅의 신호 제스처(오른손을 가볍게 들어 신호)
            if (SignalWeight > 0.01f)
            {
                ApplySignalPose(SignalWeight);
                return;
            }

            // 경비원이 총소리에 뒤돌아본 상태(PanicWeight > 0)에서도 T포즈나 목 회전 없이
            // 자연스럽게 무기를 쥔 상태로 회담장 쪽을 바라보게 한다.
            if (WeaponTransform != null && WeaponVisible)
            {
                if (ActiveWeaponType == Ch4EnemyWeaponType.BaseballBat)
                {
                    ApplyBatPose();
                }
                else
                {
                    ApplyFirearmPose();
                }
            }
        }

        private void ApplyRelaxedIdleArmsFallback()
        {
            Vector3 pelvisPos = GetPelvisWorldPosition();

            // T포즈로 양팔이 옆으로 뻗어 있지 않도록 자연스럽게 허벅지 옆으로 내려둔다.
            var rUp = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLo = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHa = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (rUp != null && rLo != null && rHa != null)
            {
                Vector3 rGoal = pelvisPos + transform.right * 0.25f - Vector3.up * 0.08f + transform.forward * 0.05f;
                SolveTwoBoneIK(rUp, rLo, rHa, rGoal, -transform.forward * 0.7f + transform.right * 0.25f - Vector3.up * 0.35f);
            }

            var lUp = Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLo = Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHa = Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (lUp != null && lLo != null && lHa != null)
            {
                Vector3 lGoal = pelvisPos - transform.right * 0.25f - Vector3.up * 0.08f + transform.forward * 0.05f;
                SolveTwoBoneIK(lUp, lLo, lHa, lGoal, -transform.forward * 0.7f - transform.right * 0.25f - Vector3.up * 0.35f);
            }
        }

        private void ApplyProceduralLegs()
        {
            float amp = CurrentMoveSpeed > 0.15f ? Mathf.Clamp01(CurrentMoveSpeed / 4.2f) * 28f : 0f;
            var lUp = Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var rUp = Animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var lLo = Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var rLo = Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);

            if (amp > 0.5f && lUp != null && rUp != null)
            {
                float s = Mathf.Sin(proceduralStridePhase);
                lUp.rotation = Quaternion.AngleAxis(s * amp, transform.right) * lUp.rotation;
                rUp.rotation = Quaternion.AngleAxis(-s * amp, transform.right) * rUp.rotation;
                if (lLo != null) lLo.rotation = Quaternion.AngleAxis(Mathf.Max(0f, -s) * amp * 0.9f, transform.right) * lLo.rotation;
                if (rLo != null) rLo.rotation = Quaternion.AngleAxis(Mathf.Max(0f, s) * amp * 0.9f, transform.right) * rLo.rotation;
            }
        }

        private void ApplyCrouchIK(float weight)
        {
            float drop = 0.45f * weight;
            var pelvis = GetPelvisBone();
            var lFoot = Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rFoot = Animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (pelvis == null || lFoot == null || rFoot == null) return;

            Vector3 lfPos = lFoot.position;
            Vector3 rfPos = rFoot.position;
            pelvis.position -= Vector3.up * drop;

            SolveTwoBoneIK(
                Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
                Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                lFoot, lfPos, transform.forward);
            SolveTwoBoneIK(
                Animator.GetBoneTransform(HumanBodyBones.RightUpperLeg),
                Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                rFoot, rfPos, transform.forward);

            if (mainCapsule != null)
            {
                mainCapsule.height = Mathf.Lerp(1.78f, 1.25f, weight);
                mainCapsule.center = new Vector3(0f, mainCapsule.height * 0.5f, 0f);
            }
        }

        private void ApplySignalPose(float weight)
        {
            var chest = Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine);
            var rHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (chest != null && rHand != null)
            {
                // 박진웅이 고개를 살짝 돌리며 오른손을 들어 부하에게 발포 신호를 보내는 자연스러운 제스처
                Vector3 signalGoal = chest.position + transform.right * 0.34f + transform.forward * 0.28f + Vector3.up * 0.22f;
                SolveTwoBoneIK(
                    Animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
                    Animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                    rHand, Vector3.Lerp(rHand.position, signalGoal, weight), transform.right - Vector3.up * 0.4f);
            }
        }

        private void ApplyBossSwordBodyPosture()
        {
            float targetDrop = 0f;
            float targetPitch = 0f;   // + = 전방 숙임, - = 후방 젖힘
            float targetYaw = 0f;     // + = 우측 비틀기(오른어깨 뒤로), - = 좌측 비틀기(오른어깨 앞으로)
            float targetRoll = 0f;    // + = 좌측 기울임, - = 우측 기울임
            float targetHeadPitch = 0f;
            float targetHeadYaw = 0f;
            float sign = BossStanceMirror ? -1f : 1f;
            float p = Mathf.Clamp01(BossStanceProgress);
            float sw = Mathf.Clamp01(BatSwingPhase);
            bool airborne = false;

            switch (BossStance)
            {
                case Ch4BossSwordStance.SwordmasterReady:
                {
                    float runRatio = Mathf.Clamp01(CurrentMoveSpeed / 7.5f);
                    // 달릴수록 공격적인 검신 전방 기울임, 정지 시 날카로운 측면 검술 대기 자세
                    targetDrop = Mathf.Lerp(0.08f, 0.14f, runRatio);
                    targetPitch = Mathf.Lerp(8f, 24f, runRatio);
                    targetYaw = Mathf.Lerp(18f, 12f, runRatio);
                    targetRoll = Mathf.Lerp(-4f, -6f, runRatio);
                    break;
                }

                case Ch4BossSwordStance.IaidoDragonCoil:
                {
                    // 던파 검신 맹룡단공참·발도 선딜레이: 극저자세 발도 웅크림!
                    float coil = Mathf.SmoothStep(0.35f, 1f, p);
                    targetDrop = 0.34f * coil;
                    targetPitch = 36f * coil;
                    targetYaw = 46f * sign * coil;
                    targetRoll = -12f * sign * coil;
                    targetHeadPitch = -24f * coil;
                    break;
                }

                case Ch4BossSwordStance.DragonDashCut:
                {
                    // 고속 관통·지그재그 돌진 중: 몸을 낮게 깔고 날카롭게 베고 지나가는 에어로다이내믹 자세
                    targetDrop = 0.24f;
                    targetPitch = 34f;
                    targetYaw = Mathf.Lerp(32f, -44f, p) * sign;
                    targetRoll = -14f * sign;
                    targetHeadPitch = -20f;
                    break;
                }

                case Ch4BossSwordStance.SwordQiDraw:
                {
                    // 소드마스터 검기 발도 & 연격: 명확한 비틀기 선딜레이 → 폭발적 회전 팔로스루
                    if (BatOverheadSmash)
                    {
                        if (sw < 0.42f)
                        {
                            float t = Mathf.SmoothStep(0f, 1f, sw / 0.42f);
                            targetDrop = Mathf.Lerp(0.10f, 0.16f, t);
                            targetPitch = Mathf.Lerp(6f, -18f, t);
                            targetYaw = Mathf.Lerp(14f, 22f, t);
                            targetHeadPitch = 10f * t;
                        }
                        else if (sw < 0.68f)
                        {
                            float t = Mathf.SmoothStep(0f, 1f, (sw - 0.42f) / 0.26f);
                            targetDrop = Mathf.Lerp(0.16f, 0.26f, t);
                            targetPitch = Mathf.Lerp(-18f, 34f, t);
                            targetYaw = Mathf.Lerp(22f, -16f, t);
                            targetHeadPitch = -18f * t;
                        }
                        else
                        {
                            float t = Mathf.SmoothStep(0f, 1f, (sw - 0.68f) / 0.32f);
                            targetDrop = Mathf.Lerp(0.26f, 0.08f, t);
                            targetPitch = Mathf.Lerp(34f, 8f, t);
                            targetYaw = Mathf.Lerp(-16f, 16f, t);
                        }
                    }
                    else
                    {
                        float dir = BatReverseSlash ? -1f : 1f;
                        if (sw < 0.40f)
                        {
                            float t = Mathf.SmoothStep(0f, 1f, sw / 0.40f);
                            targetDrop = Mathf.Lerp(0.10f, 0.24f, t);
                            targetPitch = Mathf.Lerp(10f, 16f, t);
                            targetYaw = Mathf.Lerp(14f * dir, 54f * dir, t);
                            targetRoll = -10f * dir * t;
                        }
                        else if (sw < 0.66f)
                        {
                            float t = Mathf.SmoothStep(0f, 1f, (sw - 0.40f) / 0.26f);
                            targetDrop = Mathf.Lerp(0.24f, 0.20f, t);
                            targetPitch = Mathf.Lerp(16f, 26f, t);
                            targetYaw = Mathf.Lerp(54f * dir, -48f * dir, t);
                            targetRoll = 10f * dir * t;
                        }
                        else
                        {
                            float t = Mathf.SmoothStep(0f, 1f, (sw - 0.66f) / 0.34f);
                            targetDrop = Mathf.Lerp(0.20f, 0.08f, t);
                            targetPitch = Mathf.Lerp(26f, 8f, t);
                            targetYaw = Mathf.Lerp(-48f * dir, 14f, t);
                            targetRoll = Mathf.Lerp(10f * dir, 0f, t);
                        }
                    }
                    break;
                }

                case Ch4BossSwordStance.Ring360Gather:
                {
                    float coil = Mathf.SmoothStep(0.3f, 1f, p);
                    targetDrop = 0.28f * coil;
                    targetPitch = 22f * coil;
                    targetYaw = 58f * coil;
                    targetRoll = -12f * coil;
                    break;
                }

                case Ch4BossSwordStance.Ring360Whirlwind:
                {
                    targetDrop = 0.20f;
                    targetPitch = 24f;
                    targetYaw = -42f * sign;
                    targetRoll = 12f * sign;
                    break;
                }

                case Ch4BossSwordStance.IllusionDancePrep:
                {
                    // 환영검무 개시 전 검신 특유의 가드·발검 자세
                    targetDrop = 0.22f;
                    targetPitch = 14f;
                    targetYaw = 34f;
                    targetRoll = -8f;
                    break;
                }

                case Ch4BossSwordStance.IllusionDanceFlurry:
                {
                    targetDrop = 0.18f;
                    targetPitch = 22f;
                    targetYaw = -40f * sign;
                    targetRoll = 11f * sign;
                    break;
                }

                case Ch4BossSwordStance.IllusionFinaleGather:
                {
                    // 환영검무 막타 대형 검기 예고: 상체를 뒤로 강하게 젖혀 에너지 응축!
                    float charge = Mathf.SmoothStep(0.25f, 1f, p);
                    targetDrop = 0.16f * charge;
                    targetPitch = -22f * charge;
                    targetYaw = 24f * charge;
                    targetRoll = -6f * charge;
                    targetHeadPitch = 14f * charge;
                    break;
                }

                case Ch4BossSwordStance.LeapCrouchCoil:
                {
                    float coil = Mathf.SmoothStep(0.2f, 1f, p);
                    targetDrop = 0.42f * coil;
                    targetPitch = 40f * coil;
                    targetYaw = 24f * coil;
                    targetHeadPitch = -26f * coil;
                    break;
                }

                case Ch4BossSwordStance.LeapAirborneArch:
                {
                    airborne = true;
                    targetDrop = 0f;
                    // 상승(0~0.55): 활처럼 뒤로 젖혀 방망이 치켜세움 / 하강(0.55~1): 앞으로 맹렬히 꺾어 내려찍기!
                    if (p < 0.55f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, p / 0.55f);
                        targetPitch = Mathf.Lerp(10f, -24f, t);
                        targetYaw = 14f * t;
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.55f) / 0.45f);
                        targetPitch = Mathf.Lerp(-24f, 34f, t);
                        targetYaw = Mathf.Lerp(14f, -12f, t);
                    }
                    break;
                }

                case Ch4BossSwordStance.LeapImpactKneel:
                {
                    float recover = Mathf.SmoothStep(0f, 1f, p);
                    targetDrop = Mathf.Lerp(0.38f, 0.10f, recover);
                    targetPitch = Mathf.Lerp(40f, 10f, recover);
                    targetYaw = Mathf.Lerp(-18f, 12f, recover);
                    targetHeadPitch = Mathf.Lerp(-24f, 0f, recover);
                    break;
                }

                case Ch4BossSwordStance.JaxCounterStance:
                {
                    targetDrop = 0.20f;
                    targetPitch = 16f;
                    targetYaw = 22f;
                    targetRoll = -8f;
                    break;
                }

                case Ch4BossSwordStance.AwakeningBurst:
                {
                    float burst = Mathf.Sin(p * Mathf.PI);
                    targetDrop = 0.12f * burst;
                    targetPitch = -20f * burst;
                    targetYaw = 16f * burst;
                    targetHeadPitch = -14f * burst;
                    break;
                }
            }

            // 어떤 자세에서도 머리는 플레이어를 매섭게 응시하도록 상체 비틀림의 상당 부분을 상쇄
            targetHeadYaw = -targetYaw * 0.72f;

            float blend = 1f - Mathf.Exp(-20f * Time.deltaTime);
            curStancePelvisDrop = Mathf.Lerp(curStancePelvisDrop, targetDrop, blend);
            curStanceSpinePitch = Mathf.Lerp(curStanceSpinePitch, targetPitch, blend);
            curStanceSpineYaw = Mathf.Lerp(curStanceSpineYaw, targetYaw, blend);
            curStanceChestRoll = Mathf.Lerp(curStanceChestRoll, targetRoll, blend);
            curStanceHeadPitch = Mathf.Lerp(curStanceHeadPitch, targetHeadPitch, blend);
            curStanceHeadYaw = Mathf.Lerp(curStanceHeadYaw, targetHeadYaw, blend);

            float combinedDrop = Mathf.Max(curStancePelvisDrop, CrouchWeight * 0.45f);
            if (!airborne && combinedDrop > 0.01f)
            {
                ApplyCrouchIK(Mathf.Clamp01(combinedDrop / 0.45f));
            }
            else if (airborne)
            {
                // 체공 중 두 무릎을 살짝 접어 역동적인 공중 도약 실루엣 구성
                var lUpLeg = Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                var lLoLeg = Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                var rUpLeg = Animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                var rLoLeg = Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                if (lUpLeg != null) lUpLeg.rotation = Quaternion.AngleAxis(-28f, transform.right) * lUpLeg.rotation;
                if (lLoLeg != null) lLoLeg.rotation = Quaternion.AngleAxis(54f, transform.right) * lLoLeg.rotation;
                if (rUpLeg != null) rUpLeg.rotation = Quaternion.AngleAxis(-14f, transform.right) * rUpLeg.rotation;
                if (rLoLeg != null) rLoLeg.rotation = Quaternion.AngleAxis(36f, transform.right) * rLoLeg.rotation;
            }

            var spine = Animator.GetBoneTransform(HumanBodyBones.Spine);
            var chest = Animator.GetBoneTransform(HumanBodyBones.Chest);
            var head = Animator.GetBoneTransform(HumanBodyBones.Head);

            if (spine != null)
            {
                float sPitch = chest != null ? curStanceSpinePitch * 0.55f : curStanceSpinePitch;
                float sYaw = chest != null ? curStanceSpineYaw * 0.45f : curStanceSpineYaw;
                float sRoll = chest != null ? curStanceChestRoll * 0.45f : curStanceChestRoll;
                Quaternion qSpine = Quaternion.AngleAxis(sYaw, transform.up)
                                    * Quaternion.AngleAxis(sPitch, transform.right)
                                    * Quaternion.AngleAxis(sRoll, transform.forward);
                spine.rotation = qSpine * spine.rotation;
            }

            if (chest != null)
            {
                Quaternion qChest = Quaternion.AngleAxis(curStanceSpineYaw * 0.55f, transform.up)
                                    * Quaternion.AngleAxis(curStanceSpinePitch * 0.45f, transform.right)
                                    * Quaternion.AngleAxis(curStanceChestRoll * 0.55f, transform.forward);
                chest.rotation = qChest * chest.rotation;
            }

            if (head != null)
            {
                Quaternion qHead = Quaternion.AngleAxis(curStanceHeadYaw, transform.up)
                                   * Quaternion.AngleAxis(curStanceHeadPitch, transform.right);
                head.rotation = qHead * head.rotation;
            }
        }

        private void ApplyBatPose()
        {
            var rUpper = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLower = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            var lUpper = Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLower = Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHand = Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var chest = Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine);
            if (rUpper == null || rLower == null || rHand == null || chest == null) return;

            Vector3 shoulderAnchor = rUpper.position;
            Vector3 pelvisPos = GetPelvisWorldPosition();
            float sway = Mathf.Sin(proceduralStridePhase) * 0.022f;
            float sp = Mathf.Clamp01(BossStanceProgress);
            float sign = BossStanceMirror ? -1f : 1f;

            // 기본 대기 자세: 오른팔을 몸 우측 앞쪽으로 자연스럽게 뻗어 얼굴을 가리지 않으면서
            // 야구방망이 끝(+Y)이 플레이어 쪽을 겨누도록 포즈 구성
            Vector3 readyPalmGoal = BossStance != Ch4BossSwordStance.None
                ? shoulderAnchor + transform.right * 0.22f + transform.forward * 0.38f + Vector3.up * (-0.16f + sway)
                : shoulderAnchor + transform.right * 0.17f + transform.forward * 0.43f + Vector3.up * (-0.18f + sway);
            Quaternion readyBatRot = BossStance != Ch4BossSwordStance.None
                ? transform.rotation * Quaternion.Euler(56f, 10f, -10f)
                : transform.rotation * Quaternion.Euler(62f, -4f, 0f);

            Vector3 rightPalmGoal;
            Quaternion batRot;
            float swingBlend = 0f;
            bool leftTwoHandAssist = false;
            Vector3 rightElbowBend = transform.right * 0.45f - Vector3.up * 0.85f - transform.forward * 0.25f;

            if (BatCounterSpinActive || BossStance == Ch4BossSwordStance.JaxCounterStance)
            {
                // 롤 잭스 E(반격): 오른손을 머리 위로 치켜들고 야구방망이를 프로펠러처럼 고속 회전
                rightPalmGoal = shoulderAnchor
                    - transform.right * 0.03f
                    + transform.forward * 0.14f
                    + Vector3.up * 0.45f;
                batRot = transform.rotation * Quaternion.Euler(0f, BatCounterSpinAngle, 0f) * Quaternion.Euler(86f, 0f, 0f);
                rightElbowBend = transform.right * 0.65f + Vector3.up * 0.35f - transform.forward * 0.15f;
            }
            else if (BossStance == Ch4BossSwordStance.IaidoDragonCoil)
            {
                // 던파 검신 맹룡단공참·발도 선딜레이: 오른손을 우측 허리 뒤 낮게 젖히고 방망이를 뒤로 수평 발도!
                rightPalmGoal = pelvisPos
                    + transform.right * (0.34f * sign)
                    - transform.forward * 0.24f
                    + Vector3.up * 0.04f;
                batRot = transform.rotation * Quaternion.Euler(-84f, 16f * sign, 14f * sign);
                rightElbowBend = transform.right * (0.6f * sign) - transform.forward * 0.7f + Vector3.up * 0.15f;
            }
            else if (BossStance == Ch4BossSwordStance.DragonDashCut)
            {
                // 맹룡단공참·고속 돌진 중: 몸을 낮춘 채 방망이를 수평으로 크게 휘두르며 관통!
                float sweep = Mathf.SmoothStep(0f, 1f, sp);
                Vector3 fromPos = shoulderAnchor + transform.right * (0.38f * sign) - transform.forward * 0.18f - Vector3.up * 0.10f;
                Vector3 toPos = shoulderAnchor - transform.right * (0.28f * sign) + transform.forward * 0.44f - Vector3.up * 0.06f;
                rightPalmGoal = Vector3.Lerp(fromPos, toPos, sweep);
                batRot = Quaternion.Slerp(
                    transform.rotation * Quaternion.Euler(-74f, 52f * sign, 18f * sign),
                    transform.rotation * Quaternion.Euler(84f, -86f * sign, -14f * sign),
                    sweep);
                rightElbowBend = transform.right * (0.55f * sign) - Vector3.up * 0.65f - transform.forward * 0.35f;
            }
            else if (BossStance == Ch4BossSwordStance.Ring360Gather)
            {
                // 360도 검기폭풍 선딜레이: 배트를 가슴·허리 앞에서 수평으로 당겨 감은 자세
                rightPalmGoal = chest.position
                    + transform.right * 0.34f
                    - transform.forward * 0.08f
                    - Vector3.up * 0.10f;
                batRot = transform.rotation * Quaternion.Euler(82f, 108f, -12f);
                rightElbowBend = transform.right * 0.75f - transform.forward * 0.55f - Vector3.up * 0.30f;
            }
            else if (BossStance == Ch4BossSwordStance.Ring360Whirlwind)
            {
                // 360도 검기폭풍 전개: 오른팔을 바깥으로 길게 뻗어 수평 회전 베기
                rightPalmGoal = shoulderAnchor
                    + transform.right * (0.36f * -sign)
                    + transform.forward * 0.36f
                    - Vector3.up * 0.04f;
                batRot = transform.rotation * Quaternion.Euler(86f, -88f * sign, 0f);
                rightElbowBend = transform.right * 0.40f - Vector3.up * 0.70f - transform.forward * 0.25f;
            }
            else if (BossStance == Ch4BossSwordStance.IllusionDancePrep)
            {
                // 환영검무 선딜레이: 오른손을 우측 어깨 위로 사선 거상(擧上)해 검무 시동 예고
                rightPalmGoal = shoulderAnchor
                    + transform.right * 0.30f
                    - transform.forward * 0.06f
                    + Vector3.up * 0.32f;
                batRot = transform.rotation * Quaternion.Euler(-38f, 34f, -26f);
                rightElbowBend = transform.right * 0.72f - transform.forward * 0.35f + Vector3.up * 0.12f;
            }
            else if (BossStance == Ch4BossSwordStance.IllusionFinaleGather)
            {
                // 환영검무 막타 대형 검기 예고: 양손을 머리 위 뒤로 크게 들어올려 힘껏 모으는 필살기 자세!
                rightPalmGoal = shoulderAnchor
                    + transform.right * 0.10f
                    - transform.forward * 0.14f
                    + Vector3.up * 0.48f;
                batRot = transform.rotation * Quaternion.Euler(-58f, 4f, -6f);
                rightElbowBend = transform.right * 0.55f + Vector3.up * 0.32f - transform.forward * 0.30f;
                leftTwoHandAssist = true;
            }
            else if (BossStance == Ch4BossSwordStance.LeapCrouchCoil)
            {
                // 도약 강타 직전 깊은 웅크림: 방망이를 오른쪽 뒤 낮게 당겨 도약 준비
                rightPalmGoal = pelvisPos
                    + transform.right * 0.32f
                    - transform.forward * 0.22f
                    + Vector3.up * 0.06f;
                batRot = transform.rotation * Quaternion.Euler(-70f, 24f, -12f);
                rightElbowBend = transform.right * 0.65f - transform.forward * 0.65f + Vector3.up * 0.15f;
            }
            else if (BatAirborneSlamPose || BossStance == Ch4BossSwordStance.LeapAirborneArch)
            {
                // 도약 지면 강타 체공: 상승 시 머리 위 뒤로 최대한 젖혔다 하강 시 앞으로 강하게 내리찍기!
                float slamT = Mathf.Clamp01((sp - 0.55f) / 0.45f);
                Vector3 cockedPos = shoulderAnchor + transform.right * 0.08f - transform.forward * 0.12f + Vector3.up * 0.50f;
                Vector3 dropPos = shoulderAnchor + transform.right * 0.04f + transform.forward * 0.42f + Vector3.up * 0.16f;
                rightPalmGoal = Vector3.Lerp(cockedPos, dropPos, slamT);
                batRot = Quaternion.Slerp(
                    transform.rotation * Quaternion.Euler(-62f, 0f, -4f),
                    transform.rotation * Quaternion.Euler(78f, 0f, 0f),
                    slamT);
                rightElbowBend = transform.right * 0.55f + Vector3.up * 0.22f - transform.forward * 0.30f;
                leftTwoHandAssist = true;
            }
            else if (BossStance == Ch4BossSwordStance.LeapImpactKneel)
            {
                // 도약 지면 강타 착지: 지면에 방망이를 내리꽂은 뒤 천천히 일으켜 세움
                float rec = Mathf.SmoothStep(0f, 1f, sp);
                Vector3 slammedPos = shoulderAnchor + transform.right * 0.06f + transform.forward * 0.44f - Vector3.up * 0.32f;
                rightPalmGoal = Vector3.Lerp(slammedPos, readyPalmGoal, rec);
                batRot = Quaternion.Slerp(transform.rotation * Quaternion.Euler(126f, -4f, 0f), readyBatRot, rec);
                leftTwoHandAssist = rec < 0.45f;
            }
            else if (BossStance == Ch4BossSwordStance.AwakeningBurst)
            {
                // 2페이즈 각성 포효: 방망이를 우측 아래 뒤로 힘껏 내리며 기 폭발!
                rightPalmGoal = pelvisPos + transform.right * 0.44f - transform.forward * 0.14f + Vector3.up * 0.06f;
                batRot = transform.rotation * Quaternion.Euler(138f, 28f, -24f);
                rightElbowBend = transform.right * 0.65f - transform.forward * 0.50f - Vector3.up * 0.20f;
            }
            else if (BatSwingPhase > 0.001f)
            {
                float p = Mathf.Clamp01(BatSwingPhase);
                swingBlend = Mathf.Sin(p * Mathf.PI);

                if (BatOverheadSmash)
                {
                    leftTwoHandAssist = BossStance != Ch4BossSwordStance.None && p < 0.62f;
                    if (p < 0.40f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, p / 0.40f);
                        rightPalmGoal = Vector3.Lerp(
                            readyPalmGoal,
                            shoulderAnchor + transform.right * 0.12f + Vector3.up * 0.46f - transform.forward * 0.10f,
                            t);
                        batRot = Quaternion.Slerp(
                            readyBatRot,
                            transform.rotation * Quaternion.Euler(-58f, 4f, -8f),
                            t);
                    }
                    else if (p < 0.64f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.40f) / 0.24f);
                        rightPalmGoal = Vector3.Lerp(
                            shoulderAnchor + transform.right * 0.12f + Vector3.up * 0.46f - transform.forward * 0.10f,
                            shoulderAnchor + transform.right * 0.02f - Vector3.up * 0.28f + transform.forward * 0.50f,
                            t);
                        batRot = Quaternion.Slerp(
                            transform.rotation * Quaternion.Euler(-58f, 4f, -8f),
                            transform.rotation * Quaternion.Euler(122f, -6f, 0f),
                            t);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.64f) / 0.36f);
                        rightPalmGoal = Vector3.Lerp(
                            shoulderAnchor + transform.right * 0.02f - Vector3.up * 0.28f + transform.forward * 0.50f,
                            readyPalmGoal,
                            t);
                        batRot = Quaternion.Slerp(
                            transform.rotation * Quaternion.Euler(122f, -6f, 0f),
                            readyBatRot,
                            t);
                    }
                }
                else if (BatReverseSlash)
                {
                    // 역방향 가로 베기 (좌 → 우, 환영검무·연속 콤보 교차 베기용)
                    if (p < 0.34f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, p / 0.34f);
                        rightPalmGoal = Vector3.Lerp(
                            readyPalmGoal,
                            shoulderAnchor - transform.right * 0.30f + Vector3.up * 0.02f + transform.forward * 0.32f,
                            t);
                        batRot = Quaternion.Slerp(
                            readyBatRot,
                            transform.rotation * Quaternion.Euler(78f, -86f, 0f),
                            t);
                    }
                    else if (p < 0.60f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.34f) / 0.26f);
                        rightPalmGoal = Vector3.Lerp(
                            shoulderAnchor - transform.right * 0.30f + Vector3.up * 0.02f + transform.forward * 0.32f,
                            shoulderAnchor + transform.right * 0.42f + Vector3.up * 0.06f + transform.forward * 0.30f,
                            t);
                        batRot = Quaternion.Slerp(
                            transform.rotation * Quaternion.Euler(78f, -86f, 0f),
                            transform.rotation * Quaternion.Euler(84f, 96f, 0f),
                            t);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.60f) / 0.40f);
                        rightPalmGoal = Vector3.Lerp(
                            shoulderAnchor + transform.right * 0.42f + Vector3.up * 0.06f + transform.forward * 0.30f,
                            readyPalmGoal,
                            t);
                        batRot = Quaternion.Slerp(
                            transform.rotation * Quaternion.Euler(84f, 96f, 0f),
                            readyBatRot,
                            t);
                    }
                }
                else
                {
                    if (p < 0.36f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, p / 0.36f);
                        rightPalmGoal = Vector3.Lerp(
                            readyPalmGoal,
                            shoulderAnchor + transform.right * 0.38f + Vector3.up * 0.06f - transform.forward * 0.14f,
                            t);
                        batRot = Quaternion.Slerp(
                            readyBatRot,
                            transform.rotation * Quaternion.Euler(76f, 104f, 0f),
                            t);
                    }
                    else if (p < 0.62f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.36f) / 0.26f);
                        rightPalmGoal = Vector3.Lerp(
                            shoulderAnchor + transform.right * 0.38f + Vector3.up * 0.06f - transform.forward * 0.14f,
                            shoulderAnchor - transform.right * 0.28f - Vector3.up * 0.06f + transform.forward * 0.46f,
                            t);
                        batRot = Quaternion.Slerp(
                            transform.rotation * Quaternion.Euler(76f, 104f, 0f),
                            transform.rotation * Quaternion.Euler(84f, -78f, 0f),
                            t);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.62f) / 0.38f);
                        rightPalmGoal = Vector3.Lerp(
                            shoulderAnchor - transform.right * 0.28f - Vector3.up * 0.06f + transform.forward * 0.46f,
                            readyPalmGoal,
                            t);
                        batRot = Quaternion.Slerp(
                            transform.rotation * Quaternion.Euler(84f, -78f, 0f),
                            readyBatRot,
                            t);
                    }
                }
            }
            else
            {
                rightPalmGoal = readyPalmGoal;
                batRot = readyBatRot;
            }

            // 오른손 파지 정렬 (Synty / Blender 단일 손가락 리그 / 일반 리그 모두 자연스럽게 손바닥 안에 그립 밀착)
            if (isSyntyHandRig)
            {
                ComputeSyntyRightHandBasis(batRot, true, rLower, rHand, out Quaternion rightHandRot, out Vector3 rightPalmOffset);
                SolveTwoBoneIK(rUpper, rLower, rHand, rightPalmGoal - rightPalmOffset, rightElbowBend);
                rHand.rotation = rightHandRot;
                WeaponTransform.SetPositionAndRotation(rHand.position + rightPalmOffset, batRot);
                SetSafeFingerCurl(true, 1f, false);
            }
            else if (rightSingleFinger != null)
            {
                // Blender 휴머노이드(Transaction contact / Park Jinwoong):
                // Hand.R: +Z = 엄지, +Y = 손가락 뻗는 방향(전완 연장), +X = 손바닥 안쪽(그립 감싸기)
                // 말린 손가락(Finger.R) 안쪽 오목한 파지 홈 중심에 배트 손잡이가 정확히 들어가도록 오프셋 정밀 정렬
                Vector3 batUp = (batRot * Vector3.up).normalized;
                Vector3 batFwd = (batRot * Vector3.forward).normalized;
                Vector3 thumbDir = (batUp * 0.92f - batFwd * 0.39f).normalized;
                Vector3 fingerDir = (batFwd * 0.92f + batUp * 0.39f).normalized;
                Vector3 palmDir = Vector3.Cross(fingerDir, thumbDir).normalized;

                float handLen = Vector3.Distance(rHand.position, rightSingleFinger.position);
                float palmAlongFinger = Mathf.Clamp(handLen * 1.66f, 0.130f, 0.175f);
                Vector3 rightPalmOffset = fingerDir * palmAlongFinger + palmDir * 0.056f - thumbDir * 0.024f;

                SolveTwoBoneIK(rUpper, rLower, rHand, rightPalmGoal - rightPalmOffset, rightElbowBend);
                rHand.rotation = Quaternion.LookRotation(thumbDir, fingerDir);
                WeaponTransform.SetPositionAndRotation(rHand.position + rightPalmOffset, batRot);
                SetSafeFingerCurl(true, 1f, false);
            }
            else
            {
                WeaponTransform.SetPositionAndRotation(rightPalmGoal, batRot);
                Vector3 rightWristGoal = rightPalmGoal - (batRot * Vector3.forward) * 0.055f;
                SolveTwoBoneIK(rUpper, rLower, rHand, rightWristGoal, rightElbowBend);
                SetSafeFingerCurl(true, 0.92f, false);
            }

            // 왼팔: 검신·소드마스터 자세에 맞춘 역동적인 균형·검지 가드·양손 지지 포즈
            if (lUpper != null && lLower != null && lHand != null)
            {
                Vector3 lGoal;
                Vector3 lElbowBend = -transform.right * 0.65f - transform.forward * 0.55f - Vector3.up * 0.45f;
                float lCurl = 0.65f;

                if (leftTwoHandAssist && WeaponTransform != null)
                {
                    // 도약 강타·환영검무 막타·오버헤드 강타 시 왼손이 배트 하단 그립을 힘차게 받침
                    Vector3 batDown = -(batRot * Vector3.up).normalized;
                    lGoal = WeaponTransform.position + batDown * 0.08f - transform.right * 0.05f;
                    lElbowBend = -transform.right * 0.72f + transform.forward * 0.25f - Vector3.up * 0.35f;
                    lCurl = 0.92f;
                }
                else if (BatCounterSpinActive || BossStance == Ch4BossSwordStance.JaxCounterStance)
                {
                    // 반격 자세: 왼팔을 가슴 앞으로 세워 방어 가드
                    lGoal = chest.position - transform.right * 0.04f + transform.forward * 0.30f + Vector3.up * 0.04f;
                    lElbowBend = -transform.right * 0.75f - Vector3.up * 0.55f;
                    lCurl = 0.85f;
                }
                else if (BossStance == Ch4BossSwordStance.IaidoDragonCoil)
                {
                    // 발도 웅크림: 왼손을 전방 하단으로 뻗어 돌진 경로 조준 (검신 발도/맹룡 특유의 왼손 포즈!)
                    lGoal = chest.position - transform.right * (0.14f * sign) + transform.forward * 0.44f - Vector3.up * 0.14f;
                    lElbowBend = -transform.right * 0.60f - Vector3.up * 0.75f;
                    lCurl = 0.25f;
                }
                else if (BossStance == Ch4BossSwordStance.DragonDashCut)
                {
                    // 고속 질주 베기: 왼팔을 뒤로 크게 뻗어 에어로다이내믹 균형 유지
                    lGoal = pelvisPos - transform.right * (0.34f * sign) - transform.forward * 0.28f + Vector3.up * 0.12f;
                    lElbowBend = -transform.right * 0.55f - transform.forward * 0.75f + Vector3.up * 0.15f;
                    lCurl = 0.35f;
                }
                else if (BossStance == Ch4BossSwordStance.IllusionDancePrep)
                {
                    // 환영검무 시동: 왼손을 얼굴·가슴 앞쪽으로 세운 소드마스터 검지 가드!
                    lGoal = chest.position - transform.right * 0.06f + transform.forward * 0.34f + Vector3.up * 0.14f;
                    lElbowBend = -transform.right * 0.70f - Vector3.up * 0.60f;
                    lCurl = 0.20f;
                }
                else if (BossStance == Ch4BossSwordStance.Ring360Gather)
                {
                    // 360도 검기 응축: 왼손을 가슴 앞 배트 근처로 끌어당겨 기 응축
                    lGoal = chest.position - transform.right * 0.08f + transform.forward * 0.28f - Vector3.up * 0.06f;
                    lElbowBend = -transform.right * 0.75f - Vector3.up * 0.55f;
                    lCurl = 0.75f;
                }
                else if (BossStance == Ch4BossSwordStance.Ring360Whirlwind || BossStance == Ch4BossSwordStance.IllusionDanceFlurry)
                {
                    // 고속 회전·난무 중 오른팔 반대쪽으로 왼팔을 강하게 뻗어 원심력 밸런스 표현
                    lGoal = chest.position - transform.right * (0.42f * sign) - transform.forward * 0.12f + Vector3.up * 0.06f;
                    lElbowBend = -transform.right * 0.70f - transform.forward * 0.50f;
                    lCurl = 0.50f;
                }
                else if (BossStance == Ch4BossSwordStance.AwakeningBurst)
                {
                    lGoal = pelvisPos - transform.right * 0.42f + transform.forward * 0.18f + Vector3.up * 0.04f;
                    lCurl = 0.95f;
                }
                else if (BossStance == Ch4BossSwordStance.SwordmasterReady)
                {
                    // 검신 기본 태세: 왼손을 전방 하단 가드 위치에 자연스럽게 세움
                    lGoal = chest.position - transform.right * 0.20f + transform.forward * 0.26f - Vector3.up * (0.12f + sway * 0.6f);
                    lElbowBend = -transform.right * 0.65f - transform.forward * 0.35f - Vector3.up * 0.65f;
                    lCurl = 0.45f;
                }
                else
                {
                    Vector3 lIdleGoal = pelvisPos
                        - transform.right * 0.27f
                        + transform.forward * 0.10f
                        + Vector3.up * (0.05f - sway * 0.7f);
                    Vector3 lSwingGoal = pelvisPos
                        - transform.right * 0.34f
                        - transform.forward * 0.14f
                        + Vector3.up * 0.15f;
                    lGoal = Vector3.Lerp(lIdleGoal, lSwingGoal, swingBlend);
                }

                SolveTwoBoneIK(lUpper, lLower, lHand, lGoal, lElbowBend);
                SetSafeFingerCurl(false, lCurl, false);
            }
        }

        private void ApplyFirearmPose()
        {
            var rUpper = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLower = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            var lUpper = Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var lLower = Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var lHand = Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var chest = Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine);
            if (rUpper == null || rLower == null || rHand == null || chest == null) return;

            bool longGun = ActiveWeaponType == Ch4EnemyWeaponType.Rifle
                           || ActiveWeaponType == Ch4EnemyWeaponType.Shotgun
                           || ActiveWeaponType == Ch4EnemyWeaponType.Sniper;

            bool oneHandPistol = !longGun && OneHandedPistolAim;
            float aimT = Mathf.SmoothStep(0f, 1f, aimPoseBlend);

            if (aimT > 0.01f && longGun)
            {
                chest.rotation = Quaternion.AngleAxis(-18f * aimT, transform.up) * chest.rotation;
            }
            else if (aimT > 0.01f && oneHandPistol)
            {
                // 한손 사격 시 오른어깨가 자연스럽게 앞을 향하도록 상체를 살짝 틀어준다.
                chest.rotation = Quaternion.AngleAxis(-14f * aimT, transform.up) * chest.rotation;
            }

            Vector3 shoulderAnchor = rUpper.position;
            Vector3 aimTarget = AimWorldPoint.sqrMagnitude > 0.01f
                ? AimWorldPoint
                : chest.position + transform.forward * 16f;

            Vector3 aimDirRaw = aimTarget - shoulderAnchor;
            if (aimDirRaw.sqrMagnitude < 0.04f) aimDirRaw = transform.forward;
            aimDirRaw.Normalize();

            // 조준 시:
            //   - 한손 권총(박진웅 등): 오른팔을 어깨 높이로 자연스럽게 곧게 뻗어 정면 조준
            //   - 일반 권총: 오른팔 전방 조준 / 장총: 오른어깨 앞 견착
            Vector3 aimOrigin;
            if (longGun)
            {
                aimOrigin = shoulderAnchor + transform.forward * 0.26f - transform.right * 0.02f - Vector3.up * 0.03f;
            }
            else if (oneHandPistol)
            {
                float upperLen = Vector3.Distance(rUpper.position, rLower.position);
                float lowerLen = Vector3.Distance(rLower.position, rHand.position);
                float handForwardComp = rightSingleFinger != null
                    ? Mathf.Clamp(Vector3.Distance(rHand.position, rightSingleFinger.position) * 1.90f, 0.155f, 0.205f)
                    : 0.075f;
                // 손목(rHand)이 팔 전체 길이의 약 96.5%까지 뻗도록 손바닥 오프셋을 포함한 전방 목표점 계산
                float wristReach = Mathf.Clamp((upperLen + lowerLen) * 0.965f, 0.44f, 0.68f);
                aimOrigin = shoulderAnchor + aimDirRaw * (wristReach + handForwardComp) - Vector3.up * 0.02f;
            }
            else
            {
                aimOrigin = shoulderAnchor + transform.forward * 0.44f - transform.right * 0.03f - Vector3.up * 0.02f;
            }

            Vector3 aimDir = aimTarget - aimOrigin;
            if (aimDir.sqrMagnitude < 0.04f) aimDir = aimDirRaw;
            aimDir.Normalize();

            Vector3 aimPalmPos = aimOrigin - aimDir * (RecoilKick * 0.04f) + Vector3.up * (RecoilKick * 0.018f);
            Quaternion aimGunRot = Quaternion.LookRotation(aimDir, Vector3.up)
                                   * Quaternion.Euler(-RecoilKick * (longGun ? 4.2f : 7.5f), 0f, 0f);

            // 대기(경계) 포즈:
            //   - 모든 캐릭터(Generic_Characters 포함)에서 실제 골반 높이를 사용해 바닥으로 총이 떨어지지 않도록 보정
            //   - 장총: 가슴 앞을 비스듬히 가로지르는 전술 로우 레디 파지
            //   - 권총: 오른팔꿈치를 몸통 옆·뒤로 자연스럽게 붙인 채, 오른손이 오른 허벅지 앞쪽 옆에서 권총 손잡이를 쥐고
            //           총구를 아래 전방(38도)으로 자연스럽게 내린 경호원 대기 자세
            float walkSway = Mathf.Sin(proceduralStridePhase) * 0.015f;
            Vector3 pelvisPos = GetPelvisWorldPosition();
            Vector3 pistolReadyAnchor = pelvisPos
                + transform.right * 0.25f
                + transform.forward * 0.19f
                + Vector3.up * (-0.01f + walkSway);

            Vector3 readyPalmPos = longGun
                ? chest.position + transform.right * 0.14f + transform.forward * 0.25f + Vector3.up * (0.01f + walkSway)
                : pistolReadyAnchor;

            Quaternion readyGunRot = longGun
                ? transform.rotation * Quaternion.Euler(20f, -32f, 4f)
                : transform.rotation * Quaternion.Euler(38f, -8f, -5f);

            Vector3 finalPalmPos = Vector3.Lerp(readyPalmPos, aimPalmPos, aimT);
            Quaternion finalGunRot = Quaternion.Slerp(readyGunRot, aimGunRot, aimT);

            // 팔꿈치 방향: 한손 사격 시 팔꿈치를 자연스럽게 아래로 유지해 얼굴 앞으로 꺾이지 않게 한다.
            Vector3 aimElbowBend = oneHandPistol
                ? -Vector3.up * 0.90f + transform.right * 0.25f - transform.forward * 0.22f
                : transform.right * 0.48f - transform.forward * 0.45f - Vector3.up * 0.78f;

            Vector3 rightElbowBend = Vector3.Lerp(
                -transform.forward * 0.88f + transform.right * 0.18f - Vector3.up * 0.28f,
                aimElbowBend,
                longGun ? 1f : aimT);

            if (isSyntyHandRig)
            {
                ComputeSyntyRightHandBasis(finalGunRot, false, rLower, rHand, out Quaternion rightHandRot, out Vector3 rightPalmOffset);
                SolveTwoBoneIK(rUpper, rLower, rHand, finalPalmPos - rightPalmOffset, rightElbowBend);
                rHand.rotation = rightHandRot;
                // 풀린 오른손바닥 중심에 총기 그립을 정확히 밀착해 손과 총 사이에 틈이 생기지 않게 한다.
                WeaponTransform.SetPositionAndRotation(rHand.position + rightPalmOffset, finalGunRot);
                SetSafeFingerCurl(true, 1f, true);
            }
            else if (rightSingleFinger != null)
            {
                // Blender 휴머노이드(Park Jinwoong 등, 실제 바인드 포즈 검증):
                // Hand.R: +Y = 손가락 끝 방향(wrist->fingers), +X = 손바닥 안쪽(palm inward), +Z = 엄지 방향(thumb up)
                Vector3 gunFwd = finalGunRot * Vector3.forward;
                Vector3 gunRight = finalGunRot * Vector3.right;
                Vector3 gunUp = finalGunRot * Vector3.up;

                Vector3 fingerDir = (gunFwd - gunUp * 0.16f).normalized;
                Vector3 thumbDir = Vector3.Cross(-gunRight, fingerDir).normalized;
                if (thumbDir.sqrMagnitude < 0.001f) thumbDir = gunUp;

                float handLen = Vector3.Distance(rHand.position, rightSingleFinger.position);
                float palmForward = Mathf.Clamp(handLen * 1.90f, 0.155f, 0.205f);
                Vector3 palmOffset = fingerDir * palmForward - gunRight * 0.052f - gunUp * 0.032f;

                SolveTwoBoneIK(rUpper, rLower, rHand, finalPalmPos - palmOffset, rightElbowBend);
                // LookRotation(+Z = thumbDir, +Y = fingerDir) => +X = Cross(+Y, +Z) = -gunRight (손바닥이 그립을 안쪽으로 감쌈)
                rHand.rotation = Quaternion.LookRotation(thumbDir, fingerDir);
                WeaponTransform.SetPositionAndRotation(rHand.position + palmOffset, finalGunRot);
                SetSafeFingerCurl(true, 1f, true);
            }
            else
            {
                WeaponTransform.SetPositionAndRotation(finalPalmPos, finalGunRot);
                Vector3 rightWristPos = finalPalmPos - (finalGunRot * Vector3.forward) * 0.058f - (finalGunRot * Vector3.up) * 0.016f;
                SolveTwoBoneIK(rUpper, rLower, rHand, rightWristPos, rightElbowBend);
                SetSafeFingerCurl(true, 1f, true);
            }

            // 왼손 IK:
            //   - 장총: 항상 핸드가드/펌프(LeftHandGripTransform)를 받침
            //   - 한손 권총 사격(박진웅): 왼팔은 자연스럽게 왼쪽 허벅지 옆으로 내려둔다.
            //   - 일반 권총: 조준 시 양손 지지, 대기 중에는 허벅지 옆 자연 하강
            if (lUpper != null && lLower != null && lHand != null)
            {
                if (longGun)
                {
                    Vector3 leftPalmPos = LeftHandGripTransform != null
                        ? LeftHandGripTransform.position
                        : WeaponTransform.TransformPoint(WeaponConfig.leftHandForendLocalOffset);

                    if (isSyntyHandRig)
                    {
                        ComputeSyntyLeftHandBasis(finalGunRot, true, false, lLower, lHand, out Quaternion leftHandRot, out Vector3 leftPalmOffset);
                        SolveTwoBoneIK(lUpper, lLower, lHand, leftPalmPos - leftPalmOffset, -transform.right * 0.40f - transform.forward * 0.35f - Vector3.up * 0.90f);
                        lHand.rotation = leftHandRot;
                        SetSafeFingerCurl(false, 0.85f, false);
                    }
                    else
                    {
                        Vector3 leftWristPos = leftPalmPos - (finalGunRot * Vector3.forward) * 0.055f - (finalGunRot * Vector3.up) * 0.025f;
                        SolveTwoBoneIK(lUpper, lLower, lHand, leftWristPos, -transform.right * 0.45f - Vector3.up * 0.95f);
                        SetSafeFingerCurl(false, 0.90f, false);
                    }
                }
                else if (oneHandPistol)
                {
                    Vector3 lRelaxed = pelvisPos - transform.right * 0.24f - Vector3.up * 0.10f + transform.forward * 0.03f;
                    SolveTwoBoneIK(lUpper, lLower, lHand, lRelaxed, -transform.forward * 0.72f - transform.right * 0.22f - Vector3.up * 0.45f);
                    SetSafeFingerCurl(false, 0.15f, false);
                }
                else if (aimT > 0.2f)
                {
                    Vector3 supportPalm = WeaponTransform.position - (finalGunRot * Vector3.right) * 0.022f - (finalGunRot * Vector3.up) * 0.012f;
                    if (isSyntyHandRig)
                    {
                        ComputeSyntyLeftHandBasis(finalGunRot, false, false, lLower, lHand, out Quaternion leftHandRot, out Vector3 leftPalmOffset);
                        Vector3 blendedLeft = Vector3.Lerp(lHand.position, supportPalm - leftPalmOffset, aimT);
                        SolveTwoBoneIK(lUpper, lLower, lHand, blendedLeft, -transform.right * 0.45f - transform.forward * 0.35f - Vector3.up * 0.85f);
                        lHand.rotation = Quaternion.Slerp(lHand.rotation, leftHandRot, aimT);
                        SetSafeFingerCurl(false, aimT * 0.9f, false);
                    }
                    else
                    {
                        Vector3 leftWristGoal = supportPalm - (finalGunRot * Vector3.forward) * 0.062f;
                        Vector3 blendedLeft = Vector3.Lerp(lHand.position, leftWristGoal, aimT);
                        SolveTwoBoneIK(lUpper, lLower, lHand, blendedLeft, -transform.right * 0.55f - Vector3.up * 0.85f);
                        SetSafeFingerCurl(false, aimT * 0.9f, false);
                    }
                }
                else if (!hasController || (Vector3.Distance(lHand.position, lUpper.position) > 0.45f && lHand.position.y > pelvisPos.y + 0.25f))
                {
                    // 혹시 왼팔이 T포즈 높이로 떠 있다면 강제로 왼쪽 허벅지 옆 자연 대기 위치로 내려준다.
                    Vector3 lRelaxed = pelvisPos - transform.right * 0.24f - Vector3.up * 0.06f + transform.forward * 0.05f;
                    SolveTwoBoneIK(lUpper, lLower, lHand, lRelaxed, -transform.forward * 0.7f - transform.right * 0.25f - Vector3.up * 0.4f);
                }
            }
        }

        /// <summary>
        /// Synty Hand_R 로컬 축(+X=손가락 끝, +Y=손바닥 정면, -Z=엄지, +Z=새끼손가락)을
        /// 무기 손잡이에 맞춰 정확히 정렬하고, 손목(Hand_R)에서 손바닥 파지 중심까지의 월드 오프셋을 반환한다.
        /// </summary>
        private static void ComputeSyntyRightHandBasis(
            Quaternion weaponRot,
            bool isBat,
            Transform rLower,
            Transform rHand,
            out Quaternion rightHandRot,
            out Vector3 palmWorldOffset)
        {
            Vector3 gunRight = weaponRot * Vector3.right;
            Vector3 gunUp = weaponRot * Vector3.up;
            Vector3 gunForward = weaponRot * Vector3.forward;

            // 손가락(+X)은 총구 전방(손잡이 각도 보정 포함), 손바닥(+Y)은 그립 안쪽(-gunRight), 새끼손가락(+Z)은 아래(-gunUp)
            Vector3 fingerDir = isBat ? gunForward : (gunForward - gunUp * 0.14f).normalized;
            Vector3 palmDir = -gunRight;
            Vector3 pinkyDir = Vector3.Cross(fingerDir, palmDir).normalized;
            palmDir = Vector3.Cross(pinkyDir, fingerDir).normalized;

            // Unity Quaternion.LookRotation(Z, Y) => +Z = pinkyDir, +Y = palmDir, +X = Cross(Y, Z) = fingerDir
            rightHandRot = Quaternion.LookRotation(pinkyDir, palmDir);

            float handScale = (rLower != null && rHand != null)
                ? Mathf.Clamp(Vector3.Distance(rLower.position, rHand.position) / 0.271f, 0.65f, 1.5f)
                : 1f;

            palmWorldOffset = isBat
                ? (fingerDir * 0.080f + palmDir * 0.034f) * handScale
                : (fingerDir * 0.082f + palmDir * 0.032f + pinkyDir * 0.005f) * handScale;
        }

        /// <summary>
        /// Synty Hand_L 로컬 축(-X=손가락 끝, -Y=손바닥 정면, +Z=엄지)을
        /// 장총 핸드가드 받침 / 권총 양손 지지 / 야구방망이 하단 파지에 맞춰 정렬한다.
        /// </summary>
        private static void ComputeSyntyLeftHandBasis(
            Quaternion weaponRot,
            bool isLongGunForend,
            bool isBat,
            Transform lLower,
            Transform lHand,
            out Quaternion leftHandRot,
            out Vector3 palmWorldOffset)
        {
            Vector3 gunRight = weaponRot * Vector3.right;
            Vector3 gunUp = weaponRot * Vector3.up;
            Vector3 gunForward = weaponRot * Vector3.forward;

            Vector3 fingerDir;
            Vector3 palmDir;
            if (isLongGunForend)
            {
                fingerDir = (gunForward * 0.50f + gunRight * 0.86f).normalized;
                palmDir = (gunUp * 0.85f + gunRight * 0.30f).normalized;
            }
            else
            {
                fingerDir = isBat ? gunForward : (gunForward - gunUp * 0.14f).normalized;
                palmDir = gunRight;
            }

            // Hand_L은 -X = fingerDir, -Y = palmDir 이므로 +X = -fingerDir, +Y = -palmDir, +Z = Cross(+X, +Y)
            Vector3 xAxis = -fingerDir;
            Vector3 zAxis = Vector3.Cross(xAxis, -palmDir).normalized;
            Vector3 yAxis = Vector3.Cross(zAxis, xAxis).normalized;
            leftHandRot = Quaternion.LookRotation(zAxis, yAxis);

            float handScale = (lLower != null && lHand != null)
                ? Mathf.Clamp(Vector3.Distance(lLower.position, lHand.position) / 0.271f, 0.65f, 1.5f)
                : 1f;

            palmWorldOffset = (fingerDir * 0.078f + palmDir * 0.030f) * handScale;
        }

        /// <summary>
        /// 손가락 본을 절대 프레임마다 누적 회전시키지 않고, 초기 저장된 로컬 회전(savedLocalRotations)을
        /// 기준으로만 안전하게 굽혀 그립을 감싼다. (총구 앞 손가락 폭발/왜곡 원천 차단)
        /// </summary>
        private void SetSafeFingerCurl(bool isRight, float gripStrength, bool triggerFingerIndex)
        {
            float s = Mathf.Clamp01(gripStrength);

            // 1) Blender/단일 손가락 본 (Park Jinwoong / Transaction contact 등: Finger.R / Finger.L)
            //    Hand.R은 +Y->+X(-Z 회전)가 손바닥 안쪽 말림, Hand.L은 +Y->-X(+Z 회전)가 손바닥 안쪽 말림
            Transform singleFinger = isRight ? rightSingleFinger : leftSingleFinger;
            if (singleFinger != null)
            {
                Quaternion rest = savedLocalRotations.TryGetValue(singleFinger, out Quaternion r) ? r : Quaternion.identity;
                float curlZ = isRight ? -92f * s : 92f * s;
                singleFinger.localRotation = rest * Quaternion.Euler(0f, 0f, curlZ);
                return;
            }

            // 2) Synty 개별 손가락 본 (SM_Chr_Male_SuitVest_01 / SM_Gen_Chr_Business_Male_01 등):
            //    양손 모두 로컬 +Z 회전이 정확히 손바닥 안쪽으로 감기는 축(바인드 포즈 쿼터니언 검증 완료).
            var fingerList = isRight ? rightSyntyFingers : leftSyntyFingers;
            for (int i = 0; i < fingerList.Count; i++)
            {
                var entry = fingerList[i];
                if (entry.bone == null) continue;
                Quaternion rest = savedLocalRotations.TryGetValue(entry.bone, out Quaternion r) ? r : entry.bone.localRotation;

                switch (entry.fingerKind)
                {
                    case 0: // Thumb
                        if (entry.segmentIndex == 1)
                            entry.bone.localRotation = rest * Quaternion.Euler(0f, -32f * s, 28f * s);
                        else if (entry.segmentIndex == 2)
                            entry.bone.localRotation = rest * Quaternion.Euler(0f, -10f * s, 24f * s);
                        else
                            entry.bone.localRotation = rest * Quaternion.Euler(0f, 0f, 16f * s);
                        break;

                    case 1: // IndexFinger
                        if (triggerFingerIndex)
                        {
                            float deg = entry.segmentIndex == 1 ? 40f : (entry.segmentIndex == 2 ? 54f : 36f);
                            entry.bone.localRotation = rest * Quaternion.Euler(0f, 0f, deg * s);
                        }
                        else
                        {
                            float deg = entry.segmentIndex == 1 ? 68f : (entry.segmentIndex == 2 ? 64f : 40f);
                            entry.bone.localRotation = rest * Quaternion.Euler(0f, 0f, deg * s);
                        }
                        break;

                    case 2: // Middle / Ring / Pinky (Finger_01..03)
                        {
                            float deg = entry.segmentIndex == 1 ? 72f : (entry.segmentIndex == 2 ? 65f : 40f);
                            entry.bone.localRotation = rest * Quaternion.Euler(0f, 0f, deg * s);
                        }
                        break;

                    default: // Tip (_04)
                        entry.bone.localRotation = rest;
                        break;
                }
            }
        }

        private static void SolveTwoBoneIK(Transform upper, Transform lower, Transform end, Vector3 goal, Vector3 bendDir)
        {
            if (upper == null || lower == null || end == null) return;

            Vector3 origin = upper.position;
            float a = Vector3.Distance(origin, lower.position);
            float b = Vector3.Distance(lower.position, end.position);
            if (a < 0.001f || b < 0.001f) return;

            Vector3 delta = goal - origin;
            float d = Mathf.Clamp(delta.magnitude, 0.02f, a + b - 0.005f);
            Vector3 dir = delta.normalized;
            float along = (a * a - b * b + d * d) / (2f * d);
            float perpSq = Mathf.Max(0f, a * a - along * along);

            Vector3 side = Vector3.ProjectOnPlane(bendDir, dir);
            if (side.sqrMagnitude < 0.0001f) side = Vector3.Cross(dir, Vector3.up);
            side.Normalize();

            Vector3 jointPos = origin + dir * along + side * Mathf.Sqrt(perpSq);
            upper.rotation = Quaternion.FromToRotation(lower.position - origin, jointPos - origin) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, goal - lower.position) * lower.rotation;
        }
    }
}
