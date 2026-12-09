using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 김평오(전투 파트 3) 보스전 시작 시 입구를 막는 투명 차단벽.
    /// - 인게임(Play)에서는 MeshRenderer 없이 완전 투명으로 동작하며,
    ///   BoxCollider(플레이어·총알 물리 차단) + NavMeshObstacle(Carve = true, 김평오 AI 경로 실시간 차단)을 자동 동기화한다.
    /// - Unity Scene 뷰에서는 반투명 주황색 기즈모 박스로 표시되어 위치·회전·크기 배치가 매우 편리하다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class Ch4ArenaBarrier : MonoBehaviour
    {
        [Tooltip("보스전(전투 파트 3) 시작 시 자동으로 차단벽을 활성화할지 여부")]
        public bool activateOnMidBossBattle = true;

        [Tooltip("Scene 뷰에서 투명 벽 위치를 쉽게 확인하기 위한 기즈모 색상")]
        public Color sceneGizmoColor = new Color(1f, 0.36f, 0.12f, 0.28f);

        private void Reset()
        {
            var box = GetComponent<BoxCollider>();
            if (box != null && box.size == Vector3.one)
            {
                box.center = new Vector3(0f, 2.5f, 0f);
                box.size = new Vector3(10f, 5f, 1.4f);
            }
            EnsurePhysicsAndNavObstacle();
        }

        private void Awake()
        {
            EnsurePhysicsAndNavObstacle();
        }

        private void OnValidate()
        {
            EnsurePhysicsAndNavObstacle();
        }

        public void EnsurePhysicsAndNavObstacle()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.enabled = true;

            var obstacle = GetComponent<NavMeshObstacle>();
            if (obstacle == null) obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            obstacle.center = box.center;
            obstacle.size = box.size;
        }

        private void OnDrawGizmos()
        {
            DrawBarrierBox(selected: false);
        }

        private void OnDrawGizmosSelected()
        {
            DrawBarrierBox(selected: true);
        }

        private void DrawBarrierBox(bool selected)
        {
            var box = GetComponent<BoxCollider>();
            Vector3 center = box != null ? box.center : new Vector3(0f, 2.5f, 0f);
            Vector3 size = box != null ? box.size : new Vector3(10f, 5f, 1.4f);

            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;

            Color fill = sceneGizmoColor;
            fill.a = selected ? Mathf.Clamp01(sceneGizmoColor.a + 0.20f) : sceneGizmoColor.a;
            Gizmos.color = fill;
            Gizmos.DrawCube(center, size);

            Gizmos.color = selected ? new Color(1f, 0.85f, 0.25f, 1f) : new Color(sceneGizmoColor.r, sceneGizmoColor.g, sceneGizmoColor.b, 0.92f);
            Gizmos.DrawWireCube(center, size);

            Gizmos.matrix = prev;
        }
    }
}

