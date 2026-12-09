using UnityEngine;

public class MotorcycleController : MonoBehaviour
{
    [Header("Physics References")]
    public Rigidbody sphereRB;
    public Rigidbody bikeBody;
    public Collider sphereCollider;
    public Collider bodyCollider;

    [Header("속도 및 현실 주행 가감속")]
    public float maxSpeed = 30f;
    public float boostMaxSpeedMultiplier = 1.25f;
    public float reverseSpeed = 7.5f;
    public float acceleration = 18f;
    public float shiftAccelMultiplier = 1.55f;
    public float deceleration = 7.5f;
    public float brakePower = 38f;
    public float steerStrength = 108f;

    [Header("현실 조향 · 차체 기울기 · 노면 접지")]
    [Tooltip("고속 주행 시 조향이 안정적으로 묵직해지는 배율")]
    [Range(0.35f, 0.9f)] public float highSpeedSteerScale = 0.56f;
    [Tooltip("평상시 타이어 측면 접지력 (높을수록 미끄러지지 않고 날카롭게 코너링)")]
    public float normalLateralGrip = 22.0f;
    [Tooltip("주행 중 차체 최대 코너 뱅킹 각도 (도)")]
    public float maxLeanAngle = 32f;
    [Tooltip("급가속 시 리어 스쿼트(앞 들림) / 급제동 시 프론트 노즈 다이브 각도")]
    public float maxPitchFlexAngle = 6.5f;
    [Tooltip("언덕·다리 경사면에 차체 기울기를 자연스럽게 맞추는 속도")]
    public float slopeAlignSpeed = 8.5f;

    [Header("드리프트 (Space + A/D 코너링)")]
    [Tooltip("드리프트 진입 가능한 최소 속도 (m/s)")]
    public float minDriftSpeed = 8.5f;
    [Tooltip("드리프트 중 선회 각속도 배율 (급커브를 날카롭게 꺾을 수 있음)")]
    public float driftTurnMultiplier = 1.48f;
    [Tooltip("드리프트 중 후륜 측면 접지력 (아스팔트에 안정적으로 물리는 수준)")]
    public float driftLateralGrip = 8.5f;
    [Tooltip("드리프트 중 차체 추가 뱅킹 각도")]
    public float driftMaxLeanAngle = 35f;
    [Tooltip("드리프트 중 차체 뒤가 옆으로 틀어지는 시각 슬립 각도 (도)")]
    public float maxDriftSlipAngle = 14f;
    [Tooltip("드리프트 중 유지되는 최대 속도 비율 (maxSpeed 대비, 낮을수록 코너링 감속이 확실함)")]
    [Range(0.25f, 0.65f)] public float driftSpeedCapRatio = 0.44f;
    [Tooltip("드리프트 종료 시 적용되는 감속 배율 (빙판길처럼 튀어나가지 않도록 안정 감속)")]
    [Range(0.5f, 0.9f)] public float driftExitSpeedMultiplier = 0.72f;
    [Tooltip("드리프트 탈출 부스트 (0 = 부스트 없음, 감속 위주 안정 탈출)")]
    public float driftExitBoostSpeed = 0f;

    [Header("안전 하차 (장애물 감지)")]
    [Tooltip("좌·우 하차 시도 거리 (m)")]
    public float dismountSideDistance = 1.45f;
    [Tooltip("플레이어 스탠딩 캡슐 검사 반경 (m)")]
    public float dismountCheckRadius = 0.34f;
    [Tooltip("플레이어 스탠딩 캡슐 검사 높이 (m)")]
    public float dismountCheckHeight = 1.72f;

    [Header("Camera and View")]
    public GameObject bikeCamera;
    public float mouseSensitivity = 2f;

    [Header("UI System (연료·내구도 패널 폐기됨)")]
    public GameObject bikeUIPanel;
    public bool isRefueling = false;

    [Header("날씨 물리 효과")]
    public bool isSnowing = false;
    public float iceSlideFactor = 1.8f;

    [Header("Phone System")]
    public PhoneController phoneController;

    [Header("Navigation System")]
    public NavigationManager navigationManager;

    private float currentSpeed = 0f;
    public float CurrentSpeed => currentSpeed;
    public bool IsControlAvailable => isActiveAndEnabled && isControllable && !isRefueling;
    public bool IsDrifting => isDrifting;

    private float currentSteerAngle = 0f;
    private float smoothedSteerInput = 0f;
    private float smoothedThrottle = 0f;
    private float currentYawRate = 0f;
    private float currentLeanAngle = 0f;
    private float currentPitchFlex = 0f;
    private float currentSlopePitch = 0f;
    private float currentDriftSlipAngle = 0f;
    private bool isGrounded = true;
    private Vector3 groundNormal = Vector3.up;

    // 드리프트 상태 & 시각/청각 효과
    private bool isDrifting = false;
    private float driftDirection = 0f;
    private float driftHoldDuration = 0f;
    private float postDriftGripTimer = 0f;
    private float postDriftAccelDampTimer = 0f;
    private float nextDriftSmokeTime = 0f;
    private TrailRenderer driftSkidTrail;
    private GameObject driftTrailHost;

    private float xRotation = 0f;
    private float yRotation = 0f;
    private float moveInput = 0f;
    private float steerInput = 0f;
    private bool isBraking = false;
    private bool isShiftPressed = false;

    public bool isDriven = false;
    private bool isControllable = true;
    private GameObject rider;
    public GameObject Rider => isDriven ? rider : null;
    private float enterTime = 0f;

    private Vector3 localOffset;
    private Camera bikeCamComponent;
    private float bikeCamBaseFov = 60f;

    // 하차 불가 안내 메시지 상태
    private string dismountBlockedMessage = "";
    private float dismountNoticeTimer = 0f;
    private GUIStyle dismountNoticeStyle;
    private GUIStyle driftBadgeStyle;

    private MotorcycleFuel fuelSystem;
    public MotorcycleDurability durabilitySystem;

    private static Material sharedDriftSmokeMat;
    private static Material sharedSkidTrailMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticBikeAssets()
    {
        if (sharedDriftSmokeMat != null) { Destroy(sharedDriftSmokeMat); sharedDriftSmokeMat = null; }
        if (sharedSkidTrailMat != null) { Destroy(sharedSkidTrailMat); sharedSkidTrailMat = null; }
    }

