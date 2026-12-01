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
                Stand(m.shutterSwitch); yield return .2f; m.InteractCurrent(); yield return .3f;
                Time.timeScale = 0; var pos = m.shutterPanels[0].position; yield return .4f;
                Require(Vector3.Distance(pos, m.shutterPanels[0].position) < .001f, "Shutter pauses");
                Time.timeScale = 1; yield return 1.2f;
                Require(m.State == ChapterThreeSiege.Phase.Weapon, "Shutter interaction unlocks stored weapon; state=" + m.State + ", canAct=" + m.player.CanAct + ", prompt=" + m.prompt.text);
                Stand(m.weaponPoint); yield return .2f; m.InteractCurrent(); yield return .8f;
                Require(m.State == ChapterThreeSiege.Phase.Call && m.dialogueRoot.activeSelf && !move.isControllable, "Phone dialogue has saved letterbox and locked controls");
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
