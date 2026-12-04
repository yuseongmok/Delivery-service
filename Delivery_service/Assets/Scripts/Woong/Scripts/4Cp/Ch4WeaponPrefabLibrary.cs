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
    /// Woong/Scripts/4Cp/Prefab 폴더의 무기 프리팹(Bat, SM_Wep_PistolSwat_01, AK74, Bennelli_M4, SM_Wep_SniperSwat_01)과
    /// 적/보스 기본 프리팹 참조를 보관하는 공용 라이브러리 컴포넌트.
    /// </summary>
    public sealed class Ch4WeaponPrefabLibrary : MonoBehaviour
    {
        public static Ch4WeaponPrefabLibrary Instance { get; private set; }

        [Header("적 무기 프리팹 설정 (Woong/Scripts/4Cp/Prefab)")]
        public Ch4WeaponVisualConfig baseballBat = new Ch4WeaponVisualConfig
        {
            localPositionOffset = new Vector3(0.02f, -0.02f, 0.04f),
            localEulerOffset = new Vector3(85f, 0f, 0f),
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.65f, 0f),
            twoHanded = false,
            leftHandForendLocalOffset = new Vector3(0f, 0.08f, 0f)
        };

        public Ch4WeaponVisualConfig pistol = new Ch4WeaponVisualConfig
        {
            localPositionOffset = new Vector3(0.02f, -0.01f, 0.05f),
            localEulerOffset = Vector3.zero,
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.07f, 0.24f),
            twoHanded = true,
            leftHandForendLocalOffset = new Vector3(-0.04f, -0.02f, 0.03f)
        };

        public Ch4WeaponVisualConfig rifle = new Ch4WeaponVisualConfig
        {
            localPositionOffset = new Vector3(0.02f, -0.02f, 0.14f),
            localEulerOffset = Vector3.zero,
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.08f, 0.68f),
            twoHanded = true,
            leftHandForendLocalOffset = new Vector3(-0.02f, 0.02f, 0.34f)
        };

        public Ch4WeaponVisualConfig shotgun = new Ch4WeaponVisualConfig
        {
            localPositionOffset = new Vector3(0.02f, -0.02f, 0.16f),
            localEulerOffset = Vector3.zero,
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.07f, 0.72f),
            twoHanded = true,
            leftHandForendLocalOffset = new Vector3(-0.02f, 0.01f, 0.36f)
        };

        public Ch4WeaponVisualConfig sniper = new Ch4WeaponVisualConfig
        {
            localPositionOffset = new Vector3(0.02f, -0.02f, 0.18f),
            localEulerOffset = Vector3.zero,
            localScale = Vector3.one,
            muzzleLocalOffset = new Vector3(0f, 0.09f, 0.92f),
            twoHanded = true,
            leftHandForendLocalOffset = new Vector3(-0.02f, 0.01f, 0.40f)
        };

        [Header("적 기본 애니메이터 컨트롤러 (없으면 절차적 자세 사용)")]
        [Tooltip("SM_Chr_Male_SuitVest_01 등 컨트롤러가 비어 있는 적에게 자동 적용할 AnimatorController (예: PoliceLocomotion)")]
        public RuntimeAnimatorController defaultEnemyAnimatorController;

        [Header("플레이어 1인칭 무기 프리팹 (비우면 WeaponCatalog에서 자동 로드)")]
        public GameObject playerPistolPrefabOverride;
        public GameObject playerGatlingPrefabOverride;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                return;
            }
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

        /// <summary>
        /// 지정된 무기 프리팹을 생성하고 총구(Muzzle) 트랜스폼을 반환한다.
        /// 프리팹이 비어 있어도 에러 없이 기본 대체 형상을 만들어 테스트 가능하게 유지한다.
        /// </summary>
        public GameObject InstantiateEnemyWeapon(
            Ch4EnemyWeaponType weaponType,
            GameObject prefabOverride,
            Transform parent,
            out Transform muzzlePoint,
            out Ch4WeaponVisualConfig config)
        {
            config = GetConfig(weaponType);
            GameObject source = prefabOverride != null ? prefabOverride : config.prefab;
            GameObject instance;

            if (source != null)
            {
                instance = Instantiate(source, parent);
                instance.name = "Ch4Weapon_" + weaponType;
            }
            else
            {
                instance = CreateFallbackWeaponMesh(weaponType, parent);
            }

            // 무기에 붙은 콜라이더는 캐릭터/총알 판정을 방해하므로 제거한다.
            foreach (var col in instance.GetComponentsInChildren<Collider>(true))
            {
                Destroy(col);
            }
            foreach (var rb in instance.GetComponentsInChildren<Rigidbody>(true))
            {
                Destroy(rb);
            }

            if (config.localScale.sqrMagnitude > 0.0001f)
            {
                instance.transform.localScale = config.localScale;
            }

            // 프리팹의 실제 메쉬 바운드를 참고해 총구 위치가 합리적인지 보정한다.
            Vector3 muzzleLocal = EstimateMuzzleLocal(instance, config.muzzleLocalOffset, weaponType);
            var muzzleGo = new GameObject("Ch4Muzzle");
            muzzleGo.transform.SetParent(instance.transform, false);
            muzzleGo.transform.localPosition = muzzleLocal;
            muzzleGo.transform.localRotation = Quaternion.identity;
            muzzlePoint = muzzleGo.transform;

            return instance;
        }

        private static Vector3 EstimateMuzzleLocal(GameObject instance, Vector3 configured, Ch4EnemyWeaponType type)
        {
            if (type == Ch4EnemyWeaponType.BaseballBat) return configured;

            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return configured;

            bool hasBounds = false;
            Bounds localBounds = default;
            Matrix4x4 invRoot = instance.transform.worldToLocalMatrix;

            foreach (var r in renderers)
            {
                Bounds lb = r.localBounds;
                Matrix4x4 m = invRoot * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents, new Vector3(
                        (i & 1) == 0 ? -1f : 1f,
                        (i & 2) == 0 ? -1f : 1f,
                        (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!hasBounds)
                    {
                        localBounds = new Bounds(p, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(p);
                    }
                }
            }

            if (!hasBounds) return configured;

            // Z축이 가장 긴 축이면 앞쪽 끝을 총구로, 아니면 설정값을 우선 사용한다.
            if (localBounds.size.z >= localBounds.size.x * 0.9f && localBounds.size.z > 0.15f)
            {
                return new Vector3(
                    localBounds.center.x,
                    Mathf.Lerp(localBounds.min.y, localBounds.max.y, 0.72f),
                    localBounds.max.z);
            }

            return configured;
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
                    body.transform.localScale = new Vector3(0.06f, 0.42f, 0.06f);
                    body.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                    break;
                case Ch4EnemyWeaponType.Pistol:
                    body.transform.localScale = new Vector3(0.05f, 0.08f, 0.24f);
                    body.transform.localPosition = new Vector3(0f, 0.04f, 0.10f);
                    break;
                case Ch4EnemyWeaponType.Rifle:
                    body.transform.localScale = new Vector3(0.06f, 0.10f, 0.72f);
                    body.transform.localPosition = new Vector3(0f, 0.04f, 0.32f);
                    break;
                case Ch4EnemyWeaponType.Shotgun:
                    body.transform.localScale = new Vector3(0.07f, 0.10f, 0.78f);
                    body.transform.localPosition = new Vector3(0f, 0.04f, 0.34f);
                    break;
                case Ch4EnemyWeaponType.Sniper:
                    body.transform.localScale = new Vector3(0.06f, 0.10f, 1.05f);
                    body.transform.localPosition = new Vector3(0f, 0.05f, 0.45f);
                    break;
            }

            var renderer = body.GetComponent<Renderer>();
            if (renderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.color = weaponType == Ch4EnemyWeaponType.BaseballBat
                        ? new Color(0.55f, 0.36f, 0.2f)
                        : new Color(0.18f, 0.19f, 0.22f);
                    renderer.material = mat;
                }
            }

            return root;
        }
    }
}

