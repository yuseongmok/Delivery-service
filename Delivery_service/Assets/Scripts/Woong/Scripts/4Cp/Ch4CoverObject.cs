using System.Collections.Generic;
using UnityEngine;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 씬의 상자·기둥·벽·테이블 등에 부착해 플레이어(Z 은엄폐)와 적(은엄폐 사격 AI)이
    /// 우선적으로 인식할 은엄폐 지점을 지정하는 컴포넌트.
    /// (이 컴포넌트가 없어도 플레이어 Z 은엄폐는 일반 콜라이더를 자동 탐색한다.)
    /// </summary>
    public sealed class Ch4CoverObject : MonoBehaviour
    {
        public static readonly List<Ch4CoverObject> All = new List<Ch4CoverObject>();

        [Header("은엄폐 설정")]
        public bool allowPlayerCover = true;
        public bool allowEnemyCover = true;
        [Tooltip("엄폐 시 몸을 숨기는 높이 (m). 1.2m 이하는 낮은 엄폐, 이상은 높은 엄폐")]
        [Range(0.7f, 2.2f)] public float coverHeight = 1.15f;
        [Tooltip("적이 이 엄폐물을 선택할 때 벽에서 떨어져 서는 거리")]
        [Min(0.4f)] public float standOffset = 0.85f;
        [Tooltip("엄폐물 주변에서 좌우 이동/피킹 가능한 여유 폭 (비워두면 콜라이더 바운드 자동 사용)")]
        [Min(0f)] public float customWidth = 0f;

        private Collider cachedCollider;
        private Ch4EnemyUnit reservedBy;

        public bool IsReservedByOther(Ch4EnemyUnit requester)
        {
            if (reservedBy != null && !reservedBy.IsAlive) reservedBy = null;
            return reservedBy != null && reservedBy != requester;
        }

        public void Reserve(Ch4EnemyUnit unit)
        {
            reservedBy = unit;
        }

        public void Release(Ch4EnemyUnit unit)
        {
            if (reservedBy == unit) reservedBy = null;
        }

        public Bounds WorldBounds
        {
            get
            {
                if (cachedCollider == null) cachedCollider = GetComponentInChildren<Collider>();
                if (cachedCollider != null) return cachedCollider.bounds;
                var r = GetComponentInChildren<Renderer>();
                if (r != null) return r.bounds;
                return new Bounds(transform.position + Vector3.up * (coverHeight * 0.5f), new Vector3(1.4f, coverHeight, 0.8f));
            }
        }

        /// <summary>
        /// 위협 위치(threatPos)의 반대편 은엄폐 위치를 계산한다.
        /// </summary>
        public Vector3 GetCoverPositionOpposite(Vector3 threatPos)
        {
            Bounds b = WorldBounds;
            Vector3 center = new Vector3(b.center.x, transform.position.y, b.center.z);
            Vector3 away = center - threatPos;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = -transform.forward;
            away.Normalize();

            float halfExtent = Mathf.Abs(away.x) * b.extents.x + Mathf.Abs(away.z) * b.extents.z;
            return center + away * (halfExtent + standOffset);
        }

        /// <summary>
        /// 은엄폐 중 좌/우 피킹 사격 위치를 계산한다.
        /// </summary>
        public Vector3 GetPeekPosition(Vector3 threatPos, float sideSign)
        {
            Vector3 hidePos = GetCoverPositionOpposite(threatPos);
            Vector3 toThreat = threatPos - hidePos;
            toThreat.y = 0f;
            if (toThreat.sqrMagnitude < 0.001f) toThreat = transform.forward;
            toThreat.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, toThreat).normalized;
            Bounds b = WorldBounds;
            float sideExtent = customWidth > 0.1f
                ? customWidth * 0.5f
                : Mathf.Abs(right.x) * b.extents.x + Mathf.Abs(right.z) * b.extents.z;

            return hidePos + right * (Mathf.Sign(sideSign) * (sideExtent + 0.55f)) + toThreat * 0.25f;
        }

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            reservedBy = null;
        }

        private void OnDrawGizmosSelected()
        {
            Bounds b = WorldBounds;
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.35f);
            Gizmos.DrawCube(b.center, b.size + Vector3.one * 0.05f);
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.95f);
            Gizmos.DrawWireCube(b.center, b.size + Vector3.one * 0.05f);
        }
    }
}

