#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DeliveryService.Mok;
using DeliveryService.Yun.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace DeliveryService.Woong.Ch4.Editor
{
    /// <summary>
    /// Ch_4 씬에서 사용자가 클릭 한 번으로 미션 컨트롤러, 무기 프리팹 라이브러리, 앵커 포인트,
    /// 그리고 배치한 적들의 무기와 중간보스·은엄폐 오브젝트를 손쉽게 세팅할 수 있도록 돕는 에디터 도구.
    /// (사용자가 메뉴를 직접 실행할 때만 씬을 수정한다.)
    /// </summary>
    public static class Ch4SceneSetupHelper
    {
        private const string PrefabRoot = "Assets/Scripts/Woong/Scripts/4Cp/Prefab/";

        [MenuItem("Tools/Chapter 4/1. Create Ch4 Mission System Rig (자동 프리팹 연결)")]
        public static void CreateMissionSystemRig()
        {
            var existing = UnityEngine.Object.FindFirstObjectByType<Ch4MissionDirector>();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                EditorUtility.DisplayDialog("Chapter 4 Setup", "이미 Ch4MissionDirector가 씬에 존재합니다. 해당 오브젝트를 선택했습니다.", "확인");
                return;
            }

            var root = new GameObject("Ch4_MissionSystem");
            Undo.RegisterCreatedObjectUndo(root, "Create Ch4 Mission System");

            var library = root.AddComponent<Ch4WeaponPrefabLibrary>();
            var director = root.AddComponent<Ch4MissionDirector>();
            root.AddComponent<Ch4CombatCoordinator>();
            root.AddComponent<Ch4CutscenePlayer>();
            root.AddComponent<Ch4HelicopterSequence>();
            root.AddComponent<Ch4HudUI>();

            // 1) 무기 프리팹 자동 연결
            library.baseballBat.prefab = LoadAsset<GameObject>(PrefabRoot + "Bat.prefab");
            library.pistol.prefab = LoadAsset<GameObject>(PrefabRoot + "SM_Wep_PistolSwat_01.prefab");
            library.rifle.prefab = LoadAsset<GameObject>(PrefabRoot + "AK74.fbx");
            library.shotgun.prefab = LoadAsset<GameObject>(PrefabRoot + "Bennelli_M4.fbx");
            library.sniper.prefab = LoadAsset<GameObject>(PrefabRoot + "SM_Wep_SniperSwat_01.prefab");
            library.defaultEnemyAnimatorController = LoadAsset<RuntimeAnimatorController>("Assets/Scripts/Mok/Art/Police/PoliceLocomotion.controller");

            // 2) 플레이어·캐릭터·헬기 프리팹 자동 연결
            director.playerPrefab = LoadAsset<GameObject>("Assets/Scripts/Woong/Prefab/Player.prefab")
                                    ?? LoadAsset<GameObject>("Assets/Scripts/Mok/Art/Player/DeliveryPlayer.prefab");
            director.parkJinwoongPrefab = LoadAsset<GameObject>(PrefabRoot + "Park Jinwoong.prefab");
            director.henchmanPrefab = LoadAsset<GameObject>(PrefabRoot + "SM_Chr_Male_SuitVest_01.prefab");
            director.yamazakiBossPrefab = LoadAsset<GameObject>(PrefabRoot + "SM_Gen_Chr_Business_Male_01.prefab");

            var heliPrefab = LoadAsset<GameObject>("Assets/Scripts/Woong/Scripts/helicopter/YoutHeli.prefab");
            director.parkEscapeHeliPrefab = heliPrefab;
            director.allyRescueHeliPrefab = heliPrefab;

            // 3) 사용자가 씬에서 원하는 위치로 끌어다 놓을 앵커 포인트 생성
            var anchors = new GameObject("Ch4_Anchors").transform;
            anchors.SetParent(root.transform, false);

            director.playerSpawnPoint = MakeAnchor(anchors, "01_PlayerSpawn", Vector3.zero);
            director.entranceDestinationPoint = MakeAnchor(anchors, "02_EntranceDestination_Guards", new Vector3(0f, 0f, 35f));
            director.conferenceHallDirectionPoint = MakeAnchor(anchors, "03_ConferenceHall_InsideDirection", new Vector3(0f, 0f, 60f));

            var s02 = MakeAnchor(anchors, "04_Scene02_ConferenceHall", new Vector3(0f, 0f, 70f));
            director.scene02CameraAnchor = MakeAnchor(s02, "Scene02_MainCamera", new Vector3(4.5f, 2.0f, 0f));
            director.scene02ActionCameraAnchor = MakeAnchor(s02, "Scene02_ShootCamera", new Vector3(2.8f, 1.8f, -2.5f));
            director.scene02BossSeatPoint = MakeAnchor(s02, "Scene02_YamazakiBossSeat", new Vector3(0f, 0f, 2.5f));
            director.scene02ParkSeatPoint = MakeAnchor(s02, "Scene02_ParkJinwoongSeat", new Vector3(0f, 0f, -2.5f));
            director.scene02ShooterPoint = MakeAnchor(s02, "Scene02_HenchmanShooterSpot", new Vector3(-2.6f, 0f, -1.6f));

            var s03 = MakeAnchor(anchors, "05_Scene03_Confrontation", new Vector3(0f, 0f, 80f));
            director.scene03EntryTriggerPoint = MakeAnchor(s03, "Scene03_EntryTrigger", new Vector3(0f, 0f, -10f));
            director.scene03PlayerStandPoint = MakeAnchor(s03, "Scene03_PlayerStand", new Vector3(0f, 0f, -6f));
            director.scene03CameraAnchor = MakeAnchor(s03, "Scene03_Camera", new Vector3(3.8f, 2.1f, -4f));
            director.scene03ParkStandPoint = MakeAnchor(s03, "Scene03_ParkStand", new Vector3(0f, 0f, 2f));
            director.scene03ParkRetreatPoint = MakeAnchor(s03, "Scene03_ParkRetreatBackDoor", new Vector3(0f, 0f, 14f));

            var s04 = MakeAnchor(anchors, "06_Scene04_HelipadAndEnding", new Vector3(0f, 0f, 115f));
            director.scene04HelipadTriggerPoint = MakeAnchor(s04, "Scene04_HelipadTrigger", new Vector3(0f, 0f, -8f));
            director.parkHeliStartPoint = MakeAnchor(s04, "ParkHeli_StartPoint", new Vector3(0f, 2f, 18f));
            director.parkHeliEscapeDirectionPoint = MakeAnchor(s04, "ParkHeli_EscapeDirection", new Vector3(0f, 30f, -40f));
            director.scene03HeliCameraAnchor = MakeAnchor(s04, "Scene03_ParkHeliCamera", new Vector3(8f, 3.5f, -2f));
            director.midBossIntroCameraAnchor = MakeAnchor(s04, "Scene03_MidBossIntroCamera", new Vector3(1.5f, 1.7f, 4f));
            director.allyHeliLandingPoint = MakeAnchor(s04, "AllyHeli_LandingPoint", new Vector3(0f, 0f, 12f));
            director.boardingInteractPoint = MakeAnchor(s04, "AllyHeli_BoardingPoint", new Vector3(0f, 0f, 12f));
            director.allyHeliBoardingCameraAnchor = MakeAnchor(s04, "AllyHeli_BoardingCamera", new Vector3(9f, 3.2f, 8f));
            director.allyHeliFlyawayCameraAnchor = MakeAnchor(s04, "AllyHeli_FlyawayCamera", new Vector3(14f, 6f, 20f));

            var cps = MakeAnchor(anchors, "07_Checkpoints", Vector3.zero);
            director.part1Checkpoint = MakeAnchor(cps, "Checkpoint_Part1", new Vector3(0f, 0f, 35f));
            director.part2Checkpoint = MakeAnchor(cps, "Checkpoint_Part2", new Vector3(0f, 0f, 74f));
            director.part3Checkpoint = MakeAnchor(cps, "Checkpoint_Part3", new Vector3(0f, 0f, 107f));

            EditorUtility.SetDirty(root);
            Selection.activeGameObject = root;
            Debug.Log("[Ch4Setup] Ch4_MissionSystem 생성 및 4Cp/Prefab 프리팹 자동 연결 완료! Ch4_Anchors 하위 포인트들을 씬의 원하는 위치로 이동해 주세요.");
        }

        [MenuItem("Tools/Chapter 4/2. Selected Enemy -> 야구방망이 (Bat)")]
        public static void SetSelectedBat() => AssignEnemyWeapon(Ch4EnemyWeaponType.BaseballBat);

        [MenuItem("Tools/Chapter 4/2. Selected Enemy -> 권총 (Pistol)")]
        public static void SetSelectedPistol() => AssignEnemyWeapon(Ch4EnemyWeaponType.Pistol);

        [MenuItem("Tools/Chapter 4/2. Selected Enemy -> 라이플 (AK74)")]
        public static void SetSelectedRifle() => AssignEnemyWeapon(Ch4EnemyWeaponType.Rifle);

        [MenuItem("Tools/Chapter 4/2. Selected Enemy -> 샷건 (Bennelli_M4)")]
        public static void SetSelectedShotgun() => AssignEnemyWeapon(Ch4EnemyWeaponType.Shotgun);

        [MenuItem("Tools/Chapter 4/2. Selected Enemy -> 저격소총 (Sniper)")]
        public static void SetSelectedSniper() => AssignEnemyWeapon(Ch4EnemyWeaponType.Sniper);

        [MenuItem("Tools/Chapter 4/2-B. Selected Enemy -> 소속: 입구 경비 (EntranceGuard)")]
        public static void SetSelectedPartEntrance() => AssignEnemyPart(Ch4CombatPart.EntranceGuard);

        [MenuItem("Tools/Chapter 4/2-B. Selected Enemy -> 소속: 1차 전투 (Part1)")]
        public static void SetSelectedPart1() => AssignEnemyPart(Ch4CombatPart.Part1);

        [MenuItem("Tools/Chapter 4/2-B. Selected Enemy -> 소속: 2차 전투 (Part2 · 회담장)")]
        public static void SetSelectedPart2() => AssignEnemyPart(Ch4CombatPart.Part2);

        [MenuItem("Tools/Chapter 4/2-B. Selected Enemy -> 소속: 3차 전투 (Part3 · 착륙 구역)")]
        public static void SetSelectedPart3() => AssignEnemyPart(Ch4CombatPart.Part3);

        [MenuItem("Tools/Chapter 4/3. Selected -> 중간 보스 (김평오)")]
        public static void SetupSelectedMidBoss()
        {
            if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("Chapter 4 Setup", "Transaction contact 프리팹 인스턴스를 먼저 선택해 주세요.", "확인");
                return;
            }

            foreach (var go in Selection.gameObjects)
            {
                var unit = go.GetComponent<Ch4EnemyUnit>();
                if (unit != null) Undo.DestroyObjectImmediate(unit);

                var boss = go.GetComponent<Ch4MidBossAI>();
                if (boss == null) boss = Undo.AddComponent<Ch4MidBossAI>(go);
                boss.bossDisplayName = "김평오";
                if (boss.maxHealth < 2000) boss.maxHealth = 2800;
                EditorUtility.SetDirty(go);
            }
            Debug.Log("[Ch4Setup] 선택한 오브젝트에 Ch4MidBossAI(김평오) 설정 완료.");
        }

        [MenuItem("Tools/Chapter 4/3-B. Create MidBoss Entrance Barrier (김평오 보스전 입구 투명 차단벽 생성)")]
        public static void CreateMidBossEntranceBarrier()
        {
            var director = UnityEngine.Object.FindFirstObjectByType<Ch4MissionDirector>(FindObjectsInactive.Include);

            var barrierGo = new GameObject("Ch4_MidBossEntranceBarrier");
            Undo.RegisterCreatedObjectUndo(barrierGo, "Create MidBoss Entrance Barrier");

            // Scene 뷰에서 현재 보고 있는 지점(없으면 보스/체크포인트 중간)에 바로 생성해 배치하기 쉽게 함
            Vector3 spawnPos = Vector3.zero;
            if (SceneView.lastActiveSceneView != null)
            {
                spawnPos = SceneView.lastActiveSceneView.pivot;
            }
            else if (director != null && director.part3Checkpoint != null)
            {
                spawnPos = director.part3Checkpoint.position;
            }
            barrierGo.transform.position = spawnPos;

            var box = Undo.AddComponent<BoxCollider>(barrierGo);
            box.center = new Vector3(0f, 2.5f, 0f);
            box.size = new Vector3(10f, 5f, 1.4f);
            box.isTrigger = false;

            var barrier = Undo.AddComponent<Ch4ArenaBarrier>(barrierGo);
            barrier.activateOnMidBossBattle = true;
            barrier.EnsurePhysicsAndNavObstacle();

            // Ch4MissionDirector의 midBossArenaBarriers 배열에도 자동 연결
            bool wired = false;
            if (director != null)
            {
                Undo.RecordObject(director, "Assign MidBoss Entrance Barrier");
                var list = director.midBossArenaBarriers != null
                    ? new List<GameObject>(director.midBossArenaBarriers)
                    : new List<GameObject>();
                list.RemoveAll(g => g == null);
                if (!list.Contains(barrierGo)) list.Add(barrierGo);
                director.midBossArenaBarriers = list.ToArray();
                EditorUtility.SetDirty(director);
                wired = true;
            }

            EditorUtility.SetDirty(barrierGo);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = barrierGo;

            string msg = "김평오 보스전 입구 투명 차단벽(Ch4_MidBossEntranceBarrier)을 생성했습니다!\n\n" +
                         $"- Ch4MissionDirector 자동 연결: {(wired ? "완료" : "씬에 Ch4MissionDirector 없음 (자동 탐색 지원)")}\n" +
                         "- 인게임에서는 투명하며, Scene 뷰에서만 반투명 주황색 박스로 보입니다.\n" +
                         "- BoxCollider + NavMeshObstacle(Carve)이 함께 적용되어 플레이어와 김평오 모두 차단됩니다.\n\n" +
                         "사용법:\n" +
                         "1. 지금 선택된 주황색 박스를 입구 위치로 이동(W)·회전(E)·크기 조절(R 또는 BoxCollider Size)하세요.\n" +
                         "2. 입구 너비와 높이를 완전히 덮게 맞춘 뒤 Ctrl+S로 저장하세요.\n" +
                         "3. Play 시 평소에는 자동으로 비활성(통과 가능)이었다가 김평오 전투 시작 순간 자동으로 입구가 막힙니다!";
            Debug.Log("[Ch4Setup] Ch4_MidBossEntranceBarrier 생성 및 연결 완료.");
            EditorUtility.DisplayDialog("보스전 입구 투명 차단벽 생성 완료", msg, "확인");
        }

        [MenuItem("Tools/Chapter 4/4. Selected -> 적 엄폐 오브젝트 (Ch4CoverObject)")]
        public static void MarkSelectedAsCover()
        {
            if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("Chapter 4 Setup", "적 AI가 사용할 엄폐 오브젝트를 선택해 주세요.", "확인");
                return;
            }

            foreach (var go in Selection.gameObjects)
            {
                if (go.GetComponent<Ch4CoverObject>() == null)
                {
                    Undo.AddComponent<Ch4CoverObject>(go);
                    EditorUtility.SetDirty(go);
                }
            }
            Debug.Log($"[Ch4Setup] {Selection.gameObjects.Length}개 오브젝트에 Ch4CoverObject 부착 완료.");
        }

        [MenuItem("Tools/Chapter 4/5. Ensure Wall Colliders (회담장 벽·건물 콜라이더 점검·추가)")]
        public static void EnsureWallCollidersMenu()
        {
            bool useSelection = Selection.gameObjects != null && Selection.gameObjects.Length > 0;
            int added = EnsureWallCollidersInternal(useSelection, out int alreadyHad);

            if (added > 0)
            {
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }

            string scopeText = useSelection
                ? $"선택한 {Selection.gameObjects.Length}개 오브젝트(하위 포함)"
                : "현재 씬의 벽·건물·울타리·바닥 오브젝트";
            string msg = $"{scopeText} 점검 완료!\n\n" +
                         $"- 새로 MeshCollider 추가: {added}개\n" +
                         $"- 이미 Collider 보유: {alreadyHad}개\n\n" +
                         "문/출입구가 막히지 않도록 비-컨벡스(Non-Convex) MeshCollider로 추가했습니다.\n" +
                         "변경 사항을 반영하려면 Ctrl+S로 씬을 저장하고 [6. Bake Ch4 NavMesh]를 실행해 주세요.";

            Debug.Log($"[Ch4Setup] 벽 콜라이더 점검 완료 (추가 {added}개, 기존 {alreadyHad}개).");
            EditorUtility.DisplayDialog("Chapter 4 Wall Collider Setup", msg, "확인");
        }

        [MenuItem("Tools/Chapter 4/6. Bake Ch4 NavMesh (벽 통과 방지 NavMesh 생성·베이크)")]
        public static void BakeCh4NavMesh()
        {
            // 1) 벽/건물 콜라이더 누락 먼저 확인
            int missingWalls = CountWallObjectsWithoutCollider();
            if (missingWalls > 0)
            {
                bool autoAdd = EditorUtility.DisplayDialog(
                    "Chapter 4 NavMesh Bake",
                    $"현재 씬에서 콜라이더가 없는 벽·건물·바닥 오브젝트가 {missingWalls}개 발견되었습니다.\n" +
                    "벽에 콜라이더가 없으면 NavMesh와 물리 충돌이 벽을 인식하지 못합니다.\n\n" +
                    "베이크 전에 자동으로 MeshCollider를 추가할까요?",
                    "자동 추가 후 베이크",
                    "그대로 베이크");
                if (autoAdd)
                {
                    EnsureWallCollidersInternal(useSelectionOnly: false, out _);
                }
            }

            // 2) Unity AI Navigation 패키지의 NavMeshSurface를 리플렉션으로 탐색 (패키지 유무와 무관하게 컴파일 안전)
            Type surfaceType = FindTypeByFullName("Unity.AI.Navigation.NavMeshSurface");
            if (surfaceType == null)
            {
                EditorUtility.DisplayDialog(
                    "AI Navigation 패키지 필요",
                    "Unity 6에서 NavMesh를 굽기 위한 'AI Navigation' 패키지가 아직 설치되지 않았습니다.\n\n" +
                    "1. Window > Package Manager 열기\n" +
                    "2. 좌측 상단을 [Unity Registry]로 변경\n" +
                    "3. 'AI Navigation' 검색 후 Install 클릭\n" +
                    "4. 설치 완료 후 Tools > Chapter 4 > 6. Bake Ch4 NavMesh 다시 실행\n\n" +
                    "(참고: Ch4EnemyUnit / Ch4MidBossAI의 물리 충돌 벽 막기 코드는 NavMesh 없이도 동작합니다.)",
                    "확인");
                return;
            }

            Component surface = UnityEngine.Object.FindFirstObjectByType(surfaceType) as Component;
            if (surface == null)
            {
                var navGo = new GameObject("Ch4_NavMeshSurface");
                Undo.RegisterCreatedObjectUndo(navGo, "Create Ch4 NavMeshSurface");
                surface = Undo.AddComponent(navGo, surfaceType);
            }
            else
            {
                Undo.RecordObject(surface, "Configure Ch4 NavMeshSurface");
            }

            // 수백 개의 장식용 풀/벼/꽃 메쉬에 NavMesh가 깨지지 않도록 PhysicsColliders 기준으로 베이크 설정
            // + minRegionArea=4.0f & Step Height>=0.55m 적용으로 중앙맵 낮은 돌출 단차 위 고립 NavMesh 섬·끼임 원천 방지!
            EnsureHumanoidNavMeshStepSettings(minStepHeight: 0.55f, minSlopeDeg: 48f);

            SetEnumProperty(surface, "collectObjects", "All", 0);
            SetEnumProperty(surface, "useGeometry", "PhysicsColliders", 1);
            SetPropertyValue(surface, "overrideVoxelSize", true);
            SetPropertyValue(surface, "voxelSize", 0.12f);
            SetPropertyValue(surface, "overrideTileSize", true);
            SetPropertyValue(surface, "tileSize", 256);
            SetPropertyValue(surface, "minRegionArea", 4.0f);

            MethodInfo buildMethod = surfaceType.GetMethod("BuildNavMesh", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (buildMethod == null)
            {
                EditorUtility.DisplayDialog("Chapter 4 NavMesh Bake", "NavMeshSurface.BuildNavMesh() 메서드를 찾지 못했습니다. 인스펙터에서 Bake 버튼을 직접 눌러 주세요.", "확인");
                Selection.activeGameObject = surface.gameObject;
                return;
            }

            buildMethod.Invoke(surface, null);

            // 생성된 NavMeshData가 메모리 전용이면 4Cp 폴더 안에 에셋으로 저장해 씬 저장 후에도 유지되게 함
            PropertyInfo dataProp = surfaceType.GetProperty("navMeshData", BindingFlags.Public | BindingFlags.Instance);
            if (dataProp != null)
            {
                var builtData = dataProp.GetValue(surface) as NavMeshData;
                if (builtData != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(builtData)))
                {
                    const string assetPath = "Assets/Scripts/Woong/Scripts/4Cp/Ch4_NavMeshData.asset";
                    if (AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath) != null)
                    {
                        AssetDatabase.DeleteAsset(assetPath);
                    }
                    AssetDatabase.CreateAsset(builtData, assetPath);
                    AssetDatabase.SaveAssets();
                    dataProp.SetValue(surface, builtData);
                }
            }

            EditorUtility.SetDirty(surface);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = surface.gameObject;

            // 3) 배치된 적들이 NavMesh 위에 정상적으로 올라왔는지 즉시 진단
            var units = UnityEngine.Object.FindObjectsByType<Ch4EnemyUnit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int onNav = 0;
            int offNav = 0;
            int snipers = 0;
            foreach (var u in units)
            {
                if (u == null) continue;
                if (u.weaponType == Ch4EnemyWeaponType.Sniper && u.behaviorMode == Ch4EnemyBehaviorMode.Auto
                    || u.behaviorMode == Ch4EnemyBehaviorMode.HighGroundSniper)
                {
                    snipers++;
                    continue;
                }

                if (NavMesh.SamplePosition(u.transform.position, out _, 2.5f, NavMesh.AllAreas)) onNav++;
                else offNav++;
            }

            var bossUnit = UnityEngine.Object.FindFirstObjectByType<Ch4MidBossAI>(FindObjectsInactive.Include);
            string bossNavNote = "";
            if (bossUnit != null)
            {
                bool bossOnNav = NavMesh.SamplePosition(bossUnit.transform.position, out _, 2.5f, NavMesh.AllAreas);
                bossNavNote = $"- 중간 보스(김평오) NavMesh 인식: {(bossOnNav ? "정상" : "범위 외(바닥 근처로 배치 권장)")}\n";
            }

            string summary = "Ch4 NavMesh 베이크 완료! (단차 끼임 방지 설정 반영)\n\n" +
                             $"- 이동형 적 NavMesh 인식 성공: {onNav}명\n" +
                             $"- NavMesh 밖(또는 고지대/미배치): {offNav}명 (저격수 고정 {snipers}명 제외)\n" +
                             bossNavNote +
                             "- 적용된 끼임 방지 베이크 옵션: Step Height ≥ 0.55m / Max Slope ≥ 48° / Min Region Area = 4.0 (작은 돌출부 고립 섬 제거)\n\n" +
                             "Scene 뷰에서 파란색 NavMesh가 중앙맵 단차에서도 끊김 없이 이어지는지 확인한 뒤 Ctrl+S로 씬을 저장해 주세요.\n" +
                             "(특정 중앙 돌출 장식물 때문에 여전히 틈이 보인다면 해당 오브젝트를 선택하고 [7-B. Selected Prop -> NavMesh 무시]를 실행 후 다시 베이크하세요.)";

            Debug.Log($"[Ch4Setup] Ch4 NavMesh 베이크 완료 (이동형 적 NavMesh 인식 {onNav}명 / 범위 외 {offNav}명 / 고정 저격수 {snipers}명).");
            EditorUtility.DisplayDialog("Chapter 4 NavMesh Bake", summary, "확인");
        }

        [MenuItem("Tools/Chapter 4/7. Selected Wall -> NavMeshObstacle (벽 Carve 강제 차단)")]
        public static void AddCarvingObstacleToSelectedWalls()
        {
            if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("Chapter 4 NavMeshObstacle", "차단할 회담장 벽 오브젝트를 Hierarchy에서 먼저 선택해 주세요.", "확인");
                return;
            }

            int configured = 0;
            foreach (var go in Selection.gameObjects)
            {
                if (go == null) continue;

                var obstacle = go.GetComponent<NavMeshObstacle>();
                if (obstacle == null)
                {
                    obstacle = Undo.AddComponent<NavMeshObstacle>(go);
                }
                else
                {
                    Undo.RecordObject(obstacle, "Configure NavMeshObstacle Carve");
                }

                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.carving = true;
                obstacle.carveOnlyStationary = true;

                if (TryComputeLocalBounds(go, out Bounds localBounds))
                {
                    Vector3 lossy = go.transform.lossyScale;
                    float minLocalX = 0.4f / Mathf.Max(0.01f, Mathf.Abs(lossy.x));
                    float minLocalY = 1.5f / Mathf.Max(0.01f, Mathf.Abs(lossy.y));
                    float minLocalZ = 0.4f / Mathf.Max(0.01f, Mathf.Abs(lossy.z));

                    Vector3 size = localBounds.size;
                    size.x = Mathf.Max(size.x, minLocalX);
                    size.y = Mathf.Max(size.y, minLocalY);
                    size.z = Mathf.Max(size.z, minLocalZ);

                    obstacle.center = localBounds.center;
                    obstacle.size = size;
                }

                EditorUtility.SetDirty(go);
                configured++;
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[Ch4Setup] {configured}개 벽 오브젝트에 NavMeshObstacle(Carve) 설정 완료.");
            EditorUtility.DisplayDialog(
                "Chapter 4 NavMeshObstacle",
                $"{configured}개 오브젝트에 NavMeshObstacle (Carve 활성화) 설정을 완료했습니다.\n" +
                "주의: 문/출입구처럼 플레이어와 적이 통과해야 하는 통로 전체가 막히지 않았는지 Scene 뷰에서 확인 후 Ctrl+S로 저장해 주세요.",
                "확인");
        }

        [MenuItem("Tools/Chapter 4/7-B. Selected Prop -> NavMesh 무시 (중앙 낮은 단차·돌출부 끼임 방지)")]
        public static void IgnoreSelectedPropsFromNavMeshBuild()
        {
            Type modifierType = FindTypeByFullName("Unity.AI.Navigation.NavMeshModifier");
            if (modifierType == null)
            {
                EditorUtility.DisplayDialog("AI Navigation 패키지 필요", "NavMeshModifier를 찾지 못했습니다.", "확인");
                return;
            }
            if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("Chapter 4 NavMesh Ignore", "중앙맵에서 김평오가 끼이는 낮은 돌출부·장식 오브젝트를 먼저 선택해 주세요.", "확인");
                return;
            }

            int count = 0;
            foreach (var go in Selection.gameObjects)
            {
                if (go == null) continue;
                Component mod = go.GetComponent(modifierType);
                if (mod == null) mod = Undo.AddComponent(go, modifierType);
                else Undo.RecordObject(mod, "Ignore From NavMesh Build");

                SetPropertyValue(mod, "ignoreFromBuild", true);
                SetPropertyValue(mod, "applyToChildren", true);
                EditorUtility.SetDirty(go);
                count++;
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            bool rebake = EditorUtility.DisplayDialog(
                "NavMesh 빌드 무시 설정 완료",
                $"{count}개 돌출부 오브젝트에 NavMeshModifier (Ignore From Build = true)를 적용했습니다.\n" +
                "이제 NavMesh를 다시 베이크하면 해당 돌출부 아래 바닥이 매끄럽게 연결됩니다.\n\n지금 바로 [6. Bake Ch4 NavMesh]를 실행할까요?",
                "지금 다시 베이크",
                "나중에 베이크");
            if (rebake)
            {
                BakeCh4NavMesh();
            }
        }

        private static void EnsureHumanoidNavMeshStepSettings(float minStepHeight, float minSlopeDeg)
        {
            try
            {
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
                if (assets == null || assets.Length == 0) return;

                var so = new SerializedObject(assets[0]);
                var settingsProp = so.FindProperty("m_Settings");
                if (settingsProp != null && settingsProp.isArray && settingsProp.arraySize > 0)
                {
                    var humanoid = settingsProp.GetArrayElementAtIndex(0);
                    var climbProp = humanoid.FindPropertyRelative("agentClimb");
                    var slopeProp = humanoid.FindPropertyRelative("agentSlope");
                    bool changed = false;

                    if (climbProp != null && climbProp.floatValue < minStepHeight)
                    {
                        climbProp.floatValue = minStepHeight;
                        changed = true;
                    }
                    if (slopeProp != null && slopeProp.floatValue < minSlopeDeg)
                    {
                        slopeProp.floatValue = minSlopeDeg;
                        changed = true;
                    }

                    if (changed)
                    {
                        so.ApplyModifiedProperties();
                        Debug.Log($"[Ch4Setup] Humanoid NavMesh Agent 단차 허용치 자동 상향 (Step Height >= {minStepHeight:F2}m, Slope >= {minSlopeDeg:F0}°).");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Ch4Setup] NavMesh Agent 단차 설정 자동 갱신 건너뜀: {ex.Message}");
            }
        }

        [MenuItem("Tools/Chapter 4/8. Selected Water -> Not Walkable (물가 진입 금지 설정)")]
        public static void MarkSelectedWaterNotWalkable()
        {
            Type modifierType = FindTypeByFullName("Unity.AI.Navigation.NavMeshModifier");
            if (modifierType == null)
            {
                EditorUtility.DisplayDialog(
                    "AI Navigation 패키지 필요",
                    "NavMeshModifier를 찾지 못했습니다. Package Manager에서 'AI Navigation' 패키지가 설치되어 있는지 확인해 주세요.",
                    "확인");
                return;
            }

            if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
            {
                EditorUtility.DisplayDialog(
                    "Chapter 4 Water Setup",
                    "먼저 Hierarchy 또는 Scene 뷰에서 연못/물 표면 오브젝트(예: Pond_1 Variant, 물 Plane 등)를 선택한 뒤 다시 실행해 주세요.\n\n" +
                    "(참고: 별도의 물 메쉬가 없고 지형 일부가 물에 잠긴 구조라면 [9. Create Water No-Walk Volume] 메뉴를 사용하세요.)",
                    "확인");
                return;
            }

            bool hasApplyToChildren = modifierType.GetProperty("applyToChildren", BindingFlags.Public | BindingFlags.Instance) != null;
            int configuredObjects = 0;
            int addedColliders = 0;

            foreach (var root in Selection.gameObjects)
            {
                if (root == null) continue;

                // NavMeshSurface(PhysicsColliders)가 곡선 형태의 물가 영역을 정확히 인식하고
                // 물 바로 아래 얕은 바닥의 NavMesh까지 차단하도록 메쉬에 콜라이더가 없으면 추가한다.
                var meshFilters = root.GetComponentsInChildren<MeshFilter>(false);
                foreach (var mf in meshFilters)
                {
                    if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) continue;
                    if (mf.GetComponent<Collider>() == null)
                    {
                        var mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = false;
                        EditorUtility.SetDirty(mf.gameObject);
                        addedColliders++;
                    }
                }

                ApplyNotWalkableModifier(root, modifierType, hasApplyToChildren);
                if (!hasApplyToChildren)
                {
                    foreach (var col in root.GetComponentsInChildren<Collider>(false))
                    {
                        if (col != null && col.gameObject != root)
                        {
                            ApplyNotWalkableModifier(col.gameObject, modifierType, false);
                        }
                    }
                }

                configuredObjects++;
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[Ch4Setup] {configuredObjects}개 물가 오브젝트에 NavMeshModifier(Not Walkable) 적용 완료 (추가 콜라이더 {addedColliders}개).");

            bool rebakeNow = EditorUtility.DisplayDialog(
                "물가 진입 금지 설정 완료",
                $"{configuredObjects}개 물가 오브젝트에 NavMeshModifier (Area = Not Walkable)를 적용했습니다.\n" +
                $"(새로 추가된 콜라이더: {addedColliders}개)\n\n" +
                "지금 바로 [6. Bake Ch4 NavMesh]를 실행해 물 위의 파란 NavMesh를 제거할까요?\n" +
                "(다리와 중앙 섬 위 NavMesh는 그대로 유지됩니다.)",
                "지금 NavMesh 다시 베이크",
                "나중에 베이크");

            if (rebakeNow)
            {
                BakeCh4NavMesh();
            }
        }

        [MenuItem("Tools/Chapter 4/9. Create Water No-Walk Volume (물가 금지 영역 볼륨 생성)")]
        public static void CreateWaterNoWalkVolume()
        {
            Type volumeType = FindTypeByFullName("Unity.AI.Navigation.NavMeshModifierVolume");
            if (volumeType == null)
            {
                EditorUtility.DisplayDialog(
                    "AI Navigation 패키지 필요",
                    "NavMeshModifierVolume을 찾지 못했습니다. Package Manager에서 'AI Navigation' 패키지가 설치되어 있는지 확인해 주세요.",
                    "확인");
                return;
            }

            Vector3 spawnPos = Vector3.zero;
            if (Selection.activeTransform != null)
            {
                spawnPos = Selection.activeTransform.position;
            }
            else if (SceneView.lastActiveSceneView != null)
            {
                spawnPos = SceneView.lastActiveSceneView.pivot;
            }

            var go = new GameObject("Ch4_WaterNoWalkVolume");
            Undo.RegisterCreatedObjectUndo(go, "Create Water No-Walk Volume");
            go.transform.position = spawnPos;

            Component vol = Undo.AddComponent(go, volumeType);
            SetPropertyValue(vol, "size", new Vector3(12f, 2.2f, 12f));
            SetPropertyValue(vol, "center", Vector3.zero);
            SetPropertyValue(vol, "area", 1); // 1 = Not Walkable

            EditorUtility.SetDirty(go);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = go;

            Debug.Log("[Ch4Setup] Ch4_WaterNoWalkVolume (Not Walkable) 생성 완료.");
            EditorUtility.DisplayDialog(
                "물가 금지 볼륨 생성 완료",
                "Ch4_WaterNoWalkVolume 오브젝트를 생성했습니다.\n\n" +
                "1. 인스펙터의 NavMeshModifierVolume > Size로 물 구역 크기에 맞게 조절하세요.\n" +
                "2. 다리(Bridge/FootBridge)와 중앙 섬은 볼륨 상단보다 위에 나오도록 높이를 맞추면 다리 위 이동은 그대로 유지됩니다.\n" +
                "3. 배치 후 [Tools > Chapter 4 > 6. Bake Ch4 NavMesh]를 실행하고 Ctrl+S로 저장하세요.",
                "확인");
        }

        [MenuItem("Tools/Chapter 4/10. Focus Scene03 Park Retreat Point (연출 2 박진웅 퇴장 위치 선택·확인)")]
        public static void FocusScene03ParkRetreatPoint()
        {
            var director = UnityEngine.Object.FindFirstObjectByType<Ch4MissionDirector>(FindObjectsInactive.Include);
            if (director == null)
            {
                EditorUtility.DisplayDialog("Chapter 4 Setup", "씬에서 Ch4MissionDirector를 찾지 못했습니다.", "확인");
                return;
            }

            if (director.scene03ParkRetreatPoint == null)
            {
                EditorUtility.DisplayDialog(
                    "연출 2 박진웅 퇴장 위치 미연결",
                    "Ch4MissionDirector의 [Scene 03 Park Retreat Point] 슬롯이 비어 있습니다!\n" +
                    "비어 있으면 박진웅이 등 뒤 10m 방향으로 자동 직진하므로 원치 않는 위치로 이동합니다.\n\n" +
                    "빈 오브젝트를 원하는 퇴장 지점에 배치한 뒤 [Scene 03 Park Retreat Point]에 연결해 주세요.",
                    "확인");
                Selection.activeGameObject = director.gameObject;
                return;
            }

            Selection.activeGameObject = director.scene03ParkRetreatPoint.gameObject;
            SceneView.FrameLastActiveSceneView();
            string standPos = director.scene03ParkStandPoint != null ? director.scene03ParkStandPoint.position.ToString("F1") : "미연결";
            string retreatPos = director.scene03ParkRetreatPoint.position.ToString("F1");
            Debug.Log($"[Ch4Setup] 연출 2 박진웅 퇴장 위치 선택 완료! 시작({standPos}) → 퇴장 목표({retreatPos}, 오브젝트: {director.scene03ParkRetreatPoint.name})");
        }

        private static void ApplyNotWalkableModifier(GameObject go, Type modifierType, bool setApplyToChildren)
        {
            Component mod = go.GetComponent(modifierType);
            if (mod == null)
            {
                mod = Undo.AddComponent(go, modifierType);
            }
            else
            {
                Undo.RecordObject(mod, "Configure Water NavMeshModifier");
            }

            SetPropertyValue(mod, "ignoreFromBuild", false);
            SetPropertyValue(mod, "overrideArea", true);
            SetPropertyValue(mod, "area", 1); // Built-in Area 1 = Not Walkable
            if (setApplyToChildren)
            {
                SetPropertyValue(mod, "applyToChildren", true);
            }
            EditorUtility.SetDirty(go);
        }

        private static int EnsureWallCollidersInternal(bool useSelectionOnly, out int alreadyHad)
        {
            alreadyHad = 0;
            int added = 0;

            if (useSelectionOnly)
            {
                foreach (var root in Selection.gameObjects)
                {
                    if (root == null) continue;
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
                    {
                        if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) continue;
                        if (ShouldSkipCharacterOrEffect(mf.gameObject)) continue;

                        if (mf.GetComponent<Collider>() != null)
                        {
                            alreadyHad++;
                            continue;
                        }

                        var mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = false;
                        EditorUtility.SetDirty(mf.gameObject);
                        added++;
                    }
                }
                return added;
            }

            var allFilters = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            // 추가 작업 전에 이미 콜라이더를 보유한 프리팹 루트를 먼저 수집해,
            // 다중 메쉬 건물 프리팹의 첫 자식 추가 후 나머지 자식이 누락되는 문제를 방지한다.
            var prefabsWithExistingCollider = new HashSet<GameObject>();
            foreach (var mf in allFilters)
            {
                if (mf == null) continue;
                GameObject prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(mf.gameObject);
                if (prefabRoot != null && !prefabsWithExistingCollider.Contains(prefabRoot)
                    && prefabRoot.GetComponentInChildren<Collider>(false) != null)
                {
                    prefabsWithExistingCollider.Add(prefabRoot);
                }
            }

            foreach (var mf in allFilters)
            {
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) continue;
                if (ShouldSkipCharacterOrEffect(mf.gameObject)) continue;
                if (!LooksLikeStructuralSurface(mf.transform)) continue;

                GameObject prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(mf.gameObject);
                bool hasExisting = mf.GetComponent<Collider>() != null
                                   || (prefabRoot != null && prefabsWithExistingCollider.Contains(prefabRoot));
                if (hasExisting)
                {
                    alreadyHad++;
                    continue;
                }

                var mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                EditorUtility.SetDirty(mf.gameObject);
                added++;
            }

            return added;
        }

        private static int CountWallObjectsWithoutCollider()
        {
            int missing = 0;
            var allFilters = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var mf in allFilters)
            {
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) continue;
                if (ShouldSkipCharacterOrEffect(mf.gameObject)) continue;
                if (!LooksLikeStructuralSurface(mf.transform)) continue;

                GameObject prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(mf.gameObject);
                bool hasExisting = mf.GetComponent<Collider>() != null
                                   || (prefabRoot != null && prefabRoot.GetComponentInChildren<Collider>(false) != null);
                if (!hasExisting) missing++;
            }
            return missing;
        }

        private static bool ShouldSkipCharacterOrEffect(GameObject go)
        {
            if (go.GetComponentInParent<Ch4EnemyUnit>() != null) return true;
            if (go.GetComponentInParent<Ch4MidBossAI>() != null) return true;
            if (go.GetComponentInParent<Ch4PlayerMotor>() != null) return true;
            if (go.GetComponentInParent<CharacterController>() != null) return true;
            if (go.GetComponentInParent<Animator>() != null) return true;
            if (go.GetComponent<ParticleSystem>() != null) return true;
            return false;
        }

        private static bool LooksLikeStructuralSurface(Transform tf)
        {
            // 본인 및 상위 2단계 이름까지 검사해 벽/건물/울타리/바닥 프리팹을 식별한다.
            Transform cur = tf;
            for (int depth = 0; depth < 3 && cur != null; depth++, cur = cur.parent)
            {
                string n = cur.name.ToLowerInvariant();
                if (n.Contains("wall") || n.Contains("building") || n.Contains("fence") || n.Contains("gate")
                    || n.Contains("floor") || n.Contains("plane") || n.Contains("roof")
                    || n.Contains("pillar") || n.Contains("academy") || n.Contains("hall") || n.Contains("dojo")
                    || n.Contains("bridge") || n.Contains("stair") || n.Contains("house") || n.Contains("temple"))
                {
                    return true;
                }

                if (n.Contains("grass") || n.Contains("rice") || n.Contains("tree") || n.Contains("sakura")
                    || n.Contains("bambo") || n.Contains("tulip") || n.Contains("plant") || n.Contains("leaf")
                    || n.Contains("leaves") || n.Contains("butterfly") || n.Contains("cloud") || n.Contains("lamp")
                    || n.Contains("coin") || n.Contains("scroll") || n.Contains("dandelion") || n.Contains("reed")
                    || n.Contains("lightshaft"))
                {
                    return false;
                }
            }
            return false;
        }

        private static bool TryComputeLocalBounds(GameObject root, out Bounds localBounds)
        {
            localBounds = default;
            var mf = root.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                localBounds = mf.sharedMesh.bounds;
                return true;
            }

            var renderers = root.GetComponentsInChildren<Renderer>(false);
            if (renderers == null || renderers.Length == 0) return false;

            Matrix4x4 invRoot = root.transform.worldToLocalMatrix;
            bool hasBounds = false;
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
                    if (!hasBounds) { localBounds = new Bounds(p, Vector3.zero); hasBounds = true; }
                    else localBounds.Encapsulate(p);
                }
            }
            return hasBounds;
        }

        private static Type FindTypeByFullName(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        private static void SetPropertyValue(object target, string propName, object value)
        {
            var prop = target.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(target, value);
            }
        }

        private static void SetEnumProperty(object target, string propName, string enumName, int fallbackInt)
        {
            var prop = target.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
            if (prop == null || !prop.CanWrite || !prop.PropertyType.IsEnum) return;

            try
            {
                object parsed = Enum.Parse(prop.PropertyType, enumName, true);
                prop.SetValue(target, parsed);
            }
            catch
            {
                prop.SetValue(target, Enum.ToObject(prop.PropertyType, fallbackInt));
            }
        }

        private static void AssignEnemyWeapon(Ch4EnemyWeaponType weaponType)
        {
            if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("Chapter 4 Setup", "적 오브젝트를 먼저 씬에서 선택해 주세요.", "확인");
                return;
            }

            foreach (var go in Selection.gameObjects)
            {
                var unit = go.GetComponent<Ch4EnemyUnit>();
                if (unit == null) unit = Undo.AddComponent<Ch4EnemyUnit>(go);
                Undo.RecordObject(unit, "Set Ch4 Enemy Weapon");
                unit.weaponType = weaponType;
                unit.behaviorMode = Ch4EnemyBehaviorMode.Auto;
                EditorUtility.SetDirty(unit);
            }
            Debug.Log($"[Ch4Setup] {Selection.gameObjects.Length}명의 적에게 무기 [{weaponType}] 설정 완료.");
        }

        private static void AssignEnemyPart(Ch4CombatPart part)
        {
            if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("Chapter 4 Setup", "소속을 변경할 적 오브젝트를 먼저 씬에서 선택해 주세요.", "확인");
                return;
            }

            foreach (var go in Selection.gameObjects)
            {
                var unit = go.GetComponent<Ch4EnemyUnit>();
                if (unit == null) unit = Undo.AddComponent<Ch4EnemyUnit>(go);
                Undo.RecordObject(unit, "Set Ch4 Enemy CombatPart");
                unit.combatPart = part;
                EditorUtility.SetDirty(unit);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[Ch4Setup] {Selection.gameObjects.Length}명의 적 소속을 [{part}]로 설정 완료.");
        }

        private static Transform MakeAnchor(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static T LoadAsset<T>(string assetPath) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(assetPath);
        }

        private const string StoryFontConfigAssetPath = "Assets/Scripts/Woong/Scripts/4Cp/Resources/Ch4StoryFontConfig.asset";
        private const string WoongSettingsCanvasPrefabPath = "Assets/Scripts/Woong/Scripts/UI/SettingsCanvas.prefab";

        [InitializeOnLoadMethod]
        private static void EnsureStoryFontConfigOnEditorLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
                EnsureStoryFontConfigAsset(silent: true);
            };
        }

        private static Ch4StoryFontConfig EnsureStoryFontConfigAsset(bool silent)
        {
            const string folder = "Assets/Scripts/Woong/Scripts/4Cp/Resources";
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }

            var cfg = AssetDatabase.LoadAssetAtPath<Ch4StoryFontConfig>(StoryFontConfigAssetPath);
            bool created = false;
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<Ch4StoryFontConfig>();
                AssetDatabase.CreateAsset(cfg, StoryFontConfigAssetPath);
                created = true;
            }

            var jua = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BMJUA_ttf.ttf");
            var nanum = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/NanumGothic-Regular.ttf");
            var settingsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WoongSettingsCanvasPrefabPath);
            bool changed = created;
            if (jua != null && cfg.juaFont != jua) { cfg.juaFont = jua; changed = true; }
            if (nanum != null && cfg.nanumGothicFont != nanum) { cfg.nanumGothicFont = nanum; changed = true; }
            if (settingsPrefab != null && cfg.settingsCanvasPrefab != settingsPrefab) { cfg.settingsCanvasPrefab = settingsPrefab; changed = true; }

            if (changed)
            {
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();
                if (!silent)
                {
                    Debug.Log("[Ch4Setup] Ch4StoryFontConfig.asset 생성/갱신 완료 (BMJUA + NanumGothic-Regular + Woong/UI/SettingsCanvas.prefab).");
                }
            }
            return cfg;
        }

        [MenuItem("Tools/Chapter 4/11. Install Woong SettingsCanvas ESC UI & EventSystem (Ch_4 · Helicopter 적용)")]
        public static void InstallSharedSettingsAndEventSystem()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || string.IsNullOrEmpty(activeScene.path))
            {
                EditorUtility.DisplayDialog("Chapter 4 Setup", "저장된 Ch_4 또는 Helicopter 씬을 먼저 열어 주세요.", "확인");
                return;
            }

            GameObject woongSettingsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WoongSettingsCanvasPrefabPath);
            if (woongSettingsPrefab == null)
            {
                EditorUtility.DisplayDialog("Chapter 4 Setup", $"프리팹을 찾지 못했습니다:\n{WoongSettingsCanvasPrefabPath}", "확인");
                return;
            }

            // 1) 변경 전 현재 씬(미저장 편집 포함) 백업 생성
            Directory.CreateDirectory("Logs");
            string backupPath = $"Logs/Before-Settings-{activeScene.name}-{DateTime.Now:yyyyMMdd-HHmmss}.unity";
            if (!EditorSceneManager.SaveScene(activeScene, backupPath, saveAsCopy: true))
            {
                EditorUtility.DisplayDialog("Chapter 4 Setup", "씬 백업 생성에 실패해 설치를 중단했습니다.", "확인");
                return;
            }

            // 2) 빌드 포함용 공용 설정 에셋(BMJUA + NanumGothic-Regular + Woong SettingsCanvas.prefab) 보장
            EnsureStoryFontConfigAsset(silent: false);

            // 3) 기존 구형/중복 ESC 설정 오브젝트 정리 후 Woong/Scripts/UI/SettingsCanvas.prefab 프리팹 인스턴스 배치
            int removedLegacy = 0;
            int installedSettings = 0;
            int installedEventSystem = 0;

            var existingRoots = new HashSet<GameObject>();
            foreach (var root in activeScene.GetRootGameObjects())
            {
                if (root == null) continue;
                bool hasSettings = root.GetComponentInChildren<GameSettingsPanel>(true) != null
                                   || root.GetComponentInChildren<GameAudioSettings>(true) != null;
                if (hasSettings)
                {
                    existingRoots.Add(root);
                }
            }

            GameObject keptWoongInstance = null;
            foreach (var root in existingRoots)
            {
                bool isWoongPrefabInstance = PrefabUtility.GetCorrespondingObjectFromSource(root) == woongSettingsPrefab;
                if (isWoongPrefabInstance && keptWoongInstance == null)
                {
                    keptWoongInstance = root;
                }
                else
                {
                    Undo.DestroyObjectImmediate(root);
                    removedLegacy++;
                }
            }

            if (keptWoongInstance == null)
            {
                keptWoongInstance = PrefabUtility.InstantiatePrefab(woongSettingsPrefab, activeScene) as GameObject;
                if (keptWoongInstance != null)
                {
                    keptWoongInstance.name = "SettingsCanvas";
                    Undo.RegisterCreatedObjectUndo(keptWoongInstance, "Install Woong SettingsCanvas Prefab");
                    installedSettings = 1;
                }
            }

            if (keptWoongInstance != null)
            {
                keptWoongInstance.SetActive(true);
                var audio = keptWoongInstance.GetComponentInChildren<GameAudioSettings>(true);
                if (audio != null)
                {
                    audio.gameObject.SetActive(true);
                    audio.enabled = true;
                }
                var panel = keptWoongInstance.GetComponentInChildren<GameSettingsPanel>(true);
                if (panel != null)
                {
                    panel.gameObject.SetActive(false);
                }
                var canvas = keptWoongInstance.GetComponentInChildren<Canvas>(true);
                if (canvas != null && canvas.sortingOrder < 1000)
                {
                    canvas.sortingOrder = 1000;
                }
                EditorUtility.SetDirty(keptWoongInstance);
            }

            // 4) EventSystem (InputSystemUIInputModule 포함) 보장 -> Alt+F4 SaveDialog 및 ESC 버튼 클릭 정상화
            var existingEs = activeScene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<EventSystem>(true))
                .FirstOrDefault();

            if (existingEs == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
                SceneManager.MoveGameObjectToScene(esGo, activeScene);
                Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
                installedEventSystem = 1;
            }
            else
            {
                if (existingEs.GetComponent<InputSystemUIInputModule>() == null)
                {
                    var legacy = existingEs.GetComponent<StandaloneInputModule>();
                    if (legacy != null) legacy.enabled = false;
                    Undo.AddComponent<InputSystemUIInputModule>(existingEs.gameObject);
                }
                EditorUtility.SetDirty(existingEs.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            string settingsStatus = installedSettings > 0
                ? $"Woong SettingsCanvas.prefab 새로 배치 (구형 {removedLegacy}개 교체)"
                : $"이미 Woong SettingsCanvas.prefab 연결됨 (중복 {removedLegacy}개 정리)";

            string summary = $"[{activeScene.name}] Woong SettingsCanvas ESC UI 설치 완료!\n\n" +
                             $"- 백업 저장 위치: {backupPath}\n" +
                             $"- ESC 설정 UI: {settingsStatus}\n" +
                             $"- 프리팹 경로: {WoongSettingsCanvasPrefabPath}\n" +
                             $"- EventSystem(Alt+F4/UI 클릭용): {(installedEventSystem > 0 ? "새로 설치됨" : "이미 존재함 (InputSystemUIInputModule 확인)")}\n" +
                             "- 공용 설정 에셋(폰트 + SettingsCanvas 프리팹): 적용 완료\n\n" +
                             "씬이 자동 저장되었습니다. Ch_4와 Helicopter 씬 모두에서 실행해 두면 씬 파일에도 프리팹이 영구 저장됩니다.";
            Debug.Log("[Ch4Setup] " + summary.Replace("\n", " | "));
            EditorUtility.DisplayDialog("Woong SettingsCanvas ESC UI 설치 완료", summary, "확인");
        }

        [MenuItem("Tools/Chapter 4/12. Optimize Scene Loading & Size (Ch_4 · Helicopter 경량화 · 백업 자동 생성)")]
        public static void OptimizeCurrentSceneForFastLoading()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || string.IsNullOrEmpty(activeScene.path))
            {
                EditorUtility.DisplayDialog("Scene Optimizer", "저장된 Ch_4 또는 Helicopter 씬을 먼저 열어 주세요.", "확인");
                return;
            }

            bool isHeliScene = string.Equals(activeScene.name, "Helicopter", StringComparison.OrdinalIgnoreCase);
            bool isCh4Scene = string.Equals(activeScene.name, "Ch_4", StringComparison.OrdinalIgnoreCase);

            if (!isHeliScene && !isCh4Scene)
            {
                EditorUtility.DisplayDialog(
                    "Scene Optimizer",
                    $"현재 열린 씬 [{activeScene.name}]은 Ch_4 또는 Helicopter 씬이 아닙니다.\n안전하게 작업하기 위해 Ch_4.unity 또는 Helicopter.unity를 연 뒤 실행해 주세요.",
                    "확인");
                return;
            }

            string confirmMsg = isHeliScene
                ? "Helicopter.unity (현재 ~41MB)를 공중전 전용으로 대폭 경량화합니다.\n\n" +
                  "수행 내용:\n" +
                  "1. Logs 폴더에 원본 백업 자동 저장\n" +
                  "2. 공중전에서 쓰지 않는 지상 AI·차량·NPC·가게·폰·미션·지상 UI·여분 카메라 제거\n" +
                  "3. Directional Light 외 180여 개 지상 가로등·실내 라이트 제거\n" +
                  "4. 지상 장식물(y < 55m)의 불필요한 수천 개 Mesh/Box 콜라이더 제거 (건물 외형·헬기·구역 유지)\n\n" +
                  "진행할까요?"
                : "Ch_4.unity의 로딩 속도 및 프레임 최적화를 수행합니다.\n\n" +
                  "수행 내용:\n" +
                  "1. Logs 폴더에 원본 백업 자동 저장\n" +
                  "2. 정적 배경 건축물·바닥·담장에 Static Batching 플래그 적용 (드로우콜·로딩 절감)\n" +
                  "3. 작은 꽃·풀·갈대 등 장식 프롭의 불필요한 콜라이더·그림자 정리\n" +
                  "4. Ch_4 폴더 내 미사용 중복 NavMesh 에셋 점검 및 안내\n\n" +
                  "진행할까요?";

            if (!EditorUtility.DisplayDialog("씬 로딩 최적화 확인", confirmMsg, "백업 후 최적화 실행", "취소"))
            {
                return;
            }

            Directory.CreateDirectory("Logs");
            string backupPath = $"Logs/Before-Optimize-{activeScene.name}-{DateTime.Now:yyyyMMdd-HHmmss}.unity";
            if (!EditorSceneManager.SaveScene(activeScene, backupPath, saveAsCopy: true))
            {
                EditorUtility.DisplayDialog("Scene Optimizer", "백업 생성에 실패하여 최적화를 중단했습니다.", "확인");
                return;
            }

            long beforeBytes = File.Exists(activeScene.path) ? new FileInfo(activeScene.path).Length : 0;
            string report;
            if (isHeliScene)
            {
                report = OptimizeHelicopterSceneInternal(activeScene);
            }
            else
            {
                report = OptimizeCh4SceneInternal(activeScene);
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();

            long afterBytes = File.Exists(activeScene.path) ? new FileInfo(activeScene.path).Length : 0;
            string sizeLine = $"씬 파일 크기: {beforeBytes / (1024f * 1024f):F2} MB → {afterBytes / (1024f * 1024f):F2} MB";
            string finalMsg = $"[{activeScene.name}] 최적화 완료!\n\n{sizeLine}\n백업 파일: {backupPath}\n\n{report}";
            Debug.Log("[Ch4Optimizer] " + finalMsg.Replace("\n", " | "));
            EditorUtility.DisplayDialog("씬 로딩 최적화 완료", finalMsg, "확인");
        }

        private static string OptimizeHelicopterSceneInternal(Scene scene)
        {
            // 절대 건드리면 안 되는 핵심 루트/오브젝트 보호 집합
            var protectedTransforms = new HashSet<Transform>();
            var roots = scene.GetRootGameObjects();
            void ProtectHierarchy(Transform t)
            {
                if (t == null) return;
                for (Transform p = t; p != null; p = p.parent) protectedTransforms.Add(p);
                foreach (var c in t.GetComponentsInChildren<Transform>(true)) protectedTransforms.Add(c);
            }

            foreach (var r in roots)
            {
                foreach (var ph in r.GetComponentsInChildren<PlayerHelicopterController>(true))
                {
                    ProtectHierarchy(ph.transform);
                    if (ph.domeCenter != null) ProtectHierarchy(ph.domeCenter);
                }
                foreach (var eh in r.GetComponentsInChildren<EnemyHelicopterAI>(true))
                {
                    ProtectHierarchy(eh.transform);
                    if (eh.domeCenter != null) ProtectHierarchy(eh.domeCenter);
                    if (eh.phase1Center != null) ProtectHierarchy(eh.phase1Center);
                    if (eh.oceanZoneCenter != null) ProtectHierarchy(eh.oceanZoneCenter);
                }
                foreach (var gs in r.GetComponentsInChildren<GameAudioSettings>(true)) ProtectHierarchy(gs.transform.root);
                foreach (var es in r.GetComponentsInChildren<EventSystem>(true)) ProtectHierarchy(es.transform.root);
                foreach (var pm in r.GetComponentsInChildren<PlayerMove>(true)) ProtectHierarchy(pm.transform);
            }

            int removedObjects = 0;
            int removedLights = 0;
            int removedColliders = 0;
            int removedGroundScripts = 0;

            // 1) 공중전에서 전혀 사용하지 않는 지상 전용 매니저/NPC/차량/미션/UI 오브젝트 정리
            string[] deadRootOrObjNames =
            {
                "NavigationScreenCanvas", "PhoneScreenCanvas", "ChiefPhoneCall_UI", "AimdotCanvas",
                "Tutorial UI", "Broker Mission UI", "Special order story UI", "First event mission UI",
                "Mechanic mission UI", "Backdoor mission UI", "UICanvas", "SnowWeatherCanvas", "TorWeatherCanvas",
                "NavigationCamera", "NavigationOverviewCamera", "NavigationUICamera", "Finale cinematic camera",
                "Night Mission - Missing Broker", "Story mission milestones", "Mok Navigation Map"
            };

            var toDestroy = new List<GameObject>();
            foreach (var r in roots)
            {
                foreach (var tr in r.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null || protectedTransforms.Contains(tr)) continue;
                    GameObject go = tr.gameObject;

                    // 지상 전용 NPC/차량/강도/오토바이/상점/주유기/미션 오브젝트 통째로 제거
                    if (go.GetComponent<CarMov>() != null
                        || go.GetComponent<NPCControl>() != null
                        || go.GetComponent<CitizenCombat>() != null
                        || go.GetComponent<RobberAI>() != null
                        || go.GetComponent<PoliceControl>() != null
                        || go.GetComponent<MotorcycleController>() != null
                        || go.GetComponent<FuelNozzle>() != null
                        || go.GetComponent<BrokerMission>() != null
                        || go.GetComponent<SpecialOrderMission>() != null
                        || go.GetComponent<BackdoorMission>() != null
                        || go.GetComponent<MechanicMission>() != null
                        || go.GetComponent<VenueFinale>() != null
                        || go.GetComponent<StoryTutorial>() != null
                        || go.GetComponent<ChiefPhoneCallEvent>() != null
                        || go.GetComponent<TornadoManager>() != null
                        || go.GetComponent<WeatherManager>() != null
                        || go.GetComponent<OrderManager>() != null
                        || go.GetComponent<OrderGenerator>() != null)
                    {
                        toDestroy.Add(go);
                        continue;
                    }

                    for (int k = 0; k < deadRootOrObjNames.Length; k++)
                    {
                        if (string.Equals(go.name, deadRootOrObjNames[k], StringComparison.OrdinalIgnoreCase))
                        {
                            toDestroy.Add(go);
                            break;
                        }
                    }
                }
            }

            foreach (var go in toDestroy.Distinct())
            {
                if (go == null) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(go))
                {
                    // 프리팹 하위 자식이면 비활성화, 프리팹 루트면 안전하게 제거
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    {
                        UnityEngine.Object.DestroyImmediate(go);
                        removedObjects++;
                    }
                    else
                    {
                        go.SetActive(false);
                        removedObjects++;
                    }
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(go);
                    removedObjects++;
                }
            }

            // 2) Directional Light 외 수백 개의 지상 가로등·실내 포인트/스팟 라이트 제거
            foreach (var r in scene.GetRootGameObjects())
            {
                foreach (var l in r.GetComponentsInChildren<Light>(true))
                {
                    if (l == null || l.type == LightType.Directional || protectedTransforms.Contains(l.transform)) continue;
                    if (PrefabUtility.IsPartOfPrefabInstance(l.gameObject) && !PrefabUtility.IsAnyPrefabInstanceRoot(l.gameObject))
                    {
                        l.enabled = false;
                    }
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(l);
                    }
                    removedLights++;
                }

                // 3) 지상 장식물(y < 55m)의 불필요한 수천 개 콜라이더 제거 (공중전은 고도 85~185m에서 진행!)
                //    바다/바닥 평면이나 보호 대상은 유지하고 일반 지상 소품/건물 하단 콜라이더 부하만 제거
                foreach (var col in r.GetComponentsInChildren<Collider>(true))
                {
                    if (col == null || protectedTransforms.Contains(col.transform)) continue;
                    string n = col.gameObject.name.ToLowerInvariant();
                    if (n.Contains("ocean") || n.Contains("water") || n.Contains("sea") || n.Contains("dome")) continue;
                    if (col.bounds.max.y > 68f) continue; // 초고층 빌딩 상단 충돌은 유지

                    if (PrefabUtility.IsPartOfPrefabInstance(col.gameObject))
                    {
                        col.enabled = false;
                    }
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(col);
                    }
                    removedColliders++;
                }

                // 4) 지상 소품에 붙어 있는 불필요한 AudioSource / Rigidbody 정리
                foreach (var rb in r.GetComponentsInChildren<Rigidbody>(true))
                {
                    if (rb == null || protectedTransforms.Contains(rb.transform)) continue;
                    rb.isKinematic = true;
                    rb.detectCollisions = false;
                    removedGroundScripts++;
                }
            }

            return $"- 지상 불필요 AI·차량·미션·UI 오브젝트 정리: {removedObjects}개\n" +
                   $"- 지상 포인트/스팟 라이트 정리: {removedLights}개\n" +
                   $"- 저고도(y<68m) 불필요 물리 콜라이더 정리: {removedColliders}개\n" +
                   $"- 지상 불필요 Rigidbody 비활성화: {removedGroundScripts}개\n\n" +
                   "팁: Assets/Scripts/Woong/Scripts/helicopter/JJinCityTest.unity (47.5MB 테스트 백업 씬)이\n" +
                   "빌드 설정(Build Profiles)에 들어 있지 않은지 함께 확인하면 빌드 용량도 크게 줄어듭니다.";
        }

        private static string OptimizeCh4SceneInternal(Scene scene)
        {
            int batchedCount = 0;
            int cleanedFoliageCols = 0;
            int disabledTinyShadows = 0;
            int unusedNavFiles = 0;

            string[] staticEnvKeywords = { "wall", "floor", "ground", "roof", "bridge", "pavilion", "rock", "pillar", "fence", "gate", "building", "house", "stair", "tile", "road", "stone", "pagoda", "temple" };
            string[] tinyFoliageKeywords = { "flower", "grass", "petal", "lily", "reed", "leaf", "weed", "fern", "lotus", "blossom" };

            foreach (var r in scene.GetRootGameObjects())
            {
                foreach (var tr in r.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null) continue;
                    GameObject go = tr.gameObject;
                    if (go.GetComponentInParent<Ch4EnemyUnit>() != null
                        || go.GetComponentInParent<Ch4MidBossAI>() != null
                        || go.GetComponentInParent<Ch4MissionDirector>() != null
                        || go.GetComponentInParent<Animator>() != null)
                    {
                        continue;
                    }

                    string n = go.name.ToLowerInvariant();

                    // 1) 작은 꽃·풀 장식 프롭의 불필요한 콜라이더 및 그림자 끄기
                    bool isTinyFoliage = false;
                    for (int i = 0; i < tinyFoliageKeywords.Length; i++)
                    {
                        if (n.Contains(tinyFoliageKeywords[i])) { isTinyFoliage = true; break; }
                    }
                    if (isTinyFoliage)
                    {
                        var col = go.GetComponent<Collider>();
                        if (col != null && col.enabled && go.GetComponent<Ch4CoverObject>() == null)
                        {
                            col.enabled = false;
                            cleanedFoliageCols++;
                        }
                        var mr = go.GetComponent<MeshRenderer>();
                        if (mr != null && mr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
                        {
                            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            disabledTinyShadows++;
                        }
                        continue;
                    }

                    // 2) 움직이지 않는 정적 환경 건축물에 Static Batching 플래그 적용 (드로우콜 대폭 절감)
                    bool isStaticEnv = false;
                    for (int i = 0; i < staticEnvKeywords.Length; i++)
                    {
                        if (n.Contains(staticEnvKeywords[i])) { isStaticEnv = true; break; }
                    }
                    if (isStaticEnv && go.GetComponent<MeshRenderer>() != null && go.GetComponent<Rigidbody>() == null)
                    {
                        var flags = GameObjectUtility.GetStaticEditorFlags(go);
                        if ((flags & StaticEditorFlags.BatchingStatic) == 0)
                        {
                            GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.BatchingStatic);
                            batchedCount++;
                        }
                    }
                }
            }

            // 3) Ch_4 폴더 내 미사용 중복 NavMesh 에셋 감지 (예: NavMesh-Ch4_NavMeshSurface 1.asset 등)
            string ch4Folder = Path.GetDirectoryName(scene.path)?.Replace("\\", "/") + "/Ch_4";
            if (AssetDatabase.IsValidFolder(ch4Folder))
            {
                var activeNavData = new HashSet<string>();
                Type surfaceType = FindTypeByFullName("Unity.AI.Navigation.NavMeshSurface");
                if (surfaceType != null)
                {
                    var prop = surfaceType.GetProperty("navMeshData", BindingFlags.Public | BindingFlags.Instance);
                    foreach (var s in UnityEngine.Object.FindObjectsByType(surfaceType, FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        if (prop?.GetValue(s) is NavMeshData nd)
                        {
                            string p = AssetDatabase.GetAssetPath(nd);
                            if (!string.IsNullOrEmpty(p)) activeNavData.Add(p);
                        }
                    }
                }

                string[] guids = AssetDatabase.FindAssets("t:NavMeshData", new[] { ch4Folder });
                foreach (var g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (!activeNavData.Contains(p))
                    {
                        unusedNavFiles++;
                    }
                }
            }

            string navNote = unusedNavFiles > 0
                ? $"- 미사용 중복 NavMesh 에셋 {unusedNavFiles}개 감지됨 (Ch_4/ 폴더에서 사용 안 하는 구버전 NavMesh 에셋 삭제 권장)"
                : "- 중복 NavMesh 에셋 없음";

            return $"- 정적 건축물 Static Batching 적용: {batchedCount}개\n" +
                   $"- 소형 풀·꽃 장식 불필요 콜라이더 비활성화: {cleanedFoliageCols}개\n" +
                   $"- 소형 풀·꽃 불필요 그림자 캐스팅 해제: {disabledTinyShadows}개\n" +
                   navNote + "\n\n" +
                   "참고: Ch_4에서 헬기 탑승 연출 시작 시 Helicopter 씬을 백그라운드 프리로드(Ch4AsyncSceneLoader)하여\n" +
                   "실제 전환 체감 로딩 시간을 크게 줄여두었습니다.";
        }
    }
}
#endif

