using System;
using UnityEngine;

namespace DeliveryService.Woong.Ch4
{
    [Serializable]
    public struct Ch4WeaponVisualConfig
    {
        public GameObject prefab;
        public Vector3 localPositionOffset;
        public Vector3 localEulerOffset;
        public Vector3 localScale;
        public Vector3 muzzleLocalOffset;
        public bool twoHanded;
        public Vector3 leftHandForendLocalOffset;
    }

    /// <summary>
    /// Woong/Scripts/4Cp/Prefab 폴더의 무기 프리팹(Bat, SM_Wep_PistolSwat_01, AK74, Bennelli_M4, SM_Wep_SniperSwat_01)
    /// 참조 및 자동 축/그립 정규화를 담당한다.
    /// - AK74.fbx, Bennelli_M4.fbx처럼 총구가 -Z를 향하는 FBX 모델을 자동 판별해 180도 보정(+Z 정면)하고,
    ///   손잡이(Trigger/Grip)를 루트 원점(0,0,0)에, 왼손 파지점(Ch4LeftHandGrip)과 총구(Ch4Muzzle)를 정확히 생성한다.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class Ch4WeaponPrefabLibrary : MonoBehaviour
    {
        public static Ch4WeaponPrefabLibrary Instance { get; private set; }

        [Header("적 무기 프리팹 설정 (Woong/Scripts/4Cp/Prefab)")]
        public Ch4WeaponVisualConfig baseballBat = new Ch4WeaponVisualConfig
        {
            localPositionOffset = Vector3.zero,
            localEulerOffset = Vector3.zero,
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.65f, 0f),
            twoHanded = true,
            leftHandForendLocalOffset = new Vector3(0f, -0.09f, 0f)
        };

