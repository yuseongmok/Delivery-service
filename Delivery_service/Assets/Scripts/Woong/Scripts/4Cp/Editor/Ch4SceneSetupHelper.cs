#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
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

        [MenuItem("Tools/Chapter 4/3. Selected -> 중간 보스 (박진웅의 오른팔)")]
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
                boss.bossDisplayName = "박진웅의 오른팔";
                if (boss.maxHealth < 2000) boss.maxHealth = 2800;
                EditorUtility.SetDirty(go);
            }
            Debug.Log("[Ch4Setup] 선택한 오브젝트에 Ch4MidBossAI(박진웅의 오른팔) 설정 완료.");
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
            SetEnumProperty(surface, "collectObjects", "All", 0);
            SetEnumProperty(surface, "useGeometry", "PhysicsColliders", 1);
            SetPropertyValue(surface, "overrideVoxelSize", true);
            SetPropertyValue(surface, "voxelSize", 0.12f);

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

            string summary = "Ch4 NavMesh 베이크 완료!\n\n" +
                             $"- 이동형 적 NavMesh 인식 성공: {onNav}명\n" +
                             $"- NavMesh 밖(또는 고지대/미배치): {offNav}명 (저격수 고정 {snipers}명 제외)\n\n" +
                             "Scene 뷰에서 파란색 NavMesh가 출입구는 이어지고 회담장 벽 자리는 끊겨 있는지 확인한 뒤,\n" +
                             "Ctrl+S로 씬을 저장해 주세요.\n" +
                             "(특정 벽 아래로 파란 영역이 이어진다면 해당 벽을 선택하고 [7. Selected Wall -> NavMeshObstacle]을 실행하세요.)";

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
    }
}
#endif

