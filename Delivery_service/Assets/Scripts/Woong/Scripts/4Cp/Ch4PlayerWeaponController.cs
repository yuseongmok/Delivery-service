using System;
using System.Collections;
using System.Linq;
using DeliveryService.Mok;
using DeliveryService.Yun;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전용 플레이어 무기 컨트롤러.
    /// - ChapterThreeArmsMission에서 획득한 무기를 자동 로드하며, 챕터 3을 건너뛴 단독 테스트 시 기본 게틀링건으로 설정된다.
    /// - X 키: 빈손 ↔ 챕터 3 무기 토글 (빈손일 때는 무기 이동속도 버프/디버프가 모두 해제된다).
    /// - 권총 장착 시: 이동속도 버프, 정밀 단발 사격, R 재장전.
    /// - 게틀링건 장착 시: 이동속도 디버프, 강력한 연사 화력, 강한 반동 + 진동 화면 흔들림 + 과열 쿨다운 시스템.
    /// - 슬로우 모션 구간에서도 원활히 조준·발사할 수 있도록 unscaled 연사 타이밍을 지원한다.
    /// </summary>
    public sealed class Ch4PlayerWeaponController : MonoBehaviour
    {
        [Header("챕터 3 무기 연동 / 테스트 설정")]
        [Tooltip("AutoFromChapter3: 챕터 3 획득 무기 사용 (미획득/단독 테스트 시 게틀링건 자동 선택)")]
        public Ch4WeaponChoiceOverride weaponChoiceOverride = Ch4WeaponChoiceOverride.AutoFromChapter3;

        [Header("무기별 이동속도 버프/디버프 (무기를 손에 들고 있을 때만 적용)")]
        [Range(1.0f, 1.6f)] public float pistolMoveSpeedMultiplier = 1.24f;
        [Range(0.5f, 1.0f)] public float gatlingMoveSpeedMultiplier = 0.74f;

        [Header("권총 스탯")]
        public int pistolDamage = 42;
        public float pistolFireInterval = 0.24f;
        public int pistolMagazineSize = 15;
        public float pistolReloadSeconds = 1.35f;
        public float pistolRange = 85f;
        public float pistolRecoilPitch = 2.1f;

        [Header("게틀링건 스탯 / 반동 / 과열 쿨다운")]
        public int gatlingDamage = 18;
        [Tooltip("게틀링건 발사 간격(초). 낮을수록 연사 속도가 빠름 (0.062 = 초당 약 16발)")]
        public float gatlingFireInterval = 0.062f;
        public float gatlingRange = 85f;
        public float gatlingSpread = 0.022f;
        [Tooltip("게틀링건 1발당 상승하는 반동(도)")]
        public float gatlingRecoilPitch = 0.11f;
        [Tooltip("게틀링건 연사 시 화면 진동 세기 (어지러움 방지를 위해 절제된 값 권장)")]
        public float gatlingVibrationIntensity = 0.30f;
        [Tooltip("1발당 과열 게이지 증가량 (0.0085 = 약 118발, 약 5.3초 연속 난사 후 과열)")]
        [Range(0.003f, 0.10f)] public float gatlingHeatPerShot = 0.0085f;
        [Tooltip("과열 도달 후 강제 냉각 시간(초)")]
        [Min(0.8f)] public float gatlingOverheatCooldown = 2.2f;
        [Tooltip("사격을 멈췄을 때 자연 냉각 속도 (초당 감소량)")]
        [Min(0.05f)] public float gatlingCoolRate = 0.42f;
        public float gatlingCoolStartDelay = 0.22f;

        public WeaponKind SelectedWeapon { get; private set; } = WeaponKind.Gatling;
        public bool IsWeaponDrawn { get; private set; } = true;
        public bool WeaponsLocked { get; set; }
        public bool AllowUnscaledSlowMoFire { get; set; }

        public int PistolAmmo { get; private set; }
        public bool IsReloading { get; private set; }
        public float ReloadProgress { get; private set; }
        public float GatlingHeat { get; private set; }
        public bool IsOverheated { get; private set; }
        public float OverheatRemainingRatio => IsOverheated ? Mathf.Clamp01(overheatTimer / Mathf.Max(0.1f, gatlingOverheatCooldown)) : 0f;

        /// <summary>
        /// 현재 손에 들고 있는 무기에 따른 이동속도 배율.
        /// X로 빈손 상태가 되면 버프/디버프 없이 1.0 반환.
        /// </summary>
        public float CurrentMoveSpeedMultiplier
        {
            get
            {
                if (!IsWeaponDrawn) return 1f;
                if (SelectedWeapon == WeaponKind.Pistol) return pistolMoveSpeedMultiplier;
                if (SelectedWeapon == WeaponKind.Gatling) return gatlingMoveSpeedMultiplier;
                return 1f;
            }
        }

        public event Action<bool, bool> OnHitConfirmed; // (isHeadshot, killed)

        private Ch4PlayerMotor motor;
        private Transform heldModel;
        private Transform barrelSpinner;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private Vector3 muzzleLocal;
        private float weaponClock;
        private float nextFireTime;
        private float lastShotTime = -100f;
        private float overheatTimer;
        private float drawBlend = 1f;
        private float barrelSpinSpeed;

        private void Awake()
        {
            // 기존 씬에 구버전 과도한 게틀링 화면 흔들림 수치가 저장되어 있으면 어지러움 방지 권장값으로 보정
            if (gatlingRecoilPitch >= 0.30f) gatlingRecoilPitch = 0.11f;
            if (gatlingVibrationIntensity >= 0.70f) gatlingVibrationIntensity = 0.30f;

            motor = GetComponent<Ch4PlayerMotor>();
            PistolAmmo = pistolMagazineSize;
        }

        private void Start()
        {
            ResolveWeaponFromChapterThree();
            BuildHeldWeaponModel();
        }

        public void ResolveWeaponFromChapterThree()
        {
            if (weaponChoiceOverride == Ch4WeaponChoiceOverride.ForcePistol)
            {
                SelectedWeapon = WeaponKind.Pistol;
            }
            else if (weaponChoiceOverride == Ch4WeaponChoiceOverride.ForceGatling)
            {
                SelectedWeapon = WeaponKind.Gatling;
            }
            else
            {
                WeaponKind? ch3Weapon = ChapterThreeArmsMission.PurchasedWeapon;
                if (ch3Weapon.HasValue && (ch3Weapon.Value == WeaponKind.Pistol || ch3Weapon.Value == WeaponKind.Gatling))
                {
                    SelectedWeapon = ch3Weapon.Value;
                }
                else
                {
                    // 3챕터를 건너뛰고 4챕터에서 바로 테스트할 때는 게틀링건 기본 적용
                    SelectedWeapon = WeaponKind.Gatling;
                }
            }

            PistolAmmo = pistolMagazineSize;
            GatlingHeat = 0f;
            IsOverheated = false;
            overheatTimer = 0f;
        }

        public void ForceDrawWeapon()
        {
            if (!IsWeaponDrawn)
            {
                IsWeaponDrawn = true;
                drawBlend = 1f;
                if (heldModel != null) heldModel.gameObject.SetActive(true);
            }
        }

        public void ForceHolsterWeapon()
        {
            IsWeaponDrawn = false;
            drawBlend = 0f;
            if (heldModel != null) heldModel.gameObject.SetActive(false);
        }

        public void ResetWeaponStateForRetry()
        {
            StopAllCoroutines();
            IsReloading = false;
            ReloadProgress = 0f;
            PistolAmmo = pistolMagazineSize;
            GatlingHeat = 0f;
            IsOverheated = false;
            overheatTimer = 0f;
            nextFireTime = 0f;
            lastShotTime = -100f;
            barrelSpinSpeed = 0f;
            ForceDrawWeapon();
        }

        /// <summary>
        /// 슬로우 모션 종료 후 타이머·진동·냉각 상태를 깔끔하게 동기화해
        /// 격발 불가 및 잔여 진동 버그를 방지한다.
        /// </summary>
        public void SyncAfterSlowMo()
        {
            AllowUnscaledSlowMoFire = false;
            nextFireTime = weaponClock;
            lastShotTime = weaponClock - 10f;
            barrelSpinSpeed = 0f;
        }

        private void BuildHeldWeaponModel()
        {
            if (motor == null) motor = GetComponent<Ch4PlayerMotor>();
            if (motor == null || motor.PlayerCamera == null) return;

            if (heldModel != null)
            {
                Destroy(heldModel.gameObject);
                heldModel = null;
                barrelSpinner = null;
            }

            GameObject prefab = null;
            if (Ch4WeaponPrefabLibrary.Instance != null)
            {
                prefab = SelectedWeapon == WeaponKind.Gatling
                    ? Ch4WeaponPrefabLibrary.Instance.playerGatlingPrefabOverride
                    : Ch4WeaponPrefabLibrary.Instance.playerPistolPrefabOverride;
            }
            if (prefab == null)
            {
                prefab = WeaponCatalog.Model(SelectedWeapon);
            }
            if (prefab == null && Ch4WeaponPrefabLibrary.Instance != null && SelectedWeapon == WeaponKind.Pistol)
            {
                prefab = Ch4WeaponPrefabLibrary.Instance.pistol.prefab;
            }

            if (prefab != null)
            {
                heldModel = Instantiate(prefab, motor.PlayerCamera.transform).transform;
                heldModel.name = "Ch4Held_" + SelectedWeapon;
            }
            else
            {
                heldModel = CreateFallbackFirstPersonModel(SelectedWeapon, motor.PlayerCamera.transform);
            }

            foreach (var col in heldModel.GetComponentsInChildren<Collider>(true)) Destroy(col);
            foreach (var rb in heldModel.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            foreach (var tr in heldModel.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = 2; // Ignore Raycast

            if (SelectedWeapon == WeaponKind.Gatling)
            {
                restPosition = new Vector3(0.30f, -0.44f, 0.34f);
                restRotation = Quaternion.Euler(-2f, -6f, 0f);
                muzzleLocal = ComputeForwardMuzzle(heldModel, new Vector3(0f, 0.21f, 0.56f));
                barrelSpinner = FindBarrelTransform(heldModel);
            }
            else
            {
                restPosition = new Vector3(0.22f, -0.30f, 0.44f);
                restRotation = Quaternion.Euler(0f, -4f, 0f);
                muzzleLocal = ComputeForwardMuzzle(heldModel, new Vector3(0f, 0.25f, 0.26f));
            }

            heldModel.localPosition = restPosition;
            heldModel.localRotation = restRotation;
            heldModel.gameObject.SetActive(IsWeaponDrawn);
        }

        private static Transform FindBarrelTransform(Transform root)
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr == root) continue;
                string n = tr.name.ToLowerInvariant();
                if (n.Contains("barrel") || n.Contains("rotor") || n.Contains("spin"))
                    return tr;
            }
            return null;
        }

        private static Vector3 ComputeForwardMuzzle(Transform model, Vector3 fallback)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return fallback;
            bool first = true;
            Bounds bounds = default;
            foreach (var r in renderers)
            {
                Bounds lb = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 v = lb.center + Vector3.Scale(lb.extents, new Vector3(
                        (i & 1) == 0 ? -1f : 1f,
                        (i & 2) == 0 ? -1f : 1f,
                        (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = model.InverseTransformPoint(r.transform.TransformPoint(v));
                    if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                    else bounds.Encapsulate(p);
                }
            }
            if (first) return fallback;
            return new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, 0.52f), bounds.max.z);
        }

        private static Transform CreateFallbackFirstPersonModel(WeaponKind kind, Transform parent)
        {
            var root = new GameObject("Ch4FallbackFP_" + kind).transform;
            root.SetParent(parent, false);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(root, false);
            Destroy(cube.GetComponent<Collider>());
            cube.transform.localScale = kind == WeaponKind.Gatling
                ? new Vector3(0.16f, 0.16f, 0.65f)
                : new Vector3(0.06f, 0.10f, 0.25f);
            cube.transform.localPosition = new Vector3(0f, 0.08f, 0.22f);
            return root;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || Ch4SharedAssets.IsBlockingOverlayOpen()) return;

            float dt = AllowUnscaledSlowMoFire ? Time.unscaledDeltaTime : Time.deltaTime;
            weaponClock += dt;
            float now = weaponClock;

            UpdateGatlingCooling(dt, now);
            UpdateHeldVisual(dt, now);

            if (WeaponsLocked || motor == null || motor.ControlLocked) return;

            // X 키: 빈손 ↔ 무기 꺼내기 토글 (슬로우 모션 암살 중에는 실수로 넣지 않도록 제한)
            if (!AllowUnscaledSlowMoFire && Ch4Input.KeyPressed(Key.X, KeyCode.X))
            {
                ToggleWeaponHolster();
                return;
            }

            if (!IsWeaponDrawn || Cursor.lockState != CursorLockMode.Locked) return;

            if (SelectedWeapon == WeaponKind.Pistol)
            {
                if (Ch4Input.KeyPressed(Key.R, KeyCode.R) && !IsReloading && PistolAmmo < pistolMagazineSize)
                {
                    StartCoroutine(ReloadPistolRoutine());
                    return;
                }

                if (Ch4Input.MousePressed(0))
                {
                    TryFirePistol(now);
                }
            }
            else if (SelectedWeapon == WeaponKind.Gatling)
            {
                if (Ch4Input.MouseHeld(0))
                {
                    TryFireGatling(now);
                }
            }
        }

        private void ToggleWeaponHolster()
        {
            if (IsReloading)
            {
                StopAllCoroutines();
                IsReloading = false;
                ReloadProgress = 0f;
            }
            IsWeaponDrawn = !IsWeaponDrawn;
            if (heldModel != null && IsWeaponDrawn)
            {
                heldModel.gameObject.SetActive(true);
            }
        }

        private void UpdateGatlingCooling(float dt, float now)
        {
            if (SelectedWeapon != WeaponKind.Gatling) return;

            if (IsOverheated)
            {
                overheatTimer -= dt;
                GatlingHeat = Mathf.Clamp01(overheatTimer / Mathf.Max(0.1f, gatlingOverheatCooldown));
                if (overheatTimer <= 0f)
                {
                    IsOverheated = false;
                    GatlingHeat = 0f;
                }
            }
            else if (GatlingHeat > 0f && now - lastShotTime >= gatlingCoolStartDelay)
            {
                GatlingHeat = Mathf.MoveTowards(GatlingHeat, 0f, gatlingCoolRate * dt);
            }
        }

        private void TryFirePistol(float now)
        {
            if (IsReloading || now < nextFireTime) return;
            if (PistolAmmo <= 0)
            {
                StartCoroutine(ReloadPistolRoutine());
                return;
            }

            PistolAmmo--;
            nextFireTime = now + (AllowUnscaledSlowMoFire ? pistolFireInterval * 0.85f : pistolFireInterval);
            lastShotTime = now;

            GunshotSound.Play(gameObject, false);
            if (motor != null)
            {
                motor.AddRecoil(
                    pistolRecoilPitch * UnityEngine.Random.Range(0.9f, 1.15f),
                    UnityEngine.Random.Range(-0.35f, 0.35f),
                    UnityEngine.Random.Range(-0.4f, 0.4f));
            }

            FireHitscan(pistolDamage, pistolRange, 0.004f);

            if (PistolAmmo <= 0 && !AllowUnscaledSlowMoFire)
            {
                StartCoroutine(ReloadPistolRoutine());
            }
        }

        private void TryFireGatling(float now)
        {
            if (IsOverheated || now < nextFireTime) return;

            nextFireTime = now + (AllowUnscaledSlowMoFire ? gatlingFireInterval * 1.25f : gatlingFireInterval);
            lastShotTime = now;
            barrelSpinSpeed = 1650f;

            GunshotSound.Play(gameObject, false);

            if (motor != null)
            {
                motor.AddRecoil(
                    gatlingRecoilPitch * UnityEngine.Random.Range(0.80f, 1.15f),
                    UnityEngine.Random.Range(-0.08f, 0.08f),
                    UnityEngine.Random.Range(-0.06f, 0.06f));
                motor.AddVibrationShake(gatlingVibrationIntensity);
            }

            FireHitscan(gatlingDamage, gatlingRange, gatlingSpread);

            // 슬로우 모션 3명 제압 시에는 과열로 막히지 않도록 열 증가량을 크게 줄인다.
            float heatStep = AllowUnscaledSlowMoFire ? gatlingHeatPerShot * 0.2f : gatlingHeatPerShot;
            GatlingHeat = Mathf.Clamp01(GatlingHeat + heatStep);
            if (GatlingHeat >= 1f)
            {
                IsOverheated = true;
                overheatTimer = gatlingOverheatCooldown;
                Ch4SharedAssets.PlayOneShotAt(Ch4SharedAssets.OverheatClip, transform.position, 0.7f, 1f, false);
            }
        }

        private void FireHitscan(int baseDamage, float range, float spread)
        {
            Camera cam = motor != null ? motor.PlayerCamera : Camera.main;
            if (cam == null) return;

            float aim = motor != null ? motor.AimBlend : 0f;
            float effectiveSpread = Mathf.Lerp(spread, spread * 0.28f, aim);
            Vector3 direction = cam.transform.forward;
            if (effectiveSpread > 0.0001f)
            {
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * effectiveSpread;
                direction = (direction + cam.transform.right * jitter.x + cam.transform.up * jitter.y).normalized;
            }

            Vector3 rayOrigin = cam.transform.position;
            Vector3 start = heldModel != null ? heldModel.TransformPoint(muzzleLocal) : rayOrigin + cam.transform.forward * 0.4f;
            Vector3 end = rayOrigin + direction * range;

            bool hitFound = CastBulletRay(rayOrigin, direction, range, out RaycastHit hit);
            if (hitFound) end = hit.point;

            // 총구에서 목표점 사이 근접 벽 차폐 확인
            float muzzleDist = Vector3.Distance(start, end);
            if (muzzleDist > 0.2f && CastBulletRay(start, (end - start).normalized, muzzleDist - 0.05f, out RaycastHit wallHit))
            {
                hit = wallHit;
                end = wallHit.point;
                hitFound = true;
            }

            if (SelectedWeapon == WeaponKind.Gatling)
            {
                Ch4BulletTracer.SpawnGatling(start, end, AllowUnscaledSlowMoFire);
            }
            else
            {
                Ch4BulletTracer.SpawnPistol(start, end, AllowUnscaledSlowMoFire);
            }

            if (heldModel != null)
            {
                GunShotFeedback.Fire(heldModel, muzzleLocal, null);
            }

            if (hitFound && hit.collider != null)
            {
                bool isHeadshot = FirearmBallistics.Headshot(hit);
                int finalDamage = isHeadshot ? Mathf.RoundToInt(baseDamage * 1.5f) : baseDamage;

                var ch4Target = hit.collider.GetComponentInParent<ICh4Damageable>();
                if (ch4Target != null && ch4Target.IsAlive)
                {
                    bool wasAlive = ch4Target.IsAlive;
                    bool applied = ch4Target.ReceiveCh4Damage(new Ch4DamageInfo
                    {
                        Damage = finalDamage,
                        HitPoint = hit.point,
                        HitNormal = hit.normal,
                        Direction = direction,
                        IsHeadshot = isHeadshot,
                        IsMelee = false,
                        Attacker = gameObject,
                        WeaponKind = SelectedWeapon
                    });

                    if (applied)
                    {
                        bool killed = wasAlive && !ch4Target.IsAlive;
                        OnHitConfirmed?.Invoke(isHeadshot, killed);
                    }
                }

                BulletImpactFeedback.Play(hit);
            }
        }

        private bool CastBulletRay(Vector3 origin, Vector3 direction, float maxDist, out RaycastHit bestHit)
        {
            var hits = Physics.RaycastAll(origin, direction, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                .OrderBy(h => h.distance);

            foreach (var h in hits)
            {
                if (h.transform.IsChildOf(transform)) continue;
                if (h.collider.isTrigger && h.collider.GetComponent<HeadHitbox>() == null) continue;
                bestHit = h;
                return true;
            }

            bestHit = default;
            return false;
        }

        private IEnumerator ReloadPistolRoutine()
        {
            IsReloading = true;
            ReloadProgress = 0f;
            if (SuppliedAudio.Current != null && SuppliedAudio.Current.reload != null)
            {
                Ch4SharedAssets.PlayOneShotAt(SuppliedAudio.Current.reload, transform.position, 0.65f, 1f, false);
            }

            float elapsed = 0f;
            while (elapsed < pistolReloadSeconds)
            {
                if (Time.timeScale > 0f)
                {
                    elapsed += Time.deltaTime;
                    ReloadProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, pistolReloadSeconds));
                }
                yield return null;
            }

            PistolAmmo = pistolMagazineSize;
            ReloadProgress = 0f;
            IsReloading = false;
        }

        private void UpdateHeldVisual(float dt, float now)
        {
            if (heldModel == null) return;

            bool shouldShow = IsWeaponDrawn && (motor == null || !motor.ControlLocked);
            drawBlend = Mathf.MoveTowards(drawBlend, shouldShow ? 1f : 0f, dt * 6.5f);

            if (drawBlend <= 0.01f)
            {
                if (heldModel.gameObject.activeSelf) heldModel.gameObject.SetActive(false);
                return;
            }
            if (!heldModel.gameObject.activeSelf) heldModel.gameObject.SetActive(true);

            float aim = motor != null ? motor.AimBlend : 0f;
            float age = now - lastShotTime;
            Vector3 pos = restPosition;
            Quaternion rot = restRotation;

            if (SelectedWeapon == WeaponKind.Gatling)
            {
                bool firing = age >= 0f && age < 0.14f;
                Vector3 adsPos = new Vector3(0.16f, -0.39f, 0.32f);
                pos = Vector3.Lerp(restPosition, adsPos, aim);
                rot = Quaternion.Slerp(restRotation, Quaternion.Euler(0f, -2f, 0f), aim);

                if (firing)
                {
                    float t = Time.unscaledTime;
                    pos += new Vector3(Mathf.Sin(t * 95f) * 0.012f, Mathf.Cos(t * 82f) * 0.012f, -0.028f);
                    rot *= Quaternion.Euler(-2.4f, Mathf.Sin(t * 70f) * 1.1f, Mathf.Cos(t * 60f) * 1.2f);
                }

                if (barrelSpinner != null)
                {
                    barrelSpinSpeed = Mathf.MoveTowards(barrelSpinSpeed, 0f, dt * 680f);
                    if (barrelSpinSpeed > 1f)
                    {
                        barrelSpinner.Rotate(0f, 0f, barrelSpinSpeed * dt, Space.Self);
                    }
                }
            }
            else
            {
                Vector3 adsPos = new Vector3(0.0f, -0.22f, 0.36f);
                pos = Vector3.Lerp(restPosition, adsPos, aim);
                rot = Quaternion.Slerp(restRotation, Quaternion.identity, aim);

                if (age >= 0f && age < 0.22f)
                {
                    float kick = Mathf.Sin(Mathf.Clamp01(age / 0.22f) * Mathf.PI) * Mathf.Exp(-age * 6f);
                    pos += new Vector3(0f, 0.016f, -0.045f) * kick;
                    rot *= Quaternion.Euler(-7f * kick, 0f, 0f);
                }

                if (IsReloading)
                {
                    pos += new Vector3(-0.06f, -0.14f, -0.04f);
                    rot *= Quaternion.Euler(24f, 18f, -28f);
                }
            }

            // Q/E 기울이기 피킹 시 총기도 자연스럽게 살짝 함께 기울어지도록 보정
            float lean = motor != null ? motor.LeanAmount : 0f;
            if (Mathf.Abs(lean) > 0.002f)
            {
                pos.x += lean * (SelectedWeapon == WeaponKind.Gatling ? 0.014f : 0.022f);
                rot *= Quaternion.Euler(0f, 0f, -lean * (SelectedWeapon == WeaponKind.Gatling ? 3.5f : 5.5f));
            }

            // 무기 넣기/꺼내기 전환 애니메이션
            float holsterDrop = (1f - Mathf.SmoothStep(0f, 1f, drawBlend));
            pos.y -= holsterDrop * 0.42f;
            rot *= Quaternion.Euler(holsterDrop * 38f, 0f, holsterDrop * -12f);

            heldModel.localPosition = pos;
            heldModel.localRotation = rot;
        }
    }
}