        public Ch4WeaponVisualConfig pistol = new Ch4WeaponVisualConfig
        {
            localPositionOffset = Vector3.zero,
            localEulerOffset = Vector3.zero,
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.06f, 0.24f),
            twoHanded = true,
            leftHandForendLocalOffset = new Vector3(-0.02f, -0.015f, 0.02f)
        };

        public Ch4WeaponVisualConfig rifle = new Ch4WeaponVisualConfig
        {
            localPositionOffset = Vector3.zero,
            localEulerOffset = Vector3.zero,
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.06f, 0.52f),
            twoHanded = true,
            leftHandForendLocalOffset = new Vector3(0f, 0.015f, 0.27f)
        };

        public Ch4WeaponVisualConfig shotgun = new Ch4WeaponVisualConfig
        {
            localPositionOffset = Vector3.zero,
            localEulerOffset = Vector3.zero,
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.06f, 0.62f),
            twoHanded = true,
            leftHandForendLocalOffset = new Vector3(0f, 0.01f, 0.30f)
        };

        public Ch4WeaponVisualConfig sniper = new Ch4WeaponVisualConfig
        {
            localPositionOffset = Vector3.zero,
            localEulerOffset = Vector3.zero,
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.08f, 0.90f),
            twoHanded = true,
            leftHandForendLocalOffset = new Vector3(0f, 0.015f, 0.36f)
        };

        [Header("적 기본 애니메이터 컨트롤러 (없으면 절차적 자세 사용)")]
        [Tooltip("SM_Chr_Male_SuitVest_01 등 컨트롤러가 비어 있는 적에게 자동 적용할 AnimatorController (예: PoliceLocomotion)")]
        public RuntimeAnimatorController defaultEnemyAnimatorController;

        [Header("플레이어 1인칭 무기 프리팹 (비우면 WeaponCatalog에서 자동 로드)")]
        public GameObject playerPistolPrefabOverride;
        public GameObject playerGatlingPrefabOverride;

        private void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public Ch4WeaponVisualConfig GetConfig(Ch4EnemyWeaponType weaponType)
        {
            switch (weaponType)
            {
                case Ch4EnemyWeaponType.BaseballBat: return baseballBat;
                case Ch4EnemyWeaponType.Pistol: return pistol;
                case Ch4EnemyWeaponType.Rifle: return rifle;
                case Ch4EnemyWeaponType.Shotgun: return shotgun;
                case Ch4EnemyWeaponType.Sniper: return sniper;
                default: return pistol;
            }
        }

        public GameObject InstantiateEnemyWeapon(
            Ch4EnemyWeaponType weaponType,
            GameObject prefabOverride,
            Transform parent,
            out Transform muzzlePoint,
            out Ch4WeaponVisualConfig config)
        {
            return InstantiateEnemyWeapon(weaponType, prefabOverride, parent, out muzzlePoint, out _, out config);
        }

        /// <summary>
        /// 지정된 무기 프리팹을 정규화된 GripRoot 하위로 생성한다.
        /// 반환된 루트는 항상:
        ///   - 총기: +Z = 총구 전방, +Y = 상단, (0,0,0) = 오른손 그립 중심
        ///   - 야구방망이: +Y = 배트 끝 방향, (0,0,0) = 오른손 그립 테이프 중심
        /// </summary>
        public GameObject InstantiateEnemyWeapon(
            Ch4EnemyWeaponType weaponType,
            GameObject prefabOverride,
            Transform parent,
            out Transform muzzlePoint,
            out Transform leftHandGripPoint,
            out Ch4WeaponVisualConfig config)
        {
            config = GetConfig(weaponType);
            GameObject source = prefabOverride != null ? prefabOverride : config.prefab;

            var gripRoot = new GameObject("Ch4Weapon_" + weaponType);
            gripRoot.transform.SetParent(parent, false);
            gripRoot.transform.localPosition = Vector3.zero;
            gripRoot.transform.localRotation = Quaternion.identity;

            GameObject model;
            if (source != null)
            {
                model = Instantiate(source, gripRoot.transform);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
            }
            else
            {
                model = CreateFallbackWeaponMesh(weaponType, gripRoot.transform);
            }

            foreach (var col in model.GetComponentsInChildren<Collider>(true)) Destroy(col);
            foreach (var rb in model.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);

            if (config.localScale.sqrMagnitude > 0.0001f)
            {
                model.transform.localScale = Vector3.Scale(model.transform.localScale, config.localScale);
            }

            Vector3 muzzleLocal;
            Vector3 leftGripLocal;
            NormalizeModelInsideGripRoot(gripRoot.transform, model.transform, weaponType, out muzzleLocal, out leftGripLocal);

            // 정규화가 완료되었으므로 씬에 저장된 구버전 오프셋이 이중 회전시키지 않도록 정리
            config.twoHanded = true;
            config.leftHandForendLocalOffset = leftGripLocal;

            var muzzleGo = new GameObject("Ch4Muzzle");
            muzzleGo.transform.SetParent(gripRoot.transform, false);
            muzzleGo.transform.localPosition = muzzleLocal;
            muzzleGo.transform.localRotation = Quaternion.identity;
            muzzlePoint = muzzleGo.transform;

            var leftGripGo = new GameObject("Ch4LeftHandGrip");
            leftGripGo.transform.SetParent(gripRoot.transform, false);
            leftGripGo.transform.localPosition = leftGripLocal;
            leftGripGo.transform.localRotation = Quaternion.identity;
            leftHandGripPoint = leftGripGo.transform;

            return gripRoot;
        }

        private static void NormalizeModelInsideGripRoot(
            Transform gripRoot,
            Transform model,
            Ch4EnemyWeaponType weaponType,
            out Vector3 muzzleLocal,
            out Vector3 leftGripLocal)
        {
            if (weaponType == Ch4EnemyWeaponType.BaseballBat)
            {
                // Bat.prefab은 +Y 축으로 세워져 있으며, 그립 테이프가 하단 약 22% 지점에 위치한다.
                // 과도하게 큰 원본 메쉬라면 실제 야구방망이 비율(약 0.86m)로 자연스럽게 정규화한다.
                Bounds b = ComputeLocalBounds(gripRoot, model);
                if (b.size.y > 0.94f)
                {
                    float scaleFactor = 0.86f / b.size.y;
                    model.localScale *= scaleFactor;
                    b = ComputeLocalBounds(gripRoot, model);
                }

                float gripY = Mathf.Lerp(b.min.y, b.max.y, 0.22f);
                model.localPosition = new Vector3(-b.center.x, -gripY, -b.center.z);
                Bounds nb = ComputeLocalBounds(gripRoot, model);
                muzzleLocal = new Vector3(0f, nb.max.y, 0f);
                leftGripLocal = new Vector3(0f, -0.095f, 0f);
                return;
            }

            // 총기 전방 축 자동 판별 (Trigger vs Mag / Pump / Slide 위치 비교)
            bool hasTrigger = TryGetPartCenter(gripRoot, model, new[] { "trigger" }, out Vector3 triggerPos);
            bool hasFrontPart = TryGetPartCenter(gripRoot, model, new[] { "pump", "slide", "mag", "barrel", "bolt" }, out Vector3 frontPartPos);

            // AK74.fbx (Trigger Z > 0, Mag Z < 0) 및 Bennelli_M4.fbx (Trigger Z > 0, Pump Z < 0)처럼
            // 총구가 -Z를 바라보는 모델은 Y축 180도 회전해 +Z가 정확히 총구 앞이 되도록 보정한다!
            bool facesNegativeZ = false;
            if (hasTrigger && hasFrontPart && frontPartPos.z < triggerPos.z - 0.01f)
            {
                facesNegativeZ = true;
            }
            else if (weaponType == Ch4EnemyWeaponType.Rifle || weaponType == Ch4EnemyWeaponType.Shotgun)
            {
                Bounds raw = ComputeLocalBounds(gripRoot, model);
                // 개머리판보다 총열 쪽으로 더 길게 뻗은 방향이 -Z인 경우 보정
                if (Mathf.Abs(raw.min.z) > Mathf.Abs(raw.max.z) + 0.05f && !hasFrontPart)
                {
                    facesNegativeZ = true;
                }
            }

            if (facesNegativeZ)
            {
                model.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // 회전 보정 후 다시 바운드와 파츠 위치를 측정한다.
            Bounds bounds = ComputeLocalBounds(gripRoot, model);
            hasTrigger = TryGetPartCenter(gripRoot, model, new[] { "trigger" }, out triggerPos);
            bool hasPump = TryGetPartCenter(gripRoot, model, new[] { "pump" }, out Vector3 pumpPos);
            bool hasMag = TryGetPartCenter(gripRoot, model, new[] { "mag" }, out Vector3 magPos);

            // 오른손 그립 중심을 (0,0,0)에 정확히 정렬한다.
            Vector3 gripPoint;
            if (hasTrigger)
            {
                // 방아쇠 바로 뒤·아래쪽이 실제 손잡이(권총 그립) 중심
                gripPoint = new Vector3(
                    bounds.center.x,
                    triggerPos.y - (weaponType == Ch4EnemyWeaponType.Pistol ? 0.022f : 0.045f),
                    triggerPos.z - (weaponType == Ch4EnemyWeaponType.Pistol ? 0.025f : 0.055f));
            }
            else if (weaponType == Ch4EnemyWeaponType.Pistol)
            {
                gripPoint = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.28f, bounds.min.z + bounds.size.z * 0.22f);
            }
            else
            {
                gripPoint = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.36f, Mathf.Lerp(bounds.min.z, bounds.max.z, 0.36f));
            }

            model.localPosition -= gripPoint;

            // 이동 완료 후 최종 바운드 기준으로 총구(+Z 끝)와 왼손 파지점을 계산한다.
            Bounds finalBounds = ComputeLocalBounds(gripRoot, model);
            float barrelY = weaponType == Ch4EnemyWeaponType.Pistol
                ? Mathf.Lerp(finalBounds.min.y, finalBounds.max.y, 0.78f)
                : Mathf.Lerp(finalBounds.min.y, finalBounds.max.y, 0.74f);
            muzzleLocal = new Vector3(finalBounds.center.x, barrelY, finalBounds.max.z + 0.02f);

            if (weaponType == Ch4EnemyWeaponType.Pistol)
            {
                // 권총은 왼손이 오른손 손등을 감싸 쥐는 양손 파지
                leftGripLocal = new Vector3(-0.028f, -0.01f, 0.025f);
            }
            else if (hasPump)
            {
                // 샷건은 펌프 손잡이 정중앙을 왼손이 받침
                Vector3 shiftedPump = pumpPos - gripPoint;
                leftGripLocal = new Vector3(finalBounds.center.x - 0.015f, shiftedPump.y - 0.01f, Mathf.Clamp(shiftedPump.z, 0.22f, finalBounds.max.z - 0.12f));
            }
            else if (hasMag)
            {
                // 라이플/스나이퍼는 탄창 바로 앞 총열 덮개(핸드가드)를 왼손이 받침
                Vector3 shiftedMag = magPos - gripPoint;
                float forendZ = Mathf.Clamp(shiftedMag.z + 0.14f, 0.22f, Mathf.Max(0.24f, finalBounds.max.z - 0.16f));
                leftGripLocal = new Vector3(finalBounds.center.x - 0.015f, barrelY - 0.045f, forendZ);
            }
            else
            {
                float forendZ = Mathf.Clamp(finalBounds.max.z * 0.52f, 0.22f, 0.42f);
                leftGripLocal = new Vector3(finalBounds.center.x - 0.015f, barrelY - 0.045f, forendZ);
            }
        }

        private static bool TryGetPartCenter(Transform root, Transform model, string[] keywords, out Vector3 centerInRoot)
        {
            centerInRoot = Vector3.zero;
            var filters = model.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 invRoot = root.worldToLocalMatrix;

            foreach (var kw in keywords)
            {
                foreach (var mf in filters)
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (!mf.name.ToLowerInvariant().Contains(kw)) continue;

                    Vector3 worldCenter = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
                    centerInRoot = invRoot.MultiplyPoint3x4(worldCenter);
                    return true;
                }
            }
            return false;
        }

        private static Bounds ComputeLocalBounds(Transform root, Transform model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
            {
                return new Bounds(Vector3.zero, new Vector3(0.08f, 0.12f, 0.5f));
            }

            bool hasBounds = false;
            Bounds result = default;
            Matrix4x4 invRoot = root.worldToLocalMatrix;

            foreach (var r in renderers)
            {
                if (r == null) continue;
                Bounds lb = r.localBounds;
                Matrix4x4 m = invRoot * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents, new Vector3(
                        (i & 1) == 0 ? -1f : 1f,
                        (i & 2) == 0 ? -1f : 1f,
                        (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!hasBounds) { result = new Bounds(p, Vector3.zero); hasBounds = true; }
                    else result.Encapsulate(p);
                }
            }

            return hasBounds ? result : new Bounds(Vector3.zero, new Vector3(0.08f, 0.12f, 0.5f));
        }

        private static GameObject CreateFallbackWeaponMesh(Ch4EnemyWeaponType weaponType, Transform parent)
        {
            var root = new GameObject("Ch4FallbackWeapon_" + weaponType);
            root.transform.SetParent(parent, false);

            var body = GameObject.CreatePrimitive(weaponType == Ch4EnemyWeaponType.BaseballBat ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            body.transform.SetParent(root.transform, false);
            Destroy(body.GetComponent<Collider>());

            switch (weaponType)
            {
                case Ch4EnemyWeaponType.BaseballBat:
                    body.transform.localScale = new Vector3(0.055f, 0.42f, 0.055f);
                    body.transform.localPosition = new Vector3(0f, 0.42f, 0f);
                    break;
                case Ch4EnemyWeaponType.Pistol:
                    body.transform.localScale = new Vector3(0.045f, 0.08f, 0.24f);
                    body.transform.localPosition = new Vector3(0f, 0.04f, 0.10f);
                    break;
                case Ch4EnemyWeaponType.Rifle:
                    body.transform.localScale = new Vector3(0.055f, 0.09f, 0.72f);
                    body.transform.localPosition = new Vector3(0f, 0.04f, 0.26f);
                    break;
                case Ch4EnemyWeaponType.Shotgun:
                    body.transform.localScale = new Vector3(0.065f, 0.09f, 0.78f);
                    body.transform.localPosition = new Vector3(0f, 0.04f, 0.28f);
                    break;
                case Ch4EnemyWeaponType.Sniper:
                    body.transform.localScale = new Vector3(0.055f, 0.09f, 1.02f);
                    body.transform.localPosition = new Vector3(0f, 0.05f, 0.38f);
                    break;
            }

            return root;
        }
    }
}
