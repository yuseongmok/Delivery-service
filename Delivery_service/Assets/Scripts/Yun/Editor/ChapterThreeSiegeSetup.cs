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
    public static partial class ChapterThreeSiegeSetup
    {
        static IEnumerator checks; static double next, deadline; static int frame;
        static ChapterThreeSiegeSetup()
        {
            EditorApplication.update+=PollHeavySetup;
            EditorApplication.update+=PollVehicleAssaultSetup;
            EditorApplication.update+=PollOriginalMount;
            EditorApplication.update+=PollHeavyPolish;
            EditorApplication.update+=PollHeavyGeometry;
            EditorApplication.update+=PollHeavyCheck;
            EditorApplication.update+=PollAssaultCheck;
            EditorApplication.playModeStateChanged += state => {
                if (!SessionState.GetBool("Yun.Siege.Test", false)) return;
                if (state == PlayModeStateChange.EnteredPlayMode) { checks = CheckPlay(); next = EditorApplication.timeSinceStartup + 5; deadline = next + 420; EditorApplication.update += Tick; }
                if (state == PlayModeStateChange.EnteredEditMode) { SessionState.SetBool("Yun.Siege.Test", false); EditorApplication.Exit(SessionState.GetInt("Yun.Siege.Result", 1)); }
            };
        }
        public static void TestBatch()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
            SessionState.SetBool("Yun.Siege.Test", true); SessionState.SetInt("Yun.Siege.Result", 1); EditorApplication.EnterPlaymode();
        }
        public static void SyncFinaleDialogueBatch()
        {
            try
            {
                var source=File.ReadAllText("C:/Users/q2244/Downloads/3챕터 스크립트 수정본.txt");
                int start=source.IndexOf("피날레 -",StringComparison.Ordinal);Require(start>=0,"Source finale section found");
                var lines=source.Substring(start).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
                    .Select(s=>s.Trim()).Where(s=>System.Text.RegularExpressions.Regex.IsMatch(s,@"^(플레이어|민기|박진웅|실장|조직원|야마자키파 간부 이현우).*:")).ToArray();
                Require(lines.Length==29 && lines[10]=="민기: 그래 준비해!","Expected source boundaries and line count");
                const string path="Assets/Scenes/YamajakiChapter.unity";
                var scene=EditorSceneManager.OpenScene(path);
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-dialogue-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                var report=new System.Text.StringBuilder("챕터 3 피날레 대사 검증\n출처: 3챕터 스크립트 수정본.txt\n");
                report.AppendLine("기존 도입 2개 일치: "+m.openingLines.SequenceEqual(lines.Take(2)));
                report.AppendLine("기존 통화 9개 일치: "+m.callLines.SequenceEqual(lines.Skip(2).Take(9)));
                m.openingLines=lines.Take(2).ToArray();m.callLines=lines.Skip(2).Take(9).ToArray();m.reopenLines=Array.Empty<string>();
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                scene=EditorSceneManager.OpenScene(path);m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                Require(m.openingLines.Concat(m.callLines).SequenceEqual(lines.Take(11)) && m.reopenLines.Length==0,"Saved scene exactly matches implemented source dialogue");
                report.AppendLine("원문 외 추가 대사 6개 제거. 셔터 재개방·차량 도착 연출 유지.");
                report.AppendLine("현재 미구현 구간의 대사·문자 18개:");foreach(var line in lines.Skip(11))report.AppendLine(line);
                File.WriteAllText("Logs/chapter3-finale-dialogue-audit.txt",report.ToString());
                Debug.Log("YUN_FINALE_DIALOGUE_SYNC_PASS");EditorApplication.Exit(0);
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void DiagnoseDamageBatch()
        {
            SessionState.SetBool("Yun.Siege.Damage",true);TestBatch();
        }
        public static void DiagnoseHandoffBatch(){SessionState.SetBool("Yun.Siege.Handoff",true);TestBatch();}
        public static void TestRecoveryBatch(){SessionState.SetBool("Yun.Siege.Recovery",true);TestBatch();}
        public static void InstallPlayerCoverAndTestBatch()
        {
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-player-cover-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                if(m.playerCoverStand)throw new Exception("Player cover already saved");
                var group=new GameObject("Yun 플레이어 매장 엄폐물").transform;group.SetParent(m.transform);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonGeneric/Prefabs/Props/SM_Gen_Prop_Crate_01.prefab");
                foreach(float x in new[]{-2.65f,2.65f})
                {
                    var prop=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);prop.name="플레이어 엄폐 적재 상자";prop.transform.SetParent(group);
                    var renderers=prop.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
                    prop.transform.localScale=Vector3.Scale(prop.transform.localScale,new Vector3(1.6f/bounds.size.x,1.3f/bounds.size.y,.7f/bounds.size.z));
                    bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
                    var center=new Vector3(x,.69f,.8f);prop.transform.position+=center-bounds.center;
                    foreach(var c in prop.GetComponentsInChildren<Collider>())c.enabled=false;
                    var solid=new GameObject("플레이어 엄폐 충돌");solid.transform.SetParent(group);solid.transform.position=center;solid.AddComponent<BoxCollider>().size=new Vector3(1.6f,1.3f,.7f);
                }
                m.playerCoverStand=new GameObject("플레이어 오른쪽 엄폐 자리").transform;m.playerCoverStand.SetParent(group);m.playerCoverStand.position=new Vector3(2.65f,.08f,1.85f);m.playerCoverStand.rotation=Quaternion.Euler(0,180,0);
                Physics.SyncTransforms();
                Require(!Physics.CheckCapsule(m.playerCoverStand.position+Vector3.up*.4f,m.playerCoverStand.position+Vector3.up*1.6f,.3f,~0,QueryTriggerInteraction.Ignore),"Player cover standing space remains clear");
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);DiagnoseDamageBatch();
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void InstallCoverBattleAndTestBatch()
        {
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-cover-battle-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                foreach(var surface in UnityEngine.Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsSortMode.None))surface.AddData();
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                if(m.defenseCoverPoints!=null && m.defenseCoverPoints.Length>0)throw new Exception("Cover layout already saved");
                var group=new GameObject("Yun 매장 외부 총격전 엄폐물").transform;group.SetParent(m.transform);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Props/SM_Prop_Barrier_01.prefab");
                Require(prefab,"Synty cover model exists");
                m.defenseCoverPoints=new Transform[6];
                for(int i=0;i<6;i++)
                {
                    float x=-3.5f+i*1.4f;float z=i%2==0?-7f:-5f;
                    Require(NavMesh.SamplePosition(new Vector3(x,0,z),out var hit,1,NavMesh.AllAreas),"Outside cover point on navigation "+i);
                    var post=new GameObject("조직원 엄폐 위치 "+(i+1)).transform;post.SetParent(group);post.position=hit.position;post.rotation=Quaternion.identity;m.defenseCoverPoints[i]=post;
                    var prop=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);prop.name="총격전 엄폐 방호벽 "+(i+1);prop.transform.SetParent(group);
                    var renderers=prop.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
                    prop.transform.localScale=Vector3.Scale(prop.transform.localScale,new Vector3(1.15f/bounds.size.x,.95f/bounds.size.y,.5f/bounds.size.z));
                    bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
                    var center=hit.position+new Vector3(0,.475f,.85f);prop.transform.position+=center-bounds.center;
                    foreach(var c in prop.GetComponentsInChildren<Collider>())c.enabled=false;
                    var solid=new GameObject("엄폐물 충돌과 경로 차단");solid.transform.SetParent(group);solid.transform.position=center;
                    var box=solid.AddComponent<BoxCollider>();box.size=new Vector3(1.15f,.95f,.5f);
                    var obstacle=solid.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Box;obstacle.size=box.size;obstacle.carving=true;
                }
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);TestBatch();
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void RefineCoverModelsAndTestBatch()
        {
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-cover-models-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                var group=m.transform.Find("Yun 매장 외부 총격전 엄폐물");
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonGeneric/Prefabs/Props/SM_Gen_Prop_Crate_01.prefab");
                Require(prefab,"Synty solid crate exists");
                foreach(var old in group.Cast<Transform>().Where(t=>t.name.StartsWith("총격전 엄폐 방호벽")).ToArray())UnityEngine.Object.DestroyImmediate(old.gameObject);
                var solids=group.Cast<Transform>().Where(t=>t.name=="엄폐물 충돌과 경로 차단").ToArray();
                for(int i=0;i<m.defenseCoverPoints.Length;i++)
                {
                    var center=m.defenseCoverPoints[i].position+new Vector3(0,.55f,.85f);
                    var prop=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);prop.name="총격전 엄폐 적재 상자 "+(i+1);prop.transform.SetParent(group);
                    var renderers=prop.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
                    prop.transform.localScale=Vector3.Scale(prop.transform.localScale,new Vector3(1.2f/bounds.size.x,1.1f/bounds.size.y,.6f/bounds.size.z));
                    bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
                    prop.transform.position+=center-bounds.center;
                    foreach(var c in prop.GetComponentsInChildren<Collider>())c.enabled=false;
                    solids[i].position=center;solids[i].GetComponent<BoxCollider>().size=new Vector3(1.2f,1.1f,.6f);
                    solids[i].GetComponent<NavMeshObstacle>().size=new Vector3(1.2f,1.1f,.6f);
                }
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);TestBatch();
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void TuneClosingShotAndTestBatch()
        {
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
            EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-camera-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
            var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            m.closingShot.position=new Vector3(1,2.4f,9);m.closingShot.LookAt(new Vector3(6,1.4f,2));
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);TestBatch();
        }
        public static void InstallIntroStagingAndTestBatch()
        {
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
            EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-intro-staging-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
            var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            Transform Stand(string name,Vector3 p,float yaw)
            {
                var t=m.transform.Find(name);if(!t){t=new GameObject(name).transform;t.SetParent(m.transform);}
                t.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));
                Require(!Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*1.6f,.3f,~0,QueryTriggerInteraction.Ignore).Any(c=>!c.GetComponentInParent<NPCControl>()&&!c.GetComponentInParent<AftermathActor>()&&!c.GetComponentInParent<PlayerCombat>()),"Clear saved dialogue stand: "+name);
                return t;
            }
            m.introPlayerStand=Stand("도입 대화 플레이어 자리",new Vector3(9.5f,.08f,17.2f),180);
            m.introMingiStand=Stand("도입 대화 민기 자리",new Vector3(9.5f,.08f,15),0);
            EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);TestBatch();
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
            Require((bool)typeof(ChapterThreeSiege).GetMethod("BindGameplayPlayer",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,null),"Current gameplay rig bound for siege validation");
            for(var parent=m.player.transform;parent;parent=parent.parent)parent.gameObject.SetActive(true);
            yield return .2f;
            Require(!m.BattleCoverVisible && !m.transform.Find("Yun 매장 외부 총격전 엄폐물").gameObject.activeSelf && !m.transform.Find("Yun 플레이어 매장 엄폐물").gameObject.activeSelf,"Indoor and outdoor battle cover hidden before mission");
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
            var mingi = m.previous.chapter.mingiActor;
            if (m.previous.mingiUntie) mingi.transform.SetPositionAndRotation(m.previous.mingiUntie.position,m.previous.mingiUntie.rotation);
            var agent = mingi.GetComponent<NavMeshAgent>(); if(agent) agent.enabled=false;
            var playerCollider=m.player.GetComponent<CharacterController>();playerCollider.enabled=false;
            m.player.transform.SetPositionAndRotation(m.previous.insideShop.position+Vector3.up*.1f,m.previous.insideShop.rotation);playerCollider.enabled=true;Physics.SyncTransforms();
            m.lineSeconds=2;
            m.previous.backDoorLeaf.localRotation=Quaternion.Euler(0,m.previous.backDoorClosedYaw,0);
            if(SessionState.GetBool("Yun.Siege.EscapeOnly",false)){
                mingi.transform.SetPositionAndRotation(m.mingiBattleStand.position,m.mingiBattleStand.rotation);
                if(SessionState.GetBool("Yun.Siege.ArrivalRecovery",false)){
                    DeveloperCheats.SetInvincible(false);
                    typeof(ChapterThreeSiege).GetField("<State>k__BackingField",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(m,ChapterThreeSiege.Phase.Defending);
                    Require(m.player.ReceiveBullet(Vector3.back),"Final defense hit starts real knockdown");
                }
                typeof(ChapterThreeSiege).GetField("<State>k__BackingField",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(m,ChapterThreeSiege.Phase.Arrival);
                typeof(ChapterThreeSiege).GetMethod("SetBattleCoverVisible",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,new object[]{true});
                m.StartCoroutine((IEnumerator)typeof(ChapterThreeSiege).GetMethod("Arrival",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,null));
                var escapeOnly=CheckRearEscape(m);while(escapeOnly.MoveNext())yield return escapeOnly.Current;
                yield break;
            }
            m.previous.onSiege.Invoke();
            for(int n=0;n<60 && !m.subtitle.text.Contains("앞도 뒤도");n++)yield return .1f;
            Require(Vector3.Distance(mingi.transform.position,m.introMingiStand.position)<.1f && mingi.walkSpeed==0,"Mingi starts stationary at saved dialogue stand");
            Require(Vector3.Dot(mingi.transform.forward,m.player.transform.forward)<-.95f && Vector3.Distance(mingi.transform.position,m.player.transform.position)>2,"Dialogue pair faces each other without overlapping");
            ScreenCapture.CaptureScreenshot("Logs/siege-opening-diagnostic.png");yield return .1f;
            Require(m.conversationCamera.enabled && !m.player.View.enabled && m.DialogueCameraClear,"Opening player shot is unobstructed and exclusive: player="+m.player.transform.position+", mingi="+mingi.transform.position+", camera="+m.conversationCamera.transform.position+", clear="+m.DialogueCameraClear);
            ScreenCapture.CaptureScreenshot("Logs/siege-camera-opening-player.png"); yield return 2f;
            Require(m.DialogueCameraClear,"Opening Mingi shot is unobstructed at return doorway");
            ScreenCapture.CaptureScreenshot("Logs/siege-camera-opening-mingi.png"); yield return 2.5f;
            Require(!m.conversationCamera.enabled && m.player.View.enabled,"Opening restores gameplay camera");
            foreach (var kind in SessionState.GetBool("Yun.Siege.Gatling",false)?new[]{WeaponKind.Gatling}:new[] { WeaponKind.Pistol, WeaponKind.Gatling })
            {
                selection.SetValue(null, (WeaponKind?)kind);
                typeof(ChapterThreeSiege).GetField("<State>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(m, ChapterThreeSiege.Phase.Idle);
                m.lineSeconds = .2f; Stand(m.shutterSwitch);
                m.previous.onSiege.Invoke(); m.previous.onSiege.Invoke();
                for(int n=0;n<60 && m.State!=ChapterThreeSiege.Phase.Shutter;n++) yield return .1f;
                Require(m.State == ChapterThreeSiege.Phase.Shutter, kind + " event starts once and hands control back");
                yield return .2f;
                if(m.entranceShutter) Require(!m.entranceBlocker.enabled && !m.entranceObstacle.enabled, "Entrance is open before switch");
                Require(m.objectiveCard.activeSelf && !m.objective.enabled && m.objectiveTitle.text == "매장 방어", "Saved objective card replaces loose text: active=" + m.objectiveCard.activeSelf + ", source=" + m.objective.enabled + ", title=" + m.objectiveTitle.text);
                ScreenCapture.CaptureScreenshot("Logs/siege-objective-" + kind + ".png"); yield return .2f;
                Stand(m.shutterSwitch); yield return .2f; m.InteractCurrent(); yield return .3f;
                Require(m.conversationCamera.enabled && m.dialogueRoot.activeSelf,"Closing shutters uses saved cinematic camera and bars");
                ScreenCapture.CaptureScreenshot("Logs/siege-closing-shutters.png");
                Time.timeScale = 0; var pos = m.shutterPanels[0].position; yield return .4f;
                Require(Vector3.Distance(pos, m.shutterPanels[0].position) < .001f, "Shutter pauses");
                Time.timeScale = 1; yield return 1f;
                ScreenCapture.CaptureScreenshot("Logs/siege-closing-midway.png");yield return 3f;
                Require(m.State == ChapterThreeSiege.Phase.Weapon, "Shutter interaction unlocks stored weapon; state=" + m.State + ", canAct=" + m.player.CanAct + ", prompt=" + m.prompt.text);
                foreach(var s in m.additionalShutters)
                {
                    var center=s.root.TransformPoint(s.blocker.center);Physics.SyncTransforms();
                    Require(s.blocker.enabled && s.obstacle.enabled && Physics.Linecast(center+s.root.forward,center-s.root.forward,out var sideHit)&&sideHit.collider==s.blocker,"Closed additional shutter blocks passage and navigation: "+s.root.name);
                }
                if(m.entranceShutter)
                {
                    Physics.SyncTransforms(); var p=m.entranceShutter.position+Vector3.down*1.5f;
                    Require(m.entranceBlocker.enabled && m.entranceObstacle.enabled && Physics.Linecast(p+Vector3.forward*2,p-Vector3.forward*2,out var doorHit) && doorHit.collider==m.entranceBlocker,"Closed entrance blocks passage and navigation");
                    var camera=m.player.View; var cameraPos=camera.transform.position; var cameraRot=camera.transform.rotation;
                    camera.transform.position=p+new Vector3(.4f,.1f,4); camera.transform.LookAt(p);
                    ScreenCapture.CaptureScreenshot("Logs/siege-entrance-closed-"+kind+".png"); yield return .3f;
                    camera.transform.SetPositionAndRotation(cameraPos,cameraRot);
                }
                Stand(m.weaponPoint); yield return .2f; m.InteractCurrent();
                for(int n=0;n<30 && m.State==ChapterThreeSiege.Phase.Weapon;n++) yield return .1f;
                Require(m.State == ChapterThreeSiege.Phase.Call && m.dialogueRoot.activeSelf && !move.isControllable, "Phone dialogue has saved letterbox and locked controls; state="+m.State);
                Require(m.DialogueCameraClear && !m.player.View.enabled,"Phone shot is unobstructed and exclusive");
                Require(m.dialogueHint.enabled && m.dialogueHint.color == Color.white && !m.objectiveCard.activeSelf, "White hint only during local dialogue");
                ScreenCapture.CaptureScreenshot("Logs/siege-call-" + kind + ".png");
                yield return .2f;
                if(kind==WeaponKind.Gatling) ((StoryCutscene.LineSkip)typeof(ChapterThreeSiege).GetField("skip", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(m)).Skipping = true;
                bool captured=false, contactCaptured=false, shutterCaptured=false;
                for(int n=0;n<70 && m.State!=ChapterThreeSiege.Phase.Defending;n++)
                {
                    if(m.State==ChapterThreeSiege.Phase.Reopening && !captured)
                    {ScreenCapture.CaptureScreenshot("Logs/siege-reopen.png");captured=true;}
                    if(m.State==ChapterThreeSiege.Phase.Reopening && mingi.reach>.6f && !contactCaptured)
                    {ScreenCapture.CaptureScreenshot("Logs/siege-switch-contact.png");contactCaptured=true;}
                    if(m.State==ChapterThreeSiege.Phase.Reopening && m.entranceBottom.localPosition.y>-m.entranceHeight+.3f && !shutterCaptured)
                    {ScreenCapture.CaptureScreenshot("Logs/siege-shutter-rising.png");shutterCaptured=true;}
                    yield return .3f;
                }
                Require(m.State == ChapterThreeSiege.Phase.Defending && m.ActiveAttackers==3 && !m.entranceBlocker.enabled, "Reopening starts three front attackers with open entrance");
                Require(m.BattleCoverVisible,"Indoor and outdoor cover activated for gunfight");
                Require(m.additionalShutters[0].blocker.enabled && m.additionalShutters.Skip(1).All(s=>!s.blocker.enabled && !s.obstacle.enabled),"All three front shutters open while side entrance stays closed");
                Require(m.HiddenCivilianCount>0 && !UnityEngine.Object.FindObjectsByType<NPCControl>(FindObjectsSortMode.None).Any(n=>!n.transform.IsChildOf(m.transform)&&n.GetComponent<AftermathActor>()!=mingi),"Wandering civilians hidden during battle");
                Require(m.player.GetComponent<PlayerWeapon>().Equipped == kind && move.isControllable && !m.dialogueRoot.activeSelf, "Selected weapon and controls restored");
                Require(!m.conversationCamera.enabled && m.player.View.enabled,"Skip restores gameplay camera");
                if(SessionState.GetBool("Yun.Siege.Escape",false)){
                    var escape=CheckRearEscape(m);while(escape.MoveNext())yield return escape.Current;
                    yield break;
                }
                if(SessionState.GetBool("Yun.Siege.Modern",false)){
                    var modern=CheckModernBattle(m);while(modern.MoveNext())yield return modern.Current;
                    yield break;
                }
                if(SessionState.GetBool("Yun.Siege.Recovery",false)){
                    SessionState.SetBool("Yun.Siege.Recovery",false);
                    foreach(var actor in m.GetComponentsInChildren<SiegeCoverActor>()){actor.Stop();actor.enabled=false;}
                    DeveloperCheats.SetInvincible(false);
                    Require(m.player.ReceiveBullet(Vector3.back),"Initial bullet causes knockdown");
                    int health=m.player.Health;
                    Require(m.player.IsDown && !m.player.ReceiveBullet(Vector3.back) && m.player.Health==health,"No additional bullet damage while down");
                    for(int n=0;n<200 && m.player.IsDown;n++)yield return .05f;
                    Require(!m.player.IsDown && move.isControllable,"Recovery restores player control");
                    float recoveredAt=Time.time;
                    Require(!m.player.CanReceiveBullet && !m.player.ReceiveBullet(Vector3.back),"Recovery immediately blocks further bullets");
                    var weapon=m.player.GetComponent<PlayerWeapon>();
                    m.player.View.transform.rotation=Quaternion.Euler(-80,180,0);m.player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
                    Require(weapon.Attack(false),"Player can shoot during recovery protection");
                    for(int n=0;n<80 && Time.time-recoveredAt<3.5f;n++)yield return .05f;
                    Require(!m.player.ReceiveBullet(Vector3.back) && m.player.Health==health,"Protection still active 3.5 seconds after recovery");
                    Time.timeScale=0;yield return .8f;Time.timeScale=1;
                    Require(!m.player.CanReceiveBullet,"Pause does not consume protection duration");
                    for(int n=0;n<40 && Time.time-recoveredAt<4.15f;n++)yield return .05f;
                    Require(m.player.CanReceiveBullet && m.player.ReceiveBullet(Vector3.back) && m.player.Health<health,"Damage resumes after four seconds");
                    yield break;
                }
                if(SessionState.GetBool("Yun.Siege.Handoff",false)){
                    SessionState.SetBool("Yun.Siege.Handoff",false);DeveloperCheats.SetInvincible(false);
                    for(int sample=0;sample<15;sample++){
                        Debug.Log("HANDOFF player="+m.player.transform.position+" eye="+m.player.View.transform.position+" hit="+m.player.CanReceiveHit+" bullet="+m.player.CanReceiveBullet+" hp="+m.player.Health+" move="+move.isControllable);
                        foreach(var shooter in m.GetComponentsInChildren<SiegeCoverActor>()){
                            var gun=shooter.GetComponent<GangFirearm>();var origin=gun.gun.TransformPoint(HandgunGeometry.Get(gun.gun).Muzzle);var delta=m.player.View.transform.position-origin;
                            Debug.Log("HANDOFF enemy="+shooter.transform.position+" shots="+shooter.Shots+" blocking="+(FirearmBallistics.Cast(origin,delta.normalized,delta.magnitude,shooter.transform,out var block)?block.collider.name:"clear"));
                        }
                        yield return 1f;
                    }
                    yield break;
                }
                playerCollider.enabled=false;m.player.transform.position=new Vector3(0,1.12f,3);playerCollider.enabled=true;
                m.player.transform.rotation=Quaternion.Euler(0,180,0);m.player.View.transform.rotation=Quaternion.Euler(0,180,0);m.player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
                if(SessionState.GetBool("Yun.Siege.Damage",false))
                {
                    SessionState.SetBool("Yun.Siege.Damage",false);DeveloperCheats.SetInvincible(true);
                    // A dedicated test keyboard avoids native focus/physical-key events
                    // clearing the held crouch key while the editor runs unattended.
                    UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
                    var testKeyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();testKeyboard.MakeCurrent();
                    EditorWindow.GetWindow(gameView).Focus();Cursor.lockState=CursorLockMode.Locked;
                    if(m.playerCoverStand)
                    {
                        playerCollider.enabled=false;m.player.transform.position=m.playerCoverStand.position+Vector3.up*1.04f;playerCollider.enabled=true;
                        UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.LeftCtrl));
                        yield return .8f;
                        Require(m.player.GetComponent<PlayerTacticalStance>().IsCrouching,"Ctrl crouches behind saved cover");
                        m.player.ResetAfterWaterRescue();DeveloperCheats.SetInvincible(false);
                        for(int n=0;n<60;n++)yield return .2f;
                        Require(m.player.BulletHitsTaken==0 && m.player.Health==m.player.maximumHealth,"Crouched player protected by physical cover");
                        ScreenCapture.CaptureScreenshot("Logs/siege-player-covered.png");
                        UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());yield return .8f;
                        playerCollider.enabled=false;m.player.transform.position=new Vector3(0,1.12f,3);playerCollider.enabled=true;
                    }
                    var seen=new System.Collections.Generic.Dictionary<SiegeCoverActor,int>();
                    for(int n=0;n<120 && m.player.BulletHitsTaken==0;n++)
                    {
                        foreach(var shooter in m.GetComponentsInChildren<SiegeCoverActor>())
                        {
                            if(seen.TryGetValue(shooter,out var shots)&&shots==shooter.Shots)continue;seen[shooter]=shooter.Shots;
                            var gun=shooter.GetComponent<GangFirearm>();
                            var start=gun.gun.TransformPoint(HandgunGeometry.Get(gun.gun).Muzzle);var delta=m.player.View.transform.position-start;
                            Debug.Log("DAMAGE_DIAGNOSTIC shots="+gun.Shots+" muzzle="+start+" hit="+(FirearmBallistics.Cast(start,delta.normalized,delta.magnitude,gun.transform,out var hit)?hit.collider.name:"clear")+" canReceive="+m.player.CanReceiveBullet+" health="+m.player.Health);
                        }
                        yield return .2f;
                    }
                    Require(m.player.BulletHitsTaken>0 && m.player.Health<m.player.maximumHealth,"Exposed player actually receives gunshot damage; health="+m.player.Health);
                    ScreenCapture.CaptureScreenshot("Logs/siege-player-hit.png");DeveloperCheats.SetInvincible(true);
                    for(int n=0;n<60 && !m.player.CanAct;n++)yield return .2f;
                    var target=m.GetComponentsInChildren<SiegeCoverActor>().First(c=>c.GetComponent<CitizenCombat>().Health>0);
                    int health=target.GetComponent<CitizenCombat>().Health;
                    for(int n=0;n<100 && target.GetComponent<CitizenCombat>().Health==health;n++)
                    {
                        if(target.CanFire)
                        {
                            var head=target.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
                            m.player.View.transform.LookAt(head.position-Vector3.up*.12f);m.player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
                            m.player.GetComponent<PlayerWeapon>().Attack(false);
                        }
                        yield return .2f;
                    }
                    Require(target.GetComponent<CitizenCombat>().Health<health,"Player weapon deals damage to exposed gunman");
                    for(int n=0;n<60 && !m.player.CanAct;n++)yield return .2f;
                    playerCollider.enabled=false;m.player.transform.position=new Vector3(0,1.12f,12);playerCollider.enabled=true;
                    m.player.ResetAfterWaterRescue();DeveloperCheats.SetInvincible(false);
                    Require(m.GetComponentsInChildren<SiegeCoverActor>().All(c=>Vector3.Distance(c.transform.position,m.player.View.transform.position)>16),"Rear-shop test is beyond old 16 metre firing limit");
                    for(int n=0;n<120 && m.player.BulletHitsTaken==0;n++)yield return .2f;
                    Require(m.player.BulletHitsTaken>0 && m.player.Health<m.player.maximumHealth,"Rear-shop exposed player receives gunshot damage; health="+m.player.Health);
                    DeveloperCheats.SetInvincible(false);yield break;
                }
                bool exposed=false,crouched=false;
                for(int n=0;n<65;n++)
                {
                    var covers=m.GetComponentsInChildren<SiegeCoverActor>();
                    exposed|=covers.Any(c=>c.CanFire);crouched|=covers.Any(c=>c.AtCover&&!c.CanFire);
                    Require(covers.All(c=>c.transform.position.z<0),"Cover combat stays outside shop");
                    if(n==30)ScreenCapture.CaptureScreenshot("Logs/siege-cover-battle-"+kind+".png");
                    yield return .2f;
                }
                Require(exposed&&crouched&&m.GetComponentsInChildren<SiegeCoverActor>().Sum(g=>g.Shots)>0,"Cover enemies alternate hiding/exposing and actually fire");
                var equipped=m.player.GetComponent<PlayerWeapon>();
                m.player.View.transform.rotation=Quaternion.Euler(-80,180,0);m.player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
                yield return .4f;Require(equipped.Attack(false),"Selected weapon fires during defense");yield return .1f;
                Require(kind!=WeaponKind.Pistol || equipped.Ammo==90,"Pistol ammunition replenished after shot");
                m.player.View.transform.rotation=Quaternion.Euler(0,180,0);m.player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
                var positions=m.GetComponentsInChildren<CitizenCombat>().Where(e=>e.IsAggressive).ToDictionary(e=>e,e=>e.transform.position);
                float remaining=m.DefenseRemaining; Time.timeScale=0; yield return .5f;
                Require(Mathf.Abs(m.DefenseRemaining-remaining)<.01f,"Defense clock pauses"); Time.timeScale=1;
                var victim=m.GetComponentsInChildren<CitizenCombat>().First(e=>e.IsAggressive && !m.openingEnemies.Contains(e));
                var slot=victim.GetComponent<SiegeCoverActor>().cover;
                victim.ReceiveBullet(m.player,Vector3.forward,1000);
                Require(victim.Health>0 && !victim.Npc.IsKnockedDown,"First bullet survives even headshot damage without falling");
                victim.ReceiveBullet(m.player,Vector3.forward,1);
                Require(victim.Health==0 && victim.Npc.IsDead,"Second bullet kills even low damage round");
                yield return 4f;
                Require(m.ActiveAttackers==5,"No reinforcement before five seconds");
                Time.timeScale=0;yield return .6f;Require(m.ActiveAttackers==5,"Reinforcement delay pauses");Time.timeScale=1;
                for(int n=0;n<20 && m.ActiveAttackers<6;n++)yield return .1f;
                Require(m.ActiveAttackers==6 && m.State==ChapterThreeSiege.Phase.Defending,"Casualty is replenished without ending defense");
                var replacement=m.GetComponentsInChildren<SiegeCoverActor>().First(c=>c.cover==slot && c.GetComponent<CitizenCombat>().Health>0);
                Require(Vector3.Distance(replacement.transform.position,slot.position)>6,"Replacement starts far from fallen gunman slot");
                for(int n=0;n<100 && !replacement.AtCover;n++)yield return .1f;
                Require(replacement.AtCover,"Replacement visibly travels to the vacant cover slot");
                Require(m.GetComponentsInChildren<SiegeCoverActor>().All(c=>c.transform.position.z<0),"Replacements also remain outside");
                Time.timeScale=5;
                for(int n=0;n<110 && m.State==ChapterThreeSiege.Phase.Defending;n++) {if(m.ActiveAttackers>6)throw new Exception("Attacker cap exceeded");yield return .2f;}
                Time.timeScale=1;
                Require(m.State==ChapterThreeSiege.Phase.Arrival || m.State==ChapterThreeSiege.Phase.OpeningSecured,"Ninety seconds transitions to arrival");
                yield return 3f;ScreenCapture.CaptureScreenshot("Logs/siege-arrival-"+kind+".png");yield return 2f;
                Require(m.State==ChapterThreeSiege.Phase.OpeningSecured && m.arrivalVehicles.All(v=>v.gameObject.activeSelf) && move.isControllable,"Arrival completes and restores control");
                Require(!m.BattleCoverVisible,"Battle cover hidden again after gunfight");
                Require(m.HiddenCivilianCount==0,"Civilian visibility restored after battle");
                foreach (var enemy in m.openingEnemies) if(enemy) { if(enemy.Npc)enemy.EndFight(); enemy.gameObject.SetActive(false); }
            }
            DeveloperCheats.SetInvincible(false);
        }
        const string Folder = "Assets/Scripts/Yun/ChapterThreeArmsArt";
        public static void InstallSideShuttersBatch()
        {
            try
            {
                const string path="Assets/Scenes/YamajakiChapter.unity";
                Directory.CreateDirectory("Logs/SiegeBackups");
                File.Copy(path,"Logs/SiegeBackups/Yamajaki-side-shutters-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity");
                var scene=EditorSceneManager.OpenScene(path);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                if(m.additionalShutters.Length>0)throw new Exception("Additional shutters already installed");
                ChapterThreeSiege.AdditionalShutter Create(string name,Vector3 position,float yaw,float width,float height)
                {
                    var root=UnityEngine.Object.Instantiate(m.entranceShutter,m.transform);
                    root.name=name;root.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
                    foreach(Transform child in root)
                    {
                        var p=child.localPosition;p.x*=width/m.entranceWidth;p.y*=height/m.entranceHeight;child.localPosition=p;
                        var s=child.localScale;s.x*=width/m.entranceWidth;
                        if(child.name.Contains("레일") || child.name.StartsWith("금속 슬랫"))s.y*=height/m.entranceHeight;
                        child.localScale=s;
                    }
                    var blocker=root.GetComponent<BoxCollider>();blocker.center=new Vector3(0,-height*.5f,0);blocker.size=new Vector3(width,height,.2f);
                    var obstacle=root.GetComponent<NavMeshObstacle>();obstacle.center=blocker.center;obstacle.size=blocker.size;obstacle.carving=true;obstacle.carveOnlyStationary=false;
                    return new ChapterThreeSiege.AdditionalShutter {root=root,bottom=root.Find("하단 잠금 바"),slats=root.Cast<Transform>().Where(t=>t.name.StartsWith("금속 슬랫")).ToArray(),blocker=blocker,obstacle=obstacle,width=width,height=height};
                }
                m.additionalShutters=new[]{
                    Create("Yun 측면 출입구 롤링 셔터",new Vector3(12.12f,3.04f,7),90,2.05f,2.995f),
                    Create("Yun 정문 왼쪽 창 셔터",new Vector3(-2.75f,3.04f,.23f),0,2.3f,2.1f),
                    Create("Yun 정문 오른쪽 창 셔터",new Vector3(2.75f,3.04f,.23f),0,2.3f,2.1f)};
                var shot=new GameObject("정문과 측면 셔터 닫힘 카메라").transform;shot.SetParent(m.transform);
                shot.position=new Vector3(3,2.2f,8);shot.LookAt(new Vector3(8,1.5f,3));m.closingShot=shot;
                Physics.SyncTransforms();
                foreach(var s in m.additionalShutters)
                {
                    var center=s.root.TransformPoint(s.blocker.center);
                    Require(Physics.Linecast(center+s.root.forward,center-s.root.forward,out var hit)&&hit.collider==s.blocker,"Saved additional shutter blocks "+s.root.name);
                }
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                Debug.Log("YUN_SIDE_SHUTTERS_SAVED");EditorApplication.Exit(0);
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void InstallDefenseBatch()
        {
            try
            {
                const string path="Assets/Scenes/YamajakiChapter.unity";
                Directory.CreateDirectory("Logs/SiegeBackups");
                File.Copy(path,"Logs/SiegeBackups/Yamajaki-defense-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity");
                var scene=EditorSceneManager.OpenScene(path);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                foreach(var surface in UnityEngine.Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsInactive.Include,FindObjectsSortMode.None)) surface.AddData();
                if(m.switchStand) throw new Exception("Defense staging exists; preserve saved edits.");
                Transform Point(string name,Vector3 pos,Vector3 look)
                {var t=new GameObject(name).transform;t.SetParent(m.transform);t.position=pos;t.LookAt(look);return t;}
                var switchFloor=m.shutterSwitch.position+Vector3.forward*.9f;
                if(!NavMesh.SamplePosition(switchFloor,out var stand,10,NavMesh.AllAreas))
                {
                    var vertices=NavMesh.CalculateTriangulation().vertices;
                    throw new Exception("Switch stand has no navigation at "+switchFloor+"; vertices="+vertices.Length+"; nearest="+string.Join(" / ",vertices.OrderBy(v=>Vector3.Distance(v,switchFloor)).Take(8)));
                }
                // The old switch sat behind the booth collision. Put its saved control
                // on a small accessible post beside the central aisle instead.
                m.shutterSwitch.position=stand.position+Vector3.left*.55f+Vector3.up*1.15f;
                m.shutterSwitch.rotation=Quaternion.Euler(0,90,0);
                var post=GameObject.CreatePrimitive(PrimitiveType.Cube);post.name="셔터 제어기 받침대";post.transform.SetParent(m.shutterSwitch,false);
                post.transform.localPosition=new Vector3(0,-.6f,0);post.transform.localScale=new Vector3(.12f,1.1f,.12f);
                post.GetComponent<Renderer>().sharedMaterial=m.entranceSlats[0].GetComponent<Renderer>().sharedMaterial;
                m.switchStand=Point("민기 셔터 스위치 조작 위치",stand.position,new Vector3(m.shutterSwitch.position.x,stand.position.y,m.shutterSwitch.position.z));
                var walk=ShopWalkRoute(m.previous.mingiUntie.position,stand.position);
                m.switchWalkPath=walk.Select((p,i)=>Point("민기 스위치 이동 경로 "+i,p,p+Vector3.forward)).ToArray();
                Require(walk.Length>0,"Collision-checked Mingi route around shop furniture");
                m.switchShot=Point("셔터 스위치 조작 카메라",stand.position+new Vector3(2.3f,1.7f,1.4f),stand.position+Vector3.up*1.1f);
                m.shutterShot=Point("정문 셔터 재개방 카메라",new Vector3(1.6f,1.8f,4.2f),m.entranceShutter.position+Vector3.down*1.4f);
                m.reinforcementPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/SiegeEnemy.prefab").GetComponent<CitizenCombat>();
                m.reinforcementPoints=new Transform[6];
                for(int i=0;i<6;i++)
                {
                    var pos=new Vector3(-10+i*4,0,-10-(i%2)*3);
                    if(!NavMesh.SamplePosition(pos,out var hit,4,NavMesh.AllAreas))throw new Exception("Spawn outside navigation: "+pos);
                    var target=m.player.transform.position;
                    if(!NavMesh.SamplePosition(new Vector3(0,0,5),out var inside,3,NavMesh.AllAreas))throw new Exception("Shop navigation missing");
                    m.reinforcementPoints[i]=Point("야마자키파 증원 "+(i+1),hit.position,inside.position);
                }
                m.maximumAttackers=6;m.defenseSeconds=90;m.reinforcementDelay=3;
                m.arrivalVehicles=new Transform[2];m.arrivalStarts=new Transform[2];
                var carPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Vehicles/SM_Veh_Car_Sedan_01.prefab");
                for(int i=0;i<2;i++)
                {
                    var car=(GameObject)PrefabUtility.InstantiatePrefab(carPrefab,m.transform);
                    car.name="박진웅 일행 도착 차량 "+(i+1);car.transform.SetPositionAndRotation(new Vector3(20+i*6,.05f,-7),Quaternion.Euler(0,270,0));
                    m.arrivalVehicles[i]=car.transform;
                    m.arrivalStarts[i]=Point("도착 차량 진입 시작 "+(i+1),car.transform.position+Vector3.right*15,car.transform.position);
                    car.SetActive(false);
                }
                m.arrivalShot=Point("박진웅 일행 도착 카메라",new Vector3(17,2.4f,-1),new Vector3(24,1,-7));
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);EditorApplication.Exit(0);
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        static Vector3[] ShopWalkRoute(Vector3 start,Vector3 goal)
        {
            Physics.SyncTransforms();
            bool Blocks(Collider c)=> !c.isTrigger && !c.GetComponentInParent<AftermathActor>() && !c.GetComponentInParent<PlayerCombat>() && !c.GetComponentInParent<NPCControl>();
            bool Clear(Vector3 p)=>!Physics.OverlapCapsule(p+Vector3.up*.35f,p+Vector3.up*1.55f,.22f,~0,QueryTriggerInteraction.Ignore).Any(Blocks);
            var points=new System.Collections.Generic.Dictionary<Vector2Int,Vector3>();
            for(int x=0;x<=48;x++)for(int z=0;z<=36;z++)
            {var p=new Vector3(-12+x*.5f,.08f,z*.5f);if(Clear(p))points[new Vector2Int(x,z)]=p;}
            var first=points.OrderBy(p=>Vector3.Distance(p.Value,start)).First().Key;
            if(Vector3.Distance(points[first],start)>1.5f)throw new Exception("No clear start for Mingi");
            var queue=new System.Collections.Generic.Queue<Vector2Int>();queue.Enqueue(first);
            var parents=new System.Collections.Generic.Dictionary<Vector2Int,Vector2Int>();parents[first]=first;
            var directions=new[]{Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right};
            while(queue.Count>0)
            {
                var a=queue.Dequeue();
                foreach(var d in directions)
                {
                    var b=a+d;if(!points.ContainsKey(b)||parents.ContainsKey(b))continue;
                    var delta=points[b]-points[a];
                    if(Physics.CapsuleCastAll(points[a]+Vector3.up*.35f,points[a]+Vector3.up*1.55f,.22f,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore).Any(h=>Blocks(h.collider)))continue;
                    parents[b]=a;queue.Enqueue(b);
                }
            }
            var last=parents.Keys.OrderBy(k=>Vector3.Distance(points[k],goal)).First();
            if(Vector3.Distance(points[last],goal)>1)throw new Exception("No collision-free shop route; closest="+points[last]);
            var route=new System.Collections.Generic.List<Vector3>{goal};
            while(last!=first){route.Add(points[last]);last=parents[last];}route.Add(points[first]);route.Reverse();return route.ToArray();
        }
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
        public static void CaptureEntranceBatch()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                var m = UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                var camera = new GameObject("Temporary entrance review camera").AddComponent<Camera>();
                camera.fieldOfView=55; camera.nearClipPlane=.05f;
                var target=m.entranceShutter.position+Vector3.down*1.5f;
                camera.transform.position=target+new Vector3(1,.3f,5); camera.transform.LookAt(target);
                var rt=new RenderTexture(1280,900,24); camera.targetTexture=rt; camera.Render();
                var old=RenderTexture.active; RenderTexture.active=rt;
                var texture=new Texture2D(1280,900,TextureFormat.RGB24,false);
                texture.ReadPixels(new Rect(0,0,1280,900),0,0); texture.Apply();
                File.WriteAllBytes("Logs/siege-entrance-saved.png",texture.EncodeToPNG());
                RenderTexture.active=old; camera.targetTexture=null;
                UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(camera.gameObject);
                EditorApplication.Exit(0);
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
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
                new YamajakiCaptivityMission.Line("플레이어: 이현우이 여기로 오고 있어."),
                new YamajakiCaptivityMission.Line("민기: 그게 무슨 소리야! 이현우이 여기로 왜 와!"),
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
