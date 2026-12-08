using UnityEngine;

namespace DeliveryService.Mok
{
    // 시네마틱 전용 리그. 실제 플레이어와 동료의 컨트롤러는 수정하지 않는다.
    [DefaultExecutionOrder(2800)]
    public sealed class AftermathActor : MonoBehaviour
    {
        public Animator animator;
        public Transform leftContact, rightContact;
        [Range(0, 1)] public float seated, reach;
        public float walkSpeed;
        public float rightHandRoll;
        [Range(0, 35)] public float forwardLean;
        public Transform lookTarget;
        [Range(0, 1)] public float lookWeight;
        [Tooltip("켜는 순간의 상체 자세를 고정한다. 걷기 애니메이션 중에도 상체·팔이 흔들리지 않는다(다리만 걷는다).")]
        public bool holdUpperBody;
        static readonly HumanBodyBones[] UpperBones = {
            HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand };
        Transform[] heldBones; Quaternion[] heldPose; int heldFrame = -1;
        // 서로의 뼈를 IK 목표로 잡는 배우들이 있어, 누구의 IK든 돌기 전에 고정 중인 모든 배우의 상체를 먼저 되돌린다.
        static readonly System.Collections.Generic.List<AftermathActor> Holding = new System.Collections.Generic.List<AftermathActor>();
        void OnDisable() { Holding.Remove(this); heldBones = null; }

        void Update()
        {
            if (animator && animator.runtimeAnimatorController)
                animator.SetFloat("MoveSpeed", walkSpeed);
        }

        void LateUpdate()
        {
            if (!animator || !animator.isHuman) return;
            for (int i = Holding.Count - 1; i >= 0; i--) if (i < Holding.Count && Holding[i]) Holding[i].HoldUpperBody();
            HoldUpperBody();
            if (forwardLean > 0)
            {
                var spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (spine) spine.rotation = Quaternion.AngleAxis(forwardLean, transform.right) * spine.rotation;
            }
            if (lookTarget && lookWeight > 0)
            {
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                var direction = transform.InverseTransformDirection(lookTarget.position - head.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, -55, 55);
                head.rotation = Quaternion.AngleAxis(yaw * lookWeight, transform.up) * head.rotation;
            }
            if (seated > 0)
            {
                Turn(HumanBodyBones.LeftUpperLeg,  new Vector3(-78, 0, -5), seated);
                Turn(HumanBodyBones.RightUpperLeg, new Vector3(-78, 0, 5), seated);
                Turn(HumanBodyBones.LeftLowerLeg,  new Vector3(85, 0, 0), seated);
                Turn(HumanBodyBones.RightLowerLeg, new Vector3(85, 0, 0), seated);
            }
            if (reach > 0)
            {
                Arm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, leftContact, -transform.right);
                Arm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, rightContact, transform.right);
                if (rightContact && Mathf.Abs(rightHandRoll) > .01f)
                {
                    var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    var lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    if (hand && lower) hand.rotation = Quaternion.AngleAxis(rightHandRoll * reach, (hand.position - lower.position).normalized) * hand.rotation;
                }
            }
        }

        // 기울기·시선·IK보다 먼저 애니메이션이 만든 상체 회전을 고정 자세로 되돌린다.
        // 골반 기준이 아니라 캐릭터 루트 기준으로 저장해야 걷기의 골반 비틀림·흔들림이 상체로 전해지지 않는다.
        void HoldUpperBody()
        {
            if (!holdUpperBody) { if (heldBones != null) { heldBones = null; Holding.Remove(this); } return; }
            if (heldFrame == Time.frameCount || !animator || !animator.isHuman) return;
            heldFrame = Time.frameCount;
            var root = Quaternion.Inverse(transform.rotation);
            if (heldBones == null)
            {
                heldBones = new Transform[UpperBones.Length]; heldPose = new Quaternion[UpperBones.Length];
                for (int i = 0; i < UpperBones.Length; i++) { heldBones[i] = animator.GetBoneTransform(UpperBones[i]); if (heldBones[i]) heldPose[i] = root * heldBones[i].rotation; }
                Holding.Add(this);
                return;
            }
            // 부모(척추)부터 차례로 되돌린다.
            for (int i = 0; i < heldBones.Length; i++) if (heldBones[i]) heldBones[i].rotation = transform.rotation * heldPose[i];
        }

        void Turn(HumanBodyBones bone, Vector3 angles, float weight)
        {
            var t = animator.GetBoneTransform(bone);
            if (t) t.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(angles), weight);
        }

        void Arm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Transform target, Vector3 side)
        {
            if (!target) return;
            var u = animator.GetBoneTransform(upper);
            var l = animator.GetBoneTransform(lower);
            var h = animator.GetBoneTransform(hand);
            if (!u || !l || !h) return;
            Vector3 end = Vector3.Lerp(h.position, target.position, reach);
            float a = Vector3.Distance(u.position, l.position), b = Vector3.Distance(l.position, h.position);
            Vector3 delta = end - u.position;
            float d = Mathf.Clamp(delta.magnitude, .01f, a + b - .001f);
            Vector3 dir = delta.normalized;
            float along = (a * a - b * b + d * d) / (2 * d);
            Vector3 bend = Vector3.ProjectOnPlane(Vector3.down + side * .55f, dir).normalized;
            Vector3 elbow = u.position + dir * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            u.rotation = Quaternion.FromToRotation(l.position - u.position, elbow - u.position) * u.rotation;
            l.rotation = Quaternion.FromToRotation(h.position - l.position, end - l.position) * l.rotation;
            // Preserve the rig's wrist basis; a world-identity rotation twists Synty hands.
        }
    }
}
