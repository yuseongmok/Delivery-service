using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace DeliveryService.Mok
{
    // YamajakiChapter에 "묶인 손" 납치실과 셔터 밖 추격·매장 뒷문 연출 자리를 만들어 씬에 저장한다.
    // 납치실은 지도 아래 별도 공간(지하)에 짓고, 셔터 밖은 이미 있는 코너 상점 셔터와 빨간 카트, 매장 뒷문을 쓴다.
    public static class YamajakiCaptivityBuilder
    {
        const string ScenePath = "Assets/Scenes/YamajakiChapter.unity";
        const string RootName = "11 납치실 • 묶인 손";
        static readonly Vector3 RoomOrigin = new Vector3(40f, -40f, 120f);
        const string Generic = "Assets/Synty/PolygonGeneric/Prefabs/";
        const string Heist = "Assets/Synty/PolygonHeist/Prefab/";

        [MenuItem("Tools/Mok/Yamajaki/Build Captivity Mission")]
        public static string Build()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
            // 현재 편집 상태까지 포함해 백업한다.
            string backupDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "SceneBackups");
            Directory.CreateDirectory(backupDir);
            string backup = Path.Combine(backupDir, "YamajakiChapter_before_captivity_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
            if (scene.isDirty) EditorSceneManager.SaveScene(scene, backup, true); else File.Copy(ScenePath, backup, true);

            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (old) UnityEngine.Object.DestroyImmediate(old);
            var chapter = UnityEngine.Object.FindFirstObjectByType<ChpaterYamajaki>(FindObjectsInactive.Include);
            if (!chapter) throw new InvalidOperationException("ChpaterYamajaki 없음");

            var root = new GameObject(RootName);
            var mission = root.AddComponent<YamajakiCaptivityMission>();
            mission.chapter = chapter;
            mission.player = chapter.player ? chapter.player.GetComponent<PlayerCombat>() : UnityEngine.Object.FindFirstObjectByType<PlayerCombat>(FindObjectsInactive.Include);

            BuildRoom(root.transform, mission);
            BuildActors(root.transform, mission, chapter);
            BuildOutside(root.transform, mission);
            BuildUI(root.transform, mission);

            EditorUtility.SetDirty(mission);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "backup=" + backup;
        }

        // ───────── 납치실 ─────────
        static Material concrete, wallMat, darkMetal, shutterMat, buttonRed;
        static void Materials()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Material M(string n, Color c, float smooth = .15f, float metal = 0) { var m = new Material(shader) { name = n }; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); return m; }
            string dir = "Assets/Scripts/Mok/Art/Yamajaki"; Directory.CreateDirectory(dir);
            Material Save(Material m) { string p = dir + "/" + m.name + ".mat"; var existing = AssetDatabase.LoadAssetAtPath<Material>(p); if (existing) return existing; AssetDatabase.CreateAsset(m, p); return m; }
            concrete = Save(M("납치실 콘크리트 바닥", new Color(.33f, .33f, .32f)));
            wallMat = Save(M("납치실 벽", new Color(.42f, .43f, .41f)));
            darkMetal = Save(M("납치실 어두운 철제", new Color(.17f, .18f, .19f), .35f, .6f));
            shutterMat = Save(M("납치실 셔터", new Color(.52f, .54f, .55f), .3f, .55f));
            buttonRed = Save(M("셔터 스위치 버튼", new Color(.78f, .12f, .08f), .5f));
        }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool collider = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name;
            g.transform.SetParent(parent, false); g.transform.localPosition = center; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        static Transform Point(Transform parent, string name, Vector3 local, float yaw)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = local; t.localRotation = Quaternion.Euler(0, yaw, 0); return t;
        }

        // Synty 소품을 원하는 크기(가장 긴 변 또는 높이)에 맞춰 바닥에 놓는다.
        static GameObject Prop(Transform parent, string path, Vector3 local, float yaw, float height = 0, string name = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) { Debug.LogWarning("Synty 소품 없음: " + path); return null; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (name != null) g.name = name;
            g.transform.localPosition = local; g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            if (height > 0)
            {
                var b = Bounds(g); if (b.size.y > .01f) g.transform.localScale *= height / b.size.y;
            }
            var bounds = Bounds(g); g.transform.position += Vector3.up * (parent.TransformPoint(local).y - bounds.min.y);
            return g;
        }

        // 소품을 지정한 크기(월드 x·y·z)에 정확히 맞춘다. 원본 비율이 맞지 않는 선반 같은 소품에 쓴다.
        static GameObject Fit(Transform parent, string path, Vector3 local, Vector3 size, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) { Debug.LogWarning("Synty 소품 없음: " + path); return null; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent); g.name = name;
            g.transform.localPosition = local; g.transform.localRotation = Quaternion.identity;
            var b = Bounds(g);
            // 긴 변이 z(선반 줄 방향)로 가게 돌린다.
            if (b.size.x > b.size.z) { g.transform.localRotation = Quaternion.Euler(0, 90, 0); b = Bounds(g); }
            var s = g.transform.localScale;
            var world = new Vector3(size.x / Mathf.Max(.01f, b.size.x), size.y / Mathf.Max(.01f, b.size.y), size.z / Mathf.Max(.01f, b.size.z));
            // 90도 돌린 경우 로컬 x·z 축이 월드 z·x와 바뀐다.
            g.transform.localScale = g.transform.localRotation == Quaternion.identity ? Vector3.Scale(s, world) : Vector3.Scale(s, new Vector3(world.z, world.y, world.x));
            b = Bounds(g); g.transform.position += new Vector3(parent.TransformPoint(local).x - b.center.x, parent.TransformPoint(local).y - b.min.y, parent.TransformPoint(local).z - b.center.z);
            return g;
        }

        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        static void BuildRoom(Transform root, YamajakiCaptivityMission m)
        {
            Materials();
            var room = new GameObject("납치실 (지하 별도 공간)").transform; room.SetParent(root, false); room.position = RoomOrigin;
            m.roomRoot = room.gameObject;
            var shell = new GameObject("벽과 바닥").transform; shell.SetParent(room, false);
            const float H = 3.6f;
            // 방은 남북으로 길다: 남쪽 끝 의자와 문, 북쪽 끝(z=N) 셔터와 스위치. 사이를 엄폐물 따라 건너간다.
            const float N = 19.4f; float midZ = (N - 4.6f) * .5f, len = N + 4.6f;
            Box(shell, "바닥", new Vector3(1, -.1f, midZ), new Vector3(14, .2f, len + .2f), concrete);
            Box(shell, "천장", new Vector3(1, H + .1f, midZ), new Vector3(14, .2f, len + .2f), wallMat);
            Box(shell, "남쪽 벽", new Vector3(0, H / 2, -4.6f), new Vector3(12.4f, H, .2f), wallMat);
            Box(shell, "서쪽 벽", new Vector3(-6.1f, H / 2, midZ), new Vector3(.2f, H, len + .2f), wallMat);
            // 북쪽 벽: 셔터 개구부(x 1.5~4.5, 높이 2.8)
            Box(shell, "북쪽 벽 서측", new Vector3(-2.3f, H / 2, N), new Vector3(7.6f, H, .2f), wallMat);
            Box(shell, "북쪽 벽 동측", new Vector3(5.3f, H / 2, N), new Vector3(1.6f, H, .2f), wallMat);
            Box(shell, "셔터 위 벽", new Vector3(3f, 3.2f, N), new Vector3(3f, .8f, .2f), wallMat);
            Box(shell, "셔터 너머 막힌 벽", new Vector3(3f, 1.5f, N + 1.6f), new Vector3(3.6f, 3f, .2f), darkMetal);
            Box(shell, "셔터 너머 바닥", new Vector3(3f, -.1f, N + .8f), new Vector3(3.6f, .2f, 1.6f), concrete);
            // 동쪽 벽: 문 개구부(z -2.95~-1.85, 높이 2.2), 문 밖 짧은 복도
            Box(shell, "동쪽 벽 남측", new Vector3(6.1f, H / 2, -3.8f), new Vector3(.2f, H, 1.7f), wallMat);
            Box(shell, "동쪽 벽 북측", new Vector3(6.1f, H / 2, (N - 1.85f) * .5f), new Vector3(.2f, H, N + 1.85f), wallMat);
            Box(shell, "문 위 벽", new Vector3(6.1f, 2.9f, -2.4f), new Vector3(.2f, 1.4f, 1.1f), wallMat);
            Box(shell, "복도 끝 벽", new Vector3(8.2f, H / 2, -2.4f), new Vector3(.2f, H, 2.2f), wallMat);
            Box(shell, "복도 남벽", new Vector3(7.1f, H / 2, -3.55f), new Vector3(2.2f, H, .2f), wallMat);
            Box(shell, "복도 북벽", new Vector3(7.1f, H / 2, -1.25f), new Vector3(2.2f, H, .2f), wallMat);

            // 방 문: 경첩 축(Y 0 닫힘 / -95 열림 = 방 안쪽)
            var hinge = Point(room, "방 문 경첩 • Y 0 닫힘 / -95 열림", new Vector3(6.05f, 0, -2.95f), 0);
            var door = Prop(hinge, Heist + "Environment/SM_Env_Door_01.prefab", Vector3.zero, 0, 0, "방 문");
            if (door)
            {
                // 문짝 크기와 방향을 개구부(폭 1.1, 높이 2.15)에 맞춘다: 경첩에서 +Z로 뻗게 한다.
                var b = Bounds(door); float width = Mathf.Max(b.size.x, b.size.z);
                if (b.size.x > b.size.z) door.transform.localRotation = Quaternion.Euler(0, 90, 0);
                door.transform.localScale = Vector3.Scale(door.transform.localScale, new Vector3(1.08f / width, 2.15f / b.size.y, 1.08f / width));
                b = Bounds(door); door.transform.position += new Vector3(hinge.position.x - b.center.x, hinge.position.y - b.min.y, hinge.position.z - b.min.z);
            }
            else Box(hinge, "방 문", new Vector3(0, 1.075f, .54f), new Vector3(.06f, 2.15f, 1.08f), darkMetal);
            m.roomDoor = hinge;

            // 방 셔터(말려 올라가는 슬랫)와 수납함
            var shutterGroup = new GameObject("방 셔터 • 위로 말려 올라감").transform; shutterGroup.SetParent(room, false); shutterGroup.localPosition = new Vector3(3, 0, N - .12f);
            for (int i = 0; i < 16; i++) Box(shutterGroup, "셔터 슬랫", new Vector3(0, .09f + .175f * i, 0), new Vector3(3f, .17f, .05f), shutterMat);
            m.roomShutter = shutterGroup;
            Box(shell, "셔터 수납함", new Vector3(3, 2.98f, N - .25f), new Vector3(3.3f, .36f, .36f), darkMetal);
            Box(shell, "셔터 레일 서측", new Vector3(1.45f, 1.4f, N - .15f), new Vector3(.08f, 2.8f, .12f), darkMetal);
            Box(shell, "셔터 레일 동측", new Vector3(4.55f, 1.4f, N - .15f), new Vector3(.08f, 2.8f, .12f), darkMetal);

            // 셔터 스위치: 벽에 붙은 함과 큰 빨간 버튼. 피벗 +Z가 벽 쪽(누르는 방향)이다.
            var housing = Box(shell, "셔터 스위치 함", new Vector3(.9f, 1.25f, N - .16f), new Vector3(.32f, .42f, .12f), darkMetal);
            var press = Point(room, "셔터 스위치 • 묶인 손으로 누르기", new Vector3(.9f, 1.25f, N - .24f), 0);
            var button = Prop(press, Generic + "Props/SM_Gen_Prop_Button_01.prefab", Vector3.zero, 0, 0, "큰 버튼");
            if (button)
            {
                var b = Bounds(button); float s = .18f / Mathf.Max(.01f, Mathf.Max(b.size.x, b.size.y, b.size.z)); button.transform.localScale *= s;
                // 버튼 윗면이 방 쪽(-Z)을 보게 세운다.
                button.transform.localRotation = Quaternion.Euler(-90, 0, 0);
                b = Bounds(button); button.transform.position += press.position - b.center;
            }
            else Box(press, "큰 버튼", Vector3.zero, new Vector3(.16f, .16f, .06f), buttonRed, false);
            var pivot = new GameObject("눌림 축").transform; pivot.SetParent(press, false);
            foreach (Transform c in press.Cast<Transform>().ToArray()) if (c != pivot) c.SetParent(pivot, true);
            m.shutterSwitch = press; m.switchButton = pivot;

            // 의자와 밧줄
            var chair = Prop(room, Generic + "Props/SM_Gen_Prop_Chair_01.prefab", new Vector3(-3.5f, 0, -2.5f), 0, .95f, "결박 의자");
            Prop(room, Generic + "Props/SM_Gen_Prop_Rope_Knot_01.prefab", new Vector3(-3.1f, 0, -2.9f), 30, .12f, "풀린 밧줄 매듭");
            m.chairSeat = Point(room, "의자 자리 • 정면 차문석", new Vector3(-3.5f, 0, -2.45f), 0);
            m.stealthStart = Point(room, "잠입 시작점 • 의자 옆", new Vector3(-3.0f, 0, -1.9f), 15);

            BuildCover(room);
            Prop(room, "Assets/Synty/PolygonCity/Prefabs/Props/SM_Prop_Pallet_01.prefab", new Vector3(-4.6f, 0, 3.4f), 10, 0, "팔레트");
            Prop(room, "Assets/Synty/PolygonCity/Prefabs/Props/SM_Prop_CardboardBox_02.prefab", new Vector3(-4.4f, .15f, 3.3f), 25, .5f, "상자");
            Prop(room, "Assets/Synty/PolygonCity/Prefabs/Props/SM_Prop_Pallet_01.prefab", new Vector3(4.6f, 0, 11f), 80, 0, "팔레트");
            var table = Prop(room, "Assets/Synty/PolygonCity/Prefabs/Props/SM_Prop_Table_02.prefab", new Vector3(4.4f, 0, -3.8f), 0, .8f, "작업 탁자");

            // 조명: 긴 방을 따라 천장등을 두고, 사이사이 어두운 구간을 남긴다.
            Prop(room, Heist + "Environment/SM_Env_Ceiling_Light_01.prefab", new Vector3(-3.3f, H - .05f, -2f), 0, 0, "천장등");
            Prop(room, Heist + "Environment/SM_Env_Ceiling_Light_01.prefab", new Vector3(1.5f, H - .05f, 6f), 0, 0, "천장등");
            Prop(room, Heist + "Environment/SM_Env_Ceiling_Light_01.prefab", new Vector3(-1f, H - .05f, 12.5f), 0, 0, "천장등");
            Prop(room, Heist + "Environment/SM_Env_Ceiling_Light_01.prefab", new Vector3(2.5f, H - .05f, 17.5f), 0, 0, "천장등");
            Light(room, "의자 위 백열등", new Vector3(-3.4f, 3.1f, -2f), new Color(1f, .78f, .5f), 2.2f, 8);
            Light(room, "문 쪽 조명", new Vector3(4.5f, 3f, -3f), new Color(1f, .85f, .65f), 1.1f, 6);
            Light(room, "창고 중간 조명", new Vector3(1.5f, 3.1f, 6f), new Color(.85f, .9f, 1f), 1.3f, 9);
            Light(room, "창고 안쪽 조명", new Vector3(-1f, 3.1f, 12.5f), new Color(.85f, .9f, 1f), 1.2f, 9);
            Light(room, "셔터 쪽 조명", new Vector3(2.5f, 3.1f, 17.5f), new Color(1f, .82f, .6f), 1.5f, 9);
        }

        // 엄폐물만 다시 짓는다(방의 다른 부분과 씬의 다른 편집은 건드리지 않는다).
        [MenuItem("Tools/Mok/Yamajaki/Rebuild Captivity Cover Only")]
        public static string RebuildCover()
        {
            var m = UnityEngine.Object.FindFirstObjectByType<YamajakiCaptivityMission>(FindObjectsInactive.Include);
            if (!m || !m.roomRoot) return "no mission";
            var old = m.roomRoot.transform.Find("엄폐물 • 부하 시선 차단");
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
            BuildCover(m.roomRoot.transform);
            EditorSceneManager.MarkSceneDirty(m.gameObject.scene);
            return "cover rebuilt";
        }

        static void BuildCover(Transform room)
        {
            Materials();
            // 엄폐물: 키 큰 선반·상자 더미는 서 있어도 가리고, 한 단짜리 낮은 상자 줄은 웅크려야(Ctrl) 가린다.
            var cover = new GameObject("엄폐물 • 부하 시선 차단").transform; cover.SetParent(room, false);
            string[] crates = { "SM_Gen_Prop_Crate_01", "SM_Gen_Prop_Crate_02", "SM_Gen_Prop_Crate_03" };
            void ShelfRow(string name, float x, float z0, int count)
            {
                for (int i = 0; i < count; i++) Fit(cover, Generic + "Props/SM_Gen_Prop_Shelf_01.prefab", new Vector3(x, 0, z0 + i * 1.05f), new Vector3(.55f, 2.1f, 1.0f), name);
                Box(cover, name + " 시선 차단", new Vector3(x, 1.1f, z0 + (count - 1) * .525f), new Vector3(.6f, 2.2f, count * 1.05f + .1f), wallMat).GetComponent<Renderer>().enabled = false;
            }
            void CrateWall(string name, float x0, float z, int columns, bool tall)
            {
                for (int i = 0; i < columns * (tall ? 2 : 1); i++)
                    Prop(cover, Generic + "Props/" + crates[i % 3] + ".prefab", new Vector3(x0 + (i % columns) * .85f, i < columns ? 0 : .95f, z), i * 17, .9f, tall ? "적재 상자" : "낮은 상자");
                Box(cover, name + " 시선 차단", new Vector3(x0 + (columns - 1) * .425f, tall ? 1f : .47f, z), new Vector3(columns * .85f + .1f, tall ? 2f : .95f, .9f), wallMat).GetComponent<Renderer>().enabled = false;
            }
            // 부하(문 옆, 남동쪽)가 방 대부분을 보도록 키 큰 엄폐물은 서쪽 벽과 작은 더미로 두고,
            // 낮은 상자 줄은 부하 시야가 트인 통로에 둔다(서 있으면 보이고 웅크리면 가려진다).
            ShelfRow("창고 선반 1", -4.6f, -.5f, 4);
            CrateWall("낮은 상자 줄 1", .9f, 4.2f, 4, false);
            CrateWall("상자 더미 1", -1.6f, 6.5f, 2, true);
            ShelfRow("창고 선반 2", -4.6f, 9f, 4);
            CrateWall("낮은 상자 줄 2", -2.6f, 11.5f, 4, false);
            CrateWall("상자 더미 2", 2.4f, 13.6f, 2, true);
            CrateWall("낮은 상자 줄 3", -2.2f, 16.4f, 4, false);
        }

        static void Light(Transform parent, string name, Vector3 local, Color color, float intensity, float range)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = local;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range; l.shadows = LightShadows.Soft;
        }

        // ───────── 인물: 차문석(간부)과 부하 ─────────
        static void BuildActors(Transform root, YamajakiCaptivityMission m, ChpaterYamajaki chapter)
        {
            var room = m.roomRoot.transform;
            var controller = chapter.attacker ? chapter.attacker.runtimeAnimatorController : null;
            m.bossStand = Point(room, "차문석 추궁 자리", new Vector3(-3.5f, 0, -1.05f), 180);
            m.bossDoorway = Point(room, "차문석 문 앞", new Vector3(5.6f, 0, -2.4f), 90);
            m.bossGone = Point(room, "차문석 복도 끝", new Vector3(7.6f, 0, -2.4f), 90);
            m.guardOutside = Point(room, "부하 복도 대기", new Vector3(7.4f, 0, -2.4f), 270);
            m.guardReport = Point(room, "부하 보고 자리", new Vector3(-1.7f, 0, -1.6f), 250);
            m.guardPost = Point(room, "부하 감시 자리 • 문 옆", new Vector3(4.2f, 0, -2.7f), 270);
            m.guardRadioFacing = Point(room, "무전 받을 때 바라보는 방향 (문 쪽)", new Vector3(4.2f, 0, -2.7f), 100);

            // 인물은 방 밖(셔터 밖 추격)에도 나오므로 방이 아니라 미션 루트 아래에 둔다.
            m.boss = Actor(root, "야마자키파 간부 차문석", Heist + "Characters/SM_Chr_Male_SuitVest_01.prefab", "Character_Male_SuitVest_01", controller, m.bossStand,
                Generic + "Characters/Attachments/SM_Gen_Chr_Attach_Sunglasses_01.prefab", false);
            m.guard = Actor(root, "차문석의 부하", Heist + "Characters/SM_Chr_Male_SuitVest_01.prefab", "Character_Male_Overall_01", controller, m.guardOutside,
                Generic + "Characters/Attachments/SM_Gen_Chr_Attach_Beanie_01.prefab", true);
            var walkie = Prop(m.guard.transform, Heist + "Items/SM_Item_WalkieTalkie_01.prefab", new Vector3(.16f, 1.58f, .1f), 0, .2f, "무전기 • 귀에 대는 자리");
            if (walkie) { foreach (var c in walkie.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c); m.walkieTalkie = walkie.transform; }
        }

        static AftermathActor Actor(Transform parent, string name, string prefabPath, string outfit, RuntimeAnimatorController controller, Transform at, string hat, bool agent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent); g.name = name;
            g.transform.SetPositionAndRotation(at.position, at.rotation);
            // 같은 Heist 리그에서 옷 모델만 고른다(간부는 정장 조끼, 부하는 작업복 + 비니로 실루엣을 구분).
            foreach (Transform c in g.transform) if (c.name.StartsWith("Character_") || c.name.StartsWith("Item_")) c.gameObject.SetActive(c.name == outfit);
            var animator = g.GetComponent<Animator>();
            if (controller) animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            var actor = g.AddComponent<AftermathActor>(); actor.animator = animator;
            if (!string.IsNullOrEmpty(hat) && animator.isHuman)
            {
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                var hatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(hat);
                if (head && hatPrefab) { var h = (GameObject)PrefabUtility.InstantiatePrefab(hatPrefab, head); h.transform.localPosition = Vector3.zero; h.transform.localRotation = Quaternion.identity; h.transform.localScale = Vector3.one; }
            }
            if (agent) { var a = g.AddComponent<NavMeshAgent>(); a.radius = .3f; a.height = 1.8f; a.enabled = false; }
            return actor;
        }

        // ───────── 셔터 밖(코너 상점)과 매장 뒷문 ─────────
        static void BuildOutside(Transform root, YamajakiCaptivityMission m)
        {
            var outside = new GameObject("셔터 밖 추격 • 매장 뒷문").transform; outside.SetParent(root, false);
            // 기존 코너 상점 셔터 슬랫(지도의 납품/반송 셔터)
            var alley = GameObject.Find("07 세탁 피날레 • 후문 탈출 골목");
            if (alley) m.cornerShutterSlats = alley.transform.Cast<Transform>().Where(t => t.name == "셔터 슬랫").ToArray();
            // 납치실은 상가 12 건물 안쪽이다. 서쪽 옆문으로 빠져나와 서쪽 골목을 돌아 매장 뒷문까지 달린다(약 58m).
            var exitDoor = new Vector3(8.42f, 0, 57.34f);
            m.outsideArrival = Point(outside, "상가 12 옆문 밖 도착", exitDoor + new Vector3(-1.2f, 0, -.3f), 225);
            m.guardChaseStart = Point(outside, "부하가 뛰쳐나오는 상가 12 옆문", exitDoor + new Vector3(-.45f, 0, 0), 250);
            BuildSideDoor(outside, exitDoor);

            // 매장 뒷문 개구부(STAFF ONLY 아래)에 문짝을 단다. 평소에는 열어 둬 기존 동선을 막지 않는다.
            var lintel = GameObject.Find("후문 상인방");
            Bounds lb = lintel ? lintel.GetComponent<Renderer>().bounds : new Bounds(new Vector3(9.2f, 3.6f, 18f), new Vector3(2f, .2f, .3f));
            float width = Mathf.Clamp(lb.size.x, .9f, 2.4f);
            var hinge = Point(outside, "매장 뒷문 경첩 • Y 0 닫힘 / 100 열림(매장 안쪽)", new Vector3(lb.min.x + .02f, 0, lb.center.z), 0);
            var leaf = Box(hinge, "매장 뒷문", new Vector3(width * .5f, 1.1f, 0), new Vector3(width - .06f, 2.2f, .06f), shutterMat);
            var glass = Box(hinge, "뒷문 유리창", new Vector3(width * .5f, 1.55f, -.035f), new Vector3(width * .45f, .5f, .02f), shutterMat, false);
            const string glassPath = "Assets/Scripts/Mok/Art/Yamajaki/뒷문 유리.mat";
            var glassMat = AssetDatabase.LoadAssetAtPath<Material>(glassPath);
            if (!glassMat) { glassMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "뒷문 유리" }; glassMat.SetColor("_BaseColor", new Color(.55f, .7f, .8f)); glassMat.SetFloat("_Smoothness", .9f); AssetDatabase.CreateAsset(glassMat, glassPath); }
            glass.GetComponent<Renderer>().sharedMaterial = glassMat;
            m.backDoorLeaf = hinge; m.backDoorClosedYaw = 0; m.backDoorOpenYaw = 100;
            hinge.localRotation = Quaternion.Euler(0, 100, 0);
            m.backDoorKnock = Point(outside, "뒷문 두드리는 자리", new Vector3(lb.center.x, 0, lb.center.z + 1.25f), 180);
            // 골목 입구부터 뒷문까지 안내 지점: 건물 옆문에서 뒷문까지 NavMesh 최단 경로의 모퉁이를 5m 이상 간격으로 고른다.
            var route = new System.Collections.Generic.List<Transform>();
            var routeRoot = new GameObject("뒷문 안내 경로 • 가까이 가면 다음 표시").transform; routeRoot.SetParent(outside, false);
            if (NavMesh.SamplePosition(m.outsideArrival.position, out var from, 3, NavMesh.AllAreas) && NavMesh.SamplePosition(m.backDoorKnock.position, out var to, 3, NavMesh.AllAreas))
            {
                var path = new NavMeshPath();
                if (NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    Vector3 last = path.corners[0];
                    for (int i = 1; i < path.corners.Length - 1; i++)
                    {
                        var c = path.corners[i];
                        if (Vector3.Distance(c, last) < 5f || Vector3.Distance(c, to.position) < 4f) continue;
                        route.Add(Point(routeRoot, route.Count == 0 ? "골목 입구" : "골목 안내 " + route.Count, c, 0)); last = c;
                    }
                }
            }
            if (route.Count == 0) Debug.LogWarning("뒷문 안내 경로를 만들지 못했습니다(NavMesh 경로 없음).");
            m.backDoorRoute = route.ToArray();
            m.mingiInside = Point(outside, "민기 문 안쪽", new Vector3(lb.center.x + .3f, 0, lb.center.z - 1.6f), 0);
            m.mingiUntie = Point(outside, "민기 손 풀어 주는 자리", new Vector3(lb.center.x, 0, lb.center.z - .05f), 0);
            m.untieHands = Point(m.backDoorKnock, "묶인 손 위치", new Vector3(0, 1.2f, .6f), 0);
            m.insideShop = Point(outside, "포위 시작 • 매장 안쪽", new Vector3(lb.center.x, 0, lb.center.z - 1.8f), 180);

            // 차량 헤드라이트: 뒷마당 북쪽 골목에 선 차가 플레이어 등 뒤에서 비추며 뒷문 유리를 훑고 멈춘다.
            var car = new Vector3(lb.center.x + 1.6f, .9f, 27.4f);
            m.headlightFrom = Point(outside, "헤드라이트 시작 방향", car, 0);
            m.headlightFrom.rotation = Quaternion.LookRotation(new Vector3(lb.center.x + 3.5f, .6f, 21f) - car);
            m.headlightTo = Point(outside, "헤드라이트 멈춤 방향", car, 0);
            m.headlightTo.rotation = Quaternion.LookRotation(new Vector3(lb.center.x, 1.5f, lb.center.z) - m.headlightTo.position);
            m.headlights = new Light[2];
            for (int i = 0; i < 2; i++)
            {
                var g = new GameObject("차문석 차량 헤드라이트 " + (i + 1)); g.transform.SetParent(outside, false); g.transform.position = car + new Vector3(-.65f + i * 1.3f, 0, 0);
                var l = g.AddComponent<Light>(); l.type = LightType.Spot; l.color = new Color(1f, .96f, .85f); l.range = 26; l.spotAngle = 42; l.innerSpotAngle = 20; l.intensity = 0; l.shadows = LightShadows.None; l.enabled = false; // 플레이어 몸이 빛을 가리지 않게 그림자는 끈다
                m.headlights[i] = l;
            }
        }

        // 상가 12 서쪽 벽의 열린 옆문(문틀 안쪽 어둠 + 바깥으로 열린 문짝)
        static void BuildSideDoor(Transform parent, Vector3 at)
        {
            var g = new GameObject("상가 12 옆문 • 납치실에서 나오는 문").transform; g.SetParent(parent, false); g.position = at;
            Box(g, "문 안쪽 어둠", new Vector3(.05f, 1.1f, 0), new Vector3(.06f, 2.2f, 1.1f), darkMetal, false);
            Box(g, "문틀 위", new Vector3(-.02f, 2.25f, 0), new Vector3(.1f, .12f, 1.3f), darkMetal, false);
            Box(g, "문틀 남", new Vector3(-.02f, 1.1f, -.6f), new Vector3(.1f, 2.3f, .1f), darkMetal, false);
            Box(g, "문틀 북", new Vector3(-.02f, 1.1f, .6f), new Vector3(.1f, 2.3f, .1f), darkMetal, false);
            var hinge = Point(g, "옆문 경첩 • 바깥으로 열림", new Vector3(-.04f, 0, .55f), 0);
            Box(hinge, "옆문 문짝", new Vector3(0, 1.1f, -.54f), new Vector3(.05f, 2.15f, 1.06f), shutterMat, false);
            hinge.localRotation = Quaternion.Euler(0, 110, 0);
        }

        // ───────── UI: 목표 원문과 미션 제목 카드 ─────────
        static void BuildUI(Transform root, YamajakiCaptivityMission m)
        {
            var canvasGo = new GameObject("묶인 손 UI", typeof(RectTransform)); canvasGo.transform.SetParent(root, false);
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30;
            var scaler = canvasGo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1;
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BMJUA_ttf.ttf");
            Text Label(string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
            {
                var g = new GameObject(name, typeof(RectTransform)); g.transform.SetParent(canvasGo.transform, false);
                var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size;
                var t = g.AddComponent<Text>(); t.font = font; t.fontSize = fontSize; t.alignment = align; t.color = Color.white; t.raycastTarget = false; return t;
            }
            m.objective = Label("목표 원문 (StoryObjectiveCard)", new Vector2(0, 1), new Vector2(32, -32), new Vector2(650, 126), 27, TextAnchor.UpperLeft);
            m.titleCard = Label("미션 제목 카드", new Vector2(.5f, .5f), new Vector2(0, 60), new Vector2(1200, 120), 72, TextAnchor.MiddleCenter);
            m.titleCard.color = new Color(1f, .62f, .28f);
            m.titleCard.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor = new Color(0, 0, 0, .8f);
            m.titleCard.gameObject.SetActive(false);
        }
    }
}
