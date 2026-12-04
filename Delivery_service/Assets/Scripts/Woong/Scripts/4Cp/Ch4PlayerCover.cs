using UnityEngine;
using UnityEngine.InputSystem;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 플레이어 Z 키 은엄폐 시스템.
    /// - 근처의 Ch4CoverObject 또는 일반 허리/가슴 높이 오브젝트(콜라이더)를 자동 탐색해 붙는다.
    /// - 엄폐 중에는 자동으로 낮게 웅크려 총알을 피하고, 좌클릭(사격) / 우클릭(조준) 시 자동으로 고개를 내밀어 피킹 사격한다.
    /// - A/D로 엄폐물 벽면을 따라 슬라이드 이동하고, Z 재입력 / 점프 / 뒤로 빼기(S)로 엄폐를 해제한다.
    /// </summary>
    public sealed class Ch4PlayerCover : MonoBehaviour
    {
        [Header("은엄폐 감지 설정")]
        [Min(1f)] public float coverSearchRadius = 3.2f;
        [Tooltip("자동 엄폐 감지에 포함할 레이어 (기본: 모든 일반 레이어)")]
        public LayerMask coverLayerMask = Physics.DefaultRaycastLayers;
        [Tooltip("엄폐물 표면에서 플레이어 중심까지의 간격")]
        [Range(0.35f, 1.0f)] public float wallStandOff = 0.62f;
        [Tooltip("엄폐물로 이동(스냅)하는 속도")]
        [Min(3f)] public float snapMoveSpeed = 10f;
        [Tooltip("엄폐 상태에서 A/D 슬라이드 이동 속도")]
        [Min(1f)] public float coverSlideSpeed = 2.6f;

        [Header("엄폐 자세 / 피킹 높이")]
        [Range(0.25f, 0.9f)] public float coverCrouchDrop = 0.62f;
        [Range(0f, 0.35f)] public float peekLiftOffset = 0.08f;
        [Range(0f, 0.35f)] public float peekForwardOffset = 0.16f;

        public bool IsInCover { get; private set; }
        public bool IsPeeking { get; private set; }
        public bool HasNearbyCover { get; private set; }
        public float CoverBlend { get; private set; }
        public float PeekBlend { get; private set; }
        public Vector3 CoverNormal { get; private set; } = Vector3.forward;

        private Ch4PlayerMotor motor;
        private CharacterController controller;
        private Collider activeCoverCollider;
        private Vector3 coverAnchorPos;
        private float backHoldTimer;
        private bool controlsEnabled = true;

        private void Awake()
        {
            motor = GetComponent<Ch4PlayerMotor>();
            controller = GetComponent<CharacterController>();
        }

        public void SetEnabledForGameplay(bool enabledState)
        {
            controlsEnabled = enabledState;
            if (!enabledState && IsInCover)
            {
                ExitCover();
            }
        }

        public void ForceExitCover()
        {
            ExitCover();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            if (!controlsEnabled || (motor != null && motor.ControlLocked))
            {
                HasNearbyCover = false;
                if (IsInCover) ExitCover();
                UpdateBlends();
                return;
            }

            if (!IsInCover)
            {
                HasNearbyCover = FindBestCover(out _, out _, out _);
                if (Ch4Input.KeyPressed(Key.Z, KeyCode.Z) && FindBestCover(out Collider col, out Vector3 snapPos, out Vector3 normal))
                {
                    EnterCover(col, snapPos, normal);
                }
            }
            else
            {
                HasNearbyCover = true;
                UpdateActiveCover();
            }

            UpdateBlends();
        }

        private void UpdateBlends()
        {
            float dt = Time.deltaTime;
            float t = 1f - Mathf.Exp(-14f * dt);
            CoverBlend = Mathf.Lerp(CoverBlend, IsInCover ? 1f : 0f, t);
            PeekBlend = Mathf.Lerp(PeekBlend, (IsInCover && IsPeeking) ? 1f : 0f, t);
        }

        private void EnterCover(Collider col, Vector3 snapPos, Vector3 normal)
        {
            activeCoverCollider = col;
            coverAnchorPos = snapPos;
            CoverNormal = normal;
            IsInCover = true;
            IsPeeking = false;
            backHoldTimer = 0f;
        }

        private void ExitCover()
        {
            IsInCover = false;
            IsPeeking = false;
            activeCoverCollider = null;
            backHoldTimer = 0f;
        }

        private void UpdateActiveCover()
        {
            if (activeCoverCollider == null || !activeCoverCollider.enabled || !activeCoverCollider.gameObject.activeInHierarchy)
            {
                ExitCover();
                return;
            }

            // Z 재입력 또는 Space(점프)로 즉시 해제
            if (Ch4Input.KeyPressed(Key.Z, KeyCode.Z) || Ch4Input.KeyPressed(Key.Space, KeyCode.Space))
            {
                ExitCover();
                return;
            }

            // S(뒤로 이동)를 잠깐 누르면 엄폐 해제
            Vector2 axis = Ch4Input.MoveAxis();
            if (axis.y < -0.5f)
            {
                backHoldTimer += Time.deltaTime;
                if (backHoldTimer >= 0.22f)
                {
                    ExitCover();
                    return;
                }
            }
            else
            {
                backHoldTimer = 0f;
            }

            // 조준(우클릭) 또는 사격(좌클릭) 시 자동으로 엄폐 위로 고개 내밀기(피킹)
            bool wantsShootOrAim = Ch4Input.MouseHeld(1) || Ch4Input.MouseHeld(0);
            IsPeeking = wantsShootOrAim;

            // 엄폐 표면 법선을 기준으로 좌/우 슬라이드
            Vector3 wallRight = Vector3.Cross(Vector3.up, CoverNormal).normalized;
            // 플레이어 카메라 방향과 맞춰 A/D가 직관적으로 좌/우가 되도록 부호 보정
            Transform cam = motor != null && motor.PlayerCamera != null ? motor.PlayerCamera.transform : transform;
            if (Vector3.Dot(wallRight, cam.right) < 0f) wallRight = -wallRight;

            if (Mathf.Abs(axis.x) > 0.05f && controller != null && controller.enabled)
            {
                Vector3 slideDelta = wallRight * (axis.x * coverSlideSpeed * Time.deltaTime);
                Vector3 nextPos = coverAnchorPos + slideDelta;

                // 슬라이드할 위치 앞쪽에도 엄폐물이 유지되는지 체크
                Vector3 probeOrigin = new Vector3(nextPos.x, transform.position.y + 0.55f, nextPos.z);
                if (Physics.Raycast(probeOrigin, -CoverNormal, out RaycastHit wallHit, wallStandOff + 0.65f, coverLayerMask, QueryTriggerInteraction.Ignore)
                    && !IsOwnOrCharacter(wallHit.collider))
                {
                    Vector3 newNormal = new Vector3(wallHit.normal.x, 0f, wallHit.normal.z);
                    if (newNormal.sqrMagnitude > 0.01f) CoverNormal = newNormal.normalized;
                    coverAnchorPos = new Vector3(wallHit.point.x, transform.position.y, wallHit.point.z) + CoverNormal * wallStandOff;
                    activeCoverCollider = wallHit.collider;
                }
            }

            // 스냅 위치로 부드럽게 이동
            if (controller != null && controller.enabled)
            {
                Vector3 targetXZ = new Vector3(coverAnchorPos.x, transform.position.y, coverAnchorPos.z);
                Vector3 diff = targetXZ - transform.position;
                diff.y = 0f;
                Vector3 move = Vector3.ClampMagnitude(diff * snapMoveSpeed, snapMoveSpeed);
                move.y = -6f; // 지면 밀착
                controller.Move(move * Time.deltaTime);
            }
        }

        /// <summary>
        /// 현재 엄폐/피킹에 따른 카메라 로컬 오프셋(수직 하강 + 피킹 시 복귀/전진)을 반환한다.
        /// </summary>
        public Vector3 GetCameraLocalOffset()
        {
            if (CoverBlend <= 0.001f) return Vector3.zero;
            float crouchY = -coverCrouchDrop * CoverBlend * (1f - PeekBlend);
            float peekY = peekLiftOffset * PeekBlend;
            float peekZ = peekForwardOffset * PeekBlend;
            return new Vector3(0f, crouchY + peekY, peekZ);
        }

        /// <summary>
        /// 현재 엄폐로 인해 줄어드는 CharacterController 높이 변화량.
        /// </summary>
        public float GetHeightDrop()
        {
            return coverCrouchDrop * CoverBlend * (1f - PeekBlend);
        }

        private bool FindBestCover(out Collider bestCollider, out Vector3 bestSnapPos, out Vector3 bestNormal)
        {
            bestCollider = null;
            bestSnapPos = Vector3.zero;
            bestNormal = Vector3.forward;
            float bestScore = float.MaxValue;

            Transform cam = motor != null && motor.PlayerCamera != null ? motor.PlayerCamera.transform : transform;
            Vector3 lookFlat = cam.forward;
            lookFlat.y = 0f;
            if (lookFlat.sqrMagnitude < 0.001f) lookFlat = transform.forward;
            lookFlat.Normalize();

            // 1) 명시적으로 Ch4CoverObject가 붙은 오브젝트 우선 탐색
            for (int i = 0; i < Ch4CoverObject.All.Count; i++)
            {
                var cov = Ch4CoverObject.All[i];
                if (cov == null || !cov.allowPlayerCover) continue;
                var col = cov.GetComponentInChildren<Collider>();
                if (col == null || !col.enabled) continue;

                Vector3 closest = col.ClosestPoint(transform.position + Vector3.up * 0.6f);
                Vector3 delta = closest - transform.position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > coverSearchRadius || dist < 0.05f) continue;

                Vector3 dirToWall = delta / dist;
                Vector3 probeOrigin = transform.position + Vector3.up * 0.55f;
                if (Physics.Raycast(probeOrigin, dirToWall, out RaycastHit hit, coverSearchRadius + 0.5f, coverLayerMask, QueryTriggerInteraction.Ignore)
                    && hit.collider == col)
                {
                    Vector3 normal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                    if (normal.sqrMagnitude < 0.01f) continue;
                    normal.Normalize();

                    float alignPenalty = (1f - Mathf.Clamp01(Vector3.Dot(lookFlat, dirToWall))) * 0.8f;
                    float score = dist + alignPenalty - 0.5f; // Ch4CoverObject 가산점
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestCollider = col;
                        bestNormal = normal;
                        bestSnapPos = new Vector3(hit.point.x, transform.position.y, hit.point.z) + normal * wallStandOff;
                    }
                }
            }

            if (bestCollider != null) return true;

            // 2) 주변 12방향 허리 높이 레이캐스트로 일반 오브젝트(상자·벽·기둥·바위 등) 자동 감지
            Vector3 origin = transform.position + Vector3.up * 0.65f;
            const int rays = 12;
            for (int i = 0; i < rays; i++)
            {
                float angle = (i / (float)rays) * 360f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * lookFlat;
                if (!Physics.Raycast(origin, dir, out RaycastHit hit, coverSearchRadius, coverLayerMask, QueryTriggerInteraction.Ignore))
                    continue;
                if (IsOwnOrCharacter(hit.collider)) continue;

                // 바닥/완만한 경사는 엄폐물에서 제외 (수직에 가까운 벽면만 허용)
                if (Mathf.Abs(hit.normal.y) > 0.35f) continue;

                // 엄폐물 높이가 최소 0.55m 이상인지 확인
                Bounds b = hit.collider.bounds;
                if (b.size.y < 0.55f) continue;

                Vector3 normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                float alignPenalty = (1f - Mathf.Clamp01(Vector3.Dot(lookFlat, dir))) * 1.1f;
                float score = hit.distance + alignPenalty;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestCollider = hit.collider;
                    bestNormal = normal;
                    bestSnapPos = new Vector3(hit.point.x, transform.position.y, hit.point.z) + normal * wallStandOff;
                }
            }

            return bestCollider != null;
        }

        private bool IsOwnOrCharacter(Collider col)
        {
            if (col == null) return true;
            if (col.transform.IsChildOf(transform)) return true;
            if (col.GetComponentInParent<ICh4Damageable>() != null) return true;
            if (col.GetComponentInParent<Ch4EnemyUnit>() != null) return true;
            if (col.GetComponentInParent<Ch4MidBossAI>() != null) return true;
            return false;
        }
    }
}

