using System.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 적·보스·컷신 캐릭터 공용 휴머노이드 포즈/무기 파지/엄폐 웅크리기/사망 쓰러짐 처리기.
    /// BankPrologue의 ArmedHandPose 개념을 확장해 야구방망이·권총·라이플·샷건·저격소총 5종을
    /// 모두 자연스러운 상체 회전·양손 파지·반동·근접 휘두르기로 표현한다.
    /// </summary>
    [DefaultExecutionOrder(2200)]
    public sealed class Ch4EnemyPoseAndRig : MonoBehaviour
    {
        public Animator Animator { get; private set; }
        public bool IsDead { get; private set; }

        // 실시간 포즈 제어 상태 (AI 또는 컷신에서 갱신)
        public Ch4EnemyWeaponType ActiveWeaponType { get; set; } = Ch4EnemyWeaponType.Pistol;
        public Transform WeaponTransform { get; set; }
        public Ch4WeaponVisualConfig WeaponConfig { get; set; }
        public Vector3 AimWorldPoint { get; set; }
        public bool IsAiming { get; set; }
        public float CrouchWeight { get; set; }
        public float PanicWeight { get; set; }
        public float SignalWeight { get; set; }
        public float BatSwingPhase { get; set; } // 0 = 대기, 0~1 = 휘두르기 진행
        public bool BatOverheadSmash { get; set; }
        public float RecoilKick { get; set; }
        public float CurrentMoveSpeed { get; set; }
        public float StaggerWeight { get; set; }

        private bool hasMoveSpeedParam;
        private bool hasRunRateParam;
        private bool hasController;
        private float proceduralStridePhase;
        private Vector3 initialRootPos;
        private Quaternion initialRootRot;

        // 래그돌(프리팹에 이미 있는 경우) 또는 절차적 쓰러짐
        private Rigidbody[] ragdollBodies;
        private Collider[] ragdollColliders;
        private CapsuleCollider mainCapsule;
        private bool hasNativeRagdoll;
        private Coroutine collapseRoutine;

        private readonly List<(Transform bone, Vector3 localPos, Quaternion localRot)> savedBonePose
            = new List<(Transform, Vector3, Quaternion)>();

        private void Awake()
        {
            InitializeRig();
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
                if (Animator.runtimeAnimatorController == null
                    && Ch4WeaponPrefabLibrary.Instance != null
                    && Ch4WeaponPrefabLibrary.Instance.defaultEnemyAnimatorController != null)
                {
                    Animator.runtimeAnimatorController = Ch4WeaponPrefabLibrary.Instance.defaultEnemyAnimatorController;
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

                CacheRagdollParts();
                CacheDefaultBones();
            }

            initialRootPos = transform.position;
            initialRootRot = transform.rotation;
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

            ragdollBodies = validRbs.ToArray();
            ragdollColliders = cols.ToArray();
            hasNativeRagdoll = ragdollBodies.Length >= 4;
        }

        private void CacheDefaultBones()
        {
            savedBonePose.Clear();
            if (Animator == null) return;
            foreach (var tr in Animator.GetComponentsInChildren<Transform>(true))
            {
                savedBonePose.Add((tr, tr.localPosition, tr.localRotation));
            }
        }

        public void AddRecoilKick(float amount = 1f)
        {
            RecoilKick = Mathf.Clamp(RecoilKick + amount, 0f, 1.8f);
        }

        public void ResetAlivePose(Vector3 position, Quaternion rotation)
        {
            if (collapseRoutine != null)
            {
                StopCoroutine(collapseRoutine);
                collapseRoutine = null;
            }

            IsDead = false;
            RecoilKick = 0f;
            BatSwingPhase = 0f;
            PanicWeight = 0f;
            SignalWeight = 0f;
            CrouchWeight = 0f;
            StaggerWeight = 0f;

            if (hasNativeRagdoll)
            {
                foreach (var rb in ragdollBodies)
                {
                    if (rb == null) continue;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                }
                foreach (var c in ragdollColliders)
                {
                    if (c != null) c.enabled = false;
                }
            }

            foreach (var item in savedBonePose)
            {
                if (item.bone != null)
                {
                    item.bone.localPosition = item.localPos;
                    item.bone.localRotation = item.localRot;
                }
            }

            transform.SetPositionAndRotation(position, rotation);
            if (mainCapsule != null) mainCapsule.enabled = true;
            if (Animator != null)
            {
                Animator.enabled = true;
                if (hasController) Animator.Rebind();
                Animator.Update(0f);
            }
        }

        public void TriggerDeathCollapse(Vector3 hitDirection, float impulse = 5.5f)
        {
            if (IsDead) return;
            IsDead = true;
            IsAiming = false;
            CurrentMoveSpeed = 0f;

            var agent = GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled) agent.enabled = false;
            if (mainCapsule != null) mainCapsule.enabled = false;

            if (SuppliedAudio.Current != null && SuppliedAudio.Current.bodyFall != null)
            {
                Ch4SharedAssets.PlayOneShotAt(SuppliedAudio.Current.bodyFall, transform.position, 0.45f, Random.Range(0.9f, 1.08f));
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

                Vector3 vel = hitDirection.normalized * impulse + Vector3.up * 1.6f;
                foreach (var rb in ragdollBodies)
                {
                    if (rb == null) continue;
                    rb.isKinematic = false;
                    rb.useGravity = true;
                    rb.linearVelocity = vel;
                }
            }
            else
            {
                // 프리팹에 래그돌 리지드바디가 없는 Synty 모델은 부드러운 피격 쓰러짐 연출로 처리한다.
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

            // 피격 방향으로 넘어지는 회전축 계산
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
            if (IsDead || Time.timeScale <= 0f) return;

            RecoilKick = Mathf.MoveTowards(RecoilKick, 0f, Time.deltaTime * 8.5f);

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

            if (IsDead)
            {
                // 사망 시에도 무기가 손에 자연스럽게 따라가도록 유지
                if (WeaponTransform != null)
                {
                    var deadHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
                    if (deadHand != null)
                    {
                        WeaponTransform.SetPositionAndRotation(deadHand.position, deadHand.rotation);
                    }
                }
                return;
            }

            // 컨트롤러가 비어 있는 Synty 모델(SM_Chr_Male_SuitVest_01 등)을 위한 경량 다리 보행 애니메이션
            if (!hasController)
            {
                ApplyProceduralLegs();
            }

            // 엄폐 웅크리기 IK
            if (CrouchWeight > 0.01f)
            {
                ApplyCrouchIK(CrouchWeight);
            }

            // 경직(보스 포이즈 브레이크 등)
            if (StaggerWeight > 0.01f)
            {
                var spine = Animator.GetBoneTransform(HumanBodyBones.Spine);
                if (spine != null)
                {
                    spine.rotation = Quaternion.AngleAxis(24f * StaggerWeight, transform.right) * spine.rotation;
                }
            }

            // 당황/회담장 총성 반응 포즈
            if (PanicWeight > 0.01f)
            {
                ApplyPanicPose(PanicWeight);
            }
            else if (SignalWeight > 0.01f)
            {
                ApplySignalPose(SignalWeight);
            }
            else if (WeaponTransform != null)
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
            var hips = Animator.GetBoneTransform(HumanBodyBones.Hips);
            var lFoot = Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rFoot = Animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || lFoot == null || rFoot == null) return;

            Vector3 lfPos = lFoot.position;
            Vector3 rfPos = rFoot.position;
            hips.position -= Vector3.up * drop;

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

        private void ApplyPanicPose(float weight)
        {
            var head = Animator.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                float lookJitter = Mathf.Sin(Time.unscaledTime * 11f) * 18f * weight;
                head.rotation = Quaternion.AngleAxis(lookJitter, transform.up) * head.rotation;
            }

            var chest = Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine);
            if (chest != null)
            {
                Vector3 rGoal = chest.position + transform.right * 0.34f + transform.forward * 0.22f + Vector3.up * 0.25f;
                Vector3 lGoal = chest.position - transform.right * 0.34f + transform.forward * 0.22f + Vector3.up * 0.22f;
                SolveTwoBoneIK(
                    Animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
                    Animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                    Animator.GetBoneTransform(HumanBodyBones.RightHand),
                    rGoal, transform.right - Vector3.up * 0.4f);
                SolveTwoBoneIK(
                    Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                    Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                    Animator.GetBoneTransform(HumanBodyBones.LeftHand),
                    lGoal, -transform.right - Vector3.up * 0.4f);
            }

            if (WeaponTransform != null)
            {
                var hand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (hand != null)
                {
                    WeaponTransform.SetPositionAndRotation(hand.position, hand.rotation * Quaternion.Euler(WeaponConfig.localEulerOffset));
                }
            }
        }

        private void ApplySignalPose(float weight)
        {
            var chest = Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine);
            var rHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (chest != null && rHand != null)
            {
                // 박진웅이 부하에게 고개/손짓으로 사격 신호를 보내는 자세
                Vector3 signalGoal = chest.position + transform.right * 0.38f + transform.forward * 0.32f + Vector3.up * (0.28f + Mathf.Sin(Time.time * 5f) * 0.05f);
                SolveTwoBoneIK(
                    Animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
                    Animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                    rHand, Vector3.Lerp(rHand.position, signalGoal, weight), transform.right);
            }
        }

        private void ApplyBatPose()
        {
            var rUpper = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLower = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            var chest = Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine);
            if (rUpper == null || rLower == null || rHand == null || chest == null) return;

            Vector3 handGoal;
            Quaternion batRot;

            if (BatSwingPhase > 0.001f)
            {
                float p = Mathf.Clamp01(BatSwingPhase);
                if (BatOverheadSmash)
                {
                    // 강력한 오버헤드 내리치기
                    if (p < 0.35f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, p / 0.35f);
                        handGoal = Vector3.Lerp(
                            chest.position + transform.right * 0.32f + Vector3.up * 0.25f + transform.forward * 0.12f,
                            chest.position + transform.right * 0.16f + Vector3.up * 0.62f - transform.forward * 0.12f,
                            t);
                        batRot = transform.rotation * Quaternion.Euler(Mathf.Lerp(-30f, -125f, t), 0f, 12f);
                    }
                    else if (p < 0.62f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.35f) / 0.27f);
                        handGoal = Vector3.Lerp(
                            chest.position + transform.right * 0.16f + Vector3.up * 0.62f - transform.forward * 0.12f,
                            chest.position + transform.right * 0.05f - Vector3.up * 0.10f + transform.forward * 0.62f,
                            t);
                        batRot = transform.rotation * Quaternion.Euler(Mathf.Lerp(-125f, 92f, t), 0f, 4f);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.62f) / 0.38f);
                        handGoal = Vector3.Lerp(
                            chest.position + transform.right * 0.05f - Vector3.up * 0.10f + transform.forward * 0.62f,
                            chest.position + transform.right * 0.30f + Vector3.up * 0.22f + transform.forward * 0.15f,
                            t);
                        batRot = transform.rotation * Quaternion.Euler(Mathf.Lerp(92f, -28f, t), 0f, 12f);
                    }
                }
                else
                {
                    // 빠른 가로/대각선 휘두르기
                    if (p < 0.3f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, p / 0.3f);
                        handGoal = chest.position + transform.right * Mathf.Lerp(0.32f, 0.52f, t) + Vector3.up * 0.22f + transform.forward * Mathf.Lerp(0.18f, -0.05f, t);
                        batRot = transform.rotation * Quaternion.Euler(20f, Mathf.Lerp(25f, 85f, t), -45f);
                    }
                    else if (p < 0.6f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.3f) / 0.3f);
                        handGoal = chest.position + transform.right * Mathf.Lerp(0.52f, -0.30f, t) + Vector3.up * Mathf.Lerp(0.22f, 0.02f, t) + transform.forward * 0.55f;
                        batRot = transform.rotation * Quaternion.Euler(78f, Mathf.Lerp(85f, -75f, t), -20f);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (p - 0.6f) / 0.4f);
                        handGoal = chest.position + transform.right * Mathf.Lerp(-0.30f, 0.32f, t) + Vector3.up * 0.20f + transform.forward * Mathf.Lerp(0.55f, 0.18f, t);
                        batRot = transform.rotation * Quaternion.Euler(Mathf.Lerp(78f, -25f, t), Mathf.Lerp(-75f, 15f, t), 15f);
                    }
                }
            }
            else
            {
                // 돌진 대기 자세 (어깨 위로 방망이를 짊어지거나 들고 달려가는 자세)
                float sway = Mathf.Sin(proceduralStridePhase) * 0.05f;
                handGoal = chest.position + transform.right * 0.32f + Vector3.up * (0.24f + sway) + transform.forward * 0.16f;
                batRot = transform.rotation * Quaternion.Euler(-28f, 12f, 16f);
            }

            SolveTwoBoneIK(rUpper, rLower, rHand, handGoal, transform.right - Vector3.up * 0.3f);
            WeaponTransform.SetPositionAndRotation(rHand.position + batRot * WeaponConfig.localPositionOffset, batRot);
        }

        private void ApplyFirearmPose()
        {
            var rUpper = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rLower = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var rHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            var chest = Animator.GetBoneTransform(HumanBodyBones.Chest) ?? Animator.GetBoneTransform(HumanBodyBones.Spine);
            if (rUpper == null || rLower == null || rHand == null || chest == null) return;

            bool longGun = ActiveWeaponType == Ch4EnemyWeaponType.Rifle
                           || ActiveWeaponType == Ch4EnemyWeaponType.Shotgun
                           || ActiveWeaponType == Ch4EnemyWeaponType.Sniper;

            Vector3 aimTarget = AimWorldPoint.sqrMagnitude > 0.01f
                ? AimWorldPoint
                : chest.position + transform.forward * 15f;

            // 조준 시 상체를 살짝 전술 각도로 돌려 자연스러운 견착 자세 구현
            if (IsAiming && longGun)
            {
                chest.rotation = Quaternion.AngleAxis(-16f, transform.up) * chest.rotation;
            }

            Vector3 dirToTarget = (aimTarget - (rUpper.position + Vector3.up * 0.02f)).normalized;
            if (dirToTarget.sqrMagnitude < 0.001f) dirToTarget = transform.forward;

            // 조준 중/대기 중 오른손 목표 위치
            Vector3 rightHandGoal;
            Quaternion gunRotation;

            if (IsAiming)
            {
                float forwardReach = longGun ? 0.36f : 0.52f;
                float sideOffset = longGun ? 0.11f : 0.04f;
                float verticalOffset = longGun ? -0.02f : -0.04f;
                rightHandGoal = rUpper.position
                                + dirToTarget * (forwardReach - RecoilKick * 0.045f)
                                + transform.right * sideOffset
                                + Vector3.up * (verticalOffset + RecoilKick * 0.025f);
                gunRotation = Quaternion.LookRotation(dirToTarget, Vector3.up)
                              * Quaternion.Euler(-RecoilKick * (longGun ? 4.5f : 7.5f), 0f, 0f);
            }
            else
            {
                // 경계/이동 자세 (총구를 아래로 살짝 내린 로우 레디 자세)
                rightHandGoal = chest.position + transform.right * 0.22f + transform.forward * 0.30f - Vector3.up * 0.08f;
                gunRotation = transform.rotation * Quaternion.Euler(28f, longGun ? -24f : -8f, 0f);
            }

            SolveTwoBoneIK(rUpper, rLower, rHand, rightHandGoal, transform.right - Vector3.up * 0.45f);

            Quaternion finalGunRot = gunRotation * Quaternion.Euler(WeaponConfig.localEulerOffset);
            Vector3 gunWorldPos = rHand.position + finalGunRot * WeaponConfig.localPositionOffset;
            WeaponTransform.SetPositionAndRotation(gunWorldPos, finalGunRot);

            // 양손 파지 (권총 2핸드 그립 또는 라이플/샷건/스나이퍼 총열 덮개 파지)
            if (WeaponConfig.twoHanded)
            {
                var lUpper = Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                var lLower = Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                var lHand = Animator.GetBoneTransform(HumanBodyBones.LeftHand);
                if (lUpper != null && lLower != null && lHand != null)
                {
                    Vector3 forendWorld = WeaponTransform.TransformPoint(WeaponConfig.leftHandForendLocalOffset);
                    SolveTwoBoneIK(lUpper, lLower, lHand, forendWorld, -transform.right - Vector3.up * 0.55f);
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