    private void Awake()
    {
        // 기존 씬에 구버전 직렬화 값이 남아 있더라도 빙판길 미끄러짐·드리프트 과속이 재발하지 않도록 안전 보정
        if (maxLeanAngle <= 21f) maxLeanAngle = 32f;
        if (steerStrength < 95f) steerStrength = 108f;
        if (normalLateralGrip < 18f) normalLateralGrip = 22.0f;
        if (driftLateralGrip < 6f) driftLateralGrip = 8.5f;
        if (maxDriftSlipAngle > 18f) maxDriftSlipAngle = 14f;
        if (driftExitBoostSpeed > 0.01f) driftExitBoostSpeed = 0f;

        if (sphereCollider != null)
        {
            Collider[] allBikeColliders = GetComponentsInChildren<Collider>(true);
            foreach (Collider col in allBikeColliders)
            {
                if (col != null && col != sphereCollider)
                {
                    Physics.IgnoreCollision(sphereCollider, col);
                }
            }
        }

        if (sphereRB != null)
        {
            localOffset = Quaternion.Inverse(transform.rotation) * (transform.position - sphereRB.transform.position);
            sphereRB.transform.parent = null;
            sphereRB.interpolation = RigidbodyInterpolation.Interpolate;
            sphereRB.linearDamping = 0.05f;
            sphereRB.angularDamping = 0.5f;
        }

        if (bikeBody != null)
        {
            bikeBody.isKinematic = true;
            bikeBody.interpolation = RigidbodyInterpolation.None;
        }

        fuelSystem = GetComponent<MotorcycleFuel>();
        if (durabilitySystem == null) durabilitySystem = GetComponentInChildren<MotorcycleDurability>(true);

        if (bikeCamera != null)
        {
            bikeCamComponent = bikeCamera.GetComponentInChildren<Camera>(true);
            if (bikeCamComponent != null && bikeCamComponent.fieldOfView > 20f)
            {
                bikeCamBaseFov = bikeCamComponent.fieldOfView;
            }
            bikeCamera.SetActive(false);
        }

        SetupDriftSkidTrail();
        UpdateUIVisibility();
    }

    private void OnDestroy()
    {
        if (driftTrailHost != null) Destroy(driftTrailHost);
    }

    private void SetupDriftSkidTrail()
    {
        if (sharedSkidTrailMat == null)
        {
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("UI/Default");
            if (sh != null)
            {
                sharedSkidTrailMat = new Material(sh) { name = "Bike_DriftSkidMat" };
            }
        }

        driftTrailHost = new GameObject("Bike_RearSkidTrail");
        driftTrailHost.transform.SetParent(transform, false);
        driftTrailHost.transform.localPosition = new Vector3(0f, 0.06f, -0.78f);

        driftSkidTrail = driftTrailHost.AddComponent<TrailRenderer>();
        driftSkidTrail.time = 2.6f;
        driftSkidTrail.minVertexDistance = 0.16f;
        driftSkidTrail.startWidth = 0.24f;
        driftSkidTrail.endWidth = 0.20f;
        driftSkidTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        driftSkidTrail.receiveShadows = false;
        driftSkidTrail.emitting = false;
        if (sharedSkidTrailMat != null) driftSkidTrail.sharedMaterial = sharedSkidTrailMat;
        driftSkidTrail.startColor = new Color(0.08f, 0.08f, 0.09f, 0.72f);
        driftSkidTrail.endColor = new Color(0.08f, 0.08f, 0.09f, 0f);
    }

    private void Update()
    {
        if (dismountNoticeTimer > 0f)
        {
            dismountNoticeTimer = Mathf.Max(0f, dismountNoticeTimer - Time.unscaledDeltaTime);
        }

        if (Time.timeScale <= 0f) return;

        if (isDriven && isControllable)
        {
            HandleCameraLook();

            if (Time.time - enterTime > 0.2f && DeliveryService.Mok.PrologueKeyboard.Pressed(UnityEngine.InputSystem.Key.F))
            {
                if (Mathf.Abs(currentSpeed) >= 13.5f)
                {
                    BailOut();
                }
                else
                {
                    TryDismountByPlayer();
                }
            }

            moveInput = Input.GetAxis("Vertical");
            steerInput = Input.GetAxis("Horizontal");
            isBraking = Input.GetKey(KeyCode.Space);
            isShiftPressed = Input.GetKey(KeyCode.LeftShift);

            // 조향 응답: 입력 시작은 빠르고, 직진 복귀는 안정감 있게 보간
            float steerResp = Mathf.Abs(steerInput) > 0.05f ? 11.5f : 14.5f;
            smoothedSteerInput = Mathf.Lerp(smoothedSteerInput, steerInput, 1f - Mathf.Exp(-steerResp * Time.deltaTime));
            smoothedThrottle = Mathf.Lerp(smoothedThrottle, moveInput, 1f - Mathf.Exp(-9f * Time.deltaTime));

            UpdateDriftState(Time.deltaTime);
            RotationPhysics();
            UpdateDriftEffects();
        }
        else
        {
            moveInput = 0f;
            steerInput = 0f;
            isBraking = false;
            isShiftPressed = false;
            smoothedSteerInput = Mathf.Lerp(smoothedSteerInput, 0f, 1f - Mathf.Exp(-12f * Time.deltaTime));
            smoothedThrottle = Mathf.Lerp(smoothedThrottle, 0f, 1f - Mathf.Exp(-10f * Time.deltaTime));
            EndDriftImmediate(applyExitStabilize: false);
        }
    }

    private void FixedUpdate()
    {
        // 연료·내구도 제한 완전 제거
        Movement();
    }

    private void LateUpdate()
    {
        if (sphereRB != null)
        {
            transform.position = sphereRB.transform.position + (transform.rotation * localOffset);
        }

        // 탑승 중에도 미션과 NPC가 현재 위치를 인식하도록 동기화한다.
        if (isDriven && rider != null) rider.transform.position = transform.position;

        UpdateBodyAttitudeAndCamera();
    }

