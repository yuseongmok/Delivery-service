using UnityEngine;
using UnityEngine.Rendering;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전용 고속·중화기 예광탄 트레이서.
    /// 기존 PrologueTracer보다 훨씬 빠르고 굵은 이중 발광(내부 백열 코어 + 외부 화염 잔상)으로
    /// 게틀링건과 권총의 타격감과 탄속을 선명하게 표현한다.
    /// </summary>
    public sealed class Ch4BulletTracer : MonoBehaviour
    {
        private static Material sharedOuterMat;
        private static Material sharedCoreMat;

        private LineRenderer outerLine;
        private LineRenderer coreLine;
        private Vector3 from;
        private Vector3 to;
        private Vector3 dir;
        private float totalDistance;
        private float speed;
        private float tailLength;
        private float elapsed;
        private bool useUnscaled;

        public static void SpawnGatling(Vector3 start, Vector3 end, bool unscaledInSlowMo = false)
        {
            Spawn(
                start,
                end,
                new Color(1f, 0.56f, 0.12f, 0.95f),
                new Color(1f, 0.97f, 0.82f, 1f),
                outerWidth: 0.095f,
                coreWidth: 0.036f,
                speed: 290f,
                tailLength: 12f,
                unscaled: unscaledInSlowMo);
        }

        public static void SpawnPistol(Vector3 start, Vector3 end, bool unscaledInSlowMo = false)
        {
            Spawn(
                start,
                end,
                new Color(1f, 0.78f, 0.30f, 0.9f),
                new Color(1f, 0.98f, 0.88f, 1f),
                outerWidth: 0.055f,
                coreWidth: 0.022f,
                speed: 250f,
                tailLength: 7.5f,
                unscaled: unscaledInSlowMo);
        }

        private static void Spawn(
            Vector3 start,
            Vector3 end,
            Color outerColor,
            Color coreColor,
            float outerWidth,
            float coreWidth,
            float speed,
            float tailLength,
            bool unscaled)
        {
            EnsureMaterials();

            var go = new GameObject("Ch4_BulletTracer");
            var tracer = go.AddComponent<Ch4BulletTracer>();
            tracer.from = start;
            tracer.to = end;
            tracer.totalDistance = Vector3.Distance(start, end);
            tracer.dir = tracer.totalDistance > 0.001f ? (end - start) / tracer.totalDistance : Vector3.forward;
            tracer.speed = speed;
            tracer.tailLength = tailLength;
            tracer.useUnscaled = unscaled;

            tracer.outerLine = SetupLine(go, sharedOuterMat, outerWidth, outerColor);

            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(go.transform, false);
            tracer.coreLine = SetupLine(coreGo, sharedCoreMat, coreWidth, coreColor);

            // 첫 프레임부터 총구 앞쪽으로 짧은 광선이 바로 보이게 배치해 발사 즉시 타격감을 준다.
            float initialHead = Mathf.Min(tracer.totalDistance, tailLength * 0.42f);
            tracer.SetBeamPositions(0f, initialHead);
        }

        private static LineRenderer SetupLine(GameObject target, Material mat, float width, Color color)
        {
            var lr = target.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.startWidth = width * 0.35f; // 꼬리는 가늘게
            lr.endWidth = width;           // 탄두는 굵고 강하게
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = color;
            lr.endColor = color;

            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            lr.SetPropertyBlock(block);
            return lr;
        }

        private static void EnsureMaterials()
        {
            if (sharedOuterMat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                sharedOuterMat = new Material(shader) { name = "Ch4TracerOuter" };
                ConfigureAdditiveOrUnlit(sharedOuterMat);
            }
            if (sharedCoreMat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                sharedCoreMat = new Material(shader) { name = "Ch4TracerCore" };
                ConfigureAdditiveOrUnlit(sharedCoreMat);
            }
        }

        private static void ConfigureAdditiveOrUnlit(Material mat)
        {
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One); // Additive glow
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 100;
        }

        private void Update()
        {
            float dt = useUnscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            if (dt <= 0f) return;

            elapsed += dt;
            float head = elapsed * speed + tailLength * 0.42f;
            float tail = Mathf.Max(0f, head - tailLength);

            if (tail >= totalDistance)
            {
                Destroy(gameObject);
                return;
            }

            SetBeamPositions(Mathf.Min(tail, totalDistance), Mathf.Min(head, totalDistance));
        }

        private void SetBeamPositions(float tailDist, float headDist)
        {
            Vector3 p0 = from + dir * tailDist;
            Vector3 p1 = from + dir * headDist;
            if (outerLine != null)
            {
                outerLine.SetPosition(0, p0);
                outerLine.SetPosition(1, p1);
            }
            if (coreLine != null)
            {
                coreLine.SetPosition(0, p0);
                coreLine.SetPosition(1, p1);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetShared()
        {
            if (sharedOuterMat != null) Destroy(sharedOuterMat);
            if (sharedCoreMat != null) Destroy(sharedCoreMat);
            sharedOuterMat = null;
            sharedCoreMat = null;
        }
    }
}

