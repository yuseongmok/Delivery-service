using System.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 (Ch_4.unity) 메인 미션 디렉터.
    /// 전체 시나리오 흐름을 순서대로 총괄한다:
    ///   1. 플레이어 스폰 & 회담장 입구 거리 UI 안내
    ///   2. 입구(경비원 3명) 도착 → 연출 1 (SCENE 02 회담장: 신호 → 부하 선제 발포 → 박진웅의 두목 살해)
    ///   3. 플레이어 시점 복귀 → 경비원 검문 → 내부 총성 → 경비원 3명 당황 뒤돌아봄 → 슬로우 모션 3명 제압 (실패 시 재도전)
    ///   4. 독백("어디있냐.. 박진웅..") → 전투 파트 1
    ///   5. 연출 2 (SCENE 03 회담은 끝났다: 박진웅 대치 후 후방 통로 이탈) → 전투 파트 2 → 실장 무전
    ///   6. 연출 3 (박진웅 헬기 탈출 + 실장 무전) → 전투 파트 3 (착륙 구역 확보 · 중간보스 '박진웅의 오른팔')
    ///   7. 오른팔 격파 → 조종사 무전 + 아군 헬기 착륙 → [F] 탑승 → 연출 4 (탑승 대화 + 최초 스폰 방향 상공 비행)
    /// </summary>
    public sealed class Ch4MissionDirector : MonoBehaviour
    {
        public static Ch4MissionDirector Instance { get; private set; }

        [Header("1. 플레이어 스폰 & 회담장 입구 목적지")]
        [Tooltip("씬 시작 시 스폰할 플레이어 프리팹 (DeliveryPlayer 또는 Woong/Prefab/Player 등)")]
        public GameObject playerPrefab;
        [Tooltip("플레이어가 처음 스폰될 위치 (마지막 아군 헬기 비행 방향 기준으로도 사용됨)")]
        public Transform playerSpawnPoint;
        [Tooltip("회담장 입구 목적지 위치 (경비원 3명 앞)")]
        public Transform entranceDestinationPoint;
        [Min(1.5f)] public float entranceTriggerRadius = 6.5f;
        [Tooltip("입구 경비원 3명이 총소리를 듣고 돌아볼 회담장 안쪽 방향 기준점")]
        public Transform conferenceHallDirectionPoint;

        [Header("2. 슬로우 모션 경비원 제압 설정")]
        [Range(0.1f, 0.5f)] public float slowMoTimeScale = 0.22f;
        [Tooltip("슬로우 모션 제한 시간 (실제 초 기준)")]
        [Min(2f)] public float slowMoRealSeconds = 5.5f;

        [Header("3. 연출 1 (SCENE 02 회담장) 위치 및 액터")]
        [Tooltip("회담장 내부 연출 메인 카메라 위치")]
        public Transform scene02CameraAnchor;
        [Tooltip("총격/두목 살해 순간 클로즈업 카메라 위치 (비우면 메인 카메라 유지)")]
        public Transform scene02ActionCameraAnchor;
        [Tooltip("씬에 미리 배치한 야마자키파 두목 액터 (또는 비우고 아래 프리팹+위치로 자동 스폰)")]
        public GameObject yamazakiBossActor;
        public GameObject yamazakiBossPrefab;
        public Transform scene02BossSeatPoint;
        [Tooltip("씬에 미리 배치한 박진웅 액터 (또는 비우고 Park Jinwoong 프리팹+위치로 자동 스폰)")]
        public GameObject parkJinwoongActor;
        public GameObject parkJinwoongPrefab;
        public Transform scene02ParkSeatPoint;
        [Tooltip("선제 발포할 박진웅 부하 액터 (비우면 henchmanPrefab으로 자동 스폰)")]
        public GameObject scene02ShooterHenchman;
        public GameObject henchmanPrefab;
        public Transform scene02ShooterPoint;
        [Tooltip("야마자키파 두목 양옆 호위 부하 2명 프리팹/액터 (비우면 두목 좌우에 자동 배치)")]
        public GameObject yamazakiGuardPrefab;
        public GameObject scene02YamazakiGuardLeft;
        public GameObject scene02YamazakiGuardRight;
        public Transform scene02YamazakiGuardLeftPoint;
        public Transform scene02YamazakiGuardRightPoint;

        [Header("4. 전투 파트 1 → 연출 2 (SCENE 03 회담은 끝났다)")]
        [Tooltip("파트 1 전투 종료 후 회담장 안으로 진입하는 트리거 위치")]
        public Transform scene03EntryTriggerPoint;
        [Min(1.5f)] public float scene03TriggerRadius = 5.5f;
        [Tooltip("연출 2 시작 시 플레이어가 서게 될 위치 (비우면 현재 위치 유지)")]
        public Transform scene03PlayerStandPoint;
        public Transform scene03CameraAnchor;
        [Tooltip("연출 2에서 박진웅이 쓰러진 두목 앞에 서 있을 위치")]
        public Transform scene03ParkStandPoint;
        [Tooltip("연출 2 마지막에 박진웅이 빠져나갈 후방 통로 방향 위치 (Scene03_ParkRetreatBackDoor)")]
        public Transform scene03ParkRetreatPoint;
        [Tooltip("(선택) 박진웅이 계단·코너를 돌아 자연스럽게 빠져나가도록 중간 경유지들을 추가할 수 있다.")]
        public Transform[] scene03ParkRetreatWaypoints;
        [Tooltip("전투 파트 1 체크포인트 부활 위치 (비우면 입구 목적지 사용)")]
        public Transform part1Checkpoint;

        [Header("5. 전투 파트 2 → 연출 3 (박진웅 헬기 탈출) → 전투 파트 3")]
        [Tooltip("파트 2 전투 종료 후 후방 착륙 구역으로 나가는 트리거 위치")]
        public Transform scene04HelipadTriggerPoint;
        [Min(1.5f)] public float scene04TriggerRadius = 6f;
        [Tooltip("박진웅 탈출 헬기 프리팹 (YoutHeli.prefab 등, 비우면 기본 헬기 모델 사용)")]
        public GameObject parkEscapeHeliPrefab;
        public Transform parkHeliStartPoint;
        public Transform parkHeliEscapeDirectionPoint;
        public Transform scene03HeliCameraAnchor;
        [Tooltip("3차 연출 직후 박진웅의 오른팔 등장 대사 때 비출 카메라 위치 (비우면 오른팔 정면 클로즈업 자동 촬영)")]
        public Transform midBossIntroCameraAnchor;
        [Tooltip("전투 파트 2 체크포인트 부활 위치")]
        public Transform part2Checkpoint;
        [Tooltip("전투 파트 3(오른팔 중간보스) 체크포인트 부활 위치")]
        public Transform part3Checkpoint;
        [Tooltip("김평오 보스전(전투 파트 3) 시작 시 입구를 막을 투명 벽 / 차단 오브젝트들 (보스전 전에는 자동 비활성, 시작 시 자동 활성화 + NavMesh Carve)")]
        public GameObject[] midBossArenaBarriers;
        [Tooltip("켜면 김평오 처치 완료 시 입구 차단벽을 다시 해제(비활성화)한다.")]
        public bool unlockArenaBarriersAfterMidBoss = true;

        [Header("6. 연출 4 (아군 헬기 착륙 · 탑승 · 최초 스폰 방향 하늘 비행)")]
        [Tooltip("아군 구출 헬기 프리팹 (YoutHeli.prefab 등, 비우면 기본 헬기 모델 사용)")]
        public GameObject allyRescueHeliPrefab;
        public Transform allyHeliLandingPoint;
        [Tooltip("플레이어가 [F]로 탑승 상호작용할 지점 (비우면 allyHeliLandingPoint 사용)")]
        public Transform boardingInteractPoint;
        [Min(1.5f)] public float boardingInteractRadius = 4.2f;
        public Transform allyHeliBoardingCameraAnchor;
        public Transform allyHeliFlyawayCameraAnchor;
        [Min(15f)] public float flyawaySkyAltitude = 65f;
        [Min(40f)] public float flyawayDistance = 150f;
        [Min(2f)] public float flyawayDuration = 6.2f;

        [Header("7. 챕터 4 종료 후 다음 씬 (기본값: Helicopter — 비워두면 자동으로 Helicopter 씬 연결)")]
        public string nextSceneName = "Helicopter";
        public UnityEvent onChapter4Completed;

        [Header("8. 편집 가능한 대사 시퀀스")]
        public Ch4DialogueLine[] scene02Lines;
        public Ch4DialogueLine[] entranceGuardLines;
        public Ch4DialogueLine[] postAmbushMonologueLines;
        public Ch4DialogueLine[] scene03Lines;
        public Ch4DialogueLine[] postPart2RadioLines;
        public Ch4DialogueLine[] parkHeliEscapeLines;
        [Tooltip("3차 연출(박진웅 헬기 탈출) 직후, 보스전 시작 전 김평오 등장 대사")]
        public Ch4DialogueLine[] midBossIntroLines =
        {
            new Ch4DialogueLine("김평오", "박진웅님에겐 갈 수 없다. 넌 여기서 막는다.", "", 3.8f)
        };
        public Ch4DialogueLine[] allyHeliArrivalRadioLines;
        public Ch4DialogueLine[] allyHeliBoardingLines;

        [Header("9. 테스트용 전투/이동 스킵 설정 (기본 F8)")]
        [Tooltip("켜면 전투/이동 중 F8(또는 아래 지정 키)을 눌러 현재 전투 적을 전원 처치 처리하고 다음 체크포인트·연출로 즉시 넘어간다.")]
        public bool enableCombatSkipShortcut = true;
        public Key combatSkipKey = Key.F8;
        public KeyCode combatSkipFallbackKey = KeyCode.F8;

        public Ch4MissionPhase CurrentPhase { get; private set; } = Ch4MissionPhase.ApproachEntrance;

        private Ch4CutscenePlayer cutscenePlayer;
        private Ch4CombatCoordinator coordinator;
        private Ch4HelicopterSequence heliSequence;
        private Ch4HudUI hud;

        private GameObject playerInstance;
        private Ch4PlayerMotor playerMotor;
        private Ch4PlayerWeaponController playerWeapon;
        private Ch4PlayerVitality playerVitality;

        private Ch4EnemyPoseAndRig parkRig;
        private Ch4EnemyPoseAndRig bossRig;
        private Ch4EnemyPoseAndRig shooterRig;
        private Ch4EnemyPoseAndRig yamazakiGuardLeftRig;
        private Ch4EnemyPoseAndRig yamazakiGuardRightRig;
        private Transform parkWeaponMuzzle;
        private Transform shooterWeaponMuzzle;

        private GameObject allyHeliInstance;
        private Vector3 initialPlayerSpawnPos;
        private bool handlingPlayerDeath;
        private bool skipPhaseRequested;

        [ContextMenu("Skip Current Combat Phase (현재 전투/구간 스킵)")]
        public void RequestSkipCurrentPhase()
        {
            skipPhaseRequested = true;
        }

        private bool ConsumePhaseSkipRequest()
        {
            if (skipPhaseRequested)
            {
                skipPhaseRequested = false;
                return true;
            }
            return enableCombatSkipShortcut && Ch4Input.KeyPressed(combatSkipKey, combatSkipFallbackKey);
        }

        private void TeleportPlayerToAnchor(Transform anchor)
        {
            if (anchor == null || playerInstance == null || playerMotor == null) return;
            Vector3 grounded = SnapToFloorBelowWaist(anchor.position, anchor.position.y);
            var cc = playerInstance.GetComponent<CharacterController>();
            float footLift = cc != null ? Mathf.Max(0f, cc.height * 0.5f - cc.center.y) + 0.05f : 0.05f;
            playerMotor.TeleportAndLook(grounded + Vector3.up * footLift, anchor.rotation);
        }

        private void Reset()
        {
            PopulateDefaultDialogues();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;

            EnsureDefaultDialogues();
            EnsureSubsystems();
        }

        private void EnsureSubsystems()
        {
            Ch4SharedAssets.EnsureEventSystem();
            Ch4SettingsBridge.EnsureInstalled();

            if (GetComponent<Ch4WeaponPrefabLibrary>() == null && FindFirstObjectByType<Ch4WeaponPrefabLibrary>() == null)
            {
                gameObject.AddComponent<Ch4WeaponPrefabLibrary>();
            }

            coordinator = GetComponent<Ch4CombatCoordinator>() ?? FindFirstObjectByType<Ch4CombatCoordinator>() ?? gameObject.AddComponent<Ch4CombatCoordinator>();
            cutscenePlayer = GetComponent<Ch4CutscenePlayer>() ?? FindFirstObjectByType<Ch4CutscenePlayer>() ?? gameObject.AddComponent<Ch4CutscenePlayer>();
            heliSequence = GetComponent<Ch4HelicopterSequence>() ?? FindFirstObjectByType<Ch4HelicopterSequence>() ?? gameObject.AddComponent<Ch4HelicopterSequence>();
            hud = GetComponent<Ch4HudUI>() ?? FindFirstObjectByType<Ch4HudUI>() ?? gameObject.AddComponent<Ch4HudUI>();
        }

        private void EnsureDefaultDialogues()
        {
            if (scene02Lines == null || scene02Lines.Length == 0) PopulateDefaultDialogues();
            if (midBossIntroLines == null || midBossIntroLines.Length == 0)
            {
                midBossIntroLines = CreateDefaultMidBossIntroLines();
            }
            else
            {
                for (int i = 0; i < midBossIntroLines.Length; i++)
                {
                    if (!string.IsNullOrEmpty(midBossIntroLines[i].speaker) && midBossIntroLines[i].speaker.Contains("오른팔"))
                    {
                        midBossIntroLines[i].speaker = "김평오";
                    }
                }
            }
        }

        private static Ch4DialogueLine[] CreateDefaultMidBossIntroLines()
        {
            return new[]
            {
                new Ch4DialogueLine("김평오", "박진웅님에겐 갈 수 없다. 넌 여기서 막는다.", "", 3.8f)
            };
        }

        private void PopulateDefaultDialogues()
        {
            const string hallHeader = "같은 시각, 회담장 안";
            scene02Lines = new[]
            {
                new Ch4DialogueLine("상황", "같은 시각, 회담장 안. 야마자키파 두목과 박진웅이 마주 앉아 있다.", hallHeader, 4.0f, "Scene02_Setup"),
                new Ch4DialogueLine("야마자키파 두목", "금고를 턴 놈들. 네가 보냈지.", hallHeader, 3.8f),
                new Ch4DialogueLine("박진웅", "그놈들 때문에 저도 피해를 봤습니다.", hallHeader, 3.8f),
                new Ch4DialogueLine("야마자키파 두목", "우리 돈을 건드리고, 우리 애들한테 총까지 쏴놓고 피해자 행세냐?", hallHeader, 4.8f),
                new Ch4DialogueLine("박진웅", "그래서 정리하러 왔잖습니까.", hallHeader, 3.6f),
                new Ch4DialogueLine("야마자키파 두목", "돈부터 돌려놔. 그다음에 네가 한 짓도 계산하고.", hallHeader, 4.4f),
                new Ch4DialogueLine("박진웅", "끝까지 명령만 하시는군요.", hallHeader, 3.6f, "Scene02_Signal"),
                new Ch4DialogueLine("상황", "박진웅이 부하에게 신호를 보낸다. 기다리고 있던 부하가 먼저 총을 쏘자 회담장이 총격에 휩싸인다.", hallHeader, 4.8f, "Scene02_HenchmanShot"),
                new Ch4DialogueLine("야마자키파 두목", "네놈이…!", hallHeader, 2.8f),
                new Ch4DialogueLine("박진웅", "정리하러 왔다고 했잖습니까.", hallHeader, 3.4f, "Scene02_ParkKillsBoss"),
                new Ch4DialogueLine("상황", "박진웅이 야마자키파 두목을 직접 쏜다. 두목이 쓰러지고, 박진웅의 부하들은 후방 통로를 확보한다.", hallHeader, 4.8f),
                new Ch4DialogueLine("박진웅", "남은 놈들 막아. 난 위로 간다.", hallHeader, 3.6f)
            };

            entranceGuardLines = new[]
            {
                new Ch4DialogueLine("경비병", "멈춰라. 이곳은 야마자키파의 회담장이다. 신분 조사가 있겠다.", "", 4.2f)
            };

            postAmbushMonologueLines = new[]
            {
                new Ch4DialogueLine("플레이어", "어디있냐.. 박진웅..", "", 3.4f)
            };

            const string s3Header = "SCENE 03 · 회담은 끝났다";
            scene03Lines = new[]
            {
                new Ch4DialogueLine("상황", "플레이어가 회담장에 들어선다. 쓰러진 두목 앞에 총을 든 박진웅이 서 있다.", s3Header, 4.2f, "Scene03_Setup"),
                new Ch4DialogueLine("박진웅", "너까지 왔냐.", s3Header, 3.0f),
                new Ch4DialogueLine("플레이어", "오늘은 못 가.", s3Header, 3.0f),
                new Ch4DialogueLine("박진웅", "네 친구가 시간 벌어줬을 때 도망갔어야지.", s3Header, 4.0f),
                new Ch4DialogueLine("플레이어", "민기 이름 꺼내지 마.", s3Header, 3.2f),
                new Ch4DialogueLine("박진웅", "여기서 끝내. 따라오게 두지 마.", s3Header, 3.4f, "Scene03_ParkRetreat"),
                new Ch4DialogueLine("상황", "부하들을 남긴 박진웅이 후방 통로로 빠져나간다.", s3Header, 3.6f)
            };

            postPart2RadioLines = new[]
            {
                new Ch4DialogueLine("실장 [무전]", "안쪽에서 총성이 났어. 괜찮아?", "", 3.6f),
                new Ch4DialogueLine("플레이어", "야마자키파 두목이 죽었어. 박진웅이 일을 벌였어.", "", 4.0f),
                new Ch4DialogueLine("실장 [무전]", "결국… 그럴 생각이었구나.", "", 3.4f),
                new Ch4DialogueLine("플레이어", "뒤로 빠졌어. 따라간다.", "", 3.2f)
            };

            parkHeliEscapeLines = new[]
            {
                new Ch4DialogueLine("상황", "박진웅을 태운 헬기가 회담장을 벗어난다.", "", 3.8f, "Scene04_ParkHeliTakeoff"),
                new Ch4DialogueLine("플레이어", "젠장… 저걸 어떻게 쫓아가…", "", 3.2f),
                new Ch4DialogueLine("실장 [무전]", "일단 살아남아. 아직 끝난 거 아니야.", "", 4.4f)
            };

            midBossIntroLines = CreateDefaultMidBossIntroLines();

            allyHeliArrivalRadioLines = new[]
            {
                new Ch4DialogueLine("실장 [무전]", "포기하긴 아직 일러. 어서 타!", "", 3.6f)
            };

            allyHeliBoardingLines = new[]
            {
                new Ch4DialogueLine("상황", "확보한 착륙 구역에 헬기가 내려온다. 플레이어가 탑승한다.", "", 3.8f),
                new Ch4DialogueLine("실장", "어서 타. 여기서 빠져나가자!", "", 3.2f),
                new Ch4DialogueLine("플레이어", "아니. 저 헬기 따라가.", "", 3.2f),
                new Ch4DialogueLine("실장", "알았어. 조종은 내가 할게. 넌 옆문 기총 잡아!", "", 3.8f)
            };
        }

        private void Start()
        {
            StartCoroutine(InitializeAndRunChapter());
        }

        private IEnumerator InitializeAndRunChapter()
        {
            DisableInitialScenePreviewCameras();
            SpawnAndBindPlayer();

            coordinator.DiscoverSceneUnits();
            coordinator.BindPlayer(playerInstance.transform);

            // 입구 경비와 1차 전투 적만 먼저 배치 표시하고,
            // 2차·3차 전투 적은 해당 연출 시점까지 숨겨 두어 1차 전투 인원과 섞이지 않도록 격리한다.
            SetMidBossArenaBarriersActive(false);
            EnsureEntranceGuardsReady(spawnIfMissing: false);
            coordinator.SetPartStandby(Ch4CombatPart.EntranceGuard, true);
            coordinator.SetPartStandby(Ch4CombatPart.Part1, true);
            coordinator.SetPartStandby(Ch4CombatPart.Part2, false);
            coordinator.SetPartStandby(Ch4CombatPart.Part3, false);

            var guards = coordinator.GetUnitsInPart(Ch4CombatPart.EntranceGuard);
            foreach (var g in guards)
            {
                g.SetEntranceGuardStandoff(initialPlayerSpawnPos);
            }

            // 화면 페이드인으로 자연스럽게 시작
            cutscenePlayer.SetBlackImmediate(1f);
            if (DeliveryService.Yun.ChapterThreeSiege.ChapterFourArrivalPending)
                yield return DeliveryService.Yun.ChapterThreeSiege.PlayChapterFourArrival(playerMotor, cutscenePlayer, entranceDestinationPoint);
            else { playerMotor.SetControlLocked(false); yield return StartCoroutine(cutscenePlayer.FadeIn(0.8f)); }

            // 1단계: 회담장 입구까지 이동
            yield return StartCoroutine(Phase_ApproachEntrance());

            // 2단계: 연출 1 (SCENE 02 회담장)
            yield return StartCoroutine(Phase_Cutscene1_ConferenceHall());

            // 3단계: 경비병 검문 → 안쪽 총성 → 뒤돌아봄 → 슬로우 모션 3명 제압 (실패 시 재도전)
            yield return StartCoroutine(Phase_GuardStandoffAndSlowMoAmbush());

            // 4단계: 독백("어디있냐.. 박진웅..") → 전투 파트 1
            yield return StartCoroutine(Phase_PostAmbushAndCombatPart1());

            // 5단계: 연출 2 (SCENE 03 회담은 끝났다) → 전투 파트 2 → 실장 무전
            yield return StartCoroutine(Phase_Cutscene2AndCombatPart2());

            // 6단계: 연출 3 (박진웅 헬기 탈출) → 전투 파트 3 (착륙 구역 확보 · 오른팔 중간보스)
            yield return StartCoroutine(Phase_Cutscene3AndCombatPart3());

            // 7단계: 아군 헬기 착륙 → [F] 탑승 → 연출 4 (대화 + 최초 스폰 방향 하늘 비행)
            yield return StartCoroutine(Phase_AllyHeliBoardingAndFlyaway());
        }

        private void DisableInitialScenePreviewCameras()
        {
            // Ch_4.unity에 미리 놓여 있던 배경 프리뷰 카메라를 꺼서 플레이어 카메라와 충돌하지 않게 한다.
            var cams = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            foreach (var cam in cams)
            {
                if (cam == null || cam == cutscenePlayer.cutsceneCamera) continue;
                if (playerInstance != null && cam.transform.IsChildOf(playerInstance.transform)) continue;
                cam.enabled = false;
                var listener = cam.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;
            }
        }

        private void SpawnAndBindPlayer()
        {
            Vector3 spawnPos = playerSpawnPoint != null ? playerSpawnPoint.position : transform.position;
            Quaternion spawnRot = playerSpawnPoint != null ? playerSpawnPoint.rotation : transform.rotation;
            initialPlayerSpawnPos = spawnPos;

            if (playerPrefab != null)
            {
                bool hasController = playerPrefab.GetComponent<CharacterController>() != null;
                bool hasRagdollWithoutCombat = playerPrefab.GetComponentInChildren<PlayerRagdoll>(true) != null
                                               && playerPrefab.GetComponent<PlayerCombat>() == null;

                if (hasController && !hasRagdollWithoutCombat)
                {
                    playerInstance = Instantiate(playerPrefab, spawnPos, spawnRot);
                    playerInstance.name = "Ch4_Player";
                }
                else
                {
                    // DeliveryPlayer.prefab처럼 아바타/래그돌 전용 프리팹이 연결된 경우:
                    // CharacterController + Main Camera 루트를 만들고, 비활성 홀더에서 안전하게 인스턴스화해
                    // PlayerRagdoll.Awake()의 PlayerCombat 누락 오류를 원천 차단한다.
                    playerInstance = CreateBasePlayerRoot(spawnPos, spawnRot, "Ch4_Player");

                    var inactiveHolder = new GameObject("Ch4_TempInactiveHolder");
                    inactiveHolder.SetActive(false);
                    var visual = Instantiate(playerPrefab, inactiveHolder.transform);
                    visual.name = "Ch4_PlayerAvatarVisual";

                    foreach (var rag in visual.GetComponentsInChildren<PlayerRagdoll>(true)) DestroyImmediate(rag);
                    foreach (var av in visual.GetComponentsInChildren<PlayerAvatar>(true)) DestroyImmediate(av);
                    foreach (var rb in visual.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
                    foreach (var col in visual.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);

                    // 1인칭 시야를 가리지 않고 그림자만 남기도록 처리
                    foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
                    {
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    }

                    visual.transform.SetParent(playerInstance.transform, false);
                    visual.transform.localPosition = Vector3.zero;
                    visual.transform.localRotation = Quaternion.identity;
                    Destroy(inactiveHolder);
                }
            }
            else
            {
                playerInstance = CreateBasePlayerRoot(spawnPos, spawnRot, "Ch4_Player_Fallback");
            }

            // 캐릭터 컨트롤러 중심 오프셋 때문에 발이 바닥 아래로 파묻히지 않도록 보정
            var cc = playerInstance.GetComponent<CharacterController>();
            if (cc != null)
            {
                float footLift = Mathf.Max(0f, cc.height * 0.5f - cc.center.y) + 0.05f;
                cc.enabled = false;
                playerInstance.transform.position = spawnPos + Vector3.up * footLift;
                cc.enabled = true;
            }

            playerMotor = playerInstance.GetComponent<Ch4PlayerMotor>() ?? playerInstance.AddComponent<Ch4PlayerMotor>();
            playerVitality = playerInstance.GetComponent<Ch4PlayerVitality>() ?? playerInstance.AddComponent<Ch4PlayerVitality>();
            playerWeapon = playerInstance.GetComponent<Ch4PlayerWeaponController>() ?? playerInstance.AddComponent<Ch4PlayerWeaponController>();

            playerVitality.OnPlayerDied += HandlePlayerDied;
            UnifySceneTextsToJuaFont(playerInstance);
            hud.BindSystems(playerMotor, playerVitality, playerWeapon, cutscenePlayer);
        }

        private static void UnifySceneTextsToJuaFont(GameObject root)
        {
            if (root == null) return;
            Font jua = Ch4SharedAssets.UIFont;
            if (jua == null) return;
            foreach (var txt in root.GetComponentsInChildren<Text>(true))
            {
                if (txt != null)
                {
                    txt.font = jua;
                    txt.fontStyle = FontStyle.Normal;
                }
            }
        }

        private static GameObject CreateBasePlayerRoot(Vector3 spawnPos, Quaternion spawnRot, string name)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(spawnPos, spawnRot);

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.56f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();

            return root;
        }

        private IEnumerator Phase_ApproachEntrance()
        {
            CurrentPhase = Ch4MissionPhase.ApproachEntrance;
            hud.SetObjective("CHAPTER 4 · 야마자키 회담장", "회담장 입구로 이동하세요.");
            if (entranceDestinationPoint != null)
            {
                hud.SetWaypoint(entranceDestinationPoint, "회담장 입구", Vector3.up * 2.1f);
            }

            while (entranceDestinationPoint != null)
            {
                if (ConsumePhaseSkipRequest())
                {
                    TeleportPlayerToAnchor(entranceDestinationPoint);
                    hud.ShowCenterBanner("입구 이동 스킵 → 회담장 연출 시작", 1.5f);
                    break;
                }

                if (Time.timeScale > 0f)
                {
                    Vector3 delta = playerInstance.transform.position - entranceDestinationPoint.position;
                    delta.y = 0f;
                    if (delta.magnitude <= entranceTriggerRadius)
                    {
                        break;
                    }
                }
                yield return null;
            }

            hud.ClearWaypoint();
        }

        private IEnumerator Phase_Cutscene1_ConferenceHall()
        {
            CurrentPhase = Ch4MissionPhase.Cutscene1_Hall;
            playerMotor.SetControlLocked(true);
            playerWeapon.WeaponsLocked = true;
            playerVitality.Invulnerable = true;

            yield return StartCoroutine(cutscenePlayer.FadeOut(0.75f));

            PrepareScene02Actors();
            if (scene02CameraAnchor != null)
            {
                cutscenePlayer.ActivateCutsceneCamera(playerMotor.PlayerCamera, scene02CameraAnchor.position, scene02CameraAnchor.rotation, 48f);
            }
            else if (yamazakiBossActor != null && parkJinwoongActor != null)
            {
                Vector3 mid = (yamazakiBossActor.transform.position + parkJinwoongActor.transform.position) * 0.5f;
                Vector3 camPos = mid + Vector3.Cross(Vector3.up, (parkJinwoongActor.transform.position - yamazakiBossActor.transform.position).normalized) * 4.2f + Vector3.up * 1.7f;
                cutscenePlayer.ActivateCutsceneCamera(playerMotor.PlayerCamera, camPos, Quaternion.LookRotation((mid + Vector3.up * 1.2f) - camPos), 48f);
            }

            cutscenePlayer.SetLetterbox(true, true);
            yield return StartCoroutine(cutscenePlayer.FadeIn(0.75f));

            yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(scene02Lines, HandleScene02Beat, keepLetterboxAfter: true));

            // 마지막 대사 종료 후 페이드 아웃 → 씬02 연출 부하/박진웅 정리 → 경비원 3명 정면 배치 → 페이드 인
            yield return StartCoroutine(cutscenePlayer.FadeOut(0.75f));

            // 두목을 쏜 연출용 부하는 연출 종료와 함께 회담장에서 퇴장(비활성화)
            if (scene02ShooterHenchman != null) scene02ShooterHenchman.SetActive(false);
            // 박진웅은 연출 2(SCENE 03) 진입 전까지 잠시 숨김 (쓰러진 두목은 바닥에 유지)
            if (parkJinwoongActor != null) parkJinwoongActor.SetActive(false);

            cutscenePlayer.RestorePlayerCamera();
            FramePlayerInFrontOfEntranceGuards();
            yield return StartCoroutine(cutscenePlayer.FadeIn(0.65f));
        }

        private void PrepareScene02Actors()
        {
            yamazakiBossActor = ResolveSceneActor(yamazakiBossActor, yamazakiBossPrefab, scene02BossSeatPoint, "Scene02_YamazakiBoss");
            parkJinwoongActor = ResolveSceneActor(parkJinwoongActor, parkJinwoongPrefab, scene02ParkSeatPoint, "Scene02_ParkJinwoong");
            scene02ShooterHenchman = ResolveSceneActor(scene02ShooterHenchman, henchmanPrefab, scene02ShooterPoint, "Scene02_HenchmanShooter");

            var lib = Ch4WeaponPrefabLibrary.Instance;

            if (yamazakiBossActor != null)
            {
                bossRig = yamazakiBossActor.GetComponent<Ch4EnemyPoseAndRig>() ?? yamazakiBossActor.AddComponent<Ch4EnemyPoseAndRig>();
                bossRig.InitializeRig();
                if (parkJinwoongActor != null) FaceActor(yamazakiBossActor.transform, parkJinwoongActor.transform.position);
            }

            if (parkJinwoongActor != null)
            {
                parkRig = parkJinwoongActor.GetComponent<Ch4EnemyPoseAndRig>() ?? parkJinwoongActor.AddComponent<Ch4EnemyPoseAndRig>();
                parkRig.InitializeRig();
                if (yamazakiBossActor != null) FaceActor(parkJinwoongActor.transform, yamazakiBossActor.transform.position);
                if (lib != null && parkRig.WeaponTransform == null)
                {
                    var gun = lib.InstantiateEnemyWeapon(Ch4EnemyWeaponType.Pistol, null, parkJinwoongActor.transform, out parkWeaponMuzzle, out var leftGrip, out var cfg);
                    parkRig.ActiveWeaponType = Ch4EnemyWeaponType.Pistol;
                    parkRig.WeaponTransform = gun.transform;
                    parkRig.LeftHandGripTransform = leftGrip;
                    parkRig.WeaponConfig = cfg;
                }
                // 회담 초반 대화 중에는 총을 꺼내지 않고 자연스럽게 대화하다가, 사살 순간에 한손으로 권총을 뽑아 겨눈다.
                parkRig.OneHandedPistolAim = true;
                parkRig.IsAiming = false;
                parkRig.WeaponVisible = false;
            }

            if (scene02ShooterHenchman != null)
            {
                shooterRig = scene02ShooterHenchman.GetComponent<Ch4EnemyPoseAndRig>() ?? scene02ShooterHenchman.AddComponent<Ch4EnemyPoseAndRig>();
                shooterRig.InitializeRig();
                if (yamazakiBossActor != null) FaceActor(scene02ShooterHenchman.transform, yamazakiBossActor.transform.position);
                if (lib != null && shooterRig.WeaponTransform == null)
                {
                    var rifle = lib.InstantiateEnemyWeapon(Ch4EnemyWeaponType.Rifle, null, scene02ShooterHenchman.transform, out shooterWeaponMuzzle, out var leftGrip, out var cfg);
                    shooterRig.ActiveWeaponType = Ch4EnemyWeaponType.Rifle;
                    shooterRig.WeaponTransform = rifle.transform;
                    shooterRig.LeftHandGripTransform = leftGrip;
                    shooterRig.WeaponConfig = cfg;
                    shooterRig.IsAiming = false;
                }
            }

            // 야마자키파 두목 양옆에 호위 부하 2명 배치 (박진웅 부하의 선제 발포 대상)
            PrepareScene02YamazakiFlankGuards(lib);
        }

        private void PrepareScene02YamazakiFlankGuards(Ch4WeaponPrefabLibrary lib)
        {
            if (yamazakiBossActor == null) return;

            Vector3 bossPos = yamazakiBossActor.transform.position;
            Vector3 bossFwd = yamazakiBossActor.transform.forward;
            bossFwd.y = 0f;
            if (bossFwd.sqrMagnitude < 0.01f) bossFwd = Vector3.forward;
            bossFwd.Normalize();
            Vector3 bossRight = Vector3.Cross(Vector3.up, bossFwd).normalized;

            Vector3 leftPos = scene02YamazakiGuardLeftPoint != null
                ? scene02YamazakiGuardLeftPoint.position
                : SnapToFloorBelowWaist(bossPos - bossRight * 1.08f - bossFwd * 0.24f, bossPos.y);
            Vector3 rightPos = scene02YamazakiGuardRightPoint != null
                ? scene02YamazakiGuardRightPoint.position
                : SnapToFloorBelowWaist(bossPos + bossRight * 1.08f - bossFwd * 0.24f, bossPos.y);

            GameObject guardFallback = yamazakiGuardPrefab != null
                ? yamazakiGuardPrefab
                : (yamazakiBossPrefab != null ? yamazakiBossPrefab : henchmanPrefab);

            Quaternion faceParkRot = parkJinwoongActor != null
                ? Quaternion.LookRotation(new Vector3(parkJinwoongActor.transform.position.x - bossPos.x, 0f, parkJinwoongActor.transform.position.z - bossPos.z).normalized, Vector3.up)
                : yamazakiBossActor.transform.rotation;

            scene02YamazakiGuardLeft = ResolveSceneActorAtPose(scene02YamazakiGuardLeft, guardFallback, leftPos, faceParkRot, "Scene02_YamazakiGuard_Left");
            scene02YamazakiGuardRight = ResolveSceneActorAtPose(scene02YamazakiGuardRight, guardFallback, rightPos, faceParkRot, "Scene02_YamazakiGuard_Right");

            yamazakiGuardLeftRig = SetupScene02YamazakiGuardRig(scene02YamazakiGuardLeft, lib);
            yamazakiGuardRightRig = SetupScene02YamazakiGuardRig(scene02YamazakiGuardRight, lib);
        }

        private Ch4EnemyPoseAndRig SetupScene02YamazakiGuardRig(GameObject guardGo, Ch4WeaponPrefabLibrary lib)
        {
            if (guardGo == null) return null;
            if (parkJinwoongActor != null) FaceActor(guardGo.transform, parkJinwoongActor.transform.position);

            var rig = guardGo.GetComponent<Ch4EnemyPoseAndRig>() ?? guardGo.AddComponent<Ch4EnemyPoseAndRig>();
            rig.InitializeRig();
            if (lib != null && rig.WeaponTransform == null)
            {
                var gun = lib.InstantiateEnemyWeapon(Ch4EnemyWeaponType.Pistol, null, guardGo.transform, out _, out var leftGrip, out var cfg);
                rig.ActiveWeaponType = Ch4EnemyWeaponType.Pistol;
                rig.WeaponTransform = gun.transform;
                rig.LeftHandGripTransform = leftGrip;
                rig.WeaponConfig = cfg;
            }
            rig.IsAiming = false;
            rig.WeaponVisible = true;
            return rig;
        }

        private static GameObject ResolveSceneActorAtPose(GameObject actorSlot, GameObject fallbackPrefab, Vector3 pos, Quaternion rot, string spawnedName)
        {
            if (actorSlot != null)
            {
                bool isPrefabAsset = !actorSlot.scene.IsValid() || string.IsNullOrEmpty(actorSlot.scene.name);
#if UNITY_EDITOR
                isPrefabAsset |= UnityEditor.PrefabUtility.IsPartOfPrefabAsset(actorSlot);
#endif
                if (isPrefabAsset)
                {
                    var clone = Instantiate(actorSlot, pos, rot);
                    clone.name = spawnedName;
                    return clone;
                }

                actorSlot.SetActive(true);
                actorSlot.transform.SetPositionAndRotation(pos, rot);
                return actorSlot;
            }

            if (fallbackPrefab != null)
            {
                var clone = Instantiate(fallbackPrefab, pos, rot);
                clone.name = spawnedName;
                return clone;
            }

            return null;
        }

        private static Vector3 SnapToFloorBelowWaist(Vector3 pos, float fallbackY)
        {
            Vector3 origin = new Vector3(pos.x, fallbackY + 0.95f, pos.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            return new Vector3(pos.x, fallbackY, pos.z);
        }

        private static GameObject ResolveSceneActor(GameObject actorSlot, GameObject fallbackPrefab, Transform seatPoint, string spawnedName)
        {
            Vector3 pos = seatPoint != null ? seatPoint.position : Vector3.zero;
            Quaternion rot = seatPoint != null ? seatPoint.rotation : Quaternion.identity;

            if (actorSlot != null)
            {
                bool isPrefabAsset = !actorSlot.scene.IsValid() || string.IsNullOrEmpty(actorSlot.scene.name);
#if UNITY_EDITOR
                isPrefabAsset |= UnityEditor.PrefabUtility.IsPartOfPrefabAsset(actorSlot);
#endif
                // 프로젝트 창의 프리팹 에셋이 Actor 슬롯에 직접 할당된 경우 원본을 건드리지 않고 안전하게 복제 스폰한다.
                if (isPrefabAsset)
                {
                    var clone = Instantiate(actorSlot, pos, rot);
                    clone.name = spawnedName;
                    return clone;
                }

                // 씬(Hierarchy)에 실제 배치된 오브젝트인 경우 활성화 및 위치 배치
                actorSlot.SetActive(true);
                if (seatPoint != null) actorSlot.transform.SetPositionAndRotation(pos, rot);
                return actorSlot;
            }

            // Actor 슬롯이 비어 있으면 기본 프리팹을 자동 스폰
            if (fallbackPrefab != null)
            {
                var clone = Instantiate(fallbackPrefab, pos, rot);
                clone.name = spawnedName;
                return clone;
            }

            return null;
        }

        private void HandleScene02Beat(string beatTag, bool skipping)
        {
            Vector3 bossTargetPos = yamazakiBossActor != null
                ? yamazakiBossActor.transform.position + Vector3.up * 1.25f
                : transform.position + Vector3.up * 1.25f;

            switch (beatTag)
            {
                case "Scene02_Signal":
                    // 1) 박진웅이 부하에게 준비된 신호를 보냄
                    if (parkRig != null) parkRig.SignalWeight = 1f;
                    break;

                case "Scene02_HenchmanShot":
                    // 2) 박진웅 부하의 선제 발포: 야마자키파 두목 양옆 부하 2명을 먼저 사살 (래그돌 쓰러짐)
                    if (parkRig != null) parkRig.SignalWeight = 0f;
                    if (scene02ActionCameraAnchor != null && !skipping)
                    {
                        cutscenePlayer.MoveCutsceneCamera(scene02ActionCameraAnchor.position, scene02ActionCameraAnchor.rotation, 46f);
                    }
                    if (skipping)
                    {
                        CollapseScene02GuardImmediate(scene02YamazakiGuardLeft, yamazakiGuardLeftRig);
                        CollapseScene02GuardImmediate(scene02YamazakiGuardRight, yamazakiGuardRightRig);
                    }
                    else
                    {
                        StartCoroutine(Scene02HenchmanBurstRoutine(bossTargetPos));
                    }
                    break;

                case "Scene02_ParkKillsBoss":
                    // 3) 이전 컷을 빨리 넘긴 경우를 대비해 양옆 호위 부하도 확실히 쓰러트림
                    CollapseScene02GuardImmediate(scene02YamazakiGuardLeft, yamazakiGuardLeftRig);
                    CollapseScene02GuardImmediate(scene02YamazakiGuardRight, yamazakiGuardRightRig);

                    // 박진웅이 한손으로 권총을 겨누고 야마자키파 두목을 직접 사살 (래그돌 쓰러짐)
                    if (parkJinwoongActor != null)
                    {
                        FaceActor(parkJinwoongActor.transform, bossTargetPos);
                    }
                    if (parkRig != null)
                    {
                        parkRig.SignalWeight = 0f;
                        parkRig.OneHandedPistolAim = true;
                        parkRig.WeaponVisible = true;
                        parkRig.IsAiming = true;
                        parkRig.AimWorldPoint = bossTargetPos;
                    }
                    if (skipping)
                    {
                        if (bossRig != null && !bossRig.IsDead)
                        {
                            Vector3 dir = parkJinwoongActor != null ? (bossTargetPos - parkJinwoongActor.transform.position).normalized : Vector3.back;
                            bossRig.TriggerDeathCollapse(dir, 5.5f);
                        }
                    }
                    else
                    {
                        StartCoroutine(Scene02ParkKillsBossRoutine(bossTargetPos));
                    }
                    break;
            }
        }

        private void CollapseScene02GuardImmediate(GameObject guardGo, Ch4EnemyPoseAndRig guardRig)
        {
            if (guardGo == null || guardRig == null || guardRig.IsDead) return;
            Vector3 fromPos = scene02ShooterHenchman != null
                ? scene02ShooterHenchman.transform.position
                : (parkJinwoongActor != null ? parkJinwoongActor.transform.position : guardGo.transform.position - guardGo.transform.forward);
            Vector3 dir = guardGo.transform.position - fromPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = -guardGo.transform.forward;
            guardRig.TriggerDeathCollapse(dir.normalized, 5.5f);
        }

        private IEnumerator Scene02ParkKillsBossRoutine(Vector3 bossTargetPos)
        {
            // 한손 권총 사격 자세가 완전히 뻗어 보인 뒤 격발한다.
            yield return new WaitForSecondsRealtime(0.24f);

            if (parkJinwoongActor != null) FaceActor(parkJinwoongActor.transform, bossTargetPos);
            if (parkRig != null)
            {
                parkRig.OneHandedPistolAim = true;
                parkRig.WeaponVisible = true;
                parkRig.IsAiming = true;
                parkRig.AimWorldPoint = bossTargetPos;
                parkRig.AddRecoilKick(1.1f);
            }

            Vector3 start = parkWeaponMuzzle != null
                ? parkWeaponMuzzle.position
                : (parkJinwoongActor != null ? parkJinwoongActor.transform.position + Vector3.up * 1.38f : bossTargetPos - Vector3.forward * 2f);
            GunshotSound.Play(parkJinwoongActor != null ? parkJinwoongActor : gameObject, false);
            Ch4BulletTracer.SpawnPistol(start, bossTargetPos, true);
            if (parkRig != null && parkRig.WeaponTransform != null && parkWeaponMuzzle != null)
            {
                GunShotFeedback.Fire(parkRig.WeaponTransform, parkWeaponMuzzle.localPosition, null);
            }
            cutscenePlayer.ShakeCutsceneCamera(1.4f, 0.35f);

            if (bossRig != null && !bossRig.IsDead)
            {
                Vector3 dir = parkJinwoongActor != null ? (bossTargetPos - parkJinwoongActor.transform.position).normalized : Vector3.back;
                bossRig.TriggerDeathCollapse(dir, 5.5f);
            }
        }

        private IEnumerator Scene02HenchmanBurstRoutine(Vector3 fallbackBossTargetPos)
        {
            var targets = new List<(GameObject actor, Ch4EnemyPoseAndRig rig)>();
            if (scene02YamazakiGuardLeft != null && yamazakiGuardLeftRig != null)
                targets.Add((scene02YamazakiGuardLeft, yamazakiGuardLeftRig));
            if (scene02YamazakiGuardRight != null && yamazakiGuardRightRig != null)
                targets.Add((scene02YamazakiGuardRight, yamazakiGuardRightRig));

            // 조준 자세가 정렬되도록 짧게 대기
            yield return new WaitForSecondsRealtime(0.16f);

            if (targets.Count == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    FireScene02ShooterRound(fallbackBossTargetPos);
                    yield return new WaitForSecondsRealtime(0.14f);
                }
                yield break;
            }

            for (int t = 0; t < targets.Count; t++)
            {
                var entry = targets[t];
                if (entry.actor == null) continue;
                Vector3 aimPos = entry.actor.transform.position + Vector3.up * 1.25f;

                for (int s = 0; s < 2; s++)
                {
                    if (scene02ShooterHenchman == null || !scene02ShooterHenchman.activeInHierarchy) yield break;
                    FireScene02ShooterRound(aimPos);
                    if (s == 1 && entry.rig != null && !entry.rig.IsDead)
                    {
                        CollapseScene02GuardImmediate(entry.actor, entry.rig);
                    }
                    yield return new WaitForSecondsRealtime(0.13f);
                }

                yield return new WaitForSecondsRealtime(0.10f);
            }
        }

        private void FireScene02ShooterRound(Vector3 targetPos)
        {
            if (scene02ShooterHenchman == null || !scene02ShooterHenchman.activeInHierarchy) return;
            FaceActor(scene02ShooterHenchman.transform, targetPos);
            if (shooterRig != null)
            {
                shooterRig.IsAiming = true;
                shooterRig.AimWorldPoint = targetPos;
            }

            Vector3 origin = shooterWeaponMuzzle != null
                ? shooterWeaponMuzzle.position
                : scene02ShooterHenchman.transform.position + scene02ShooterHenchman.transform.forward * 0.7f + Vector3.up * 1.35f;
            Vector3 end = targetPos + Random.insideUnitSphere * 0.22f;

            GunshotSound.Play(scene02ShooterHenchman, false);
            Ch4BulletTracer.SpawnGatling(origin, end, true);
            if (shooterRig != null)
            {
                if (shooterRig.WeaponTransform != null && shooterWeaponMuzzle != null)
                {
                    GunShotFeedback.Fire(shooterRig.WeaponTransform, shooterWeaponMuzzle.localPosition, null);
                }
                shooterRig.AddRecoilKick(0.85f);
            }
            cutscenePlayer.ShakeCutsceneCamera(0.75f, 0.2f);
        }

        private List<Ch4EnemyUnit> EnsureEntranceGuardsReady(bool spawnIfMissing)
        {
            var guards = coordinator.GetUnitsInPart(Ch4CombatPart.EntranceGuard);
            if (guards.Count > 0) return guards;

            // 입구 근처(16m 이내)에 배치했지만 CombatPart를 EntranceGuard로 바꾸지 않은 적 3명이 있으면 자동 인식
            Vector3 refPos = entranceDestinationPoint != null ? entranceDestinationPoint.position : transform.position;
            var allSceneUnits = FindObjectsByType<Ch4EnemyUnit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var nearby = new List<Ch4EnemyUnit>();
            foreach (var u in allSceneUnits)
            {
                if (u == null) continue;
                // 2차·3차 전투 전용으로 지정된 적은 절대 입구 경비로 자동 편입하지 않는다.
                if (u.combatPart == Ch4CombatPart.Part2 || u.combatPart == Ch4CombatPart.Part3) continue;
                float d = Vector3.Distance(new Vector3(u.transform.position.x, 0f, u.transform.position.z), new Vector3(refPos.x, 0f, refPos.z));
                if (d <= 16f) nearby.Add(u);
            }
            nearby.Sort((a, b) => Vector3.Distance(a.transform.position, refPos).CompareTo(Vector3.Distance(b.transform.position, refPos)));

            int promoteCount = Mathf.Min(3, nearby.Count);
            for (int i = 0; i < promoteCount; i++)
            {
                nearby[i].combatPart = Ch4CombatPart.EntranceGuard;
                coordinator.RegisterUnit(nearby[i]);
            }

            guards = coordinator.GetUnitsInPart(Ch4CombatPart.EntranceGuard);
            if (guards.Count > 0 || !spawnIfMissing) return guards;

            // 씬에 입구 경비원이 아예 없다면 입구 목적지 앞에 3명을 자동 스폰해 슬로우 모션 연출이 절대 생략되지 않게 보장
            Vector3 hallDir = GetConferenceHallDirectionPoint() - refPos;
            hallDir.y = 0f;
            if (hallDir.sqrMagnitude < 0.01f) hallDir = entranceDestinationPoint != null ? entranceDestinationPoint.forward : Vector3.forward;
            hallDir.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, hallDir).normalized;

            Vector3[] offsets = { -right * 1.85f, hallDir * 0.45f, right * 1.85f };
            GameObject guardPrefab = henchmanPrefab != null ? henchmanPrefab : yamazakiBossPrefab;

            for (int i = 0; i < 3; i++)
            {
                Vector3 pos = SnapToGround(refPos + offsets[i]);
                GameObject go;
                if (guardPrefab != null)
                {
                    go = Instantiate(guardPrefab, pos, Quaternion.LookRotation(-hallDir, Vector3.up));
                }
                else
                {
                    go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    go.transform.SetPositionAndRotation(pos + Vector3.up * 0.9f, Quaternion.LookRotation(-hallDir, Vector3.up));
                }
                go.name = "Ch4_EntranceGuard_" + (i + 1);
                var unit = go.GetComponent<Ch4EnemyUnit>() ?? go.AddComponent<Ch4EnemyUnit>();
                unit.combatPart = Ch4CombatPart.EntranceGuard;
                unit.weaponType = i == 1 ? Ch4EnemyWeaponType.Rifle : Ch4EnemyWeaponType.Pistol;
                coordinator.RegisterUnit(unit);
            }

            return coordinator.GetUnitsInPart(Ch4CombatPart.EntranceGuard);
        }

        private Vector3 GetConferenceHallDirectionPoint()
        {
            if (conferenceHallDirectionPoint != null) return conferenceHallDirectionPoint.position;
            if (scene02BossSeatPoint != null) return scene02BossSeatPoint.position;
            if (entranceDestinationPoint != null) return entranceDestinationPoint.position + entranceDestinationPoint.forward * 20f;
            return playerInstance.transform.position + playerInstance.transform.forward * 25f;
        }

        private Vector3 SnapToGround(Vector3 pos)
        {
            if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            return pos;
        }

        private void FramePlayerInFrontOfEntranceGuards()
        {
            var guards = EnsureEntranceGuardsReady(spawnIfMissing: true);
            if (guards.Count == 0) return;

            Vector3 guardsCenter = Vector3.zero;
            foreach (var g in guards)
            {
                g.gameObject.SetActive(true);
                guardsCenter += g.transform.position;
            }
            guardsCenter /= guards.Count;

            // 회담장 안쪽 방향의 반대편(입구 바깥 정면)에서 경비원 3명을 한눈에 바라보도록 플레이어 위치와 시선을 정렬한다.
            Vector3 hallPoint = GetConferenceHallDirectionPoint();
            Vector3 awayFromHall = guardsCenter - hallPoint;
            awayFromHall.y = 0f;
            if (awayFromHall.sqrMagnitude < 0.01f)
            {
                awayFromHall = playerInstance.transform.position - guardsCenter;
                awayFromHall.y = 0f;
            }
            if (awayFromHall.sqrMagnitude < 0.01f) awayFromHall = -Vector3.forward;
            awayFromHall.Normalize();

            Vector3 desiredStand = SnapToGround(guardsCenter + awayFromHall * 4.8f);
            var cc = playerInstance.GetComponent<CharacterController>();
            float footLift = cc != null ? Mathf.Max(0f, cc.height * 0.5f - cc.center.y) + 0.05f : 0.05f;

            Quaternion lookAtGuards = Quaternion.LookRotation(-awayFromHall, Vector3.up);
            playerMotor.TeleportAndLook(desiredStand + Vector3.up * footLift, lookAtGuards, 0f);
            playerMotor.LookAtWorldPoint(guardsCenter + Vector3.up * 1.45f);

            foreach (var g in guards)
            {
                g.SetEntranceGuardStandoff(playerInstance.transform.position);
            }
        }

        private IEnumerator Phase_GuardStandoffAndSlowMoAmbush()
        {
            CurrentPhase = Ch4MissionPhase.GuardStandoff;
            var guards = EnsureEntranceGuardsReady(spawnIfMissing: true);

            // 경비원 3명이 시야 정면에 뚜렷하게 보이는 상태에서 검문 대사 출력
            if (guards.Count > 0)
            {
                Vector3 center = Vector3.zero;
                foreach (var g in guards)
                {
                    g.gameObject.SetActive(true);
                    g.SetEntranceGuardStandoff(playerInstance.transform.position);
                    center += g.transform.position;
                }
                center /= guards.Count;
                playerMotor.LookAtWorldPoint(center + Vector3.up * 1.45f);
            }

            // 레터박스 유지 상태에서 경비병 검문 대사
            yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(entranceGuardLines, null, keepLetterboxAfter: true));

            // 회담장 안쪽에서 총성이 울림과 동시에 경비원 3명이 회담장 쪽으로 뒤돌아보며 당황!
            Vector3 hallDirPoint = GetConferenceHallDirectionPoint();
            AudioClip shotClip = SuppliedAudio.Current != null && SuppliedAudio.Current.gunshot != null
                ? SuppliedAudio.Current.gunshot
                : Ch4SharedAssets.SniperCrackClip;

            // 첫 총성과 동시에 경비원 3명 일제히 뒤돌아봄 시작
            Ch4SharedAssets.PlayOneShotAt(shotClip, hallDirPoint, 1.0f, 0.92f, false);
            playerMotor.AddHitPunch(0.75f);
            foreach (var g in guards)
            {
                g.TriggerStartledTurn(hallDirPoint);
            }

            // 연속 총성 2발이 울리는 동안 경비원들이 돌아서는 연출 (약 0.36초)
            yield return new WaitForSecondsRealtime(0.14f);
            Ch4SharedAssets.PlayOneShotAt(shotClip, hallDirPoint, 0.95f, 1.02f, false);
            playerMotor.AddHitPunch(0.55f);
            yield return new WaitForSecondsRealtime(0.14f);
            Ch4SharedAssets.PlayOneShotAt(shotClip, hallDirPoint, 0.9f, 0.88f, false);
            yield return new WaitForSecondsRealtime(0.22f);

            // 슬로우 모션 3명 제압 시퀀스 (실패 시 자동 재도전 루프)
            CurrentPhase = Ch4MissionPhase.SlowMoAmbush;
            cutscenePlayer.EndCutsceneOverlay();
            hud.SetObjective("회담장 입구 · 기습 기회", "지금이다! 뒤돌아선 경비원 3명을 모두 제압하세요!");

            if (guards.Count == 0)
            {
                yield break;
            }

            float effectiveSlowMoSeconds = Mathf.Max(slowMoRealSeconds, 6.0f);
            int attempt = 0;
            while (true)
            {
                // 첫 시도에는 이미 뒤돌아 당황한 경비원을 그대로 제압 대상으로 전환하고,
                // 재도전 시에는 초기 위치에서 곧바로 뒤돌아선 당황 상태로 리셋한다.
                Vector3 guardCenter = Vector3.zero;
                foreach (var g in guards)
                {
                    g.gameObject.SetActive(true);
                    if (attempt > 0)
                    {
                        g.ResetUnitToInitialState();
                        g.SnapStartledTowardHall(hallDirPoint);
                    }
                    g.SetAmbushVulnerable(true);
                    guardCenter += g.transform.position;
                }
                guardCenter /= guards.Count;
                attempt++;

                playerWeapon.ResetWeaponStateForRetry();
                playerWeapon.ForceDrawWeapon();
                playerWeapon.WeaponsLocked = false;
                playerWeapon.AllowUnscaledSlowMoFire = true;
                playerMotor.SetControlLocked(false);
                playerMotor.SetMovementLocked(true); // 슬로우 모션 조준에 집중 (시점·사격 자유)
                playerMotor.LookAtWorldPoint(guardCenter + Vector3.up * 1.4f);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;

                Time.timeScale = slowMoTimeScale;
                Time.fixedDeltaTime = 0.02f * Time.timeScale;

                float remaining = effectiveSlowMoSeconds;
                bool allEliminated = false;

                while (remaining > 0f)
                {
                    if (ConsumePhaseSkipRequest())
                    {
                        coordinator.ForceEliminatePart(Ch4CombatPart.EntranceGuard, false);
                        hud.ShowCenterBanner("경비원 3명 제압 스킵", 1.4f);
                        allEliminated = true;
                        break;
                    }

                    int alive = coordinator.GetAliveCount(Ch4CombatPart.EntranceGuard, false);
                    hud.SetSlowMoAmbushUI(true, remaining / effectiveSlowMoSeconds, alive, guards.Count, guards);

                    if (alive <= 0)
                    {
                        allEliminated = true;
                        break;
                    }

                    remaining -= Time.unscaledDeltaTime;
                    yield return null;
                }

                // 슬로우 모션 종료
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
                playerWeapon.SyncAfterSlowMo();
                playerMotor.SetMovementLocked(false);
                hud.SetSlowMoAmbushUI(false, 0f, 0, guards.Count, null);
                foreach (var g in guards)
                {
                    if (g != null && g.IsAlive) g.SetAmbushVulnerable(false);
                }

                if (allEliminated)
                {
                    // 3명 제압 완료 직후 짧은 여운 뒤 다음 독백으로 연결
                    yield return new WaitForSecondsRealtime(0.45f);
                    break;
                }

                // 세 명을 다 잡지 못했다면 재도전 안내 후 슬로우 모션 재시작!
                playerMotor.SetControlLocked(true);
                playerWeapon.WeaponsLocked = true;
                hud.ShowCenterBanner("경비원 3명을 모두 제압하지 못했습니다! 다시 시도합니다...", 1.8f);
                yield return StartCoroutine(cutscenePlayer.FadeOut(0.45f));
                yield return new WaitForSecondsRealtime(0.4f);
                yield return StartCoroutine(cutscenePlayer.FadeIn(0.4f));
            }
        }

        private IEnumerator Phase_PostAmbushAndCombatPart1()
        {
            // 독백: "어디있냐.. 박진웅.." (레터박스 + F/Space 준수)
            CurrentPhase = Ch4MissionPhase.PostAmbushMonologue;
            playerMotor.SetControlLocked(true);
            playerWeapon.WeaponsLocked = true;

            yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(postAmbushMonologueLines, null, keepLetterboxAfter: false));

            // 전투 파트 1 시작
            CurrentPhase = Ch4MissionPhase.CombatPart1;
            playerVitality.Invulnerable = false;
            playerVitality.ResetFullHealth();
            playerMotor.SetControlLocked(false);
            playerWeapon.WeaponsLocked = false;

            coordinator.ActivatePart(Ch4CombatPart.Part1);
            int part1Total = Mathf.Max(1, coordinator.GetUnitsInPart(Ch4CombatPart.Part1).Count);

            while (true)
            {
                if (ConsumePhaseSkipRequest())
                {
                    coordinator.ForceEliminatePart(Ch4CombatPart.Part1, false);
                    Transform cp2 = part2Checkpoint != null
                        ? part2Checkpoint
                        : (scene03EntryTriggerPoint != null ? scene03EntryTriggerPoint : scene03PlayerStandPoint);
                    TeleportPlayerToAnchor(cp2);
                    hud.ShowCenterBanner("1차 전투 스킵 → 2차 체크포인트 이동 · 다음 연출 시작", 1.8f);
                    break;
                }

                int alive = coordinator.GetAliveCount(Ch4CombatPart.Part1, false);
                int eliminated = Mathf.Clamp(part1Total - alive, 0, part1Total);
                if (alive > 0)
                {
                    hud.SetObjective("전투 파트 1 · 회담장 진입", $"박진웅의 부하들을 제압하며 전진하세요. (남은 적: {alive}명)");
                    hud.SetCombatProgressBar(true, "전투 파트 1 · 적 섬멸 현황", eliminated, part1Total);
                    if (scene03EntryTriggerPoint != null) hud.SetWaypoint(scene03EntryTriggerPoint, "회담장 본회의장", Vector3.up * 2f);
                }
                else
                {
                    hud.SetObjective("회담장 진입", "본회의장 안으로 들어가 박진웅을 추격하세요.");
                    hud.SetCombatProgressBar(true, "전투 파트 1 완료 · 본회의장으로 진입하세요", part1Total, part1Total);
                    if (scene03EntryTriggerPoint == null) break;
                    hud.SetWaypoint(scene03EntryTriggerPoint, "본회의장 진입", Vector3.up * 2f);

                    Vector3 delta = playerInstance.transform.position - scene03EntryTriggerPoint.position;
                    delta.y = 0f;
                    if (delta.magnitude <= scene03TriggerRadius) break;
                }
                yield return null;
            }

            hud.SetCombatProgressBar(false, "", 0, 0);
            hud.ClearWaypoint();
        }

        private IEnumerator Phase_Cutscene2AndCombatPart2()
        {
            CurrentPhase = Ch4MissionPhase.Cutscene2_Confrontation;
            playerMotor.SetControlLocked(true);
            playerWeapon.WeaponsLocked = true;
            playerVitality.Invulnerable = true;

            yield return StartCoroutine(cutscenePlayer.FadeOut(0.65f));

            // 연출 2 동안 파트 2 적들은 보이지만 공격하지 않도록 대기 상태 고정
            coordinator.SetPartStandby(Ch4CombatPart.Part2, true);

            // 연출 2 액터 및 카메라 배치
            if (scene03PlayerStandPoint != null)
            {
                var cc = playerInstance.GetComponent<CharacterController>();
                float footLift = cc != null ? Mathf.Max(0f, cc.height * 0.5f - cc.center.y) + 0.05f : 0.05f;
                playerMotor.TeleportAndLook(scene03PlayerStandPoint.position + Vector3.up * footLift, scene03PlayerStandPoint.rotation);
            }
            if (parkJinwoongActor != null && scene03ParkStandPoint != null)
            {
                parkJinwoongActor.SetActive(true);
                parkJinwoongActor.transform.SetPositionAndRotation(scene03ParkStandPoint.position, scene03ParkStandPoint.rotation);
                FaceActor(parkJinwoongActor.transform, playerInstance.transform.position);
                if (parkRig != null)
                {
                    parkRig.OneHandedPistolAim = true;
                    parkRig.WeaponVisible = true;
                    parkRig.IsAiming = true;
                    parkRig.AimWorldPoint = playerInstance.transform.position + Vector3.up * 1.4f;
                }
            }

            if (scene03CameraAnchor != null)
            {
                cutscenePlayer.ActivateCutsceneCamera(playerMotor.PlayerCamera, scene03CameraAnchor.position, scene03CameraAnchor.rotation, 50f);
            }

            cutscenePlayer.SetLetterbox(true, true);
            yield return StartCoroutine(cutscenePlayer.FadeIn(0.65f));

            yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(scene03Lines, HandleScene03Beat, keepLetterboxAfter: false));

            cutscenePlayer.RestorePlayerCamera();

            // 전투 파트 2 시작
            CurrentPhase = Ch4MissionPhase.CombatPart2;
            playerVitality.Invulnerable = false;
            playerMotor.SetControlLocked(false);
            playerWeapon.WeaponsLocked = false;
            coordinator.ActivatePart(Ch4CombatPart.Part2);
            int part2Total = Mathf.Max(1, coordinator.GetUnitsInPart(Ch4CombatPart.Part2).Count);

            while (coordinator.GetAliveCount(Ch4CombatPart.Part2, false) > 0)
            {
                if (ConsumePhaseSkipRequest())
                {
                    coordinator.ForceEliminatePart(Ch4CombatPart.Part2, false);
                    hud.ShowCenterBanner("2차 전투 스킵 → 다음 구간 진행", 1.8f);
                    break;
                }

                int alive = coordinator.GetAliveCount(Ch4CombatPart.Part2, false);
                int eliminated = Mathf.Clamp(part2Total - alive, 0, part2Total);
                hud.SetObjective("전투 파트 2 · 본회의장 제압", $"본회의장의 잔류 병력을 모두 제압하세요. (남은 적: {alive}명)");
                hud.SetCombatProgressBar(true, "전투 파트 2 · 본회의장 적 섬멸 현황", eliminated, part2Total);
                yield return null;
            }

            hud.SetCombatProgressBar(false, "", 0, 0);

            // 전투 2 종료 지점: 실장 무전 대화 (레터박스 + F/Space)
            CurrentPhase = Ch4MissionPhase.PostPart2Radio;
            playerMotor.SetControlLocked(true);
            playerWeapon.WeaponsLocked = true;
            yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(postPart2RadioLines, null, keepLetterboxAfter: false));

            playerMotor.SetControlLocked(false);
            playerWeapon.WeaponsLocked = false;

            // 후방 통로 / 착륙 구역으로 이동
            if (scene04HelipadTriggerPoint != null)
            {
                hud.SetObjective("박진웅 추격", "후방 통로를 통해 외부 착륙 구역으로 이동하세요.");
                hud.SetWaypoint(scene04HelipadTriggerPoint, "후방 착륙 구역", Vector3.up * 2f);

                while (true)
                {
                    if (ConsumePhaseSkipRequest())
                    {
                        Transform cp3 = part3Checkpoint != null ? part3Checkpoint : scene04HelipadTriggerPoint;
                        TeleportPlayerToAnchor(cp3);
                        hud.ShowCenterBanner("착륙 구역 이동 스킵 → 3차 연출 시작", 1.6f);
                        break;
                    }

                    Vector3 delta = playerInstance.transform.position - scene04HelipadTriggerPoint.position;
                    delta.y = 0f;
                    if (delta.magnitude <= scene04TriggerRadius) break;
                    yield return null;
                }
                hud.ClearWaypoint();
            }
        }

        private void HandleScene03Beat(string beatTag, bool skipping)
        {
            if (beatTag == "Scene03_ParkRetreat" && parkJinwoongActor != null)
            {
                if (skipping)
                {
                    parkJinwoongActor.SetActive(false);
                }
                else
                {
                    StartCoroutine(ParkRetreatRoutine());
                }
            }
        }

        private IEnumerator ParkRetreatRoutine()
        {
            if (parkJinwoongActor == null) yield break;

            var path = new List<Vector3>();
            if (scene03ParkRetreatWaypoints != null)
            {
                for (int i = 0; i < scene03ParkRetreatWaypoints.Length; i++)
                {
                    if (scene03ParkRetreatWaypoints[i] != null) path.Add(scene03ParkRetreatWaypoints[i].position);
                }
            }

            Vector3 finalTarget = scene03ParkRetreatPoint != null
                ? scene03ParkRetreatPoint.position
                : parkJinwoongActor.transform.position - parkJinwoongActor.transform.forward * 10f;
            path.Add(finalTarget);

            Debug.Log($"[Ch4Scene03] 박진웅 퇴장 경로 시작: 현재={parkJinwoongActor.transform.position} → 최종목표={finalTarget} (앵커: {(scene03ParkRetreatPoint != null ? scene03ParkRetreatPoint.name : "미연결-자동후진")})");

            if (parkRig != null) parkRig.IsAiming = false;

            const float walkSpeed = 4.6f;
            for (int seg = 0; seg < path.Count && parkJinwoongActor != null; seg++)
            {
                Vector3 segStart = parkJinwoongActor.transform.position;
                Vector3 segEnd = path[seg];
                float dist = Vector3.Distance(segStart, segEnd);
                float segDur = Mathf.Clamp(dist / walkSpeed, 0.35f, 3.5f);
                FaceActor(parkJinwoongActor.transform, segEnd);

                float elapsed = 0f;
                while (elapsed < segDur && parkJinwoongActor != null)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / segDur);
                    Vector3 pos = Vector3.Lerp(segStart, segEnd, t);
                    pos = SnapToFloorBelowWaist(pos, pos.y);
                    parkJinwoongActor.transform.position = pos;
                    if (parkRig != null) parkRig.CurrentMoveSpeed = walkSpeed;
                    yield return null;
                }
            }

            if (parkRig != null) parkRig.CurrentMoveSpeed = 0f;
            if (parkJinwoongActor != null) parkJinwoongActor.SetActive(false);
        }

        private IEnumerator Phase_Cutscene3AndCombatPart3()
        {
            // 연출 3: 박진웅을 태운 헬기 이탈 + 실장 무전
            CurrentPhase = Ch4MissionPhase.Cutscene3_ParkHeliEscape;
            playerMotor.SetControlLocked(true);
            playerWeapon.WeaponsLocked = true;
            playerVitality.Invulnerable = true;

            yield return StartCoroutine(cutscenePlayer.FadeOut(0.55f));

            // 연출 3 시작과 함께 3차 전투 인원 및 중간 보스를 대기 상태로 표시
            coordinator.SetPartStandby(Ch4CombatPart.Part3, true);

            Vector3 parkHeliStart = parkHeliStartPoint != null
                ? parkHeliStartPoint.position
                : (scene04HelipadTriggerPoint != null ? scene04HelipadTriggerPoint.position + Vector3.forward * 22f + Vector3.up * 4f : transform.position + Vector3.forward * 20f);
            Vector3 escapeDir = parkHeliEscapeDirectionPoint != null
                ? (parkHeliEscapeDirectionPoint.position - parkHeliStart)
                : (initialPlayerSpawnPos - parkHeliStart);

            GameObject parkHeli = heliSequence.SpawnOrBindHelicopter(parkEscapeHeliPrefab, parkHeliStart, Quaternion.LookRotation(new Vector3(escapeDir.x, 0f, escapeDir.z).normalized), "Ch4_ParkEscapeHeli");

            if (scene03HeliCameraAnchor != null)
            {
                cutscenePlayer.ActivateCutsceneCamera(playerMotor.PlayerCamera, scene03HeliCameraAnchor.position, scene03HeliCameraAnchor.rotation, 52f);
                cutscenePlayer.LookCutsceneCameraAt(parkHeliStart + Vector3.up * 2f);
            }

            cutscenePlayer.SetLetterbox(true, true);
            yield return StartCoroutine(cutscenePlayer.FadeIn(0.55f));

            bool hasMidBossIntro = midBossIntroLines != null && midBossIntroLines.Length > 0;
            Coroutine takeoffRoutine = null;
            yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(parkHeliEscapeLines, (tag, skipping) =>
            {
                if (tag == "Scene04_ParkHeliTakeoff" && parkHeli != null)
                {
                    if (skipping)
                    {
                        parkHeli.SetActive(false);
                    }
                    else
                    {
                        takeoffRoutine = StartCoroutine(heliSequence.PlayParkEscapeTakeoff(
                            parkHeli.transform, parkHeliStart, escapeDir, 28f, 120f, 6.0f, cutscenePlayer));
                    }
                }
            }, keepLetterboxAfter: hasMidBossIntro));

            if (takeoffRoutine != null) StopCoroutine(takeoffRoutine);
            heliSequence.StopAudio();
            if (parkHeli != null) parkHeli.SetActive(false);

            // 3차 연출 종료 직후 → 박진웅의 오른팔 등장 대사 ("박진웅님에겐 갈 수 없다. 넌 여기서 막는다.")
            if (hasMidBossIntro)
            {
                if (coordinator.MidBoss != null)
                {
                    Transform bossTf = coordinator.MidBoss.transform;
                    coordinator.MidBoss.gameObject.SetActive(true);
                    if (playerInstance != null) FaceActor(bossTf, playerInstance.transform.position);

                    Vector3 bossFocus = bossTf.position + Vector3.up * 1.42f;
                    if (midBossIntroCameraAnchor != null)
                    {
                        cutscenePlayer.ActivateCutsceneCamera(playerMotor.PlayerCamera, midBossIntroCameraAnchor.position, midBossIntroCameraAnchor.rotation, 46f);
                        cutscenePlayer.LookCutsceneCameraAt(bossFocus);
                    }
                    else
                    {
                        Vector3 desiredCam = bossTf.position + bossTf.forward * 3.1f + bossTf.right * 0.4f + Vector3.up * 1.52f;
                        if (Physics.Linecast(bossFocus, desiredCam, out RaycastHit camHit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                            && !camHit.transform.IsChildOf(bossTf))
                        {
                            desiredCam = Vector3.Lerp(bossFocus, camHit.point, 0.78f);
                        }
                        Quaternion lookRot = Quaternion.LookRotation((bossFocus - desiredCam).normalized, Vector3.up);
                        cutscenePlayer.ActivateCutsceneCamera(playerMotor.PlayerCamera, desiredCam, lookRot, 44f);
                    }
                }
                else
                {
                    cutscenePlayer.RestorePlayerCamera();
                }

                yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(midBossIntroLines, null, keepLetterboxAfter: false));
            }

            cutscenePlayer.RestorePlayerCamera();
            if (coordinator.MidBoss != null)
            {
                playerMotor.LookAtWorldPoint(coordinator.MidBoss.transform.position + Vector3.up * 1.45f);
            }

            // 전투 파트 3: 착륙 구역 확보 + 박진웅의 오른팔(중간 보스)
            CurrentPhase = Ch4MissionPhase.CombatPart3_LandingZone;
            SetMidBossArenaBarriersActive(true);
            playerVitality.Invulnerable = false;
            playerVitality.ResetFullHealth();
            playerMotor.SetControlLocked(false);
            playerWeapon.WeaponsLocked = false;

            coordinator.ActivatePart(Ch4CombatPart.Part3);
            if (coordinator.MidBoss != null)
            {
                hud.SetTrackedBoss(coordinator.MidBoss);
                hud.ShowCenterBanner($"중간 보스 등장 · {coordinator.MidBoss.bossDisplayName}", 2.4f);
            }

            while (coordinator.GetAliveCount(Ch4CombatPart.Part3, true) > 0)
            {
                if (ConsumePhaseSkipRequest())
                {
                    coordinator.ForceEliminatePart(Ch4CombatPart.Part3, true);
                    hud.ShowCenterBanner("3차 전투 스킵 → 아군 헬기 도착 연출 시작", 1.8f);
                    break;
                }

                int normalAlive = coordinator.GetAliveCount(Ch4CombatPart.Part3, false);
                bool bossAlive = coordinator.MidBoss != null && coordinator.MidBoss.IsAlive;
                string bossName = coordinator.MidBoss != null ? coordinator.MidBoss.bossDisplayName : "김평오";
                string detail = bossAlive
                    ? (normalAlive > 0 ? $"{bossName} 및 잔여 병력({normalAlive}명)을 제압하세요." : $"{bossName}를 쓰러트리세요!")
                    : $"남은 잔여 병력({normalAlive}명)을 정리해 착륙 구역을 확보하세요.";

                hud.SetObjective("착륙 구역 확보", detail);
                yield return null;
            }

            hud.SetTrackedBoss(null);
            if (unlockArenaBarriersAfterMidBoss)
            {
                SetMidBossArenaBarriersActive(false);
            }
        }

        private IEnumerator Phase_AllyHeliBoardingAndFlyaway()
        {
            CurrentPhase = Ch4MissionPhase.AllyHeliArrival;

            // 조종사 무전: "내려갑니다. 이쪽으로 와요!"
            playerMotor.SetControlLocked(true);
            playerWeapon.WeaponsLocked = true;
            yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(new[]{new Ch4DialogueLine("플레이어", "젠장… 저걸 어떻게 쫓아가…")}, null, keepLetterboxAfter: true));

            // 아군 헬기 착륙 연출
            Transform landTf = allyHeliLandingPoint != null ? allyHeliLandingPoint : scene04HelipadTriggerPoint;
            Vector3 landPos = landTf != null ? landTf.position : playerInstance.transform.position + playerInstance.transform.forward * 14f;
            Quaternion landRot = landTf != null ? landTf.rotation : Quaternion.LookRotation((initialPlayerSpawnPos - landPos).normalized);

            allyHeliInstance = heliSequence.SpawnOrBindHelicopter(allyRescueHeliPrefab, landPos + Vector3.up * 35f, landRot, "Ch4_AllyRescueHeli");
            StartCoroutine(heliSequence.PlayAllyDescendToPad(allyHeliInstance.transform, landPos, landRot, 34f, 24f, 4.2f));
            Vector3 revealView=playerMotor.PlayerCamera.transform.position;
            cutscenePlayer.ActivateCutsceneCamera(playerMotor.PlayerCamera,revealView,Quaternion.LookRotation(allyHeliInstance.transform.position-revealView),58);
            float revealTime=0;while(revealTime<4.3f){revealTime+=Time.deltaTime;cutscenePlayer.LookCutsceneCameraAt(allyHeliInstance.transform.position);yield return null;}
            yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(allyHeliArrivalRadioLines,null,keepLetterboxAfter:false));
            cutscenePlayer.RestorePlayerCamera();

            // 플레이어가 탑승 지점으로 이동해 [F] 상호작용
            playerMotor.SetControlLocked(false);
            playerWeapon.WeaponsLocked = false;

            Transform boardTf = boardingInteractPoint != null ? boardingInteractPoint : landTf;
            hud.SetObjective("착륙 구역 확보 완료", "실장의 헬기 탑승 지점으로 이동해 [F] 키로 탑승하세요.");
            if (boardTf != null) hud.SetWaypoint(boardTf, "실장의 헬기 탑승", Vector3.up * 2.2f);

            while (boardTf != null)
            {
                if (ConsumePhaseSkipRequest())
                {
                    break;
                }

                float dist = Vector3.Distance(playerInstance.transform.position, boardTf.position);
                bool inRange = dist <= boardingInteractRadius;
                hud.SetInteractPrompt(inRange ? "[F] 헬기 탑승" : "");

                if (inRange && Ch4Input.KeyPressed(Key.F, KeyCode.F))
                {
                    break;
                }
                yield return null;
            }

            hud.SetInteractPrompt("");
            hud.ClearWaypoint();

            // 연출 4: 탑승 대화 + 최초 스폰 방향 하늘로 비행!
            CurrentPhase = Ch4MissionPhase.Cutscene4_BoardingAndFlyaway;
            playerMotor.SetControlLocked(true);
            playerWeapon.WeaponsLocked = true;
            playerWeapon.ForceHolsterWeapon();
            playerVitality.Invulnerable = true;

            yield return StartCoroutine(cutscenePlayer.FadeOut(0.55f));

            if (allyHeliBoardingCameraAnchor != null)
            {
                cutscenePlayer.ActivateCutsceneCamera(playerMotor.PlayerCamera, allyHeliBoardingCameraAnchor.position, allyHeliBoardingCameraAnchor.rotation, 52f);
            }
            else if (allyHeliInstance != null)
            {
                Vector3 camPos = allyHeliInstance.transform.position + allyHeliInstance.transform.right * 8f + Vector3.up * 3.5f + allyHeliInstance.transform.forward * 4f;
                cutscenePlayer.ActivateCutsceneCamera(playerMotor.PlayerCamera, camPos, Quaternion.LookRotation((allyHeliInstance.transform.position + Vector3.up * 1.5f) - camPos), 52f);
            }

            cutscenePlayer.SetLetterbox(true, true);
            yield return StartCoroutine(cutscenePlayer.FadeIn(0.55f));

            yield return StartCoroutine(cutscenePlayer.PlayDialogueSequence(allyHeliBoardingLines, null, keepLetterboxAfter: true));

            string targetScene = string.IsNullOrWhiteSpace(nextSceneName) ? "Helicopter" : nextSceneName;
            if (Application.CanStreamedLevelBeLoaded(targetScene))
            {
                // 엔딩 헬기 비행(약 6.2초) + 페이드아웃(1.1초) 동안 Helicopter 씬을 백그라운드로 미리 로드해 전환 대기를 줄인다.
                Ch4AsyncSceneLoader.PreloadScene(targetScene);
            }

            // Continue in the gunner seat from this same landing pad, without a second flyaway.
            yield return StartCoroutine(cutscenePlayer.FadeOut(1.1f));
            cutscenePlayer.EndCutsceneOverlay();
            cutscenePlayer.SetBlackImmediate(1f);
            heliSequence.StopAudio();

            CurrentPhase = Ch4MissionPhase.Complete;
            onChapter4Completed?.Invoke();

            if (Application.CanStreamedLevelBeLoaded(targetScene))
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
                Ch4AsyncSceneLoader.ActivatePreloadedOrLoad(
                    targetScene,
                    "CHAPTER 4 · 공중 추격전",
                    "도시 상공 헬기 추격전을 준비하는 중입니다",
                    startBlack: true);
            }
            else
            {
                cutscenePlayer.SetBlackImmediate(0f);
                hud.ShowCenterBanner($"다음 씬({targetScene})이 Build Settings에 등록되어 있지 않습니다.", 6f);
            }
        }

        private void HandlePlayerDied()
        {
            if (handlingPlayerDeath) return;
            StartCoroutine(RetryCurrentCombatCheckpointRoutine());
        }

        private IEnumerator RetryCurrentCombatCheckpointRoutine()
        {
            handlingPlayerDeath = true;
            playerMotor.SetControlLocked(true);
            playerWeapon.WeaponsLocked = true;
            hud.ShowCenterBanner("쓰러졌습니다... 현재 전투 구간을 다시 시작합니다.", 2.0f);

            yield return StartCoroutine(cutscenePlayer.FadeOut(0.8f));

            Transform cp = playerSpawnPoint;
            Ch4CombatPart resetPart = Ch4CombatPart.Part1;

            if (CurrentPhase == Ch4MissionPhase.CombatPart1)
            {
                cp = part1Checkpoint != null ? part1Checkpoint : entranceDestinationPoint;
                resetPart = Ch4CombatPart.Part1;
            }
            else if (CurrentPhase == Ch4MissionPhase.CombatPart2)
            {
                cp = part2Checkpoint != null ? part2Checkpoint : (scene03PlayerStandPoint != null ? scene03PlayerStandPoint : scene03EntryTriggerPoint);
                resetPart = Ch4CombatPart.Part2;
            }
            else if (CurrentPhase == Ch4MissionPhase.CombatPart3_LandingZone)
            {
                cp = part3Checkpoint != null ? part3Checkpoint : scene04HelipadTriggerPoint;
                resetPart = Ch4CombatPart.Part3;
            }

            if (cp != null)
            {
                playerMotor.TeleportAndLook(cp.position, cp.rotation);
            }

            playerVitality.ResetFullHealth();
            playerMotor.ResetSlideCooldown();
            playerWeapon.ResetWeaponStateForRetry();
            coordinator.ResetPartForCheckpoint(resetPart);
            SetMidBossArenaBarriersActive(CurrentPhase == Ch4MissionPhase.CombatPart3_LandingZone);

            yield return StartCoroutine(cutscenePlayer.FadeIn(0.7f));
            playerMotor.SetControlLocked(false);
            playerWeapon.WeaponsLocked = false;
            handlingPlayerDeath = false;
        }

        private void SetMidBossArenaBarriersActive(bool active)
        {
            var targets = new HashSet<GameObject>();
            if (midBossArenaBarriers != null)
            {
                for (int i = 0; i < midBossArenaBarriers.Length; i++)
                {
                    if (midBossArenaBarriers[i] != null) targets.Add(midBossArenaBarriers[i]);
                }
            }

            // 씬에 Ch4ArenaBarrier 컴포넌트로 배치해 둔 투명 차단벽도 누락 없이 자동 연동한다.
            var sceneBarriers = FindObjectsByType<Ch4ArenaBarrier>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sceneBarriers.Length; i++)
            {
                if (sceneBarriers[i] != null && sceneBarriers[i].activateOnMidBossBattle)
                {
                    targets.Add(sceneBarriers[i].gameObject);
                }
            }

            if (targets.Count == 0) return;

            foreach (var barrier in targets)
            {
                if (barrier == null) continue;
                if (active)
                {
                    barrier.SetActive(true);
                    EnsureBarrierColliderAndNavCarve(barrier);
                    NudgePlayerClearOfBarrierIfOverlapping(barrier);
                }
                else
                {
                    barrier.SetActive(false);
                }
            }
        }

        private static void EnsureBarrierColliderAndNavCarve(GameObject barrier)
        {
            var comp = barrier.GetComponent<Ch4ArenaBarrier>();
            if (comp != null)
            {
                comp.EnsurePhysicsAndNavObstacle();
                return;
            }

            var box = barrier.GetComponent<BoxCollider>();
            var anyCol = barrier.GetComponent<Collider>();
            if (anyCol == null)
            {
                box = barrier.AddComponent<BoxCollider>();
                anyCol = box;
            }
            anyCol.isTrigger = false;
            anyCol.enabled = true;

            var obstacle = barrier.GetComponent<NavMeshObstacle>();
            if (obstacle == null) obstacle = barrier.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            if (box != null)
            {
                obstacle.center = box.center;
                obstacle.size = box.size;
            }
        }

        private void NudgePlayerClearOfBarrierIfOverlapping(GameObject barrier)
        {
            if (playerInstance == null || playerMotor == null) return;
            var col = barrier.GetComponent<Collider>();
            if (col == null) return;

            Vector3 pPos = playerInstance.transform.position;
            Bounds expanded = col.bounds;
            expanded.Expand(new Vector3(0.95f, 0.5f, 0.95f));
            if (!expanded.Contains(pPos + Vector3.up * 0.9f)) return;

            // 플레이어가 막 생성된 입구 투명벽 자리에 걸쳐 있다면 김평오(또는 파트3 체크포인트) 쪽 마당 안으로 안전 이동
            Vector3 arenaRef = coordinator != null && coordinator.MidBoss != null
                ? coordinator.MidBoss.transform.position
                : (part3Checkpoint != null ? part3Checkpoint.position : pPos + playerInstance.transform.forward * 2.5f);

            Vector3 inward = arenaRef - col.bounds.center;
            inward.y = 0f;
            if (inward.sqrMagnitude < 0.01f) inward = playerInstance.transform.forward;
            inward.Normalize();

            float halfAlongInward = Mathf.Abs(inward.x) * col.bounds.extents.x + Mathf.Abs(inward.z) * col.bounds.extents.z;
            float pushDist = halfAlongInward + 1.35f;
            Vector3 safePos = col.bounds.center + inward * pushDist;
            safePos.y = pPos.y;
            playerMotor.TeleportAndLook(safePos, playerInstance.transform.rotation);
        }

        private static void FaceActor(Transform actor, Vector3 targetPos)
        {
            Vector3 flat = targetPos - actor.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.001f)
            {
                actor.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            Ch4AsyncSceneLoader.RestorePriorityIfPreloading();
            if (playerVitality != null) playerVitality.OnPlayerDied -= HandlePlayerDied;
            if (Instance == this) Instance = null;
        }

        private void OnDrawGizmos()
        {
            DrawAnchorGizmo(playerSpawnPoint, new Color(0.2f, 0.9f, 1f), 1.2f);
            DrawTriggerGizmo(entranceDestinationPoint, new Color(1f, 0.8f, 0.2f), entranceTriggerRadius);
            DrawTriggerGizmo(scene03EntryTriggerPoint, new Color(1f, 0.5f, 0.15f), scene03TriggerRadius);
            DrawTriggerGizmo(scene04HelipadTriggerPoint, new Color(0.95f, 0.3f, 0.6f), scene04TriggerRadius);
            DrawTriggerGizmo(boardingInteractPoint != null ? boardingInteractPoint : allyHeliLandingPoint, new Color(0.3f, 1f, 0.45f), boardingInteractRadius);

            // 연출 2 박진웅 퇴장 경로 기즈모 (자홍색 굵은 화살표로 Scene 뷰에서 즉시 확인 가능)
            if (scene03ParkStandPoint != null && scene03ParkRetreatPoint != null)
            {
                DrawPathGizmo(scene03ParkStandPoint.position, scene03ParkRetreatWaypoints, scene03ParkRetreatPoint.position, new Color(1f, 0.22f, 0.86f, 0.95f));
            }

            // 연출 3 박진웅 탈출 헬기 비행 방향 기즈모 (청록색)
            if (parkHeliStartPoint != null && parkHeliEscapeDirectionPoint != null)
            {
                Gizmos.color = new Color(0.18f, 0.92f, 1f, 0.9f);
                Vector3 p0 = parkHeliStartPoint.position;
                Vector3 p1 = parkHeliEscapeDirectionPoint.position;
                Gizmos.DrawWireSphere(p0, 1.4f);
                Gizmos.DrawLine(p0, p1);
                Gizmos.DrawWireSphere(p1, 1.1f);
            }

            if (allyHeliLandingPoint != null && playerSpawnPoint != null)
            {
                Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.75f);
                Vector3 dir = playerSpawnPoint.position - allyHeliLandingPoint.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.1f)
                {
                    Gizmos.DrawLine(allyHeliLandingPoint.position + Vector3.up * 4f,
                        allyHeliLandingPoint.position + dir.normalized * 25f + Vector3.up * 18f);
                }
            }
        }

        private static void DrawPathGizmo(Vector3 start, Transform[] midWaypoints, Vector3 end, Color c)
        {
            Gizmos.color = c;
            Vector3 prev = start + Vector3.up * 1.0f;
            Gizmos.DrawWireSphere(prev, 0.55f);

            if (midWaypoints != null)
            {
                for (int i = 0; i < midWaypoints.Length; i++)
                {
                    if (midWaypoints[i] == null) continue;
                    Vector3 cur = midWaypoints[i].position + Vector3.up * 1.0f;
                    Gizmos.DrawLine(prev, cur);
                    Gizmos.DrawWireSphere(cur, 0.45f);
                    prev = cur;
                }
            }

            Vector3 dst = end + Vector3.up * 1.0f;
            Gizmos.DrawLine(prev, dst);
            Gizmos.DrawSphere(dst, 0.42f);
            Vector3 dir = (dst - prev);
            if (dir.sqrMagnitude > 0.25f)
            {
                Vector3 n = dir.normalized;
                Vector3 side = Vector3.Cross(Vector3.up, n).normalized;
                Vector3 headBase = dst - n * 1.2f;
                Gizmos.DrawLine(dst, headBase + side * 0.55f);
                Gizmos.DrawLine(dst, headBase - side * 0.55f);
            }
        }

        private static void DrawAnchorGizmo(Transform tf, Color c, float radius)
        {
            if (tf == null) return;
            Gizmos.color = c;
            Gizmos.DrawWireSphere(tf.position + Vector3.up * 0.9f, radius);
            Gizmos.DrawLine(tf.position + Vector3.up * 0.9f, tf.position + Vector3.up * 0.9f + tf.forward * 2.5f);
        }

        private static void DrawTriggerGizmo(Transform tf, Color c, float radius)
        {
            if (tf == null) return;
            Gizmos.color = new Color(c.r, c.g, c.b, 0.7f);
            Gizmos.DrawWireSphere(tf.position, radius);
        }
    }
}