    private void CheckGroundSurface()
    {
        if (sphereRB == null)
        {
            isGrounded = true;
            groundNormal = Vector3.up;
            return;
        }

        float probeDist = 0.85f;
        if (sphereCollider is SphereCollider sc)
        {
            probeDist = sc.radius * Mathf.Max(sphereRB.transform.lossyScale.x, sphereRB.transform.lossyScale.y) + 0.38f;
        }

        Vector3 origin = sphereRB.position + Vector3.up * 0.25f;
        var hits = Physics.RaycastAll(origin, Vector3.down, probeDist + 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;
        Vector3 bestNormal = Vector3.up;

        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            if (h.collider == null) continue;
            if (h.transform.IsChildOf(transform) || h.transform == sphereRB.transform) continue;
            if (rider != null && h.transform.IsChildOf(rider.transform)) continue;
            if (h.normal.y < 0.45f) continue;

            if (h.distance < bestDist)
            {
                bestDist = h.distance;
                bestNormal = h.normal;
                found = true;
            }
        }

        isGrounded = found;
        groundNormal = found
            ? Vector3.Slerp(groundNormal, bestNormal, Time.fixedDeltaTime * 10f)
            : Vector3.Slerp(groundNormal, Vector3.up, Time.fixedDeltaTime * 4f);
    }

    private void UpdateDriftState(float dt)
    {
        bool wantsDrift = isGrounded
                          && isBraking
                          && currentSpeed >= minDriftSpeed
                          && (Mathf.Abs(steerInput) > 0.22f || (isDrifting && Mathf.Abs(smoothedSteerInput) > 0.12f));

        if (wantsDrift)
        {
            if (!isDrifting)
            {
                isDrifting = true;
                driftDirection = Mathf.Sign(Mathf.Abs(steerInput) > 0.1f ? steerInput : smoothedSteerInput);
                driftHoldDuration = 0f;
            }
            else
            {
                driftHoldDuration += dt;
                // 드리프트 도중 강하게 반대 키를 오래 잡으면 방향 전환 허용
                if (Mathf.Abs(steerInput) > 0.65f && Mathf.Sign(steerInput) != driftDirection && driftHoldDuration > 0.25f)
                {
                    driftDirection = Mathf.Sign(steerInput);
                }
            }
        }
        else if (isDrifting)
        {
            EndDriftImmediate(applyExitStabilize: true);
        }
    }

    private void EndDriftImmediate(bool applyExitStabilize)
    {
        if (applyExitStabilize && isGrounded)
        {
            // 드리프트 탈출 시 가속 부스트 대신 아스팔트 그립 회복과 확실한 감속 적용
            float exitCap = maxSpeed * Mathf.Clamp(driftSpeedCapRatio + 0.04f, 0.28f, 0.56f);
            float dampened = currentSpeed * Mathf.Clamp(driftExitSpeedMultiplier, 0.5f, 0.9f);
            currentSpeed = Mathf.Clamp(Mathf.Min(dampened, exitCap), 0f, maxSpeed);

            postDriftGripTimer = 0.45f;
            postDriftAccelDampTimer = 0.55f;

            // 잔여 횡속도(빙판길 느낌)를 즉시 크게 억제해 탈출 직후 차체가 곧바로 직진 그립을 회복하게 함
            if (sphereRB != null)
            {
                Vector3 v = sphereRB.linearVelocity;
                Vector3 flatFwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
                if (flatFwd.sqrMagnitude > 0.001f)
                {
                    flatFwd.Normalize();
                    Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd).normalized;
                    float remLat = Vector3.Dot(new Vector3(v.x, 0f, v.z), flatRight) * 0.28f;
                    Vector3 stabilized = flatFwd * currentSpeed + flatRight * remLat;
                    sphereRB.linearVelocity = new Vector3(stabilized.x, v.y, stabilized.z);
                }
            }
        }

