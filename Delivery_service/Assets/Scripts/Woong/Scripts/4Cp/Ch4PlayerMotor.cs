using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전용 플레이어 1인칭 이동·시점·달리기 화면 흔들림·Z 달리기 슬라이드·Q/E 피킹·반동/진동 통합 컨트롤러.
    /// - 타인 스크립트(PlayerMove, CameraMove, PlayerMovement 등)를 수정하지 않고 런타임에 일시 비활성화한 뒤
    ///   무기별 이속 버프/디버프, Shift 달리기 흔들림, Z 달리기 슬라이드(5초 쿨타임), 슬로우 모션 조준을 충돌 없이 처리한다.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class Ch4PlayerMotor : MonoBehaviour
    {
        [Header("기본 이동 속도")]
        [Min(1f)] public float baseWalkSpeed = 4.4f;
        [Min(1f)] public float baseSprintSpeed = 7.0f;
        [Range(0.3f, 1f)] public float crouchSpeedMultiplier = 0.55f;
        [Range(0.4f, 1f)] public float adsSpeedMultiplier = 0.65f;
        public float gravity = -22f;
        [Min(0.2f)] public float jumpHeight = 1.15f;

        [Header("마우스 시점")]
        [Min(0.1f)] public float mouseSensitivity = 2.1f;
        public float minPitch = -80f;
        public float maxPitch = 80f;
        public float normalFov = 60f;
        public float adsFov = 44f;

        [Header("Shift 달리기 화면 흔들림 (헤드밥)")]
        [Range(0f, 0.15f)] public float sprintBobVertical = 0.055f;
        [Range(0f, 0.1f)] public float sprintBobHorizontal = 0.032f;
        [Range(0f, 3f)] public float sprintBobRollDegrees = 1.35f;
        [Min(1f)] public float sprintBobFrequency = 11.5f;

        [Header("일반 보행 미세 흔들림")]
        [Range(0f, 0.06f)] public float walkBobVertical = 0.018f;
        [Min(1f)] public float walkBobFrequency = 7.2f;

        [Header("반동/진동 감쇠")]
        [Min(1f)] public float recoilRecoverySpeed = 10f;
        [Min(1f)] public float shakeDecaySpeed = 12f;

        [Header("Q / E 좌우 기울이기 피킹")]
        [Tooltip("Q(좌) / E(우) 기울이기 시 카메라 롤 각도(도)")]
        [Range(4f, 25f)] public float leanRollDegrees = 14.5f;
        [Tooltip("일반/앉기 상태에서 좌우로 몸을 기울이는 수평 이동 폭(m)")]
        [Range(0.15f, 0.85f)] public float leanHorizontalOffset = 0.42f;
        [Tooltip("기울이기 시 자연스러운 상체 피벗 하강 높이(m)")]
        [Range(0f, 0.2f)] public float leanVerticalDrop = 0.06f;
        [Min(2f)] public float leanSmoothSpeed = 12f;
        [Range(0.4f, 1f)] public float leanSpeedMultiplier = 0.72f;

        [Header("Z 달리기 슬라이드 (5초 쿨타임)")]
        [Tooltip("슬라이드 재사용 대기시간 (초)")]
        [Min(0.5f)] public float slideCooldown = 5.0f;
        [Tooltip("슬라이드 지속 시간 (초)")]
        [Min(0.2f)] public float slideDuration = 0.62f;
        [Tooltip("슬라이드 시작 직후 고속 이동 속도 (m/s)")]
        [Min(6f)] public float slideStartSpeed = 14.5f;
        [Tooltip("슬라이드 종료 직전 감속 속도 (m/s)")]
        [Min(2f)] public float slideEndSpeed = 6.0f;
        [Tooltip("슬라이드 중 카메라 하강 높이 (m)")]
        [Range(0.3f, 1.0f)] public float slideCameraDrop = 0.72f;
        [Tooltip("슬라이드 중 속도감을 주는 시야각(FOV) 증가량")]
        [Range(0f, 18f)] public float slideFovBoost = 11.5f;
        [Tooltip("슬라이드 중 화면 기울임 각도 (도)")]
        [Range(0f, 15f)] public float slideCameraTiltDegrees = 6.5f;
        [Tooltip("슬라이드 중 일반 적 NPC를 들이받아 래그돌 상태로 넘길 판정 반경 (m)")]
        [Min(0.5f)] public float slideKnockRadius = 1.15f;
        [Tooltip("슬라이드 충돌 시 일반 적에게 가하는 충격 피해")]
        [Min(0)] public int slideKnockDamage = 35;
        [Tooltip("슬라이드에 맞은 일반 적이 래그돌로 쓰러져 있는 시간 (초)")]
        [Min(0.8f)] public float slideKnockdownSeconds = 2.6f;

        public Camera PlayerCamera { get; private set; }
        public CharacterController Controller { get; private set; }
        public bool ControlLocked { get; private set; }
        public bool MovementLocked { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsSliding { get; private set; }
        public float SlideBlend { get; private set; }
        public float SlideCooldownRemaining => Mathf.Max(0f, nextSlideReadyTime - Time.time);
        public float SlideReadyRatio => slideCooldown <= 0.01f ? 1f : Mathf.Clamp01(1f - SlideCooldownRemaining / slideCooldown);
        public bool IsSlideReady => SlideCooldownRemaining <= 0.001f;
        public bool CanStartSlideNow => !IsSliding && IsSlideReady && IsSprinting && Controller != null && Controller.isGrounded && !ControlLocked && !MovementLocked;
        public float AimBlend { get; private set; }
        public float HorizontalSpeed { get; private set; }
        /// <summary>-1 = Q(좌측 기울이기), 0 = 중립, +1 = E(우측 기울이기)</summary>
        public float LeanInput { get; private set; }
        /// <summary>부드럽게 보간된 현재 기울이기 값 (-1 ~ +1)</summary>
        public float LeanAmount { get; private set; }
        public bool IsLeaning => Mathf.Abs(LeanAmount) > 0.12f;

        private Ch4PlayerWeaponController weaponController;
        private PlayerMove stockPlayerMove;
        private PlayerMovement stockWoongMovement;
        private CameraMove stockCameraMove;
        private PlayerTacticalStance stockStance;
        private PlayerCombat stockCombat;

        private float pitch;
        private float verticalVelocity;
        private float baseHeight;
        private Vector3 baseCenter;
        private Vector3 baseCameraLocalPos;

        // 슬라이드 상태
        private Vector3 slideDir = Vector3.forward;
        private float slideTimer;
        private float nextSlideReadyTime = -100f;
        private float slideTiltSign = -1f;
        private float crouchBlend;
        private readonly HashSet<Ch4EnemyUnit> slideHitUnits = new HashSet<Ch4EnemyUnit>();

        // 반동 및 화면 진동 상태
        private float recoilPitch;
        private float recoilYaw;
        private float recoilRoll;
        private float vibrationIntensity;
        private float hitPunchIntensity;
        private float bobPhase;
        private float bobWeight;
        private float stepAccumulator;
        private AudioSource footstepAudio;

        private void Awake()
        {
            Controller = GetComponent<CharacterController>();
            weaponController = GetComponent<Ch4PlayerWeaponController>();

            baseHeight = Controller.height;
            baseCenter = Controller.center;

            BindCamera();
            DisableConflictingStockScripts();
            SetupFootstepAudio();
        }

        private void BindCamera()
        {
            stockCombat = GetComponent<PlayerCombat>();
            if (stockCombat != null && stockCombat.View != null)
            {
                PlayerCamera = stockCombat.View;
            }
            if (PlayerCamera == null)
            {
                PlayerCamera = GetComponentInChildren<Camera>(true);
            }
            if (PlayerCamera == null)
            {
                var camGo = new GameObject("Ch4PlayerCamera");
                camGo.transform.SetParent(transform, false);
                camGo.transform.localPosition = new Vector3(0f, baseHeight * 0.42f, 0f);
                PlayerCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.tag = "MainCamera";
            }

            PlayerCamera.nearClipPlane = Mathf.Min(PlayerCamera.nearClipPlane, 0.05f);
            normalFov = PlayerCamera.fieldOfView > 20f ? PlayerCamera.fieldOfView : 60f;
            baseCameraLocalPos = PlayerCamera.transform.localPosition;
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, PlayerCamera.transform.localEulerAngles.x), minPitch, maxPitch);
        }

        private void DisableConflictingStockScripts()
        {
            stockPlayerMove = GetComponent<PlayerMove>();
            if (stockPlayerMove != null) stockPlayerMove.enabled = false;

            stockWoongMovement = GetComponent<PlayerMovement>();
            if (stockWoongMovement != null) stockWoongMovement.enabled = false;

            stockStance = GetComponent<PlayerTacticalStance>();
            if (stockStance != null) stockStance.enabled = false;

            if (PlayerCamera != null)
            {
                stockCameraMove = PlayerCamera.GetComponent<CameraMove>();
                if (stockCameraMove != null) stockCameraMove.enabled = false;
            }

            // 기존 무기/근접 발차기가 챕터 4 사격과 충돌하지 않도록 비활성화
            var stockWeapon = GetComponent<PlayerWeapon>();
            if (stockWeapon != null) stockWeapon.enabled = false;

            if (stockCombat != null)
            {
                stockCombat.AttacksLocked = true;
            }

            // 1인칭 시야를 가리지 않도록 본체 캡슐 메쉬만 숨김 (Synty 휴머노이드가 아닌 경우)
            var ownMesh = GetComponent<MeshRenderer>();
            if (ownMesh != null) ownMesh.enabled = false;
        }

        private void SetupFootstepAudio()
        {
            footstepAudio = gameObject.AddComponent<AudioSource>();
            footstepAudio.playOnAwake = false;
            footstepAudio.spatialBlend = 0f;
            footstepAudio.volume = 0.25f;
        }

        public void SetControlLocked(bool locked, bool unlockCursor = false)
        {
            ControlLocked = locked;
            if (locked)
            {
                IsSprinting = false;
                LeanInput = 0f;
                StopSlideImmediate();
            }

            if (stockPlayerMove != null)
            {
                stockPlayerMove.isControllable = !locked;
            }

            if (locked && unlockCursor)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (!locked && !Ch4SharedAssets.IsBlockingOverlayOpen())
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public void SetMovementLocked(bool locked)
        {
            MovementLocked = locked;
            if (locked)
            {
                IsSprinting = false;
                StopSlideImmediate();
            }
        }

        public void StopSlideImmediate()
        {
            IsSliding = false;
            slideTimer = 0f;
            slideHitUnits.Clear();
        }

        public void ResetSlideCooldown()
        {
            StopSlideImmediate();
            SlideBlend = 0f;
            nextSlideReadyTime = -100f;
        }

        public void TeleportAndLook(Vector3 position, Quaternion rotation, float initialPitch = 0f)
        {
            StopSlideImmediate();
            SlideBlend = 0f;
            bool wasEnabled = Controller != null && Controller.enabled;
            if (Controller != null) Controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            if (Controller != null) Controller.enabled = wasEnabled;
            verticalVelocity = 0f;
            pitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);
            SyncCameraImmediate();
        }

        public void LookAtWorldPoint(Vector3 worldPoint)
        {
            Vector3 flat = worldPoint - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            }

            if (PlayerCamera != null)
            {
                Vector3 toTarget = worldPoint - PlayerCamera.transform.position;
                float horiz = new Vector2(toTarget.x, toTarget.z).magnitude;
                if (horiz > 0.01f)
                {
                    pitch = Mathf.Clamp(-Mathf.Atan2(toTarget.y, horiz) * Mathf.Rad2Deg, minPitch, maxPitch);
                }
            }
            SyncCameraImmediate();
        }

        public void AddRecoil(float pitchKick, float yawKick, float rollKick)
        {
            recoilPitch = Mathf.Min(5.5f, recoilPitch + pitchKick);
            recoilYaw = Mathf.Clamp(recoilYaw + yawKick, -1.4f, 1.4f);
            recoilRoll = Mathf.Clamp(recoilRoll + rollKick, -1.0f, 1.0f);
        }

        public void AddVibrationShake(float intensity)
        {
            vibrationIntensity = Mathf.Clamp(Mathf.Max(vibrationIntensity, intensity), 0f, 1.5f);
        }

        public void AddHitPunch(float intensity)
        {
            hitPunchIntensity = Mathf.Clamp(hitPunchIntensity + intensity, 0f, 4.5f);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || Ch4SharedAssets.IsBlockingOverlayOpen()) return;

            if (weaponController == null) weaponController = GetComponent<Ch4PlayerWeaponController>();

            // 컷신 등 잠금 상태에서도 중력은 유지해 공중 정지를 방지한다.
            if (ControlLocked)
            {
                LeanInput = 0f;
                LeanAmount = Mathf.Lerp(LeanAmount, 0f, 1f - Mathf.Exp(-leanSmoothSpeed * Time.unscaledDeltaTime));
                SlideBlend = Mathf.Lerp(SlideBlend, 0f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                ApplyGravityOnly();
                RecoverEffects(Time.unscaledDeltaTime);
                SyncCameraImmediate();
                return;
            }

            // 에디터/창 포커스 복귀 시 좌클릭으로 마우스 잠금 복구 (설정창/저장 팝업이 열려 있지 않을 때만)
            if (Cursor.lockState != CursorLockMode.Locked && !Ch4SharedAssets.IsBlockingOverlayOpen())
            {
                if (Ch4Input.MousePressed(0))
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }

            UpdateLook();
            UpdateLean();
            UpdateMovementAndCrouch();
            RecoverEffects(Time.unscaledDeltaTime);
            UpdateCameraTransform();
        }

        private void UpdateLean()
        {
            if (IsSliding)
            {
                LeanInput = 0f;
            }
            else
            {
                bool holdQ = Ch4Input.KeyHeld(Key.Q, KeyCode.Q);
                bool holdE = Ch4Input.KeyHeld(Key.E, KeyCode.E);
                LeanInput = (holdE ? 1f : 0f) - (holdQ ? 1f : 0f);
            }

            float dt = Time.timeScale < 0.95f ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = 1f - Mathf.Exp(-leanSmoothSpeed * dt);
            LeanAmount = Mathf.Lerp(LeanAmount, LeanInput, t);
            if (Mathf.Abs(LeanAmount) < 0.002f && Mathf.Approximately(LeanInput, 0f))
            {
                LeanAmount = 0f;
            }
        }

        private void UpdateLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 look = Ch4Input.LookDelta();
            float zoomSensitivity = weaponController != null && weaponController.SelectedWeapon == WeaponKind.M107 ? Mathf.Lerp(1f, 0.22f, AimBlend) : Mathf.Lerp(1f, 0.65f, AimBlend);
            float sens = mouseSensitivity * Ch4Input.SettingsMouseSensitivity() * zoomSensitivity;
            // 슬로우 모션(Time.timeScale < 1)에서도 부드럽게 조준 가능하도록 보정
            float scale = Time.timeScale < 0.95f ? 0.9f : 1f;

            float yawDelta = look.x * sens * scale;
            float pitchDelta = look.y * sens * scale;

            transform.Rotate(Vector3.up, yawDelta, Space.World);
            pitch = Mathf.Clamp(pitch - pitchDelta, minPitch, maxPitch);
        }

        private void UpdateMovementAndCrouch()
        {
            bool wantsAim = Ch4Input.MouseHeld(1) && weaponController != null && weaponController.IsWeaponDrawn;
            AimBlend = Mathf.Lerp(AimBlend, wantsAim ? 1f : 0f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));

            // 수동 웅크리기 (Ctrl) — 슬라이드 중이 아닐 때
            bool wantsCrouch = !IsSliding && (Ch4Input.KeyHeld(Key.LeftCtrl, KeyCode.LeftControl) || Ch4Input.KeyHeld(Key.RightCtrl, KeyCode.RightControl));
            IsCrouching = wantsCrouch;
            crouchBlend = Mathf.Lerp(crouchBlend, IsCrouching ? 1f : 0f, 1f - Mathf.Exp(-14f * Time.deltaTime));
            SlideBlend = Mathf.Lerp(SlideBlend, IsSliding ? 1f : 0f, 1f - Mathf.Exp(-16f * Time.deltaTime));

            // 콜라이더 높이 조정 (슬라이드 또는 수동 웅크리기)
            float crouchDrop = crouchBlend * Mathf.Min(0.65f, baseHeight * 0.35f);
            float slideDrop = SlideBlend * Mathf.Min(0.82f, baseHeight * 0.44f);
            float totalDrop = Mathf.Max(crouchDrop, slideDrop);
            float targetHeight = Mathf.Max(Controller.radius * 2f + 0.1f, baseHeight - totalDrop);
            Controller.height = Mathf.Lerp(Controller.height, targetHeight, 1f - Mathf.Exp(-16f * Time.deltaTime));
            Controller.center = baseCenter - Vector3.up * ((baseHeight - Controller.height) * 0.5f);

            if (MovementLocked)
            {
                HorizontalSpeed = 0f;
                IsSprinting = false;
                StopSlideImmediate();
                ApplyGravityOnly();
                return;
            }

            Vector2 input = Ch4Input.MoveAxis();
            Vector3 moveDir = transform.right * input.x + transform.forward * input.y;
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            // 이미 슬라이드 중이라면 전용 고속 슬라이드 이동 처리
            if (IsSliding)
            {
                UpdateSlideMovement(moveDir);
                return;
            }

            bool shiftHeld = Ch4Input.KeyHeld(Key.LeftShift, KeyCode.LeftShift);
            bool movingForwardOrSide = moveDir.sqrMagnitude > 0.04f;
            IsSprinting = shiftHeld && movingForwardOrSide && !IsCrouching && !wantsAim && !IsLeaning && Controller.isGrounded;

            // Z 키 달리기 슬라이드 발동 (오직 달리는 중에만 + 5초 쿨타임 준비 완료 시)
            if (IsSprinting && IsSlideReady && Ch4Input.KeyPressed(Key.Z, KeyCode.Z))
            {
                StartSlide(moveDir, input.x);
                UpdateSlideMovement(moveDir);
                return;
            }

            float weaponSpeedMult = weaponController != null ? weaponController.CurrentMoveSpeedMultiplier : 1f;
            float speed = IsSprinting ? baseSprintSpeed : baseWalkSpeed;
            speed *= weaponSpeedMult;
            if (IsCrouching) speed *= crouchSpeedMultiplier;
            if (wantsAim) speed *= adsSpeedMultiplier;
            if (IsLeaning) speed *= leanSpeedMultiplier;

            if (Controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            if (!IsCrouching && Controller.isGrounded && Ch4Input.KeyPressed(Key.Space, KeyCode.Space))
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            verticalVelocity += gravity * Time.deltaTime;
            Vector3 velocity = moveDir * speed;
            velocity.y = verticalVelocity;

            if (Controller.enabled)
            {
                Controller.Move(velocity * Time.deltaTime);
            }

            HorizontalSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            UpdateFootstepAndBob(Time.deltaTime);
        }

        private void StartSlide(Vector3 moveDir, float strafeInput)
        {
            Vector3 flat = new Vector3(moveDir.x, 0f, moveDir.z);
            if (flat.sqrMagnitude < 0.01f)
            {
                flat = new Vector3(transform.forward.x, 0f, transform.forward.z);
            }
            slideDir = flat.normalized;
            slideTimer = slideDuration;
            nextSlideReadyTime = Time.time + slideCooldown;
            slideTiltSign = strafeInput > 0.1f ? -1f : (strafeInput < -0.1f ? 1f : -slideTiltSign);
            IsSliding = true;
            IsSprinting = false;
            IsCrouching = false;
            LeanInput = 0f;
            slideHitUnits.Clear();

            if (Ch4SharedAssets.WhooshClip != null)
            {
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.WhooshClip, transform.position, 0.78f, 0.76f, false);
            }
        }

        private void UpdateSlideMovement(Vector3 steerDir)
        {
            IsSprinting = false;
            slideTimer -= Time.deltaTime;

            // 점프 입력으로 슬라이드를 즉시 캔슬하고 도약할 수 있다.
            if (Controller.isGrounded && Ch4Input.KeyPressed(Key.Space, KeyCode.Space))
            {
                StopSlideImmediate();
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                Vector3 jumpVel = slideDir * Mathf.Max(baseSprintSpeed, slideEndSpeed * 1.1f);
                jumpVel.y = verticalVelocity;
                if (Controller.enabled) Controller.Move(jumpVel * Time.deltaTime);
                HorizontalSpeed = new Vector3(jumpVel.x, 0f, jumpVel.z).magnitude;
                UpdateFootstepAndBob(Time.deltaTime);
                return;
            }

            // 슬라이드 중 약간의 좌우 방향 보정 허용
            if (steerDir.sqrMagnitude > 0.04f)
            {
                Vector3 desired = Vector3.Slerp(slideDir, steerDir.normalized, 1.85f * Time.deltaTime);
                desired.y = 0f;
                if (desired.sqrMagnitude > 0.01f) slideDir = desired.normalized;
            }

            // CharacterController 이동 전에 전방 일반 적 충돌을 먼저 판정해 캡슐 걸림 없이 시원하게 날려버린다.
            CheckSlideEnemyCollisions();

            float progress = 1f - Mathf.Clamp01(slideTimer / Mathf.Max(0.05f, slideDuration));
            float ease = 1f - Mathf.Pow(progress, 1.5f);
            float speed = Mathf.Lerp(slideEndSpeed, slideStartSpeed, ease);

            if (Controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -3.2f;
            }
            verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = slideDir * speed;
            velocity.y = verticalVelocity;

            if (Controller.enabled)
            {
                Controller.Move(velocity * Time.deltaTime);
            }

            // 이동 직후에도 한 번 더 판정해 고속 슬라이드 시 적을 스쳐 지나가는 누락 방지
            CheckSlideEnemyCollisions();

            HorizontalSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            UpdateFootstepAndBob(Time.deltaTime);

            if (slideTimer <= 0f)
            {
                StopSlideImmediate();
            }
        }

        private void CheckSlideEnemyCollisions()
        {
            Vector3 probeCenter = transform.position + Vector3.up * 0.72f + slideDir * 0.58f;
            var cols = Physics.OverlapSphere(probeCenter, slideKnockRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (cols == null || cols.Length == 0) return;

            for (int i = 0; i < cols.Length; i++)
            {
                var col = cols[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;

                // 중간 보스는 슬라이드 래그돌 면역
                if (col.GetComponentInParent<Ch4MidBossAI>() != null) continue;

                var unit = col.GetComponentInParent<Ch4EnemyUnit>();
                if (unit == null || slideHitUnits.Contains(unit)) continue;

                if (unit.ApplySlideRagdollKnockdown(slideDir, slideKnockDamage, slideKnockdownSeconds))
                {
                    slideHitUnits.Add(unit);
                    AddHitPunch(1.45f);

                    // 방금 래그돌로 전환된 본 콜라이더에 플레이어가 걸리지 않도록 충돌만 예외 처리 (총알 레이캐스트는 그대로 유지)
                    if (Controller != null)
                    {
                        var enemyCols = unit.GetComponentsInChildren<Collider>(false);
                        for (int c = 0; c < enemyCols.Length; c++)
                        {
                            if (enemyCols[c] != null && enemyCols[c].enabled)
                            {
                                Physics.IgnoreCollision(Controller, enemyCols[c], true);
                            }
                        }
                    }

                    AudioClip hitClip = SuppliedAudio.Current != null && SuppliedAudio.Current.bodyFall != null
                        ? SuppliedAudio.Current.bodyFall
                        : Ch4SharedAssets.BatSwingClip;
                    if (hitClip != null)
                    {
                        Ch4SharedAssets.PlayOneShotAt(hitClip, unit.transform.position + Vector3.up * 0.9f, 0.85f, Random.Range(0.95f, 1.12f), false);
                    }
                }
            }
        }

        private void UpdateFootstepAndBob(float dt)
        {
            bool movingOnGround = Controller.isGrounded && HorizontalSpeed > 0.2f && !MovementLocked && !IsSliding;
            float targetWeight = movingOnGround ? 1f : 0f;
            bobWeight = Mathf.Lerp(bobWeight, targetWeight, 1f - Mathf.Exp(-10f * dt));

            if (movingOnGround)
            {
                float freq = IsSprinting ? sprintBobFrequency : walkBobFrequency;
                bobPhase += dt * freq;

                float strideLength = IsSprinting ? 1.85f : 1.55f;
                stepAccumulator += HorizontalSpeed * dt;
                if (stepAccumulator >= strideLength)
                {
                    stepAccumulator %= strideLength;
                    PlayFootstepSound();
                }
            }
            else
            {
                stepAccumulator = 0f;
            }
        }

        private void PlayFootstepSound()
        {
            if (footstepAudio == null) return;
            AudioClip clip = null;
            if (SuppliedAudio.Current != null)
            {
                var clips = SuppliedAudio.Current.streetSteps;
                if (clips == null || clips.Length == 0) clips = SuppliedAudio.Current.indoorSteps;
                if (clips != null && clips.Length > 0) clip = clips[Random.Range(0, clips.Length)];
            }
            if (clip == null) clip = Resources.Load<AudioClip>("MokWalk/BootStep");
            if (clip == null) return;

            footstepAudio.pitch = Random.Range(0.92f, 1.08f) * (IsSprinting ? 1.1f : 0.96f);
            footstepAudio.PlayOneShot(clip, (IsSprinting ? 0.34f : 0.2f) * SuppliedAudio.Volume);
        }

        private void ApplyGravityOnly()
        {
            if (Controller == null || !Controller.enabled) return;
            if (Controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;
            Controller.Move(new Vector3(0f, verticalVelocity, 0f) * Time.deltaTime);
        }

        private void RecoverEffects(float udt)
        {
            float rec = 1f - Mathf.Exp(-recoilRecoverySpeed * udt);
            recoilPitch = Mathf.Lerp(recoilPitch, 0f, rec);
            recoilYaw = Mathf.Lerp(recoilYaw, 0f, rec);
            recoilRoll = Mathf.Lerp(recoilRoll, 0f, rec);

            vibrationIntensity = Mathf.MoveTowards(vibrationIntensity, 0f, shakeDecaySpeed * udt);
            hitPunchIntensity = Mathf.MoveTowards(hitPunchIntensity, 0f, 8.5f * udt);
        }

        private void UpdateCameraTransform()
        {
            if (PlayerCamera == null) return;

            // 1) 위치 오프셋: 기본 눈높이 + 슬라이드/웅크리기 + 달리기/보행 헤드밥 + 게틀링 진동
            Vector3 offset = baseCameraLocalPos;

            float camDrop = Mathf.Max(crouchBlend * 0.52f, SlideBlend * slideCameraDrop);
            offset.y -= camDrop;

            // 슬라이드 중 미세한 지면 마찰 흔들림
            if (SlideBlend > 0.02f)
            {
                float st = Time.unscaledTime;
                offset.x += Mathf.Sin(st * 42f) * 0.011f * SlideBlend;
                offset.y += Mathf.Cos(st * 55f) * 0.011f * SlideBlend;
            }

            // 달리기 시 확실히 체감되는 화면 흔들림 (보행 시에는 은은하게)
            float bobVertAmp = IsSprinting ? sprintBobVertical : walkBobVertical;
            float bobHorizAmp = IsSprinting ? sprintBobHorizontal : walkBobVertical * 0.45f;
            float aimDamp = Mathf.Lerp(1f, 0.2f, AimBlend);
            if (bobWeight > 0.001f)
            {
                offset.x += Mathf.Sin(bobPhase * 0.5f) * bobHorizAmp * bobWeight * aimDamp;
                offset.y += Mathf.Sin(bobPhase) * bobVertAmp * bobWeight * aimDamp;
            }

            // 게틀링건 연사 진동 (어지러움을 유발하는 강한 롤·고주파 흔들림을 대폭 완화)
            float vibRoll = 0f;
            float vibPitch = 0f;
            float vibYaw = 0f;
            if (vibrationIntensity > 0.001f)
            {
                float t = Time.unscaledTime;
                offset.x += Mathf.Sin(t * 58f) * 0.0030f * vibrationIntensity;
                offset.y += Mathf.Cos(t * 68f) * 0.0030f * vibrationIntensity;
                vibPitch = Mathf.Sin(t * 62f) * 0.18f * vibrationIntensity;
                vibYaw = Mathf.Cos(t * 54f) * 0.10f * vibrationIntensity;
                vibRoll = Mathf.Sin(t * 48f) * 0.10f * vibrationIntensity;
            }

            // 피격 펀치
            float hitRoll = 0f;
            float hitPitch = 0f;
            if (hitPunchIntensity > 0.001f)
            {
                float t = Time.unscaledTime;
                hitPitch = -hitPunchIntensity * 1.4f;
                hitRoll = Mathf.Sin(t * 41f) * hitPunchIntensity * 2.1f;
            }

            float sprintRoll = (IsSprinting ? Mathf.Sin(bobPhase * 0.5f) * sprintBobRollDegrees * bobWeight : 0f);
            float slideRoll = slideTiltSign * slideCameraTiltDegrees * SlideBlend;

            // Q / E 좌우 기울이기 피킹 (벽 관통 방지 SphereCast)
            float leanRoll = 0f;
            if (Mathf.Abs(LeanAmount) > 0.002f)
            {
                float desiredSide = Mathf.Abs(LeanAmount) * leanHorizontalOffset;
                float sign = Mathf.Sign(LeanAmount);

                Vector3 baseCamWorld = transform.TransformPoint(offset);
                Vector3 leanWorldDir = transform.right * sign;
                float safeSide = MeasureSafeLeanDistance(baseCamWorld, leanWorldDir, desiredSide);
                float clearRatio = desiredSide > 0.001f ? Mathf.Clamp01(safeSide / desiredSide) : 0f;

                offset.x += sign * safeSide;
                offset.y -= leanVerticalDrop * Mathf.Abs(LeanAmount) * clearRatio;
                // Unity 왼손 좌표계에서 +Z 롤이 화면 상단을 왼쪽으로 기울임 (Q: -1 -> +roll, E: +1 -> -roll)
                leanRoll = -LeanAmount * leanRollDegrees * Mathf.Lerp(0.35f, 1f, clearRatio);
            }

            PlayerCamera.transform.localPosition = offset;
            PlayerCamera.transform.localRotation = Quaternion.Euler(
                pitch - recoilPitch + vibPitch + hitPitch,
                recoilYaw + vibYaw,
                recoilRoll + sprintRoll + slideRoll + vibRoll + hitRoll + leanRoll);

            // 조준/달리기/슬라이드 시 FOV 보정
            float targetFov = Mathf.Lerp(normalFov, adsFov, AimBlend);
            if (IsSprinting) targetFov += 4.5f;
            if (SlideBlend > 0.001f) targetFov += slideFovBoost * SlideBlend;
            PlayerCamera.fieldOfView = Mathf.Lerp(PlayerCamera.fieldOfView, targetFov, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }

        private float MeasureSafeLeanDistance(Vector3 originWorld, Vector3 sideDirWorld, float desiredDistance)
        {
            const float probeRadius = 0.16f;
            const float margin = 0.10f;
            var hits = Physics.SphereCastAll(originWorld, probeRadius, sideDirWorld, desiredDistance + margin, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return desiredDistance;

            float nearest = desiredDistance + margin;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.transform.IsChildOf(transform)) continue;
                if (h.distance < nearest) nearest = h.distance;
            }

            return Mathf.Clamp(nearest - margin, 0f, desiredDistance);
        }

        private void SyncCameraImmediate()
        {
            if (PlayerCamera == null) return;
            LeanInput = 0f;
            LeanAmount = 0f;
            PlayerCamera.transform.localPosition = baseCameraLocalPos;
            PlayerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}

