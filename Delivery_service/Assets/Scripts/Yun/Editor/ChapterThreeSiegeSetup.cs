#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using System.IO;
using System.Linq;
using DeliveryService.Mok;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace DeliveryService.Yun.Editor
{
    [InitializeOnLoad]
    public static class ChapterThreeSiegeSetup
    {
        static IEnumerator checks; static double next, deadline; static int frame;
        static ChapterThreeSiegeSetup()
        {
            EditorApplication.playModeStateChanged += state => {
                if (!SessionState.GetBool("Yun.Siege.Test", false)) return;
                if (state == PlayModeStateChange.EnteredPlayMode) { checks = CheckPlay(); next = EditorApplication.timeSinceStartup + 5; deadline = next + 120; EditorApplication.update += Tick; }
                if (state == PlayModeStateChange.EnteredEditMode) { SessionState.SetBool("Yun.Siege.Test", false); EditorApplication.Exit(SessionState.GetInt("Yun.Siege.Result", 1)); }
            };
        }
        public static void TestBatch()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
            SessionState.SetBool("Yun.Siege.Test", true); SessionState.SetInt("Yun.Siege.Result", 1); EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next || Time.frameCount < frame) return;
            try {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Siege test timeout");
                if (checks.MoveNext()) { next = EditorApplication.timeSinceStartup + Convert.ToDouble(checks.Current); frame = Time.frameCount + 2; return; }
                SessionState.SetInt("Yun.Siege.Result", 0); Debug.Log("YUN_SIEGE_PLAY_PASS");
            } catch (Exception ex) { Debug.LogException(ex); }
            Time.timeScale = 1; EditorApplication.update -= Tick; EditorApplication.ExitPlaymode();
        }
        static void Require(bool condition, string label) { if (!condition) throw new Exception(label); Debug.Log("SIEGE_CHECK " + label); }
        static IEnumerator CheckPlay()
        {
            var m = UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            m.previous.enabled = false; m.previous.chapter.enabled = false;
            m.previous.StopAllCoroutines(); m.previous.chapter.StopAllCoroutines();
            StoryCutscene.Exit(m.previous); StoryCutscene.Exit(m.previous.chapter);
            m.previous.chapter.dialogueText.gameObject.SetActive(false);
            m.previous.chapter.skipHint.gameObject.SetActive(false);
            typeof(YamajakiCaptivityMission).GetField("<State>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(m.previous, YamajakiCaptivityMission.Phase.Complete);
            m.previous.chapter.blackout.color = Color.clear;
            m.previous.chapter.cinemaCamera.SetActive(false); m.player.gameObject.SetActive(true); m.player.View.gameObject.SetActive(true); m.player.View.enabled = true;
            DeveloperCheats.SetInvincible(true);
            var gameView = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"); EditorWindow.GetWindow(gameView).Focus();
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            var move = m.player.GetComponent<PlayerMove>(); move.enabled = true; move.isControllable = true;
            void Stand(Transform target)
            {
                var cc = m.player.GetComponent<CharacterController>(); cc.enabled = false;
                m.player.transform.position = target.position + Vector3.back * 1.4f + Vector3.up * .1f;
                cc.enabled = true; m.player.transform.LookAt(new Vector3(target.position.x, m.player.transform.position.y, target.position.z)); m.player.View.transform.LookAt(target); m.player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform(); Physics.SyncTransforms();
            }
            var selection = typeof(ChapterThreeArmsMission).GetField("purchasedWeapon", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var kind in new[] { WeaponKind.Pistol, WeaponKind.Gatling })
            {
                selection.SetValue(null, (WeaponKind?)kind);
                typeof(ChapterThreeSiege).GetField("<State>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(m, ChapterThreeSiege.Phase.Idle);
                m.lineSeconds = .2f; Stand(m.shutterSwitch);
                m.previous.onSiege.Invoke(); m.previous.onSiege.Invoke(); yield return 1.2f;
                Require(m.State == ChapterThreeSiege.Phase.Shutter, kind + " event starts once and hands control back");
                yield return .2f;
                if(m.entranceShutter) Require(!m.entranceBlocker.enabled && !m.entranceObstacle.enabled, "Entrance is open before switch");
                Require(m.objectiveCard.activeSelf && !m.objective.enabled && m.objectiveTitle.text == "매장 방어", "Saved objective card replaces loose text: active=" + m.objectiveCard.activeSelf + ", source=" + m.objective.enabled + ", title=" + m.objectiveTitle.text);
                ScreenCapture.CaptureScreenshot("Logs/siege-objective-" + kind + ".png"); yield return .2f;
                Stand(m.shutterSwitch); yield return .2f; m.InteractCurrent(); yield return .3f;
                Time.timeScale = 0; var pos = m.shutterPanels[0].position; yield return .4f;
                Require(Vector3.Distance(pos, m.shutterPanels[0].position) < .001f, "Shutter pauses");
                Time.timeScale = 1; yield return 4f;
                Require(m.State == ChapterThreeSiege.Phase.Weapon, "Shutter interaction unlocks stored weapon; state=" + m.State + ", canAct=" + m.player.CanAct + ", prompt=" + m.prompt.text);
                if(m.entranceShutter)
                {
                    Physics.SyncTransforms(); var p=m.entranceShutter.position+Vector3.down*1.5f;
                    Require(m.entranceBlocker.enabled && m.entranceObstacle.enabled && Physics.Linecast(p+Vector3.forward*2,p-Vector3.forward*2,out var doorHit) && doorHit.collider==m.entranceBlocker,"Closed entrance blocks passage and navigation");
                    var camera=m.player.View; var cameraPos=camera.transform.position; var cameraRot=camera.transform.rotation;
                    camera.transform.position=p+new Vector3(.4f,.1f,4); camera.transform.LookAt(p);
                    ScreenCapture.CaptureScreenshot("Logs/siege-entrance-closed-"+kind+".png"); yield return .3f;
                    camera.transform.SetPositionAndRotation(cameraPos,cameraRot);
                }
                Stand(m.weaponPoint); yield return .2f; m.InteractCurrent(); yield return .8f;
                Require(m.State == ChapterThreeSiege.Phase.Call && m.dialogueRoot.activeSelf && !move.isControllable, "Phone dialogue has saved letterbox and locked controls");
                Require(m.dialogueHint.enabled && m.dialogueHint.color == Color.white && !m.objectiveCard.activeSelf, "White hint only during local dialogue");
                ScreenCapture.CaptureScreenshot("Logs/siege-call-" + kind + ".png");
                yield return .2f;
                ((StoryCutscene.LineSkip)typeof(ChapterThreeSiege).GetField("skip", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(m)).Skipping = true;
                yield return .7f;
                Require(m.State == ChapterThreeSiege.Phase.Defending && m.openingEnemies.All(e => e.IsAggressive), "Skipping call starts two attackers");
                Require(m.player.GetComponent<PlayerWeapon>().Equipped == kind && move.isControllable && !m.dialogueRoot.activeSelf, "Selected weapon and controls restored");
                foreach (var enemy in m.openingEnemies) { enemy.EndFight(); enemy.gameObject.SetActive(false); }
            }
            DeveloperCheats.SetInvincible(false);
        }
        const string Folder = "Assets/Scripts/Yun/ChapterThreeArmsArt";
        public static void InstallEntranceBatch()
        {
            try
            {
                const string path = "Assets/Scenes/YamajakiChapter.unity";
                Directory.CreateDirectory("Logs/SiegeBackups");
                File.Copy(path, "Logs/SiegeBackups/Yamajaki-entrance-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity");
                var scene = EditorSceneManager.OpenScene(path);
                var m = UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                if (m.entranceShutter) throw new Exception("Entrance already exists; preserve saved edits.");
                var pillars = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                    .Where(t => t.name == "전면 기둥" && Mathf.Abs(t.position.x) < 2).OrderBy(t => t.position.x).ToArray();
                if (pillars.Length != 2) throw new Exception("Expected two shop entrance pillars");
                var left = pillars[0].GetComponent<Renderer>().bounds;
                var right = pillars[1].GetComponent<Renderer>().bounds;
                float width = right.min.x - left.max.x + .08f;
                float top = Mathf.Min(left.max.y, right.max.y) - .06f;
                var root = new GameObject("Yun 정문 롤링 셔터").transform; root.SetParent(m.transform);
                root.position = new Vector3((left.max.x + right.min.x) * .5f, top, left.center.z + .23f);
                var steel = m.shutterPanels.First(t => t.GetComponent<Renderer>()).GetComponent<Renderer>().sharedMaterial;
                var dark = pillars[0].GetComponent<Renderer>().sharedMaterial;
                GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, bool collider)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(root, false);
                    go.transform.localPosition = pos; go.transform.localScale = size; go.GetComponent<Renderer>().sharedMaterial = mat;
                    if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                    return go;
                }
                float height = top - .045f;
                Box("셔터 수납함", new Vector3(0,.10f,0), new Vector3(width+.3f,.36f,.48f), dark, true);
                foreach (float side in new[] {-1f,1f})
                    Box("셔터 가이드 레일", new Vector3(side*(width*.5f+.035f),-height*.5f,0),new Vector3(.10f,height,.23f),dark,true);
                int count = Mathf.CeilToInt(height/.15f); float step = height/count;
                m.entranceSlats = new Transform[count];
                for (int i=0;i<count;i++)
                {
                    var slat = Box("금속 슬랫 " + (i+1),new Vector3(0,-step*(i+.5f),0),new Vector3(width,step+.008f,.09f),steel,false).transform;
                    var rib = GameObject.CreatePrimitive(PrimitiveType.Cube); rib.name="접합 리브"; rib.transform.SetParent(slat,false);
                    rib.transform.localPosition = new Vector3(0,-.43f,.55f); rib.transform.localScale=new Vector3(1,.11f,.4f);
                    rib.GetComponent<Renderer>().sharedMaterial=dark; UnityEngine.Object.DestroyImmediate(rib.GetComponent<Collider>());
                    m.entranceSlats[i]=slat;
                }
                m.entranceBottom = Box("하단 잠금 바",new Vector3(0,-height,0),new Vector3(width+.04f,.09f,.18f),dark,false).transform;
                m.entranceShutter=root; m.entranceHeight=height; m.entranceWidth=width; m.shutterCloseSeconds=2.5f;
                m.entranceBlocker=root.gameObject.AddComponent<BoxCollider>(); m.entranceBlocker.center=new Vector3(0,-height*.5f,0); m.entranceBlocker.size=new Vector3(width,height,.16f);
                m.entranceObstacle=root.gameObject.AddComponent<NavMeshObstacle>(); m.entranceObstacle.shape=NavMeshObstacleShape.Box;
                m.entranceObstacle.center=m.entranceBlocker.center; m.entranceObstacle.size=m.entranceBlocker.size; m.entranceObstacle.carving=true;
                Physics.SyncTransforms();
                Require(Physics.Linecast(root.position+new Vector3(0,-1.5f,2),root.position+new Vector3(0,-1.5f,-2),out var hit)&&hit.collider==m.entranceBlocker,"Saved entrance closes doorway");
                EditorUtility.SetDirty(m); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                File.WriteAllText("Logs/siege-entrance.txt", "Saved " + root.position + "; width=" + width + "; height=" + height + "; slats=" + count);
                EditorApplication.Exit(0);
            }
            catch(Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }
        public static void InstallBatch()
        {
            try { Install(); EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }
        static void Install()
        {
            const string path = "Assets/Scenes/YamajakiChapter.unity";
            Directory.CreateDirectory("Logs/SiegeBackups");
            File.Copy(path, "Logs/SiegeBackups/Yamajaki-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity");
            EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");
            var template = UnityEngine.Object.FindFirstObjectByType<MechanicMission>().enemyTemplate;
            if (!template) throw new Exception("Existing mission enemy template not found");
            PrefabUtility.SaveAsPrefabAsset(template.gameObject, Folder + "/SiegeEnemy.prefab");
            var scene = EditorSceneManager.OpenScene(path);
            var captivity = UnityEngine.Object.FindFirstObjectByType<YamajakiCaptivityMission>();
            if (!captivity || !captivity.chapter.weaponSlot) throw new Exception("Captivity / stored weapon slot missing");
            var existing = UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            if (existing) { Decorate(existing); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return; }
            var root = new GameObject("Yun Chapter 3 Shop Siege");
            var m = root.AddComponent<ChapterThreeSiege>(); m.previous = captivity; m.player = captivity.player;
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            m.shutterPanels = all.Where(t => t.name == "셔터 방탄 충돌판" || t.name == "셔터 가로 슬랫").ToArray();
            if (m.shutterPanels.Length == 0) throw new Exception("Saved defense shutters missing");
            Transform Anchor(string name, Vector3 position)
            { var t = new GameObject(name).transform; t.SetParent(root.transform); t.position = position; return t; }
            m.weaponPoint = Anchor("Stored weapon interaction", captivity.chapter.weaponSlot.position);
            m.shutterSwitch = Anchor("Shutter control switch", m.weaponPoint.position + new Vector3(.75f, 0, 0));
            var button = GameObject.CreatePrimitive(PrimitiveType.Cube); button.name = "Shutter switch button"; button.transform.SetParent(m.shutterSwitch, false); button.transform.localScale = new Vector3(.14f, .18f, .08f);
            GameObject Display(WeaponKind kind)
            {
                var model = WeaponCatalog.Model(kind); if (!model) throw new Exception("Missing model: " + kind);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                go.name = "Stored " + kind; go.transform.SetPositionAndRotation(m.weaponPoint.position, Quaternion.Euler(0, 90, kind == WeaponKind.Pistol ? 90 : 0));
                foreach (var c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                go.SetActive(false); return go;
            }
            m.pistolDisplay = Display(WeaponKind.Pistol); m.gatlingDisplay = Display(WeaponKind.Gatling);
            var canvas = new GameObject("Yun Siege Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(root.transform); canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 180;
            var scaler = canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            var dialogue = new GameObject("Dialogue", typeof(RectTransform)); dialogue.transform.SetParent(canvas.transform, false);
            var dr = (RectTransform)dialogue.transform; dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one; dr.offsetMin = dr.offsetMax = Vector2.zero;
            m.dialogueRoot = dialogue;
            Text TextCopy(string name, Transform parent, Vector2 min, Vector2 max, string text)
            {
                var t = UnityEngine.Object.Instantiate(captivity.chapter.dialogueText, parent); t.name = name; t.text = text; t.gameObject.SetActive(true); t.raycastTarget = false;
                var r = t.rectTransform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero; return t;
            }
            foreach (bool top in new[] { false, true })
            {
                var bar = new GameObject(top ? "Top letterbox" : "Bottom letterbox", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); bar.transform.SetParent(dialogue.transform, false); bar.color = Color.black; bar.raycastTarget = false;
                var r = bar.rectTransform; r.anchorMin = new Vector2(0, top ? .92f : 0); r.anchorMax = new Vector2(1, top ? 1 : .08f); r.offsetMin = r.offsetMax = Vector2.zero;
            }
            m.subtitle = TextCopy("Subtitle", dialogue.transform, new Vector2(.1f, .09f), new Vector2(.9f, .19f), "");
            var hint = TextCopy("Next and skip", dialogue.transform, new Vector2(.55f, 0), new Vector2(.98f, .08f), StoryCutscene.Hint); hint.fontSize = 26; hint.alignment = TextAnchor.MiddleRight;
            m.objective = TextCopy("Objective", canvas.transform, new Vector2(.03f, .83f), new Vector2(.75f, .92f), ""); m.objective.alignment = TextAnchor.MiddleLeft;
            m.prompt = TextCopy("Interaction", canvas.transform, new Vector2(.2f, .22f), new Vector2(.8f, .29f), "");
            dialogue.SetActive(false);
            m.openingEnemies = new CitizenCombat[2];
            var entrances = all.Where(t => t.name.StartsWith("적 진입 1") || t.name.StartsWith("야마자키파 • 정면 접근")).ToArray();
            if (entrances.Length < 2) throw new Exception("Defense approach markers missing");
            for (int i = 0; i < 2; i++)
            {
                if (!NavMesh.SamplePosition(entrances[i].position, out var hit, 4, NavMesh.AllAreas)) throw new Exception("Enemy post off navigation mesh");
                var e = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/SiegeEnemy.prefab"), root.transform);
                e.name = "Yamazaki opening attacker " + (i + 1); e.transform.position = hit.position;
                var combat = e.GetComponent<CitizenCombat>(); combat.missionEnemy = true; combat.usesFirearm = true; combat.combatSpacing = 8; combat.chaseSpeed = 3.2f;
                m.openingEnemies[i] = combat; e.SetActive(false);
            }
            UnityEventTools.AddPersistentListener(captivity.onSiege, m.BeginSiege);
            Decorate(m);
            EditorUtility.SetDirty(captivity); EditorUtility.SetDirty(m);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/siege-install.txt", "PASS saved onSiege handoff, shutters=" + m.shutterPanels.Length + ", enemies=2; weapon=" + m.weaponPoint.position + "; switch=" + m.shutterSwitch.position);
        }
        static void Decorate(ChapterThreeSiege m)
        {
            var hint = m.dialogueRoot.transform.Find("Next and skip").GetComponent<Text>();
            m.dialogueRoot.GetComponentInParent<Canvas>().sortingOrder = 32001;
            var speakerColors = hint.GetComponent<StorySpeakerColors>();
            if (speakerColors) UnityEngine.Object.DestroyImmediate(speakerColors);
            hint.text = StoryCutscene.Hint; hint.supportRichText = false;
            hint.horizontalOverflow = HorizontalWrapMode.Overflow; hint.verticalOverflow = VerticalWrapMode.Overflow;
            m.dialogueHint = hint; hint.color = Color.white;
            if (!m.objectiveCard)
            {
                RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
                {
                    var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
                    r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = position; r.sizeDelta = size; return r;
                }
                var card = Rect("Mission objective card", m.objective.transform.parent, new Vector2(28, -28), new Vector2(440, 136));
                var shape = card.gameObject.AddComponent<HudShape>(); shape.Kind = -1; shape.color = new Color(.035f, .065f, .09f, .88f); shape.raycastTarget = false;
                Text Label(string name, Vector2 position, Vector2 size, int fontSize, Color color)
                {
                    var text = Rect(name, card, position, size).gameObject.AddComponent<Text>();
                    text.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BMJUA_ttf.ttf"); text.fontSize = fontSize; text.color = color;
                    text.alignment = TextAnchor.UpperLeft; text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow; text.raycastTarget = false; return text;
                }
                m.objectiveCard = card.gameObject;
                m.objectiveTitle = Label("Mission", new Vector2(18, -12), new Vector2(404, 32), 25, new Color(.95f, .57f, .25f));
                m.objectiveBody = Label("Goal", new Vector2(18, -50), new Vector2(404, 76), 23, new Color(.98f, .95f, .86f));
                m.objective.enabled = false; card.gameObject.SetActive(false);
            }
            m.previous.knock = new[] {
                new YamajakiCaptivityMission.Line("민기 [문 안쪽]: 뭐야, 뒷문? 누구세요?"),
                new YamajakiCaptivityMission.Line("플레이어: 나야! 빨리 문 좀 열어줘! 야마자키파의 습격이야!"),
                new YamajakiCaptivityMission.Line("민기: 뭐라고?!") };
            m.previous.untie = new[] {
                new YamajakiCaptivityMission.Line("플레이어: 차문석이 여기로 오고 있어."),
                new YamajakiCaptivityMission.Line("민기: 그게 무슨 소리야! 차문석이 여기로 왜 와!"),
                new YamajakiCaptivityMission.Line("플레이어: 자세한 건 나중에 설명할게, 일단 싸움에 대비해!"),
                new YamajakiCaptivityMission.Line("민기: ㅁ...") };
            EditorUtility.SetDirty(m.previous);
            if (!m.conversationCamera)
            {
                var camera = new GameObject("Siege conversation camera", typeof(Camera)).GetComponent<Camera>();
                camera.transform.SetParent(m.transform); camera.depth = 120; camera.fieldOfView = 52;
                camera.nearClipPlane = .05f; camera.cullingMask = ~(1 << 2); camera.enabled = false;
                m.conversationCamera = camera;
            }
            var actor = m.previous.chapter.mingiActor;
            if (!actor || !actor.animator || !actor.animator.isHuman) throw new Exception("Mingi humanoid missing");
            if (!m.phoneContact)
            {
                var head = actor.animator.GetBoneTransform(HumanBodyBones.Head);
                var contact = new GameObject("Yun phone hand contact").transform; contact.SetParent(head, false); contact.localPosition = new Vector3(.15f, .02f, 0); m.phoneContact = contact;
                m.mingiPhone = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Props/SM_Prop_SmartPhone_01.prefab"), contact);
                m.mingiPhone.transform.localPosition = Vector3.zero; m.mingiPhone.SetActive(false);
                m.mingiPistol = (GameObject)PrefabUtility.InstantiatePrefab(WeaponCatalog.Model(WeaponKind.Pistol), actor.animator.GetBoneTransform(HumanBodyBones.RightHand));
                m.mingiPistol.name = "Yun Mingi defense pistol"; m.mingiPistol.transform.localPosition = Vector3.zero;
                m.mingiPistol.transform.localRotation = Quaternion.Euler(0, 90, 90); m.mingiPistol.SetActive(false);
                foreach (var c in m.mingiPistol.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                foreach (var c in m.mingiPhone.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            }
            EditorUtility.SetDirty(m);
        }
    }
}
#endif
