using System.Collections;
using DeliveryService.Mok;
using DeliveryService.Woong.Ch4;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DeliveryService.Woong.Helicopter
{
    /// <summary>
    /// Helicopter 씬 전용 미션 디렉터.
    /// - Ch_4에서 헬기 탑승·페이드아웃 후 진입(또는 Helicopter 씬 직접 실행) 시 자동으로 실행된다.
    /// - JJinCity 지상 배달 UI/미션들을 깔끔하게 비활성화하고, JJinCity 상공에 탑승 상태로 페이드인한다.
    /// - 3단계 헬기 조작 튜토리얼(W/A/S/D 기동 → Space/Shift 상승·하강 → 마우스 좌클릭 게틀링 사격)을 안내한다.
    /// - 튜토리얼 완료 후 뒤쫓고 있던 박진웅 헬기를 상공에 등장시키고 기존 EnemyHelicopterAI 보스전으로 돌입한다.
    /// </summary>
    public sealed class HelicopterMissionDirector : MonoBehaviour
    {
        public static HelicopterMissionDirector Instance { get; private set; }

        [Header("상공 스폰 설정 (JJinCity 상공)")]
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
            hud = gameObject.AddComponent<HelicopterHudUI>();
            hud.SetBlackImmediate(1f);
        }

        private void OnDestroy()
        {
            if (playerHeli != null) playerHeli.OnGatlingFired -= HandlePlayerGatlingFired;
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            StartCoroutine(RunHelicopterMission());
        }

        private void Update()
        {
            // 런타임 자동 설치되는 JJinCity 지상 UI(CompactHUD 등)가 씬 진입 직후 2초간 올라오는 것을 지속 차단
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

            // 한 프레임 대기해 씬 내 컴포넌트 Awake/Start가 마무리되도록 보장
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

            // 두 헬기 및 비행 구역 참조 연결
            if (enemyHeli != null)
            {
                playerHeli.enemyHelicopter = enemyHeli;
                if (playerHeli.domeCenter == null) playerHeli.domeCenter = enemyHeli.domeCenter;
                // 튜토리얼 동안 박진웅 헬기는 숨겨두어 방해 없이 조종을 익히게 한다.
                enemyHeli.gameObject.SetActive(false);
            }

            playerHeli.useLegacyOnGuiHud = false;
            playerHeli.OnGatlingFired += HandlePlayerGatlingFired;
            hud.BindHelicopters(playerHeli, enemyHeli);

            // JJinCity 상공 시작 위치 계산 (도심을 내려다보며 바다 방향을 바라보는 구도)
            Vector3 cityCenter = enemyHeli != null && enemyHeli.phase1Center != null
                ? enemyHeli.phase1Center.position
                : Vector3.zero;
            Vector3 skyStartPos = new Vector3(cityCenter.x, tutorialStartAltitude, cityCenter.z + tutorialOffsetZFromCenter);
            Quaternion skyStartRot = Quaternion.LookRotation(new Vector3(0f, 0f, -1f), Vector3.up);

            playerHeli.BoardAirborneImmediate(playerRoot, skyStartPos, skyStartRot, startEnemyImmediately: false);
            playerHeli.ControlsLocked = true;
            SetupPlayerRotorAudio();

            // 1) 검은 화면에서 JJinCity 상공으로 부드럽게 페이드인
            yield return StartCoroutine(hud.FadeIn(1.05f));

            // 2) 상공 진입 무전 브리핑 (레터박스 + F/Space)
            var introLines = new[]
            {
                new Ch4DialogueLine("조종사 [무전]", "JJinCity 상공에 진입했습니다! 박진웅의 헬기가 전방 도심으로 달아나고 있습니다.", "JJinCity 상공", 3.8f),
                new Ch4DialogueLine("조종사 [무전]", "교전에 돌입하기 전에 먼저 기체 조종과 게틀링 기관포 사격 감각을 익혀두세요!", "JJinCity 상공", 4.0f)
            };
            yield return StartCoroutine(hud.PlayDialogueSequence(introLines, keepLetterboxAfter: false));

            // 3) 헬기 조종 & 사격 튜토리얼 진행
            playerHeli.ControlsLocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            yield return StartCoroutine(RunFlightAndWeaponTutorial());

            // 4) 튜토리얼 종료 → 뒤쫓고 있던 박진웅 헬기 등장 컷신 + 본격적인 헬기 보스전 시작!
            yield return StartCoroutine(PlayBossArrivalAndStartCombat());

            // 5) 보스전 진행 모니터링 (추격 실패 재도전 / 격추 성공 엔딩)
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
                    "W, A, S, D 키로 JJinCity 상공에서 헬기를 조종해 보세요.",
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

            // 플레이어 전방 JJinCity 상공(돔 안쪽 안전 지점)에 박진웅 헬기 등장 배치
            Vector3 arrivePos = ComputeSafeEnemyArrivalPos(out Quaternion arriveRot);
            enemyHeli.gameObject.SetActive(true);
            enemyHeli.PrepareForAirborneArrival(arrivePos, arriveRot);
            SetupEnemyRotorAudio();

            // 컷신 카메라로 플레이어 헬기 옆에서 전방의 박진웅 헬기를 극적으로 포착
            ActivateBossIntroCamera(arrivePos);

            var arrivalLines = new[]
            {
                new Ch4DialogueLine("조종사 [무전]", "전방 포착! 뒤쫓고 있던 박진웅의 헬기가 시야에 들어왔습니다!", "JJinCity 상공 · 박진웅 헬기 조우", 3.6f),
                new Ch4DialogueLine("박진웅 [무전]", "끈질기게 여기까지 쫓아왔나… 좋다. 이 하늘에서 끝내주지.", "JJinCity 상공 · 박진웅 헬기 조우", 4.0f),
                new Ch4DialogueLine("플레이어", "도망칠 곳은 없어, 박진웅. 여기서 끝낸다!", "JJinCity 상공 · 박진웅 헬기 조우", 3.2f)
            };
            yield return StartCoroutine(hud.PlayDialogueSequence(arrivalLines, keepLetterboxAfter: false));

            RestorePlayerHeliCamera();
            playerHeli.ResetForBossFight();
            playerHeli.ControlsLocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            // 기존 구현된 EnemyHelicopterAI 보스전 패턴 그대로 실행!
            enemyHeli.StartEscapeSequence(playerHeli);
            hud.ShowCenterBanner("박진웅 헬기 격추전 시작!", 2.2f);
        }

        private IEnumerator MonitorBossFightLoop()
        {
            if (enemyHeli == null) yield break;

            bool victoryPlayed = false;
            while (true)
            {
                if (playerHeli.IsChaseFailed)
                {
                    hud.SetObjective("추격 실패", "박진웅 헬기를 놓쳤습니다. [R] 키를 눌러 추격전을 다시 시작하세요.");
                    if (Ch4Input.KeyPressed(Key.R, KeyCode.R))
                    {
                        yield return StartCoroutine(RestartBossFightAfterFail());
                    }
                    yield return null;
                    continue;
                }

                switch (enemyHeli.State)
                {
                    case EnemyHelicopterAI.AIState.TakeoffEscape:
                    case EnemyHelicopterAI.AIState.Phase1_Combat:
                        hud.SetObjective("1페이즈 · JJinCity 상공 추격전", "도주하는 박진웅의 헬기를 추격하며 게틀링으로 격추하세요!");
                        break;
                    case EnemyHelicopterAI.AIState.Phase2_RetreatToOcean:
                        hud.SetObjective("2페이즈 전환 · 바다로 도주", "박진웅 헬기가 바다 상공으로 도주 중입니다! 거리를 놓치지 마세요!");
                        break;
                    case EnemyHelicopterAI.AIState.Phase2_OceanBoss:
                        hud.SetObjective("2페이즈 결전 · 바다 상공", "미사일 공격을 회피하며 박진웅의 헬기를 완전히 격추하세요!");
                        break;
                    case EnemyHelicopterAI.AIState.Crashing:
                        hud.SetObjective("격추 성공!", "박진웅의 헬기가 바다로 추락하고 있습니다!");
                        break;
                    case EnemyHelicopterAI.AIState.Destroyed:
                        if (!victoryPlayed)
                        {
                            victoryPlayed = true;
                            playerHeli.ControlsLocked = true;
                            var winLines = new[]
                            {
                                new Ch4DialogueLine("조종사 [무전]", "명중입니다! 박진웅의 헬기가 바다로 추락했습니다!", "임무 완료", 3.6f),
                                new Ch4DialogueLine("플레이어", "…드디어 끝났다. 민기야, 이제 편히 쉬어.", "임무 완료", 3.8f)
                            };
                            yield return StartCoroutine(hud.PlayDialogueSequence(winLines, keepLetterboxAfter: false));
                            hud.SetObjective("CHAPTER 4 완료", "박진웅의 헬기를 격추했습니다!");
                            hud.ShowCenterBanner("CHAPTER 4 · 공중 결전 완료!", 5.0f);
                            playerHeli.ControlsLocked = false;
                        }
                        break;
                }

                yield return null;
            }
        }

        private IEnumerator RestartBossFightAfterFail()
        {
            playerHeli.ControlsLocked = true;
            yield return StartCoroutine(hud.FadeOut(0.55f));

            Vector3 cityCenter = enemyHeli.phase1Center != null ? enemyHeli.phase1Center.position : Vector3.zero;
            Vector3 pPos = new Vector3(cityCenter.x, tutorialStartAltitude, cityCenter.z + 95f);
            Quaternion pRot = Quaternion.LookRotation(Vector3.back, Vector3.up);
            playerHeli.ResetForBossFight(pPos, pRot);

            Vector3 ePos = new Vector3(cityCenter.x, Mathf.Clamp(tutorialStartAltitude + 14f, enemyHeli.minAltitude + 10f, enemyHeli.maxAltitude - 10f), cityCenter.z + 15f);
            enemyHeli.ResetAndRestartCombat(ePos, pRot, playerHeli);

            yield return StartCoroutine(hud.FadeIn(0.55f));
            playerHeli.ControlsLocked = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            hud.ShowCenterBanner("공중 추격전을 다시 시작합니다!", 2.0f);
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

            // 박진웅 헬기 전방 측면에서 웅장하게 비추는 샷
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
            if (Time.time - lastGunSoundAt >= 0.085f && playerHeli != null)
            {
                lastGunSoundAt = Time.time;
                GunshotSound.Play(playerHeli.gameObject, false);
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
                if (inbox.toast != null) inbox.toast.SetActive(false);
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
            // JJinCity 지상 배달/미션/휴대폰/날씨 시스템만 끄고 도시 배경과 헬기 전투는 그대로 유지한다.
            DisableAll<StoryTutorial>();
            DisableAll<BrokerMission>();
            DisableAll<SpecialOrderMission>();
            DisableAll<BackdoorMission>();
            DisableAll<MechanicMission>();
            DisableAll<VenueFinale>();
            DisableAll<StoryPhoneInbox>();
            DisableAll<PhoneController>();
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
