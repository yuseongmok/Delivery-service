#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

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
            var existing = Object.FindFirstObjectByType<Ch4MissionDirector>();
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
                EditorUtility.SetDirty(go);
            }
            Debug.Log("[Ch4Setup] 선택한 오브젝트에 Ch4MidBossAI(박진웅의 오른팔) 설정 완료.");
        }

        [MenuItem("Tools/Chapter 4/4. Selected -> 은엄폐 오브젝트 (Ch4CoverObject)")]
        public static void MarkSelectedAsCover()
        {
            if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("Chapter 4 Setup", "은엄폐물로 지정할 오브젝트를 선택해 주세요.", "확인");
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

        private static Transform MakeAnchor(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static T LoadAsset<T>(string assetPath) where T : Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(assetPath);
        }
    }
}
#endif

