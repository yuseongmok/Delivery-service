using UnityEngine;
using UnityEngine.InputSystem;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 플레이어 Z 키 은엄폐 시스템.
    /// - 근처의 Ch4CoverObject 또는 일반 허리/가슴 높이 오브젝트(콜라이더)를 자동 탐색해 붙는다.
    /// - 엄폐 중에는 자동으로 낮게 웅크려 총알을 피하고,
    ///   A/D로 엄폐물 양옆 끝(코너)까지 부드럽게 이동해 시야를 확보할 수 있다.
    /// - Q/E로 좌/우 기울이기 측면 피킹(높은 벽·기둥 옆 포함), 좌/우클릭으로 상단/측면 피킹 사격을 지원한다.
    /// - Z 재입력 / 점프 / 뒤로 빼기(S)로 엄폐를 해제한다.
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
        [Tooltip("엄폐 상태에서 A/D 좌우 이동 속도")]
        [Min(1f)] public float coverSlideSpeed = 3.4f;
        [Tooltip("엄폐물 좌/우 끝(코너)에서 시야 확보를 위해 더 나갈 수 있는 여유 폭")]
        [Range(0f, 0.45f)] public float cornerEdgeAllowance = 0.26f;

        [Header("엄폐 자세 / 피킹 높이")]
        [Range(0.25f, 0.9f)] public float coverCrouchDrop = 0.62f;
        [Range(0f, 0.35f)] public float peekLiftOffset = 0.08f;
        [Range(0f, 0.35f)] public float peekForwardOffset = 0.18f;

        public bool IsInCover { get; private set; }
        public bool IsPeeking { get; private set; }
        public bool IsSidePeeking { get; private set; }
        public bool AtLeftCorner { get; private set; }
        public bool AtRightCorner { get; private set; }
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
            IsSidePeeking = false;
            AtLeftCorner = false;
            AtRightCorner = false;
            backHoldTimer = 0f;
        }

        private void ExitCover()
        {
            IsInCover = false;
            IsPeeking = false;
            IsSidePeeking = false;
            AtLeftCorner = false;
            AtRightCorner = false;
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

            // 조준(우클릭) · 사격(좌클릭) · Q/E 좌우 기울이기 시 엄폐 피킹 활성화
            bool wantsShootOrAim = Ch4Input.MouseHeld(1) || Ch4Input.MouseHeld(0);
            bool wantsSideLean = motor != null && Mathf.Abs(motor.LeanInput) > 0.1f;
            IsSidePeeking = wantsSideLean;
            IsPeeking = wantsShootOrAim || wantsSideLean;

            // 엄폐 표면 법선을 기준으로 좌/우 슬라이드 방향 계산 (카메라 시선 기준 A=좌, D=우)
            Vector3 wallRight = Vector3.Cross(Vector3.up, CoverNormal).normalized;
            Transform cam = motor != null && motor.PlayerCamera != null ? motor.PlayerCamera.transform : transform;
            if (Vector3.Dot(wallRight, cam.right) < 0f) wallRight = -wallRight;

            if (Mathf.Abs(axis.x) > 0.05f && controller != null && controller.enabled)
            {
                float moveSign = Mathf.Sign(axis.x);
                Vector3 slideDir = wallRight * moveSign;
                float stepDist = Mathf.Abs(axis.x) * coverSlideSpeed * Time.deltaTime;
                Vector3 nextPos = coverAnchorPos + slideDir * stepDist;

                // 옆 방향에 직교하는 다른 벽/장애물이 가로막지 않는지 체크
                bool sideBlocked = IsBlockedSideways(transform.position, slideDir, stepDist + 0.36f);
                if (!sideBlocked)
                {
                    // 1) 진행 지점 정면(허리/가슴 높이)에 엄폐 벽이 계속 이어지는 경우: 벽면을 따라 부드럽게 이동
                    if (ProbeCoverWallAt(nextPos, -CoverNormal, out RaycastHit wallHit))
                    {
                        Vector3 newNormal = new Vector3(wallHit.normal.x, 0f, wallHit.normal.z);
                        if (newNormal.sqrMagnitude > 0.01f) CoverNormal = newNormal.normalized;
                        coverAnchorPos = new Vector3(wallHit.point.x, transform.position.y, wallHit.point.z) + CoverNormal * wallStandOff;
                        activeCoverCollider = wallHit.collider;
                    }
                    // 2) 엄폐물 양쪽 끝(코너)에 도달한 경우: cornerEdgeAllowance 만큼 끝자락까지 나가 시야를 확보할 수 있게 허용
                    else if (cornerEdgeAllowance > 0.01f
                             && ProbeCoverWallAt(nextPos - slideDir * cornerEdgeAllowance, -CoverNormal, out _))
                    {
                        coverAnchorPos = new Vector3(nextPos.x, transform.position.y, nextPos.z);
                    }
                }
            }

            // 현재 위치에서 좌/우 끝(코너 시야 확보 가능 지점) 여부 갱신
            AtLeftCorner = !ProbeCoverWallAt(coverAnchorPos - wallRight * 0.55f, -CoverNormal, out _);
            AtRightCorner = !ProbeCoverWallAt(coverAnchorPos + wallRight * 0.55f, -CoverNormal, out _);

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

        private bool ProbeCoverWallAt(Vector3 anchorPos, Vector3 towardWallDir, out RaycastHit validHit)
        {
            float probeDist = wallStandOff + 0.72f;
            float[] heights = { 0.55f, 0.98f };
            for (int i = 0; i < heights.Length; i++)
            {
                Vector3 origin = new Vector3(anchorPos.x, transform.position.y + heights[i], anchorPos.z);
                if (Physics.Raycast(origin, towardWallDir, out RaycastHit hit, probeDist, coverLayerMask, QueryTriggerInteraction.Ignore)
                    && !IsOwnOrCharacter(hit.collider)
                    && Mathf.Abs(hit.normal.y) <= 0.45f)
                {
                    validHit = hit;
                    return true;
                }
            }
            validHit = default;
            return false;
        }

        private bool IsBlockedSideways(Vector3 pos, Vector3 sideDir, float dist)
        {
            Vector3 origin = pos + Vector3.up * 0.75f;
            var hits = Physics.SphereCastAll(origin, 0.24f, sideDir, dist, coverLayerMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (IsOwnOrCharacter(h.collider)) continue;
                if (Mathf.Abs(h.normal.y) > 0.6f) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 현재 엄폐/피킹에 따른 카메라 로컬 오프셋(수직 하강 + 피킹 시 복귀/전진)을 반환한다.
        /// (Q/E 좌우 이동 및 각도 기울이기는 Ch4PlayerMotor에서 벽 충돌 검사 후 합산한다.)
        /// </summary>
        public Vector3 GetCameraLocalOffset()
        {
            if (CoverBlend <= 0.001f) return Vector3.zero;
            float crouchY = -coverCrouchDrop * CoverBlend * (1f - PeekBlend);
            float peekY = (IsSidePeeking ? peekLiftOffset * 0.55f : peekLiftOffset) * PeekBlend;
            float peekZ = (IsSidePeeking ? peekForwardOffset * 1.15f : peekForwardOffset) * PeekBlend;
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