        isDrifting = false;
        driftDirection = 0f;
        driftHoldDuration = 0f;
        if (driftSkidTrail != null) driftSkidTrail.emitting = false;
    }

    private void UpdateDriftEffects()
    {
        bool emit = isDrifting && isGrounded && currentSpeed > 5.5f;
        if (driftSkidTrail != null)
        {
            driftSkidTrail.emitting = emit;
        }

        if (emit && Time.time >= nextDriftSmokeTime)
        {
            nextDriftSmokeTime = Time.time + 0.048f;
            SpawnDriftSmokePuff(transform.position - transform.forward * 0.85f + Vector3.up * 0.14f);
        }
    }

    private void SpawnDriftSmokePuff(Vector3 worldPos)
    {
        if (sharedDriftSmokeMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            if (sh != null)
            {
                sharedDriftSmokeMat = new Material(sh) { name = "Bike_DriftSmokeMat" };
                Color col = new Color(0.84f, 0.86f, 0.88f, 0.55f);
                if (sharedDriftSmokeMat.HasProperty("_BaseColor")) sharedDriftSmokeMat.SetColor("_BaseColor", col);
                if (sharedDriftSmokeMat.HasProperty("_Color")) sharedDriftSmokeMat.SetColor("_Color", col);
            }
        }

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Bike_DriftSmoke";
        Destroy(go.GetComponent<Collider>());
        go.transform.position = worldPos + Random.insideUnitSphere * 0.14f;
        go.transform.localScale = Vector3.one * 0.24f;

        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (sharedDriftSmokeMat != null) mr.sharedMaterial = sharedDriftSmokeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        var anim = go.AddComponent<DriftSmokePuff>();
        anim.driftVel = -transform.forward * 2.2f + Vector3.up * 1.1f + Random.insideUnitSphere * 0.6f;
    }

    private sealed class DriftSmokePuff : MonoBehaviour
    {
        public Vector3 driftVel;
        private float age;
        private const float Life = 0.44f;

        private void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / Life);
            transform.position += driftVel * Time.deltaTime;
            driftVel *= Mathf.Exp(-2.4f * Time.deltaTime);
            float sc = Mathf.Lerp(0.24f, 0.92f, Mathf.Pow(t, 0.6f)) * (1f - t * 0.65f);
            transform.localScale = Vector3.one * Mathf.Max(0.02f, sc);
            if (age >= Life) Destroy(gameObject);
        }
    }

    private void Movement()
    {
        if (sphereRB == null) return;
        CheckGroundSurface();

        float dt = Time.fixedDeltaTime;
        float topSpeed = isShiftPressed ? maxSpeed * boostMaxSpeedMultiplier : maxSpeed;
        float activeAccel = isShiftPressed ? acceleration * shiftAccelMultiplier : acceleration;
        float snowGripScale = isSnowing ? 0.42f : 1f;
        float activeBrake = brakePower * (isSnowing ? 0.35f : 1f);

        // 실제 구체의 전진 속도와 동기화하여 벽 충돌·언덕 감속 시 속도 불일치 제거
        Vector3 curVel = sphereRB.linearVelocity;
        Vector3 horizVel = new Vector3(curVel.x, 0f, curVel.z);
        float actualForwardSpeed = Vector3.Dot(horizVel, transform.forward);

        if (postDriftGripTimer > 0f) postDriftGripTimer = Mathf.Max(0f, postDriftGripTimer - dt);
        if (postDriftAccelDampTimer > 0f) postDriftAccelDampTimer = Mathf.Max(0f, postDriftAccelDampTimer - dt);

        if (isGrounded)
        {
            // 충돌 등으로 물리 속도가 급감했다면 currentSpeed도 현실적으로 따라감
            if (Mathf.Abs(currentSpeed - actualForwardSpeed) > 2.5f && Mathf.Abs(actualForwardSpeed) < Mathf.Abs(currentSpeed))
            {
                currentSpeed = Mathf.Lerp(currentSpeed, actualForwardSpeed, 0.55f);
            }

            if (isDrifting)
            {
                // 드리프트 중: 급코너링 제동으로 속도를 대폭 낮춰 제어력을 확보 (부스트 최고속 무시)
                float driftCap = maxSpeed * Mathf.Clamp(driftSpeedCapRatio, 0.25f, 0.65f);
                float driftTarget = moveInput > 0.1f
                    ? Mathf.Min(currentSpeed, driftCap)
                    : Mathf.Min(currentSpeed, driftCap * 0.55f);
                float driftDrag = moveInput > 0.1f ? 19.5f : 28.0f;
                currentSpeed = Mathf.MoveTowards(currentSpeed, driftTarget, driftDrag * dt);
            }
            else if (isBraking)
            {
                // 직진 또는 저속 Space: 강력한 전·후륜 제동
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, activeBrake * dt);
            }
            else if (moveInput > 0.08f)
            {
                if (currentSpeed < -0.25f)
                {
                    currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, activeBrake * 0.95f * dt);
                }
                else
                {
                    // 실제 오토바이 토크 곡선: 저속 발진은 경쾌하고 최고속 근접 시 부드럽게 탄력 감소
                    // 드리프트 직후 0.55초 동안은 재가속을 부드럽게 제한해 탈출 직후 폭주 방지
                    float exitAccelScale = postDriftAccelDampTimer > 0f
                        ? Mathf.Lerp(1f, 0.42f, postDriftAccelDampTimer / 0.55f)
                        : 1f;
                    float speedNorm = Mathf.Clamp01(currentSpeed / Mathf.Max(1f, topSpeed));
                    float torqueCurve = Mathf.Lerp(1.28f, 0.42f, speedNorm * speedNorm);
                    float stepAccel = activeAccel * torqueCurve * Mathf.Clamp01(moveInput) * snowGripScale * exitAccelScale;
                    if (currentSpeed < topSpeed)
                    {
                        currentSpeed = Mathf.Min(topSpeed, currentSpeed + stepAccel * dt);
                    }
                    else
                    {
                        currentSpeed = Mathf.MoveTowards(currentSpeed, topSpeed, deceleration * 0.7f * dt);
                    }
                }
            }
            else if (moveInput < -0.08f)
            {
                if (currentSpeed > 0.35f)
                {
                    // 전진 중 S: 반응 좋은 엔진+브레이크 감속
                    currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, activeBrake * 0.82f * Mathf.Clamp01(-moveInput) * dt);
                }
                else
                {
                    // 정지 후 S: 자연스러운 저속 후진
                    float revStep = acceleration * 0.65f * Mathf.Clamp01(-moveInput);
                    currentSpeed = Mathf.MoveTowards(currentSpeed, -reverseSpeed, revStep * dt);
                }
            }
            else
            {
                // 스로틀 해제 시 자연스러운 타력 주행(엔진 브레이크 + 공기 저항)
                float aeroDrag = 0.012f * currentSpeed * Mathf.Abs(currentSpeed);
                float rollDrag = (isSnowing ? deceleration * 0.45f : deceleration) * dt;
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, rollDrag + Mathf.Abs(aeroDrag) * dt);
            }

            if (Mathf.Abs(currentSpeed) < 0.08f && Mathf.Abs(moveInput) < 0.05f && !isBraking)
            {
                currentSpeed = 0f;
            }

            // 전진 성분 + 타이어 측면 접지력(Lateral Grip) 분리 적용 -> 현실적인 코너링과 매끄러운 드리프트 궤적!
            Vector3 slopeForward = Vector3.ProjectOnPlane(transform.forward, groundNormal);
            if (slopeForward.sqrMagnitude < 0.001f) slopeForward = transform.forward;
            slopeForward.Normalize();

            Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;

            float lateralSpeed = Vector3.Dot(horizVel, flatRight);
            float baseNormalGrip = postDriftGripTimer > 0f ? 32.0f : normalLateralGrip;
            float activeGrip = isDrifting
                ? driftLateralGrip * (isSnowing ? 0.7f : 1f)
                : (isSnowing ? iceSlideFactor * 1.6f : baseNormalGrip);

            // 드리프트 시 빙판길처럼 크게 밀리지 않고 타이어가 노면을 움켜쥐며 짧게 꼬리만 흐르도록 제한
            if (isDrifting)
            {
                float targetSlipLat = -driftDirection * Mathf.Clamp(currentSpeed * 0.12f, 0.45f, 2.2f);
                lateralSpeed = Mathf.Lerp(lateralSpeed, targetSlipLat, 1f - Mathf.Exp(-6.8f * dt));
            }
            else
            {
                lateralSpeed = Mathf.Lerp(lateralSpeed, 0f, 1f - Mathf.Exp(-activeGrip * dt));
                if (Mathf.Abs(lateralSpeed) < 0.08f) lateralSpeed = 0f;
            }

            Vector3 desiredHoriz = flatForward * currentSpeed + flatRight * lateralSpeed;
            float verticalVel = curVel.y;

            // 완만한 오르막/내리막 주행 시 바닥에 자연스럽게 밀착 (공중 튕김 방지)
            if (Mathf.Abs(currentSpeed) > 0.5f && slopeForward.y < -0.02f && verticalVel > -4f)
            {
                verticalVel = Mathf.Min(verticalVel, slopeForward.y * Mathf.Abs(currentSpeed));
            }

            sphereRB.linearVelocity = new Vector3(desiredHoriz.x, verticalVel, desiredHoriz.z);
        }
        else
        {
            // 공중 체공 중에는 관성을 유지하며 미세한 공기 저항만 적용
            Vector3 airHoriz = horizVel * Mathf.Exp(-0.18f * dt);
            sphereRB.linearVelocity = new Vector3(airHoriz.x, curVel.y, airHoriz.z);
        }
    }

    private void RotationPhysics()
    {
        float absSpeed = Mathf.Abs(currentSpeed);
        if (absSpeed < 0.15f)
        {
            currentYawRate = Mathf.Lerp(currentYawRate, 0f, 1f - Mathf.Exp(-14f * Time.deltaTime));
            return;
        }

        // 실제 오토바이 속도별 조향 응답 곡선:
        // - 초저속(0~3m/s): 0에서 부드럽게 상승
        // - 저·중속(4~14m/s): 좁은 골목도 부드럽게 꺾는 민첩한 조향
        // - 고속(18~35m/s): 안정적이고 묵직한 고속 선회
        float launchRamp = Mathf.SmoothStep(0f, 1f, absSpeed / 3.8f);
        float highSpeedDamp = Mathf.Lerp(1.12f, highSpeedSteerScale, Mathf.Clamp01((absSpeed - 8f) / Mathf.Max(8f, maxSpeed - 6f)));
        float reverseSign = currentSpeed < -0.1f ? -1f : 1f;

        float effectiveSteer = smoothedSteerInput;
        float driftMult = 1f;
        if (isDrifting)
        {
            // 드리프트 중: 안쪽 스티어 시 날카로운 헤어핀 회전, 반대 카운터 스티어 시 각도 유지·제어
            float counterBlend = Mathf.Clamp(driftDirection * 0.52f + smoothedSteerInput * 0.85f, -1.25f, 1.25f);
            effectiveSteer = counterBlend;
            driftMult = driftTurnMultiplier;
        }

        float airPenalty = isGrounded ? 1f : 0.22f;
        float targetYawRate = effectiveSteer * steerStrength * launchRamp * highSpeedDamp * driftMult * airPenalty * reverseSign;
        currentYawRate = Mathf.Lerp(currentYawRate, targetYawRate, 1f - Mathf.Exp(-11f * Time.deltaTime));
        currentSteerAngle = currentYawRate;

        transform.Rotate(0f, currentYawRate * Time.deltaTime, 0f, Space.World);
    }

    private void UpdateBodyAttitudeAndCamera()
    {
        float dt = Time.deltaTime;
        float absSpeed = Mathf.Abs(currentSpeed);
        float speedNorm = Mathf.Clamp01(absSpeed / Mathf.Max(1f, maxSpeed));

        // 1) 차체 롤(기울기): 속도·선회율 기반 자연스러운 카운터 뱅킹 + 드리프트 시 깊은 기울기
        float leanLimit = isDrifting ? driftMaxLeanAngle : maxLeanAngle;
        float turnNorm = Mathf.Clamp(currentYawRate / Mathf.Max(20f, steerStrength * 0.85f), -1.15f, 1.15f);
        float targetLean = -turnNorm * leanLimit * Mathf.Lerp(0.32f, 1f, speedNorm);
        currentLeanAngle = Mathf.Lerp(currentLeanAngle, targetLean, 1f - Mathf.Exp(-10.5f * dt));

        // 2) 차체 피치(가속 스쿼트 / 브레이크 노즈 다이브 + 언덕 경사 정렬)
        float targetFlex = 0f;
        if (isDriven && isGrounded)
        {
            if (isBraking && !isDrifting && currentSpeed > 2f)
                targetFlex = maxPitchFlexAngle; // 제동 시 프론트 서스펜션 눌림
            else if (smoothedThrottle > 0.15f && currentSpeed >= 0f && currentSpeed < maxSpeed * 1.1f)
                targetFlex = -maxPitchFlexAngle * (isShiftPressed ? 0.95f : 0.58f) * smoothedThrottle; // 가속 시 앞 살짝 들림
            else if (smoothedThrottle < -0.15f && currentSpeed > 2f)
                targetFlex = maxPitchFlexAngle * 0.72f * (-smoothedThrottle);
        }
        currentPitchFlex = Mathf.Lerp(currentPitchFlex, targetFlex, 1f - Mathf.Exp(-8.5f * dt));

        Vector3 projFwd = Vector3.ProjectOnPlane(transform.forward, groundNormal);
        float targetSlopePitch = projFwd.sqrMagnitude > 0.001f
            ? Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(projFwd.normalized.y, -0.7f, 0.7f)) * Mathf.Rad2Deg, -24f, 24f)
            : 0f;
        currentSlopePitch = Mathf.Lerp(currentSlopePitch, targetSlopePitch, 1f - Mathf.Exp(-slopeAlignSpeed * dt));

        // 3) 드리프트 차체 시각 슬립(꼬리가 코너 바깥으로 흐르는 느낌)
        float targetSlipYaw = isDrifting
            ? driftDirection * Mathf.Lerp(10f, maxDriftSlipAngle, speedNorm)
            : 0f;
        currentDriftSlipAngle = Mathf.Lerp(currentDriftSlipAngle, targetSlipYaw, 1f - Mathf.Exp(-9f * dt));

        if (bikeBody != null)
        {
            Quaternion targetRot = Quaternion.Euler(currentSlopePitch + currentPitchFlex, currentDriftSlipAngle, currentLeanAngle);
            bikeBody.transform.localRotation = Quaternion.Slerp(bikeBody.transform.localRotation, targetRot, 1f - Mathf.Exp(-14f * dt));
        }

        // 4) 속도·부스트 연동 다이나믹 카메라 FOV (드리프트 중에는 속도감이 과장되지 않도록 FOV 보너스 제거)
        if (isDriven && bikeCamComponent != null)
        {
            float speedFovBonus = speedNorm * 7.5f + (isShiftPressed && moveInput > 0.2f && !isDrifting ? 4.8f : 0f);
            bikeCamComponent.fieldOfView = Mathf.Lerp(bikeCamComponent.fieldOfView, bikeCamBaseFov + speedFovBonus, 1f - Mathf.Exp(-6.5f * dt));
        }
    }

    private void HandleCameraLook()
    {
        if (bikeCamera == null) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * DeliveryService.Yun.Settings.GameSettingsPanel.MouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * DeliveryService.Yun.Settings.GameSettingsPanel.MouseSensitivity;
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -60f, 60f);
        yRotation += mouseX;
        yRotation = Mathf.Clamp(yRotation, -90f, 90f);

        // 코너링 시 시야가 살짝 코너 안쪽으로 자연스럽게 기울어지는 몰입감
        float subtleCamRoll = currentLeanAngle * 0.14f;
        bikeCamera.transform.localRotation = Quaternion.Euler(xRotation, yRotation, subtleCamRoll);
    }

    public void UpdateUIVisibility()
    {
        // 연료·내구도 UI는 완전히 제거했으므로 기존 bikeUIPanel은 표시하지 않는다.
        if (bikeUIPanel != null) bikeUIPanel.SetActive(false);
    }

    public bool EnterBike(GameObject playerObject)
    {
        if (playerObject != null)
        {
            ToppingInventory inventory = playerObject.GetComponent<ToppingInventory>();
            if (inventory != null && (inventory.HasPizza() || inventory.HasPackagedPizzas()))
                return false;
        }

        isDriven = true;
        rider = playerObject;
        if (navigationManager != null)
        {
            navigationManager.SetNavigationTarget(transform);
        }
        enterTime = Time.time;
        dismountNoticeTimer = 0f;
        if (phoneController != null)
        {
            phoneController.ClosePhone();
        }

        rider.SetActive(false);

        if (bikeCamera != null)
        {
            bikeCamera.SetActive(true);
            xRotation = 0f;
            yRotation = 0f;
            bikeCamera.transform.localRotation = Quaternion.Euler(0, 0, 0);
            if (bikeCamComponent != null) bikeCamComponent.fieldOfView = bikeCamBaseFov;
        }
        UpdateUIVisibility();

        RobberAI[] robbers = FindObjectsOfType<RobberAI>();
        Transform activeTarget = (bikeCamera != null) ? bikeCamera.transform : transform;
        foreach (var robber in robbers)
        {
            robber.SetTarget(activeTarget);
        }

        return true;
    }

    /// <summary>
    /// 플레이어가 [F] 키로 직접 하차할 때 호출.
    /// 우측 → 좌측 순서로 벽·장애물 충돌이 없는 안전한 하차 지점을 탐색하고,
    /// 양옆이 모두 막혀 있으면 벽 뚫기를 차단하고 하차 불가 안내를 띄운다.
    /// </summary>
    public bool TryDismountByPlayer()
    {
        if (!isDriven) return false;

        if (TryFindSafeSideDismountPosition(out Vector3 safeExitPos))
        {
            ExecuteDismountAt(safeExitPos);
            return true;
        }

        ShowDismountBlockedNotice("양옆이 장애물로 가로막혀 있어 내릴 수 없습니다!");
        return false;
    }

    /// <summary>
    /// 외부 시스템(레이스 종료·체포·물 구조·충돌 사출 등)에서 호출되는 표준 하차.
    /// 가능한 한 벽을 뚫지 않는 안전한 반대편 지점에 내려준다.
    /// </summary>
    public void ExitBike()
    {
        Vector3 exitPosition;
        if (!TryFindSafeSideDismountPosition(out exitPosition))
        {
            // 강제 하차(체포·사고·미션 컷신 등)일 때는 후방 → 상단 순으로 안전 지점 폴백
            if (!TryValidateDismountPoint(transform.position - transform.forward * 1.65f, out exitPosition))
            {
                exitPosition = transform.position + Vector3.up * 1.35f;
            }
        }
        ExecuteDismountAt(exitPosition);
    }

    private void ExecuteDismountAt(Vector3 exitPosition)
    {
        isDriven = false;
        EndDriftImmediate(applyExitStabilize: false);
        dismountNoticeTimer = 0f;

        if (rider != null)
        {
            var cc = rider.GetComponent<CharacterController>();
            bool ccWasEnabled = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            rider.transform.position = exitPosition;
            if (cc != null) cc.enabled = ccWasEnabled;
            rider.SetActive(true);

            if (navigationManager != null)
            {
                navigationManager.SetNavigationTarget(rider.transform);
            }

            RobberAI[] robbers = FindObjectsOfType<RobberAI>();
            foreach (var robber in robbers)
            {
                robber.SetTarget(rider.transform);
            }
        }

        if (bikeCamera != null)
        {
            if (bikeCamComponent != null) bikeCamComponent.fieldOfView = bikeCamBaseFov;
            bikeCamera.SetActive(false);
        }
        UpdateUIVisibility();
    }

    /// <summary>
    /// 우측 → 좌측 순으로 장애물·벽 관통이 전혀 없는 하차 좌표를 탐색한다.
    /// 한쪽이 벽/사물에 붙어 있으면 자동으로 반대편에 안전하게 하차한다.
    /// </summary>
    private bool TryFindSafeSideDismountPosition(out Vector3 safeWorldPos)
    {
        Vector3 flatRight = new Vector3(transform.right.x, 0f, transform.right.z);
        if (flatRight.sqrMagnitude < 0.001f) flatRight = Vector3.right;
        flatRight.Normalize();

        float[] distances = { dismountSideDistance, dismountSideDistance * 0.82f, dismountSideDistance * 1.18f };

        // 1) 우측 탐색
        for (int i = 0; i < distances.Length; i++)
        {
            if (TryValidateDismountPoint(transform.position + flatRight * distances[i], out safeWorldPos))
                return true;
        }

        // 2) 우측이 막혀 있으면 반대편(좌측) 탐색
        for (int i = 0; i < distances.Length; i++)
        {
            if (TryValidateDismountPoint(transform.position - flatRight * distances[i], out safeWorldPos))
                return true;
        }

        safeWorldPos = transform.position;
        return false;
    }

    private bool TryValidateDismountPoint(Vector3 candidateRaw, out Vector3 validatedPos)
    {
        validatedPos = candidateRaw;
        float radius = Mathf.Clamp(dismountCheckRadius, 0.25f, 0.55f);
        float height = Mathf.Clamp(dismountCheckHeight, 1.4f, 2.1f);

        // 1) 오토바이 중심에서 하차 지점까지 직선 경로에 벽·오브젝트가 가로막고 있는지 캡슐캐스트 검사
        Vector3 fromLow = transform.position + Vector3.up * 0.45f;
        Vector3 fromHigh = transform.position + Vector3.up * (height - 0.35f);
        Vector3 flatDelta = new Vector3(candidateRaw.x - transform.position.x, 0f, candidateRaw.z - transform.position.z);
        float moveDist = flatDelta.magnitude;

        if (moveDist > 0.05f)
        {
            Vector3 moveDir = flatDelta / moveDist;
            var pathHits = Physics.CapsuleCastAll(fromLow, fromHigh, radius * 0.82f, moveDir, moveDist + 0.12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < pathHits.Length; i++)
            {
                var h = pathHits[i];
                if (IsIgnoredBikeOrRiderCollider(h.collider)) continue;
                // 경사가 가파른 벽·장애물·건물·차량에 걸리면 이 방향은 차단
                if (h.normal.y < 0.65f)
                {
                    return false;
                }
            }
        }

        // 2) 하차 지점 아래 바닥 높이 탐색 (공중/허공 또는 벽 내부 천장 방지)
        Vector3 groundPos = new Vector3(candidateRaw.x, transform.position.y, candidateRaw.z);
        Vector3 rayStart = new Vector3(candidateRaw.x, transform.position.y + 1.4f, candidateRaw.z);
        var downHits = Physics.RaycastAll(rayStart, Vector3.down, 4.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        bool foundGround = false;
        float bestGroundDiff = float.MaxValue;
        for (int i = 0; i < downHits.Length; i++)
        {
            var h = downHits[i];
            if (IsIgnoredBikeOrRiderCollider(h.collider)) continue;
            if (h.normal.y < 0.60f) continue;
            float diff = Mathf.Abs(h.point.y - transform.position.y);
            if (diff < bestGroundDiff && diff <= 1.8f)
            {
                bestGroundDiff = diff;
                groundPos = h.point;
                foundGround = true;
            }
        }
        if (!foundGround) return false;

        // 3) 최종 하차 지점에 플레이어가 서 있을 공간(OverlapCapsule)이 완전히 비어 있는지 검사
        Vector3 capBottom = groundPos + Vector3.up * (radius + 0.14f);
        Vector3 capTop = groundPos + Vector3.up * Mathf.Max(radius + 0.35f, height - radius);
        var overlaps = Physics.OverlapCapsule(capBottom, capTop, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlaps.Length; i++)
        {
            if (IsIgnoredBikeOrRiderCollider(overlaps[i])) continue;
            return false;
        }

        // 플레이어 피벗 높이(CharacterController 기준)에 맞춰 자연스럽게 착지 좌표 계산
        float riderPivotLift = 0.95f;
        if (rider != null)
        {
            var cc = rider.GetComponent<CharacterController>();
            if (cc != null)
            {
                riderPivotLift = Mathf.Max(0.08f, cc.height * 0.5f - cc.center.y + 0.06f);
            }
        }
        validatedPos = groundPos + Vector3.up * riderPivotLift;
        return true;
    }

    private bool IsIgnoredBikeOrRiderCollider(Collider col)
    {
        if (col == null || col.isTrigger) return true;
        if (col == sphereCollider || col == bodyCollider) return true;
        if (col.transform.IsChildOf(transform)) return true;
        if (sphereRB != null && col.transform.IsChildOf(sphereRB.transform)) return true;
        if (rider != null && col.transform.IsChildOf(rider.transform)) return true;
        return false;
    }

    private void ShowDismountBlockedNotice(string message)
    {
        dismountBlockedMessage = message;
        dismountNoticeTimer = 2.4f;
    }

    private void OnGUI()
    {
        if (Time.timeScale <= 0f) return;

        bool showBlocked = dismountNoticeTimer > 0f && !string.IsNullOrEmpty(dismountBlockedMessage);
        bool showDrift = isDriven && isDrifting;
        if (!showBlocked && !showDrift) return;

        var fontAsset = Resources.Load<DeliveryService.Mok.MokUIFont>("MokUIFont");
        Font uiFont = (fontAsset != null && fontAsset.jua != null)
            ? fontAsset.jua
            : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        float scale = Screen.height / 1080f;
        Matrix4x4 prev = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        float guiW = Screen.width / scale;
        float cx = guiW * 0.5f;

        if (showBlocked)
        {
            dismountNoticeStyle ??= new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 24,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            dismountNoticeStyle.font = uiFont;

            float alpha = Mathf.Clamp01(dismountNoticeTimer * 1.4f);
            Rect bg = new Rect(cx - 320f, 790f, 640f, 56f);
            GUI.color = new Color(0.055f, 0.10f, 0.15f, 0.90f * alpha);
            GUI.DrawTexture(bg, Texture2D.whiteTexture);
            GUI.color = new Color(0.95f, 0.36f, 0.24f, 0.95f * alpha);
            GUI.DrawTexture(new Rect(bg.x, bg.y, 5f, bg.height), Texture2D.whiteTexture);

            dismountNoticeStyle.normal.textColor = new Color(0.98f, 0.95f, 0.86f, alpha);
            GUI.color = Color.white;
            GUI.Label(bg, dismountBlockedMessage, dismountNoticeStyle);
        }

        if (showDrift)
        {
            driftBadgeStyle ??= new GUIStyle(GUI.skin.label)
            {
                font = uiFont,
                fontSize = 22,
                alignment = TextAnchor.MiddleCenter
            };
            driftBadgeStyle.font = uiFont;

            Rect dBg = new Rect(cx - 105f, 868f, 210f, 38f);
            GUI.color = new Color(0.055f, 0.10f, 0.15f, 0.82f);
            GUI.DrawTexture(dBg, Texture2D.whiteTexture);
            driftBadgeStyle.normal.textColor = new Color(0.95f, 0.57f, 0.25f, 1f);
            GUI.color = Color.white;
            GUI.Label(dBg, "DRIFT", driftBadgeStyle);
        }

        GUI.color = Color.white;
        GUI.matrix = prev;
    }

    public void ApplyImpactDeceleration(float ratio = 0.2f)
    {
        currentSpeed *= ratio;
        EndDriftImmediate(applyExitStabilize: false);

        if (sphereRB != null)
        {
            Vector3 targetVelocity = transform.forward * currentSpeed;
            targetVelocity.y = sphereRB.linearVelocity.y;
            sphereRB.linearVelocity = targetVelocity;
        }
    }

    public void SetControllable(bool controllable)
    {
        isControllable = controllable;

        if (!isControllable)
        {
            moveInput = 0f;
            steerInput = 0f;
            isBraking = false;
            EndDriftImmediate(applyExitStabilize: false);
            currentSpeed = Mathf.Lerp(currentSpeed, 0f, 0.5f);
        }
    }

    public void CrashAndEject(float customSpeed = -1f, Vector3 customDirection = default)
    {
        if (!isDriven || rider == null) return;

        GameObject flyingRider = rider;
        float crashSpeed = customSpeed >= 0f ? customSpeed : Mathf.Abs(currentSpeed);

        ExitBike();
        ApplyImpactDeceleration(0.1f);

        StartCoroutine(EjectPlayerRoutine(flyingRider, crashSpeed, customDirection));
    }

    private System.Collections.IEnumerator EjectPlayerRoutine(GameObject playerToFly, float speed, Vector3 customDirection)
    {
        playerToFly.transform.position = transform.position + (transform.forward * 0.5f) + (Vector3.up * 1.5f);
        playerToFly.SetActive(true);

        // 플레이어 모델의 관절 레그돌로 사고 연출과 복구를 위임한다.
        var ragdoll = playerToFly.GetComponentInChildren<DeliveryService.Mok.PlayerRagdoll>();
        if (ragdoll != null && ragdoll.IsReady)
        {
            Vector3 direction = customDirection == default ? transform.forward : customDirection.normalized;
            ragdoll.Launch(direction * speed * 1.2f + Vector3.up * 8f);
            rider = null;
            yield break;
        }
        yield return new WaitForFixedUpdate();

        CharacterController cc = playerToFly.GetComponent<CharacterController>();
        PlayerMove pm = playerToFly.GetComponent<PlayerMove>();

        if (pm != null) pm.enabled = false;
        yield return null;
        if (cc != null) cc.enabled = false;

        CapsuleCollider tempCol = playerToFly.GetComponent<CapsuleCollider>();
        bool addedCol = false;
        if (tempCol == null)
        {
            tempCol = playerToFly.AddComponent<CapsuleCollider>();
            tempCol.height = 2f;
            tempCol.radius = 0.5f;
            tempCol.material = new PhysicsMaterial { dynamicFriction = 0.6f, bounciness = 0.2f };
            addedCol = true;
        }

        Rigidbody tempRb = playerToFly.GetComponent<Rigidbody>();
        if (tempRb == null) tempRb = playerToFly.AddComponent<Rigidbody>();

        tempRb.isKinematic = false;
        tempRb.useGravity = true;
        tempRb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        tempRb.linearVelocity = Vector3.zero;

        Vector3 flyDirection = customDirection == default ? transform.forward : customDirection.normalized;
        Vector3 force = (flyDirection * speed * 1.2f) + (Vector3.up * 8f);
        tempRb.AddForce(force, ForceMode.VelocityChange);

        tempRb.AddTorque(Random.insideUnitSphere * speed * 2f, ForceMode.VelocityChange);

        GameObject ragdollCamObj = new GameObject("RagdollActionCamera");
        Camera ragdollCam = ragdollCamObj.AddComponent<Camera>();
        ragdollCam.depth = 99;

        float ejectDuration = 2.5f;
        float timer = 0f;
        Vector3 cameraOffset = (-flyDirection * 5f) + (Vector3.up * 3f);

        while (timer < ejectDuration)
        {
            timer += Time.deltaTime;

            if (playerToFly != null)
            {
                Vector3 targetCamPos = playerToFly.transform.position + cameraOffset;
                ragdollCamObj.transform.position = Vector3.Lerp(ragdollCamObj.transform.position, targetCamPos, Time.deltaTime * 6f);
                ragdollCamObj.transform.LookAt(playerToFly.transform.position + Vector3.up * 1f);
            }

            yield return null;
        }

        Destroy(ragdollCamObj);

        if (tempRb != null) Destroy(tempRb);
        if (addedCol && tempCol != null) Destroy(tempCol);

        playerToFly.transform.rotation = Quaternion.Euler(0, playerToFly.transform.rotation.eulerAngles.y, 0);

        if (cc != null) cc.enabled = true;
        if (pm != null) pm.enabled = true;

        rider = null;
    }

    public void BailOut()
    {
        if (!isDriven || rider == null) return;

        GameObject flyingRider = rider;
        float bailSpeed = Mathf.Abs(currentSpeed);
        Vector3 bailDirection = transform.forward * Mathf.Sign(currentSpeed);

        ExitBike();
        StartCoroutine(BailOutRoutine(flyingRider, bailSpeed, bailDirection));
    }

    private System.Collections.IEnumerator BailOutRoutine(GameObject playerToRoll, float speed, Vector3 direction)
    {
        yield return DeliveryService.Mok.PlayerKnockdown.Roll(playerToRoll, speed, direction);

        rider = null;
    }

    public void RespawnBike(Transform spawnTransform)
    {
        currentSpeed = 0f;
        moveInput = 0f;
        steerInput = 0f;
        smoothedSteerInput = 0f;
        smoothedThrottle = 0f;
        currentYawRate = 0f;
        currentLeanAngle = 0f;
        currentPitchFlex = 0f;
        currentDriftSlipAngle = 0f;
        EndDriftImmediate(applyExitStabilize: false);

        transform.rotation = spawnTransform.rotation;

        if (sphereRB != null)
        {
            sphereRB.isKinematic = true;

            Vector3 safePosition = spawnTransform.position + Vector3.up * 1.5f;
            Vector3 targetSpherePos = safePosition - (spawnTransform.rotation * localOffset);

            sphereRB.position = targetSpherePos;
            sphereRB.transform.position = targetSpherePos;

            Physics.SyncTransforms();
            sphereRB.isKinematic = false;
            sphereRB.linearVelocity = Vector3.zero;
            sphereRB.angularVelocity = Vector3.zero;
        }

        transform.position = spawnTransform.position;

        if (bikeBody != null)
        {
            bikeBody.transform.localRotation = Quaternion.identity;
        }
    }
}
