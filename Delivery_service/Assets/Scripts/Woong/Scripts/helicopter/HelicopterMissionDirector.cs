using System.Collections;
using DeliveryService.Mok;
using DeliveryService.Woong.Ch4;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeliveryService.Woong.Helicopter
{
    /// <summary>
    /// Helicopter 씬 전용 미션 디렉터.
    /// - Ch_4에서 헬기 탑승·페이드아웃 후 진입(또는 Helicopter 씬 직접 실행) 시 자동으로 실행된다.
    /// - 도시 지상 배달 UI/미션들을 깔끔하게 비활성화하고, 도시 상공에 탑승 상태로 페이드인한다.
    /// - 3단계 헬기 조작 튜토리얼(W/A/S/D 기동 → Space/Shift 상승·하강 → 마우스 좌클릭 게틀링 사격)을 안내한다.
    /// - 튜토리얼 완료 후 뒤쫓고 있던 박진웅 헬기를 상공에 등장시키고 기존 EnemyHelicopterAI 보스전으로 돌입한다.
    /// - 내구도 0(기체 파괴) 또는 추격 실패 시 튜토리얼 직후 보스전 시작 지점으로 즉시 리트라이한다.
    /// </summary>
    public sealed partial class HelicopterMissionDirector : MonoBehaviour
    {
        public static HelicopterMissionDirector Instance { get; private set; }

        [Header("상공 스폰 설정 (도시 상공)")]
        public float tutorialStartAltitude = 130f;
        public float tutorialOffsetZFromCenter = 115f;
        public float enemyArrivalDistanceAhead = 80f;
        public float enemyArrivalAltitudeOffset = 14f;

        [Header("튜토리얼 완료 기준")]
        public float requiredMoveHoldSeconds = 0.28f;
        public float requiredAltitudeHoldSeconds = 0.38f;
        public int requiredGatlingShots = 5;

        [Header("테스트용 튜토리얼 스킵 키 (기본 F8)")]
        public bool enableTutorialSkipShortcut = true;

        private PlayerHelicopterController playerHeli;
        private EnemyHelicopterAI enemyHeli;
        private Transform playerRoot;
        private HelicopterHudUI hud;
        private Camera cutsceneCamera;
        private AudioListener cutsceneListener;
        private AudioSource playerRotorAudio;
        private AudioSource enemyRotorAudio;

        private int tutorialShotsFired;
        private float lastGunSoundAt = -10f;
        private float suppressSweepTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryInstallForActiveScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryInstallForActiveScene(scene);
        }

        private static void TryInstallForActiveScene(Scene scene)
        {
            if (!scene.IsValid() || !string.Equals(scene.name, "Helicopter", System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            if (FindFirstObjectByType<HelicopterMissionDirector>() != null) return;

            var go = new GameObject("Helicopter_MissionDirector");
            go.AddComponent<HelicopterMissionDirector>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Ch4SharedAssets.EnsureEventSystem();
            Ch4SettingsBridge.EnsureInstalled();
            hud = gameObject.AddComponent<HelicopterHudUI>();
            hud.SetBlackImmediate(1f);

            // 첫 프레임 Start()가 실행되기 전에 지상 전화·문자·핸드폰 시스템을 즉시 차단하고 불필요한 지상 부하를 줄인다.
            SuppressCityGroundSystems();
            SuppressRuntimeCityHuds();
            OptimizeSkylineRuntimePerformance();
        }

        private void OnDestroy()
        {
            if (playerHeli != null)
            {
                playerHeli.OnGatlingFired -= HandlePlayerGatlingFired;
                playerHeli.OnMissileIntercepted -= HandleMissileIntercepted;
                playerHeli.OnFlareDeployed -= HandleFlareDeployed;
                playerHeli.OnPlayerMissileSalvoFired -= HandlePlayerMissileSalvoFired;
            }
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            StartCoroutine(RunHelicopterMission());
        }

        private void Update()
        {
            if (enemyHeli != null && enemyHeli.IsDead) gunnerMusic.Stop();
            if (suppressSweepTimer > 0f)
            {
                suppressSweepTimer -= Time.unscaledDeltaTime;
                SuppressRuntimeCityHuds();
            }

            if (playerRotorAudio != null && playerHeli != null)
            {
                playerRotorAudio.pitch = Mathf.Lerp(0.75f, 1.08f, playerHeli.CurrentRpm);
                playerRotorAudio.volume = Mathf.Clamp01(0.28f * playerHeli.CurrentRpm * SuppliedAudio.Volume);
            }
        }

        private IEnumerator RunHelicopterMission()
        {
            suppressSweepTimer = 2.5f;
            SuppressCityGroundSystems();

            yield return null;
            SuppressCityGroundSystems();
            SuppressRuntimeCityHuds();

            playerHeli = FindFirstObjectByType<PlayerHelicopterController>(FindObjectsInactive.Include);
            enemyHeli = FindFirstObjectByType<EnemyHelicopterAI>(FindObjectsInactive.Include);
            var pm = FindFirstObjectByType<PlayerMove>(FindObjectsInactive.Include);
            playerRoot = pm != null ? pm.transform : null;

            if (playerHeli == null)
            {
                Debug.LogError("[HelicopterMission] 씬에서 PlayerHelicopterController를 찾지 못했습니다.");
                hud.SetBlackImmediate(0f);
                yield break;
            }

            // 플레이어 헬기 내구도 500 적용
            playerHeli.maxHealth = 500f;
            playerHeli.DoorGunnerMode = true;
            var presentation = playerHeli.GetComponent<DeliveryService.Yun.HelicopterBattleEffects>() ?? playerHeli.gameObject.AddComponent<DeliveryService.Yun.HelicopterBattleEffects>(); presentation.player=playerHeli;

            if (enemyHeli != null)
            {
                playerHeli.enemyHelicopter = enemyHeli;
                var visual = enemyHeli.GetComponent<DeliveryService.Yun.HelicopterBattleEffects>() ?? enemyHeli.gameObject.AddComponent<DeliveryService.Yun.HelicopterBattleEffects>(); visual.enemy=enemyHeli;
                if (playerHeli.domeCenter == null) playerHeli.domeCenter = enemyHeli.domeCenter;
                enemyHeli.gameObject.SetActive(false);
            }

            playerHeli.useLegacyOnGuiHud = false;
            playerHeli.OnGatlingFired += HandlePlayerGatlingFired;
            playerHeli.OnMissileIntercepted += HandleMissileIntercepted;
            playerHeli.OnFlareDeployed += HandleFlareDeployed;
            playerHeli.OnPlayerMissileSalvoFired += HandlePlayerMissileSalvoFired;
            hud.BindHelicopters(playerHeli, enemyHeli);

            Vector3 cityCenter = enemyHeli != null && enemyHeli.phase1Center != null
                ? enemyHeli.phase1Center.position
                : Vector3.zero;
            Vector3 skyStartPos = new Vector3(cityCenter.x, tutorialStartAltitude, cityCenter.z + tutorialOffsetZFromCenter);
            Quaternion skyStartRot = Quaternion.LookRotation(new Vector3(0f, 0f, -1f), Vector3.up);

            var openingTargets = FindObjectsByType<DeliveryService.Yun.HelicopterGroundTarget>(FindObjectsSortMode.None);
            Vector3 openingCenter = Vector3.zero;
            if (playerHeli.DoorGunnerMode && openingTargets.Length > 0) { int count=0;foreach (var target in openingTargets) if(target.required){ openingCenter += target.transform.position;count++;} openingCenter /= Mathf.Max(1,count); skyStartPos = playerHeli.DoorFlybyStart; skyStartRot=playerHeli.DoorFlybyStartRotation; }
            playerHeli.BoardAirborneImmediate(playerRoot, skyStartPos, skyStartRot, startEnemyImmediately: false);
            if (playerHeli.DoorGunnerMode && openingTargets.Length > 0) playerHeli.BeginGroundSweep(openingCenter);
            playerHeli.ControlsLocked = true;
            SetupPlayerRotorAudio();

            // 1) 검은 화면에서 도시 상공으로 부드럽게 페이드인
            yield return StartCoroutine(hud.FadeIn(1.05f));

            // 2) 상공 진입 무전 브리핑
            var introLines = new[]
            {
                new Ch4DialogueLine("실장 [무전]", "꽉 잡아. 낮게 돌아서 박진웅을 쫓는다.", "회담장 상공", 3.8f),
                new Ch4DialogueLine("실장 [무전]", "계속 쫓아간다! 지나가는 동안 아래 놈들을 막아 줘!", "회담장 상공", 4.0f)
            };
            yield return StartCoroutine(hud.PlayDialogueSequence(introLines, keepLetterboxAfter: false));

            // 3) 헬기 조종 & 사격 튜토리얼 진행
            playerHeli.ControlsLocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            yield return StartCoroutine(RunDoorGunnerTutorial());

            // 4) 튜토리얼 종료 → 뒤쫓고 있던 박진웅 헬기 등장 컷신 + 본격적인 헬기 보스전 시작
            yield return StartCoroutine(PlayBossArrivalAndStartCombat());

            // 5) 보스전 진행 모니터링 (기체 파괴·추격 실패 시 튜토리얼 직후로 리트라이 / 격추 시 대사 없이 완료)
            yield return StartCoroutine(MonitorBossFightLoop());
        }

        private IEnumerator RunFlightAndWeaponTutorial()
        {
            // Step 1: W, A, S, D 기체 이동 체험
            float wHold = 0f, sHold = 0f, aHold = 0f, dHold = 0f;
            bool skipAll = false;

            while (true)
            {
                if (enableTutorialSkipShortcut && Ch4Input.KeyPressed(Key.F8, KeyCode.F8))
                {
                    skipAll = true;
                    hud.ShowCenterBanner("헬기 튜토리얼 스킵 → 박진웅 헬기 등장!", 1.8f);
                    break;
                }

                float dt = Time.deltaTime;
                if (Time.timeScale > 0f)
                {
                    if (Ch4Input.KeyHeld(Key.W, KeyCode.W)) wHold += dt;
                    if (Ch4Input.KeyHeld(Key.S, KeyCode.S)) sHold += dt;
                    if (Ch4Input.KeyHeld(Key.A, KeyCode.A)) aHold += dt;
                    if (Ch4Input.KeyHeld(Key.D, KeyCode.D)) dHold += dt;
                }

                bool wDone = wHold >= requiredMoveHoldSeconds;
                bool sDone = sHold >= requiredMoveHoldSeconds;
                bool aDone = aHold >= requiredMoveHoldSeconds;
                bool dDone = dHold >= requiredMoveHoldSeconds;

                int doneCount = (wDone ? 1 : 0) + (sDone ? 1 : 0) + (aDone ? 1 : 0) + (dDone ? 1 : 0);
                string checklist =
                    $"{CheckMark(wDone)} [W] 전진    {CheckMark(sDone)} [S] 후진\n" +
                    $"{CheckMark(aDone)} [A] 좌선회   {CheckMark(dDone)} [D] 우선회";

                hud.SetObjective(
                    "헬기 조종 튜토리얼 · 1 / 3",
                    "W, A, S, D 키로 도시 상공에서 헬기를 조종해 보세요.",
                    checklist,
                    doneCount / 4f);

                if (wDone && sDone && aDone && dDone) break;
                yield return null;
            }

            if (skipAll) yield break;

            hud.ShowCenterBanner("수평 기동 확인 완료! 다음은 고도 상승·하강입니다.", 1.9f);
            yield return new WaitForSeconds(0.85f);

            // Step 2: Space (상승) & Left Shift (하강) 체험
            float upHold = 0f, downHold = 0f;
            while (true)
            {
                if (enableTutorialSkipShortcut && Ch4Input.KeyPressed(Key.F8, KeyCode.F8))
                {
                    skipAll = true;
                    hud.ShowCenterBanner("헬기 튜토리얼 스킵 → 박진웅 헬기 등장!", 1.8f);
                    break;
                }

                float dt = Time.deltaTime;
                if (Time.timeScale > 0f)
                {
                    if (Ch4Input.KeyHeld(Key.Space, KeyCode.Space)) upHold += dt;
                    if (Ch4Input.KeyHeld(Key.LeftShift, KeyCode.LeftShift)) downHold += dt;
                }

                bool upDone = upHold >= requiredAltitudeHoldSeconds;
                bool downDone = downHold >= requiredAltitudeHoldSeconds;
                int doneCount = (upDone ? 1 : 0) + (downDone ? 1 : 0);

                string checklist =
                    $"{CheckMark(upDone)} [Space] 고도 상승\n" +
                    $"{CheckMark(downDone)} [Left Shift] 고도 하강";

                hud.SetObjective(
                    "헬기 조종 튜토리얼 · 2 / 3",
                    "Space 키로 상승하고, Left Shift 키로 하강해 보세요.",
                    checklist,
                    doneCount / 2f);

                if (upDone && downDone) break;
                yield return null;
            }

            if (skipAll) yield break;

            hud.ShowCenterBanner("고도 조절 확인 완료! 마지막으로 게틀링 사격을 시험하세요.", 1.9f);
            yield return new WaitForSeconds(0.85f);

            // Step 3: 마우스 좌클릭 게틀링 사격 체험
            tutorialShotsFired = 0;
            while (true)
            {
                if (enableTutorialSkipShortcut && Ch4Input.KeyPressed(Key.F8, KeyCode.F8))
                {
                    skipAll = true;
                    hud.ShowCenterBanner("헬기 튜토리얼 스킵 → 박진웅 헬기 등장!", 1.8f);
                    break;
                }

                int cur = Mathf.Min(tutorialShotsFired, requiredGatlingShots);
                bool done = tutorialShotsFired >= requiredGatlingShots;
                string checklist = $"{CheckMark(done)} [마우스 좌클릭] 게틀링 기관포 발사 ({cur} / {requiredGatlingShots})";

                hud.SetObjective(
                    "헬기 조종 튜토리얼 · 3 / 3",
                    "마우스 좌클릭을 눌러 양측 게틀링 기관포를 발사해 보세요.",
                    checklist,
                    cur / (float)Mathf.Max(1, requiredGatlingShots));

                if (done) break;
                yield return null;
            }

            if (skipAll) yield break;

            hud.SetObjective("튜토리얼 완료", "모든 비행 및 무장 점검이 끝났습니다!");
            hud.ShowCenterBanner("헬기 조종 튜토리얼 완료!", 1.8f);
            yield return new WaitForSeconds(1.1f);
        }

        private IEnumerator PlayBossArrivalAndStartCombat()
        {
            if (enemyHeli == null) yield break;

            playerHeli.ControlsLocked = true;

            yield return StartCoroutine(PlayDoorPursuit());

            playerHeli.EnterDoorFormation();
            RestorePlayerHeliCamera();
            playerHeli.ResetForBossFight();
            playerHeli.ControlsLocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            enemyHeli.StartEscapeSequence(playerHeli);
            hud.ShowCenterBanner("박진웅 헬기 격추전 시작!  ([우클릭] 락온 유도 미사일 · [F] 플레어)", 3.2f);
        }

        private IEnumerator MonitorBossFightLoop()
        {
            if (enemyHeli == null) yield break;

            bool victoryBannerShown = false;
            while (true)
            {
                // The ending owns the defeated helicopter before the legacy ocean crash starts.
                if (enemyHeli.IsDead && Application.CanStreamedLevelBeLoaded("GameEnding"))
                {
                    playerHeli.ControlsLocked = true;
                    enemyHeli.enabled = false;
                    hud.SetObjective("격추 성공", "");
                    yield return StartCoroutine(DeliveryService.Yun.GameEndingCinematic.PursueDisabledHelicopter(enemyHeli, playerHeli, hud));
                    yield return StartCoroutine(hud.FadeOut(1.1f));
                    if (playerRotorAudio != null) playerRotorAudio.Stop();
                    if (enemyRotorAudio != null) enemyRotorAudio.Stop();
                    Time.timeScale = 1f;
                    DeliveryService.Yun.GameEndingCinematic.LoadStorySceneAfterBlack("GameEnding");
                    yield break;
                }
                if (playerHeli.IsDestroyed || playerHeli.IsChaseFailed)
                {
                    string failTitle = playerHeli.IsDestroyed ? "임무 실패 · 기체 파괴" : "임무 실패 · 추격 실패";
                    string failBody = playerHeli.IsDestroyed
                        ? "헬기 내구도가 모두 소진되었습니다. [R] 키를 눌러 튜토리얼 직후 보스전부터 다시 도전하세요."
                        : "박진웅 헬기를 놓쳤습니다. [R] 키를 눌러 보스전부터 다시 도전하세요.";
                    hud.SetObjective(failTitle, failBody);

                    if (Ch4Input.KeyPressed(Key.R, KeyCode.R))
                    {
                        yield return StartCoroutine(RestartBossFightFromPostTutorial());
                    }
                    yield return null;
                    continue;
                }

                switch (enemyHeli.State)
                {
                    case EnemyHelicopterAI.AIState.TakeoffEscape:
                    case EnemyHelicopterAI.AIState.Phase1_Combat:
                        hud.SetObjective("1페이즈 · 도시 상공 추격전", "[우클릭] 적 헬기 락온 후 유도 미사일 발사 · 적 미사일은 [F] 플레어 교란(냉각+락온 2배) 또는 기총으로 요격!");
                        break;
                    case EnemyHelicopterAI.AIState.Phase2_RetreatToOcean:
                        hud.SetObjective("2페이즈 전환 · 바다로 도주", "박진웅 헬기가 바다 상공으로 도주 중입니다! 실장이 거리를 좁히는 동안 계속 사격하세요!");
                        break;
                    case EnemyHelicopterAI.AIState.Phase2_OceanBoss:
                        hud.SetObjective("2페이즈 결전 · 바다 상공", "[F] 플레어로 포위 미사일을 교란하고 [우클릭] 락온 유도 미사일로 격추하세요!");
                        break;
                    case EnemyHelicopterAI.AIState.Crashing:
                        hud.SetObjective("격추 성공!", "박진웅의 헬기가 바다로 추락하고 있습니다!");
                        break;
                    case EnemyHelicopterAI.AIState.Destroyed:
                        if (!victoryBannerShown)
                        {
                            // 박진웅 헬기 격추 시 조종사/주인공 대사 없이 깔끔하게 완료 처리
                            victoryBannerShown = true;
                            hud.SetObjective("CHAPTER 4 완료", "박진웅의 헬기를 격추했습니다.");
                            hud.ShowCenterBanner("박진웅 헬기 격추 완료!", 4.5f);
                        }
                        break;
                }

                yield return null;
            }
        }

        /// <summary>
        /// 기체 파괴 또는 추격 실패 시 튜토리얼을 건너뛰고 튜토리얼 직후 박진웅 헬기 보스전부터 즉시 재도전한다.
        /// </summary>
        private IEnumerator RestartBossFightFromPostTutorial()
        {
            playerHeli.ControlsLocked = true;
            yield return StartCoroutine(hud.FadeOut(0.55f));

            // 화면에 남아 있던 모든 투사체·미사일 정리
            var activeProjectiles = FindObjectsByType<HelicopterCombatProjectile>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < activeProjectiles.Length; i++)
            {
                if (activeProjectiles[i] != null) Destroy(activeProjectiles[i].gameObject);
            }

            Vector3 cityCenter = enemyHeli.phase1Center != null ? enemyHeli.phase1Center.position : Vector3.zero;
            Vector3 pPos = new Vector3(cityCenter.x, tutorialStartAltitude, cityCenter.z + tutorialOffsetZFromCenter);
            Quaternion pRot = Quaternion.LookRotation(Vector3.back, Vector3.up);
            playerHeli.maxHealth = 500f;
            playerHeli.ResetForBossFight(pPos, pRot);

            Vector3 ePos = new Vector3(
                cityCenter.x,
                Mathf.Clamp(tutorialStartAltitude + enemyArrivalAltitudeOffset, enemyHeli.minAltitude + 10f, enemyHeli.maxAltitude - 10f),
                cityCenter.z + tutorialOffsetZFromCenter - enemyArrivalDistanceAhead);
            enemyHeli.gameObject.SetActive(true);
            enemyHeli.ResetAndRestartCombat(ePos, pRot, playerHeli);
            SetupEnemyRotorAudio();

            hud.BindHelicopters(playerHeli, enemyHeli);
            yield return StartCoroutine(hud.FadeIn(0.55f));

            playerHeli.ControlsLocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            hud.ShowCenterBanner("박진웅 헬기 격추전을 다시 시작합니다!", 2.2f);
        }

        private Vector3 ComputeSafeEnemyArrivalPos(out Quaternion rot)
        {
            Vector3 flatFwd = new Vector3(playerHeli.transform.forward.x, 0f, playerHeli.transform.forward.z);
            if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.back;
            flatFwd.Normalize();

            Vector3 candidate = playerHeli.transform.position + flatFwd * enemyArrivalDistanceAhead;
            float minY = enemyHeli != null ? enemyHeli.minAltitude + 15f : 110f;
            float maxY = enemyHeli != null ? enemyHeli.maxAltitude - 15f : 165f;
            candidate.y = Mathf.Clamp(playerHeli.transform.position.y + enemyArrivalAltitudeOffset, minY, maxY);

            Transform dome = enemyHeli != null && enemyHeli.domeCenter != null ? enemyHeli.domeCenter : playerHeli.domeCenter;
            float maxRad = (enemyHeli != null ? enemyHeli.domeMaxRadius : 380f) * 0.72f;
            if (dome != null)
            {
                Vector2 offset = new Vector2(candidate.x - dome.position.x, candidate.z - dome.position.z);
                if (offset.magnitude > maxRad)
                {
                    Vector2 clamped = offset.normalized * maxRad;
                    candidate.x = dome.position.x + clamped.x;
                    candidate.z = dome.position.z + clamped.y;
                }
            }

            Vector3 lookDir = candidate - playerHeli.transform.position;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude < 1f) lookDir = flatFwd;
            rot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            return candidate;
        }

        private void ActivateBossIntroCamera(Vector3 bossWorldPos)
        {
            if (cutsceneCamera == null)
            {
                var camGo = new GameObject("Helicopter_BossIntroCam");
                camGo.transform.SetParent(transform, false);
                cutsceneCamera = camGo.AddComponent<Camera>();
                cutsceneCamera.fieldOfView = 50f;
                cutsceneCamera.nearClipPlane = 0.2f;
                cutsceneCamera.farClipPlane = 2200f;
                cutsceneListener = camGo.AddComponent<AudioListener>();
            }

            if (playerHeli != null && playerHeli.helicopterCamera != null)
            {
                playerHeli.helicopterCamera.enabled = false;
                var ears = playerHeli.helicopterCamera.GetComponent<AudioListener>();
                if (ears != null) ears.enabled = false;
            }

            Vector3 toPlayer = (playerHeli.transform.position - bossWorldPos).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, toPlayer).normalized;
            Vector3 camPos = bossWorldPos + toPlayer * 24f + right * 11f + Vector3.up * 4.5f;
            cutsceneCamera.transform.position = camPos;
            cutsceneCamera.transform.LookAt(bossWorldPos + Vector3.up * 1.2f);
            cutsceneCamera.enabled = true;
            if (cutsceneListener != null) cutsceneListener.enabled = true;
        }

        private void RestorePlayerHeliCamera()
        {
            if (cutsceneCamera != null) cutsceneCamera.enabled = false;
            if (cutsceneListener != null) cutsceneListener.enabled = false;

            if (playerHeli != null && playerHeli.helicopterCamera != null)
            {
                playerHeli.SnapHelicopterCameraBehind();
                playerHeli.helicopterCamera.enabled = true;
                var ears = playerHeli.helicopterCamera.GetComponent<AudioListener>();
                if (ears != null) ears.enabled = true;
            }
        }

        private void HandlePlayerGatlingFired()
        {
            tutorialShotsFired++;
            if (Time.time - lastGunSoundAt >= 0.085f && playerHeli != null && !playerHeli.DoorGunnerMode)
            {
                lastGunSoundAt = Time.time;
                GunshotSound.Play(playerHeli.gameObject, false);
            }
        }

        private void HandleMissileIntercepted()
        {
            hud?.ShowCenterBanner("미사일 공중 요격!", 1.25f);
        }

        private void HandlePlayerMissileSalvoFired(int missileCount)
        {
            hud?.ShowCenterBanner($"락온 유도 미사일 {missileCount}연발 발사!", 1.35f);
        }

        private void HandleFlareDeployed(int divertedCount)
        {
            if (divertedCount > 0)
            {
                hud?.ShowCenterBanner($"플레어 교란 성공! ({divertedCount}발 무력화 · 총열 냉각 & 락온 2배!)", 1.9f);
            }
            else
            {
                hud?.ShowCenterBanner("플레어 전개!", 1.1f);
            }
        }

        /// <summary>
        /// 헬리콥터 공중전 중 도시 지상의 불필요한 보행자/차량 AI·187개 실내/가로등 라이트·오토바이 물리를
        /// 런타임에 즉시 정지시켜 프레임과 씬 전환 안정성을 끌어올린다.
        /// </summary>
        private static void OptimizeSkylineRuntimePerformance()
        {
            DisableAll<CarMov>();
            DisableAll<NPCControl>();
            DisableAll<CitizenCombat>();
            DisableAll<MotorcycleController>();
            DisableAll<PoliceControl>();

            // 공중전에서는 Directional Light 외 180여 개의 지상 가로등·실내 포인트/스팟 라이트가 불필요하므로 비활성화
            var allLights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                var l = allLights[i];
                if (l == null || l.type == LightType.Directional) continue;
                l.enabled = false;
            }
        }

        private void SetupPlayerRotorAudio()
        {
            if (playerHeli == null) return;
            playerRotorAudio = playerHeli.gameObject.AddComponent<AudioSource>();
            playerRotorAudio.clip = Ch4SharedAssets.RotorLoopClip;
            playerRotorAudio.loop = true;
            playerRotorAudio.spatialBlend = 0f;
            playerRotorAudio.volume = 0.28f * SuppliedAudio.Volume;
            playerRotorAudio.pitch = 1.0f;
            playerRotorAudio.Play();
        }

        private void SetupEnemyRotorAudio()
        {
            if (enemyHeli == null || enemyRotorAudio != null) return;
            enemyRotorAudio = enemyHeli.gameObject.AddComponent<AudioSource>();
            enemyRotorAudio.clip = Ch4SharedAssets.RotorLoopClip;
            enemyRotorAudio.loop = true;
            enemyRotorAudio.spatialBlend = 1f;
            enemyRotorAudio.minDistance = 18f;
            enemyRotorAudio.maxDistance = 260f;
            enemyRotorAudio.rolloffMode = AudioRolloffMode.Linear;
            enemyRotorAudio.volume = 0.45f * SuppliedAudio.Volume;
            enemyRotorAudio.pitch = 0.86f;
            enemyRotorAudio.Play();
        }

        private static string CheckMark(bool done)
        {
            return done ? "<color=#F29140>✓</color>" : "<color=#8FA0AA>○</color>";
        }

        private static void SuppressRuntimeCityHuds()
        {
            DisableAll<CompactHUD>();
            DisableAll<StoryHudInstaller>();
            DisableAll<StoryObjectiveCard>();
            DisableAll<StoryCutsceneHUD>();
            DisableAll<StoryInteractionCue>();
            DisableAll<WantedHUD>();

            foreach (var ch in FindObjectsByType<CompactHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var c = ch.GetComponent<Canvas>();
                if (c != null) c.enabled = false;
            }
            foreach (var inbox in FindObjectsByType<StoryPhoneInbox>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                inbox.AutoOpenEnabled = false;
                if (inbox.toast != null) inbox.toast.SetActive(false);
                if (inbox.nearbyPanel != null) inbox.nearbyPanel.SetActive(false);
                inbox.enabled = false;
            }
            foreach (var callEv in FindObjectsByType<ChiefPhoneCallEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (callEv == null) continue;
                callEv.isEventTriggered = false;
                callEv.ResetEvent();
                callEv.enabled = false;
                callEv.gameObject.SetActive(false);
            }
            foreach (var phone in FindObjectsByType<PhoneController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (phone == null) continue;
                phone.ClosePhone();
                phone.enabled = false;
                if (phone.VisualRoot != null && phone.VisualRoot.gameObject.activeSelf)
                {
                    phone.VisualRoot.gameObject.SetActive(false);
                }
            }
            foreach (var cue in FindObjectsByType<StoryInteractionCue>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                cue.gameObject.SetActive(false);
            }
            foreach (var dia in FindObjectsByType<StoryTargetDiamond>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                dia.gameObject.SetActive(false);
            }
        }

        private static void SuppressCityGroundSystems()
        {
            // 민기 문자 & 실장 전화 이벤트 완전 차단
            foreach (var callEv in FindObjectsByType<ChiefPhoneCallEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (callEv == null) continue;
                callEv.isEventTriggered = false;
                callEv.ResetEvent();
                callEv.enabled = false;
                callEv.gameObject.SetActive(false);
            }

            // 핸드폰 컨트롤러 및 3D 핸드폰 모델 완전 비활성화
            foreach (var phone in FindObjectsByType<PhoneController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (phone == null) continue;
                phone.ClosePhone();
                phone.enabled = false;
                if (phone.VisualRoot != null)
                {
                    phone.VisualRoot.gameObject.SetActive(false);
                }
            }

            // 휴대폰 홈/앱/문자함/내비게이션 플래너 완전 비활성화
            foreach (var planner in FindObjectsByType<DeliveryService.Mok.Navigation.NavigationPlanner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (planner == null) continue;
                planner.enabled = false;
                planner.gameObject.SetActive(false);
            }
            foreach (var inbox in FindObjectsByType<StoryPhoneInbox>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (inbox == null) continue;
                inbox.AutoOpenEnabled = false;
                if (inbox.toast != null) inbox.toast.SetActive(false);
                if (inbox.nearbyPanel != null) inbox.nearbyPanel.SetActive(false);
                inbox.enabled = false;
                inbox.gameObject.SetActive(false);
            }

            DisableAll<DeliveryService.Mok.Navigation.NavigationRenderBudget>();
            DisableAll<DeliveryService.Mok.Navigation.NavigationMapPins>();
            DisableAll<NavigationCameraController>();
            DisableAll<NavigationDistanceUI>();
            DisableAll<NavigationTurnUI>();
            DisableAll<StoryPhoneApp>();
            DisableAll<DeliveryService.Mok.Stocks.StockPhoneApp>();
            DisableAll<DeliveryService.Mok.Stocks.StockPhoneNews>();
            DisableAll<ReviewPhoneApp>();
            DisableAll<LoanPhoneApp>();
            DisableAll<LadderPhoneApp>();
            DisableAll<BikeRecall>();
            DisableAll<BuildingPortal>();
            DisableAll<WaterRescue>();

            // 헬기 씬에서 지상 플레이어 아바타가 기체 바깥 공중에 떠 보이지 않도록 숨긴다.
            foreach (var av in FindObjectsByType<PlayerAvatar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (av == null) continue;
                av.enabled = false;
                av.gameObject.SetActive(false);
            }

            DisableAll<StoryTutorial>();
            DisableAll<BrokerMission>();
            DisableAll<SpecialOrderMission>();
            DisableAll<BackdoorMission>();
            DisableAll<MechanicMission>();
            DisableAll<VenueFinale>();
            DisableAll<OrderManager>();
            DisableAll<OrderGenerator>();
            DisableAll<OrderUI>();
            DisableAll<CurrentOrderUI>();
            DisableAll<MoneyUI>();
            DisableAll<RobberyManager>();
            DisableAll<TornadoManager>();
            DisableAll<WeatherManager>();
            DisableAll<PoliceManager>();
            DisableAll<NavigationManager>();
            DisableAll<DayNightCycle>();
            DisableAll<InteractHoverManager>();

            string[] groundUiNames =
            {
                "NavigationScreenCanvas",
                "PhoneScreenCanvas",
                "ChiefPhoneCall_UI",
                "AimdotCanvas",
                "Tutorial UI",
                "Broker Mission UI",
                "Special order story UI",
                "First event mission UI",
                "Mechanic mission UI",
                "Backdoor mission UI",
                "UICanvas",
                "SnowWeatherCanvas",
                "TorWeatherCanvas"
            };
            var allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                var cv = allCanvases[i];
                if (cv == null) continue;
                string n = cv.gameObject.name;
                for (int k = 0; k < groundUiNames.Length; k++)
                {
                    if (string.Equals(n, groundUiNames[k], System.StringComparison.OrdinalIgnoreCase))
                    {
                        cv.gameObject.SetActive(false);
                        break;
                    }
                }
            }

            var allRawImages = FindObjectsByType<RawImage>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allRawImages.Length; i++)
            {
                var ri = allRawImages[i];
                if (ri != null && string.Equals(ri.gameObject.name, "NavigationFinalDisplay", System.StringComparison.OrdinalIgnoreCase))
                {
                    ri.gameObject.SetActive(false);
                }
            }

            string[] extraCamNames =
            {
                "NavigationCamera",
                "NavigationOverviewCamera",
                "NavigationUICamera",
                "Finale cinematic camera"
            };
            var allCams = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allCams.Length; i++)
            {
                var cam = allCams[i];
                if (cam == null) continue;
                for (int k = 0; k < extraCamNames.Length; k++)
                {
                    if (string.Equals(cam.gameObject.name, extraCamNames[k], System.StringComparison.OrdinalIgnoreCase))
                    {
                        cam.enabled = false;
                        break;
                    }
                }
            }
        }

        private static void DisableAll<T>() where T : MonoBehaviour
        {
            var found = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null) found[i].enabled = false;
            }
        }
    }
}
