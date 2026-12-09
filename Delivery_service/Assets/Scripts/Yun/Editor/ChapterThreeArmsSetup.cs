#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using DeliveryService.Mok;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.AI;

namespace DeliveryService.Yun.Editor
{
    [InitializeOnLoad]
    public static class ChapterThreeArmsSetup
    {
        const string BackupRoot = "C:/Users/q2244/.codex/visualizations/2026/09/09/01a08608-c058-7f91-9893-3ff4324de64c/chapter3-pistol";
        const string Art = "Assets/Scripts/Yun/ChapterThreeArmsArt";
        static Font font;
        static readonly Color Navy = new Color(.055f, .10f, .15f);
        static readonly Color Teal = new Color(.04f, .52f, .58f);
        static readonly Color Cream = new Color(.95f, .94f, .89f);
        static IEnumerator checks;
        static double nextCheck, startedCheck;
        static int nextFrame;
        static ChapterThreeArmsSetup()
        {
            EditorApplication.update+=PollDialogueReview;
            EditorApplication.update+=PollArmsExpansion;
            EditorApplication.update+=PollArmsFix;
            EditorApplication.update+=PollExpansionCheck;
            EditorApplication.playModeStateChanged += state =>
            {
                if (!SessionState.GetBool("Yun.Arms.Check", false)) return;
                if (state == PlayModeStateChange.EnteredPlayMode)
                { checks = SessionState.GetBool("Yun.Arms.GatlingCheck", false) ? GatlingChecks() : SessionState.GetBool("Yun.Arms.CheatCheck", false) ? CheatChecks() : PlayChecks(); startedCheck = EditorApplication.timeSinceStartup; nextCheck = startedCheck + 4; EditorApplication.update += TickChecks; }
                if (state == PlayModeStateChange.EnteredEditMode)
                { SessionState.SetBool("Yun.Arms.Check", false); EditorApplication.Exit(SessionState.GetInt("Yun.Arms.Result", 1)); }
            };
        }

        static double dialogueCheckStarted;
        static MissionManager dialogueCheckManager;
        static void PollDialogueReview()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            if(EditorApplication.isPlaying && SessionState.GetBool("DialogueReview.Check",false))
            {
                if(!dialogueCheckManager){dialogueCheckManager=UnityEngine.Object.FindFirstObjectByType<MissionManager>();dialogueCheckStarted=EditorApplication.timeSinceStartup;return;}
                var m=dialogueCheckManager;
                if(EditorApplication.timeSinceStartup-dialogueCheckStarted<3)return;
                if(!SessionState.GetBool("DialogueReview.Started",false))
                {
                    File.WriteAllText("Logs/dialogue-play-result.txt","Waiting broker visible="+m.deliveryNpc.activeInHierarchy+"; state="+m.State+"; F required="+m.requireInteractKeyForDelivery+"\n");
                    typeof(MissionManager).GetMethod("StartCutscene",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,new object[]{m.deliveryCutscene,MissionManager.MissionState.DeliveryCutscene});
                    SessionState.SetBool("DialogueReview.Started",true);return;
                }
                if(m.State==MissionManager.MissionState.ReturnToMingi){File.AppendAllText("Logs/dialogue-play-result.txt","PASS automatic conversation completed without next-line input; player active="+m.player.activeInHierarchy+"; camera disabled="+!m.deliveryCutscene.cutsceneCamera.activeSelf+"; cutscene lock="+StoryCutscene.Active+"\n");SessionState.SetBool("DialogueReview.Check",false);EditorApplication.ExitPlaymode();}
                else if(EditorApplication.timeSinceStartup-dialogueCheckStarted>180){File.AppendAllText("Logs/dialogue-play-result.txt","FAIL timeout");SessionState.SetBool("DialogueReview.Check",false);EditorApplication.ExitPlaymode();}
                return;
            }
            if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/dialogue-review.txt"))return;
            File.Delete("Logs/dialogue-review.txt");
            var current=SceneManager.GetActiveScene();
            if(current.isDirty)EditorSceneManager.SaveScene(current,"Assets/_Recovery/BeforeDialogueReview.unity",true);
            File.Copy("Assets/Scenes/NewHarborCity.unity","Logs/NewHarborCity-before-dialogue.unity",true);
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/NewHarborCity.unity");
            var manager=UnityEngine.Object.FindFirstObjectByType<MissionManager>(FindObjectsInactive.Include);
            manager.deliveryNpc.SetActive(true);manager.requireInteractKeyForDelivery=true;
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            SessionState.SetBool("DialogueReview.Check",true);SessionState.SetBool("DialogueReview.Started",false);EditorApplication.EnterPlaymode();
        }
        static int expansionStep;static double expansionAt;static ChapterThreeArmsMission expansionMission;
        static void PollExpansionCheck(){
            if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            if(!EditorApplication.isPlaying){if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/arms-check.txt"))return;File.Delete("Logs/arms-check.txt");SessionState.SetBool("ArmsExpansion.Check",true);EditorApplication.EnterPlaymode();return;}
            if(!SessionState.GetBool("ArmsExpansion.Check",false)||EditorApplication.timeSinceStartup<expansionAt)return;expansionAt=EditorApplication.timeSinceStartup+3;
            try{
                var m=expansionMission;if(!m){expansionMission=UnityEngine.Object.FindFirstObjectByType<ChapterThreeArmsMission>();expansionStep=0;return;}
                var player=UnityEngine.Object.FindFirstObjectByType<PlayerCombat>();if(!player)return;
                void RequireExpansion(bool ok,string text){File.AppendAllText("Logs/arms-check-result.txt",(ok?"PASS ":"FAIL ")+text+"\n");if(!ok)throw new Exception(text);}
                switch(expansionStep++){
                case 0: UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());File.WriteAllText("Logs/arms-check-result.txt","");m.enableStandaloneTest=true;EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).maximized=true;DeveloperCheats.SetInvincible(true);StandNear(player,m.transform.position,Vector3.forward*1.5f);FocusPlayer(player);m.Interact(player.GetComponent<ToppingInventory>());break;
                case 1:m.Skip();break;
                case 2:RequireExpansion(m.CurrentScreen==ChapterThreeArmsMission.ScreenKind.Candidates,"weapon choices open");CaptureArmsUI(m);break;
                case 3:m.ChoosePistol();break;
                case 4:m.Skip();RequireExpansion(m.State==ChapterThreeArmsMission.Stage.GatlingTravel,"M107 selection starts recovery mission");RequireExpansion(player.GetComponent<PlayerWeapon>().Equipped==WeaponKind.M107,"loan M107 equipped");foreach(var k in new[]{WeaponKind.M107,WeaponKind.M249,WeaponKind.M2_50cal})RequireExpansion(WeaponCatalog.Model(k)!=null,"model resource "+k);m.BeginChaseIntro();break;
                case 5:m.Skip();break;
                case 6:RequireExpansion(m.State==ChapterThreeArmsMission.Stage.GatlingChase,"chase starts after dialogue");var controller=player.GetComponent<CharacterController>();controller.enabled=false;player.transform.position=m.thief.transform.position-m.thief.transform.forward*1.2f+Vector3.up*.1f;controller.enabled=true;player.View.transform.LookAt(m.thief.transform.position+Vector3.up);RequireExpansion(m.TryCatchThief(),"catch uses distance and visibility");break;
                case 7:m.Skip();break;
                case 8:RequireExpansion(m.State==ChapterThreeArmsMission.Stage.CargoSearch,"catch leads to three cargo checks");PressRecoveryPoint(player,m.gatlingCargo);break;
                case 9:UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());RequireExpansion(((int)typeof(ChapterThreeArmsMission).GetField("recoveryMask",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)&1)!=0,"F key completes cargo inspection 9 state="+m.State+" screen="+m.CurrentScreen);m.Skip();break;
                case 10:PressRecoveryPoint(player,m.recoveryCrates[1]);break;
                case 11:UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());RequireExpansion(((int)typeof(ChapterThreeArmsMission).GetField("recoveryMask",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)&2)!=0,"F key completes cargo inspection 11 state="+m.State+" screen="+m.CurrentScreen);m.Skip();break;
                case 12:PressRecoveryPoint(player,m.recoveryCrates[2]);break;
                case 13:UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());RequireExpansion(((int)typeof(ChapterThreeArmsMission).GetField("recoveryMask",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)&4)!=0,"F key completes cargo inspection 13 state="+m.State+" screen="+m.CurrentScreen);m.Skip();break;
                case 14:m.Skip();break;
                case 15:RequireExpansion(m.State==ChapterThreeArmsMission.Stage.CargoBattle,"verified cargo triggers encounter");var attackers=(System.Collections.Generic.List<CitizenCombat>)typeof(ChapterThreeArmsMission).GetField("recoveryAttackers",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(m);RequireExpansion(attackers.Count==3,"three hostile actors spawned");foreach(var enemy in attackers)enemy.ReceiveBullet(player,Vector3.forward,CitizenCombat.Lethal);break;
                case 16:RequireExpansion(m.State==ChapterThreeArmsMission.Stage.GatlingCargoReady,"defeated guards unlock pickup");m.Skip();break;
                case 17:m.Inspect(m.gatlingCargo,player.GetComponent<ToppingInventory>());RequireExpansion(m.State==ChapterThreeArmsMission.Stage.GatlingReturn,"cargo pickup enables return navigation");m.Interact(player.GetComponent<ToppingInventory>());break;
                case 18:RequireExpansion(ChapterThreeArmsMission.HasM2&&ChapterThreeArmsMission.PurchasedWeapon==WeaponKind.M107,"M2 plus selected weapon reward");m.Close();break;
                case 19:player.GetComponentInChildren<CameraMove>().enabled=true;FocusPlayer(player);UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Mouse.current,new UnityEngine.InputSystem.LowLevel.MouseState{buttons=2});break;
                case 20:RequireExpansion(player.View.fieldOfView<25,"M107 right click sniper zoom");UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Mouse.current,new UnityEngine.InputSystem.LowLevel.MouseState());break;
                case 21:RequireExpansion(player.View.fieldOfView>40,"right click release restores view");SessionState.SetBool("ArmsExpansion.Check",false);EditorApplication.ExitPlaymode();break;
                }
            }catch(Exception e){File.AppendAllText("Logs/arms-check-result.txt",e.ToString());SessionState.SetBool("ArmsExpansion.Check",false);EditorApplication.ExitPlaymode();}
        }
        static void PressRecoveryPoint(PlayerCombat player,ChapterThreeArmsPoint point){
            var center=point.GetComponentInChildren<Collider>().bounds.center;
            foreach(var offset in new[]{Vector3.back,Vector3.left,Vector3.right,Vector3.forward}){
                StandNear(player,Walkable(point.transform.position+offset*1.7f),Vector3.zero);FocusPlayer(player);var facing=center-player.transform.position;facing.y=0;if(facing.sqrMagnitude>.01f)player.transform.rotation=Quaternion.LookRotation(facing);player.View.transform.LookAt(center);player.GetComponentInChildren<CameraMove>()?.SyncViewFromTransform();Physics.SyncTransforms();
                var hit=Physics.RaycastAll(player.View.transform.position,player.View.transform.forward,3f,~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance).FirstOrDefault(h=>!h.transform.IsChildOf(player.transform));
                File.AppendAllText("Logs/arms-check-result.txt","VISIBLE RAY "+(hit.collider?hit.collider.name:"none")+" target="+point.name+"\n");
                if(!hit.collider||hit.collider.GetComponentInParent<ChapterThreeArmsPoint>()!=point)continue;
                player.GetComponentInChildren<CameraMove>().enabled=false; // Keep automated aiming stable across editor focus/mouse-lock changes.
                player.StartCoroutine(PressAfterSettling(player,center));return;
            }
            throw new Exception("No reachable F interaction face: "+point.name);
        }
        static IEnumerator PressAfterSettling(PlayerCombat player,Vector3 center){
            yield return new WaitForSeconds(.5f);
            var facing=center-player.transform.position;facing.y=0;player.transform.rotation=Quaternion.LookRotation(facing);
            player.View.transform.LookAt(center);player.GetComponentInChildren<CameraMove>()?.SyncViewFromTransform();Physics.SyncTransforms();
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.F));
        }
        static void CaptureArmsUI(ChapterThreeArmsMission m){
            var canvas=m.ui.GetComponentInParent<Canvas>();var mode=canvas.renderMode;var oldCamera=canvas.worldCamera;var distance=canvas.planeDistance;
            var go=new GameObject("UI review camera");var camera=go.AddComponent<Camera>();go.transform.position=new Vector3(-10000,-10000,-10000);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.045f,.055f);camera.nearClipPlane=.01f;camera.farClipPlane=10;camera.cullingMask=1<<5;
            var rt=new RenderTexture(1280,720,24);var oldRT=RenderTexture.active;camera.targetTexture=rt;
            try{canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes("Logs/arms-new-selection.png",tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);}
            finally{canvas.renderMode=mode;canvas.worldCamera=oldCamera;canvas.planeDistance=distance;RenderTexture.active=oldRT;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);}
        }
        static void PollArmsFix(){
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/arms-fix.txt"))return;File.Delete("Logs/arms-fix.txt");
            try{
                var scene=SceneManager.GetActiveScene();if(scene.isDirty)EditorSceneManager.SaveScene(scene,"Assets/_Recovery/BeforeArmsFix.unity",true);
                File.Copy("Assets/Scenes/JJinCity.unity","Logs/JJinCity-before-arms-fix.unity",true);
                foreach(var name in new[]{"M107","M249","M2_50cal"}){
                    var path="Assets/Resources/MokWeapons/"+name+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
                    try{var model=root.transform.GetChild(0);if(!root.transform.Find("Forward corrected")){model.localRotation=Quaternion.Euler(0,180,0)*model.localRotation;var rs=model.GetComponentsInChildren<Renderer>();var bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);model.localPosition-=new Vector3(bounds.center.x,bounds.center.y,bounds.min.z);new GameObject("Forward corrected").transform.SetParent(root.transform,false);}
                    if(name=="M107"&&!root.transform.Find("Sniper scope")){var scope=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Low Poly Weapons VOL.1/Prefabs/SR_Scope_00.prefab"));scope.name="Sniper scope";scope.transform.SetParent(root.transform,false);var rs=scope.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);if(b.size.x>b.size.z)scope.transform.localRotation=Quaternion.Euler(0,90,0);scope.transform.localScale=Vector3.one*(.28f/Mathf.Max(b.size.x,b.size.y,b.size.z));scope.transform.localPosition=new Vector3(0,.115f,.39f);}
                    PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}
                }
                EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeArmsMission>(FindObjectsInactive.Include);
                var panel=m.objectivePanel.GetComponent<RectTransform>();panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(0,1);panel.anchoredPosition=new Vector2(20,-20);panel.sizeDelta=new Vector2(360,82);
                var title=m.objectivePanel.transform.Find("Chapter").GetComponent<Text>();title.text="무기상 의뢰";title.font=MokUIFont.Font;title.fontSize=18;var tr=title.rectTransform;tr.anchorMin=tr.anchorMax=tr.pivot=new Vector2(0,1);tr.anchoredPosition=new Vector2(16,-10);tr.sizeDelta=new Vector2(330,23);
                var body=m.objective.rectTransform;body.anchorMin=body.anchorMax=body.pivot=new Vector2(0,1);body.anchoredPosition=new Vector2(16,-36);body.sizeDelta=new Vector2(330,40);m.objective.fontSize=20;m.objective.font=MokUIFont.Font;
                foreach(var point in m.recoveryCrates){foreach(var c in point.GetComponentsInChildren<Collider>(true)){c.enabled=true;c.isTrigger=false;c.gameObject.layer=0;}point.gameObject.layer=0;}
                var merchant=m.legacyMerchant.transform;var old=merchant.Find("Synty arms dealer");if(!old){foreach(var r in merchant.GetComponentsInChildren<Renderer>(true))r.enabled=false;var npc=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Characters/Character_BusinessMan_Shirt.prefab"));npc.name="Synty arms dealer";npc.transform.SetParent(merchant,false);var rs=npc.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);npc.transform.localScale*=1.8f/b.size.y;npc.transform.localPosition=Vector3.zero;var anim=npc.GetComponent<Animator>();var oldAnimator=merchant.GetComponentInChildren<Animator>();if(anim&&m.thiefActor&&m.thiefActor.animator)anim.runtimeAnimatorController=m.thiefActor.animator.runtimeAnimatorController;}
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();File.WriteAllText("Logs/arms-fix-result.txt","PASS applied scene and weapon corrections");
            }catch(Exception e){File.WriteAllText("Logs/arms-fix-result.txt",e.ToString());Debug.LogException(e);}
        }
        static void PollArmsExpansion(){
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/arms-expansion.txt"))return;
            File.Delete("Logs/arms-expansion.txt");try{BuildArmsExpansion();File.WriteAllText("Logs/arms-expansion-result.txt","PASS saved models, UI, search crates and encounter");}catch(Exception e){File.WriteAllText("Logs/arms-expansion-result.txt",e.ToString());Debug.LogException(e);}
        }
        static void BuildArmsExpansion(){
            var active=SceneManager.GetActiveScene();if(active.isDirty)EditorSceneManager.SaveScene(active,"Assets/_Recovery/BeforeArmsExpansion.unity",true);
            Directory.CreateDirectory("Logs/ArmsExpansionBackup");
            foreach(var name in new[]{"JJinCity","YamajakiChapter"})if(!File.Exists("Logs/ArmsExpansionBackup/"+name+".unity"))File.Copy("Assets/Scenes/"+name+".unity","Logs/ArmsExpansionBackup/"+name+".unity");
            Directory.CreateDirectory("Assets/Resources/MokWeapons");Directory.CreateDirectory("Assets/Scripts/Yun/ChapterThreeArmsArt");
            var icons=new Sprite[3];var names=new[]{"M107","M2_50cal","M249"};
            for(int i=0;i<3;i++){
                var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Low Poly Weapons VOL.1/Prefabs/"+names[i]+".prefab");if(!source)throw new Exception("Missing "+names[i]);
                var root=new GameObject(names[i]);var model=(GameObject)PrefabUtility.InstantiatePrefab(source);model.transform.SetParent(root.transform,false);
                var renderers=model.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                if(bounds.size.x>bounds.size.z)model.transform.localRotation=Quaternion.Euler(0,90,0);
                bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                float length=names[i]=="M107"?1.25f:names[i]=="M249"?1f:1.65f;float scale=length/Mathf.Max(.01f,bounds.size.z);model.transform.localScale*=scale;model.transform.localPosition=-new Vector3(bounds.center.x,bounds.center.y,bounds.min.z)*scale;
                foreach(var c in root.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);
                PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/MokWeapons/"+names[i]+".prefab");
                var preview=new PreviewRenderUtility();preview.BeginStaticPreview(new Rect(0,0,640,360));preview.AddSingleGO(root);preview.camera.transform.position=new Vector3(2,1.1f,2)*length+Vector3.forward*length*.5f;preview.camera.transform.LookAt(Vector3.forward*length*.5f);preview.camera.nearClipPlane=.01f;preview.camera.farClipPlane=30;preview.camera.orthographic=true;preview.camera.orthographicSize=length*.34f;preview.camera.clearFlags=CameraClearFlags.SolidColor;preview.camera.backgroundColor=new Color(.08f,.1f,.12f,1);preview.camera.fieldOfView=28;preview.lights[0].intensity=1.5f;preview.lights[0].transform.rotation=Quaternion.Euler(40,40,0);preview.lights[1].intensity=1;preview.ambientColor=new Color(.4f,.4f,.4f);preview.camera.Render();var tex=preview.EndStaticPreview();
                var path="Assets/Scripts/Yun/ChapterThreeArmsArt/"+names[i]+"_Card.png";File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);preview.Cleanup();AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.alphaIsTransparency=true;importer.SaveAndReimport();icons[i]=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");var siege=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>(FindObjectsInactive.Include);var enemyPrefab=siege.reinforcementPrefab;
            var enemyPath=AssetDatabase.GetAssetPath(enemyPrefab);if(string.IsNullOrEmpty(enemyPath))throw new Exception("Reinforcement must be saved prefab");
            ReplaceWeaponDisplay(siege.pistolDisplay,"M107");ReplaceWeaponDisplay(siege.gatlingDisplay,"M249");var oldM2=GameObject.Find("M2_50cal - mandatory shop equipment");if(oldM2)UnityEngine.Object.DestroyImmediate(oldM2);var m2=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/MokWeapons/M2_50cal.prefab"));m2.name="M2_50cal - mandatory shop equipment";m2.transform.position=siege.gatlingDisplay.transform.position+siege.gatlingDisplay.transform.right*1.7f;m2.transform.rotation=siege.gatlingDisplay.transform.rotation;EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeArmsMission>(FindObjectsInactive.Include);
            var buttons=new[]{m.pistolButton,m.gatlingButton,m.smgButton};
            for(int i=0;i<3;i++){
                var card=buttons[i].transform.parent;foreach(var t in card.GetComponentsInChildren<Text>(true)){if(t.transform.IsChildOf(buttons[i].transform))t.text=i==1?"필수 보상": "선택 후 의뢰 시작";else if(t.name.Contains("Name")||t.text=="권총"||t.text=="게틀링건"||t.text=="기관단총")t.text=names[i];else if(t.name.Contains("Request")||t.text.Contains("반자동")||t.text.Contains("고중량")||t.text.Contains("거래 취소"))t.text=i==0?"장거리 정밀 사격":i==1?"매장 고정 설치 · 반드시 확보":"이동 가능한 지원화기";}
                foreach(var image in card.GetComponentsInChildren<Image>(true)){if(image.name=="Placeholder image"||(image.sprite&&image.sprite.texture.width>100)){image.sprite=icons[i];image.color=Color.white;image.preserveAspect=true;}}
                buttons[i].interactable=i!=1;if(i==2)buttons[i].colors=buttons[0].colors;
            }
            foreach(var t in m.candidatesPanel.GetComponentsInChildren<Text>(true))if(t.text.Contains("의뢰 하나"))t.text="M107 또는 M249 선택 + M2_50cal 필수 확보";
            m.gatlingBriefing=new[]{"무기상: 조직원들이 M2 본체와 거치대, 탄약까지 빼돌렸어.","무기상: 서안골목 운반책부터 잡아. 놈이 화물 위치를 알고 있을 거야.","무기상: 선택한 총은 시험용으로 빌려주지. 전부 회수하면 네 총과 M2를 매장으로 보내마.","플레이어: 물건을 찾고 돌아오면, 방어 준비까지 해주는 거지?","무기상: 약속하지. 골목 입구에 오토바이를 세우고 들어가."};
            m.chaseCaught=new[]{"도둑: 난 운반만 했어! 화물은 골목 끝 조직원들 적재장에 있어!","플레이어: 본체, 거치대, 탄약. 표식을 확인하고 전부 회수하자."};
            foreach(var t in m.candidatesPanel.GetComponentsInChildren<Transform>(true))if(t.name.ToLowerInvariant().Contains("lock"))t.gameObject.SetActive(false);
            m.greeting=new[]{"무기상: 실장이 보냈지? 돈 대신 일 하나 해줘.","무기상: 도난당한 화물을 되찾으면 M2는 반드시 매장에 설치해주지.","무기상: 함께 쓸 총은 M107과 M249 중 하나 골라."};
            var old=GameObject.Find("Arms recovery encounter");if(old)UnityEngine.Object.DestroyImmediate(old);var encounter=new GameObject("Arms recovery encounter");
            var origin=m.chaseRoute[Mathf.Max(0,m.chaseRoute.Length-2)].position;var forward=m.chaseRoute[m.chaseRoute.Length-1].position-origin;forward.y=0;forward.Normalize();var right=Vector3.Cross(Vector3.up,forward);
            m.recoveryCrates=new ChapterThreeArmsPoint[3];
            for(int i=0;i<3;i++){var crate=UnityEngine.Object.Instantiate(m.gatlingCargo,encounter.transform);crate.name="화물 확인 - "+new[]{"M2 본체","고정 거치대","탄약"}[i];crate.mission=m;crate.transform.position=Walkable(origin+forward*(i*2)+right*1.1f);crate.code=new[]{"M2 본체","고정 거치대","탄약"}[i];m.recoveryCrates[i]=crate;crate.gameObject.SetActive(false);}
            var stand=new GameObject("M2 recovery stand").transform;stand.SetParent(encounter.transform);stand.position=Walkable(origin);m.recoveryCargoStand=stand;
            m.recoveryGuards=new CitizenCombat[3];for(int i=0;i<3;i++){var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(enemyPath).GetComponent<CitizenCombat>();var guard=(CitizenCombat)PrefabUtility.InstantiatePrefab(prefab);guard.transform.SetParent(encounter.transform);guard.transform.position=Walkable(m.chaseRoute[m.chaseRoute.Length-1].position+forward*(2+i*2));guard.missionEnemy=true;guard.usesFirearm=i==2;guard.maximumHealth=i==2?100:80;guard.gameObject.SetActive(false);m.recoveryGuards[i]=guard;}
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
        }
        static Vector3 Walkable(Vector3 point){if(NavMesh.SamplePosition(point,out var hit,4,NavMesh.AllAreas))return hit.position;throw new Exception("No navigation surface at "+point);}
        static void ReplaceWeaponDisplay(GameObject display,string name){
            foreach(Transform child in display.transform.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
            foreach(var r in display.GetComponents<Renderer>())UnityEngine.Object.DestroyImmediate(r);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/MokWeapons/"+name+".prefab");display.transform.localScale=Vector3.one;var model=(GameObject)PrefabUtility.InstantiatePrefab(prefab);model.transform.SetParent(display.transform,false);
        }
        public static void RunPlayBatch()
        {
            SessionState.SetBool("Yun.Arms.GatlingCheck", false);
            SessionState.SetBool("Yun.Arms.CheatCheck", false);
            EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");
            SessionState.SetBool("Yun.Arms.Check", true); SessionState.SetInt("Yun.Arms.Result", 1);
            EditorApplication.EnterPlaymode();
        }
        public static void RunMarkerBatch()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");
                var m = UnityEngine.Object.FindObjectsByType<ChapterThreeArmsMission>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(v => !v.handoffOnly);
                var p = UnityEngine.Object.FindFirstObjectByType<PlayerCombat>(FindObjectsInactive.Include);
                var bikes = UnityEngine.Object.FindObjectsByType<MotorcycleController>(FindObjectsSortMode.None);
                var bike = bikes.First(b => b.bikeCamera && b.bikeCamera.GetComponentInChildren<Camera>(true));
                foreach (var candidate in bikes) candidate.isDriven = false;
                typeof(ChapterThreeArmsMission).GetField("player", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(m, p);
                typeof(PlayerCombat).GetField("bikes", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(p, Array.Empty<MotorcycleController>());
                var getBike = typeof(ChapterThreeArmsMission).GetMethod("GetActiveMarkerBike", BindingFlags.NonPublic | BindingFlags.Instance);
                var getCamera = typeof(ChapterThreeArmsMission).GetMethod("GetMarkerCamera", BindingFlags.NonPublic | BindingFlags.Instance);
                bike.isDriven = true; bike.bikeCamera.SetActive(true);
                var camera = bike.bikeCamera.GetComponentInChildren<Camera>(true); camera.gameObject.SetActive(true); camera.enabled = true;
                p.gameObject.SetActive(false);
                Require((MotorcycleController)getBike.Invoke(m, null) == bike, "Mounted bike found with inactive player and stale PlayerCombat bike list");
                Require((Camera)getCamera.Invoke(m, new object[] { bike }) == camera, "Marker projects through the mounted motorcycle camera");
                m.enableStandaloneTest = true;
                typeof(ChapterThreeArmsMission).GetField("progress", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, ChapterThreeArmsMission.Stage.GatlingTravel);
                typeof(ChapterThreeArmsMission).GetMethod("UpdateGatlingTravel", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(m, null);
                string expected = Vector3.Distance(bike.transform.position, m.gatlingParking.transform.position + Vector3.up).ToString("0") + "m";
                Require(m.destinationMarker.gameObject.activeSelf && m.destinationMarker.text.EndsWith(expected), "Mounted marker remains visible and measures distance from the motorcycle");
                bike.isDriven = false; bike.bikeCamera.SetActive(false); p.gameObject.SetActive(true);
                var footCamera = p.GetComponentInChildren<Camera>(true); footCamera.gameObject.SetActive(true); footCamera.enabled = true;
                Require(getBike.Invoke(m, null) == null && (Camera)getCamera.Invoke(m, new object[] { null }) == footCamera, "Dismount restores the player camera");
                Debug.Log("YUN_MOTORCYCLE_MARKER_PASS"); EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }
        public static void RunCheatBatch()
        {
            SessionState.SetBool("Yun.Arms.GatlingCheck", false);
            EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");
            SessionState.SetBool("Yun.Arms.CheatCheck", true);
            SessionState.SetBool("Yun.Arms.Check", true); SessionState.SetInt("Yun.Arms.Result", 1);
            EditorApplication.EnterPlaymode();
        }
        public static void RunGatlingBatch()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");
            SessionState.SetBool("Yun.Arms.GatlingCheck", true);
            SessionState.SetBool("Yun.Arms.Check", true); SessionState.SetInt("Yun.Arms.Result", 1);
            EditorApplication.EnterPlaymode();
        }
        public static void RunChaseRegressionBatch()
        {
            SessionState.SetBool("Yun.Arms.ChaseRegression", true);
            RunGatlingBatch();
        }
        public static void RunChaseRouteBatch()
        {
            SessionState.SetBool("Yun.Arms.ChaseRoute", true);
            RunGatlingBatch();
        }
        public static void RunCutsceneGravityBatch()
        {
            SessionState.SetBool("Yun.Arms.GravityCheck", true);
            RunGatlingBatch();
        }
        static IEnumerator GatlingChecks()
        {
            // Isolate the scripted route test from unrelated ambient NPC combat.
            bool previousInvincibility = DeveloperCheats.Invincible;
            DeveloperCheats.SetInvincible(true);
            var m = UnityEngine.Object.FindObjectsByType<ChapterThreeArmsMission>(FindObjectsSortMode.None).Single(v => !v.handoffOnly);
            var p = UnityEngine.Object.FindFirstObjectByType<PlayerCombat>();
            m.enableStandaloneTest = true;
            StandNear(p, m.transform.parent.TransformPoint(new Vector3(.5f, .1f, -1.9f)), Vector3.zero);
            UseWorldTarget(p, m); yield return .4f; m.Skip(); yield return .4f;
            m.gatlingButton.onClick.Invoke(); yield return .4f;
            Require(m.CurrentScreen == ChapterThreeArmsMission.ScreenKind.Dialogue && m.dialoguePanel.transform.Find("Top letterbox").gameObject.activeSelf, "Gatling briefing uses the merchant's letterboxed dialogue");
            m.Skip(); yield return .6f;
            Require(m.State == ChapterThreeArmsMission.Stage.GatlingTravel && !m.props.activeSelf && !m.ModalOpen, "Gatling acceptance starts travel without starting the pistol puzzle");
            var navigation = UnityEngine.Object.FindFirstObjectByType<NavigationManager>();
            Require(navigation && navigation.SelectedPlace == m.gatlingParking && m.destinationMarker.gameObject.activeSelf, "Parking navigation and distance marker are connected");
            Require(m.gatlingParking.transform.position.x < -150 && m.gatlingDestination.transform.position.x < -195, "Destination references the existing Seoan district");
            Time.timeScale = 0;
            StandNear(p, m.gatlingParking.transform.position, Vector3.zero); yield return .4f;
            Require(m.State == ChapterThreeArmsMission.Stage.GatlingTravel, "Paused arrival cannot advance the mission");
            Time.timeScale = 1; yield return .5f;
            Require(m.State == ChapterThreeArmsMission.Stage.GatlingDelivery && navigation.SelectedPlace == m.gatlingDestination, "Parking arrival changes guidance to the pedestrian delivery address");
            ScreenCapture.CaptureScreenshot(Path.Combine(BackupRoot, "gatling-parking.png")); yield return .8f;
            var rewardBefore = m.MissionCredit;
            if (SessionState.GetBool("Yun.Arms.GravityCheck", false))
            {
                SessionState.SetBool("Yun.Arms.GravityCheck", false);
                StandNear(p, m.gatlingDestination.transform.position + Vector3.up * 1.2f, Vector3.zero);
                var move = p.GetComponent<PlayerMove>();
                typeof(PlayerMove).GetField("verticalVelocity", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(move, 3f);
                m.BeginChaseIntro();
                Require(move.enabled && !move.isControllable, "Cutscene blocks controls but keeps gravity enabled");
                var airborne = p.transform.position;
                Time.timeScale = 0; yield return .4f;
                Require(Vector3.Distance(airborne, p.transform.position) < .01f, "Explicit pause still freezes airborne player");
                Time.timeScale = 1;
                var worldTime = Time.time;
                yield return 2f;
                Require(Time.time > worldTime + .5f && m.ModalOpen, "World time continues during dialogue");
                Require(p.GetComponent<CharacterController>().isGrounded && p.transform.position.y < airborne.y - .5f,
                    "Player lands during cutscene instead of freezing in midair");
                Require(Vector2.Distance(new Vector2(airborne.x, airborne.z), new Vector2(p.transform.position.x, p.transform.position.z)) < .05f,
                    "Cutscene does not move player horizontally");
                m.Skip(); yield return .5f;
                Require(move.enabled && move.isControllable && !m.ModalOpen, "Dialogue exit restores original movement controls");
                DeveloperCheats.SetInvincible(previousInvincibility);
                Debug.Log("YUN_CUTSCENE_GRAVITY_PASS");
                yield break;
            }
            StandNear(p, m.gatlingDestination.transform.position, Vector3.zero); yield return .6f;
            Require(m.State == ChapterThreeArmsMission.Stage.GatlingArrived && m.ModalOpen && m.chaseCamera.enabled, "Arrival shows the thief carrying the parcel before gameplay");
            Require(m.gatlingBlockers.Length == 0 && m.thiefActor.animator.isHuman, "Old obstacle puzzle is removed and thief uses an existing humanoid rig");
            ScreenCapture.CaptureScreenshot(Path.Combine(BackupRoot, "chase-introduction.png")); yield return .6f;
            m.Skip(); yield return .5f;
            Require(m.State == ChapterThreeArmsMission.Stage.GatlingChase && !m.chaseCamera.enabled && !m.ModalOpen, "Skipping intro hands off correctly to chase gameplay");
            Require(!m.TryCatchThief(), "Cannot catch the thief remotely");
            if (SessionState.GetBool("Yun.Arms.ChaseRegression", false))
            {
                SessionState.SetBool("Yun.Arms.ChaseRegression", false);
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    StandNear(p, m.chaseRestart.position, Vector3.zero);
                    m.BeginChaseIntro(); yield return .4f;
                    // Hold skip past dialogue close: input suppression must not stop AI.
                    var keyboard = UnityEngine.InputSystem.Keyboard.current;
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                        new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Space));
                    m.Skip(); // Invoke the same callback; injected keyboard events can be consumed by the editor.
                    var start = m.thief.transform.position;
                    yield return .6f;
                    Require(m.State == ChapterThreeArmsMission.Stage.GatlingChase && Vector3.Distance(start, m.thief.transform.position) > .5f,
                        $"Chase repetition {attempt}: starts immediately while skip is held; state={m.State}, moved={Vector3.Distance(start, m.thief.transform.position)}, stopped={m.thiefAgent.isStopped}, path={m.thiefAgent.pathStatus}, hasPath={m.thiefAgent.hasPath}, velocity={m.thiefAgent.velocity}, time={Time.timeScale}");
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                    yield return .2f;
                    var offset = attempt % 2 == 0 ? m.thief.transform.forward : m.thief.transform.right;
                    StandNear(p, m.thief.transform.position + offset * 1.3f, Vector3.zero);
                    Require(m.TryCatchThief(), $"Chase repetition {attempt}: front/side interception succeeds");
                    yield return 1f;
                    m.Skip();
                    var escapeStart = m.thief.transform.position;
                    yield return .7f;
                    Require(m.State == ChapterThreeArmsMission.Stage.GatlingCargoReady && Vector3.Distance(escapeStart, m.thief.transform.position) > .5f,
                        $"Chase repetition {attempt}: thief leaves immediately after parcel drop dialogue");
                }
                DeveloperCheats.SetInvincible(previousInvincibility);
                Debug.Log("YUN_CHASE_REGRESSION_PASS");
                yield break;
            }
            Time.timeScale = 0; yield return .2f; var pausedPosition = m.thief.transform.position; yield return .5f;
            Require(Vector3.Distance(pausedPosition, m.thief.transform.position) < .02f && m.State == ChapterThreeArmsMission.Stage.GatlingChase, "Pause stops thief movement and chase progression");
            Time.timeScale = 1;
            int furthest = 0;
            for (int i = 0; i < 200 && m.State == ChapterThreeArmsMission.Stage.GatlingChase; i++)
            {
                // Follow the actual moving agent; never teleport it past a route segment.
                var behind = m.thief.transform.position - m.thief.transform.forward * 5;
                if (NavMesh.SamplePosition(behind, out var follow, 2f, NavMesh.AllAreas)) StandNear(p, follow.position, Vector3.zero);
                furthest = Mathf.Max(furthest, m.ChaseWaypoint);
                if (i == 10) ScreenCapture.CaptureScreenshot(Path.Combine(BackupRoot, "chase-running.png"));
                yield return .4f;
            }
            Require(furthest >= m.chaseRoute.Length - 1 && m.State == ChapterThreeArmsMission.Stage.GatlingRetry, $"Thief traverses the full saved route and escaping triggers retry: furthest={furthest}, state={m.State}, position={m.thief.transform.position}, remaining={m.thiefAgent.remainingDistance}, path={m.thiefAgent.pathStatus}, down={p.IsDown}");
            yield return .4f; m.Skip(); yield return .4f;
            Require(Vector3.Distance(p.transform.position, m.chaseRestart.position) < 2 && m.State == ChapterThreeArmsMission.Stage.GatlingArrived, $"Retry returns to chase start without repeating delivery travel: {m.State}, distance={Vector3.Distance(p.transform.position, m.chaseRestart.position)}, down={p.IsDown}, screen={m.CurrentScreen}");
            m.Skip(); yield return .5f;
            StandNear(p, m.thief.transform.position - m.thief.transform.forward * 1.4f, Vector3.zero);
            Require(m.TryCatchThief(), "Nearby unobstructed thief can be caught"); yield return 1f;
            Require(m.State == ChapterThreeArmsMission.Stage.GatlingCargoReady && m.gatlingCargo.GetComponent<Collider>().enabled, "Catch drops a recoverable parcel");
            m.Skip(); yield return .4f;
            StandNear(p, m.gatlingCargo.transform.position, new Vector3(1, .1f, 0));
            UseWorldTarget(p, m.gatlingCargo); yield return .5f;
            Require(m.State == ChapterThreeArmsMission.Stage.GatlingReturn && navigation.SelectedPlace == m.gatlingMerchant, "Recovered parcel enables merchant return guidance");
            if (SessionState.GetBool("Yun.Arms.ChaseRoute", false))
            {
                SessionState.SetBool("Yun.Arms.ChaseRoute", false);
                DeveloperCheats.SetInvincible(previousInvincibility);
                Debug.Log("YUN_CHASE_ROUTE_PASS");
                yield break;
            }
            StandNear(p, m.transform.parent.TransformPoint(new Vector3(.5f, .1f, -1.9f)), Vector3.zero);
            UseWorldTarget(p, m); yield return 1.2f; m.Skip(); yield return .5f;
            Require(m.GatlingOwned && !m.gatlingCargoRoot.activeSelf && !m.ModalOpen, "Handover completes the draft and records the gatling reward");
            m.ChoosePistol(); m.ChooseGatling(); yield return .2f;
            Require(m.State == ChapterThreeArmsMission.Stage.GatlingComplete, "Completed reward cannot be claimed by stale selection callbacks");
            ChapterThreeArmsMission.PrepareChapterRestart(); yield return .3f;
            Require(m.State == ChapterThreeArmsMission.Stage.Meet, "Chapter restart resets gatling travel");
            DeveloperCheats.SetInvincible(previousInvincibility);
            Debug.Log("YUN_GATLING_MISSION_PASS");
        }
        static IEnumerator CheatChecks()
        {
            var cheat = DeveloperCheats.Current;
            Require(cheat, "Existing developer menu is available");
            FocusPlayer(UnityEngine.Object.FindFirstObjectByType<PlayerCombat>());
            yield return .5f;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.LeftShift, UnityEngine.InputSystem.Key.F12));
            yield return .3f;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState()); yield return .3f;
            Require(cheat.IsOpen && Time.timeScale == 0, "Ctrl Shift F12 opens the existing paused cheat menu");
            ScreenCapture.CaptureScreenshot(Path.Combine(BackupRoot, "chapter3-cheat-menu.png")); yield return .7f;
            // Establish old chapter-three progress to verify this is a restart, not only scene travel.
            typeof(ChapterThreeArmsMission).GetField("progress", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, ChapterThreeArmsMission.Stage.Complete);
            typeof(ChapterThreeArmsMission).GetField("granted", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, true);
            typeof(ChapterThreeArmsMission).GetField("credit", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, 25000);
            DeveloperCheats.SetInvincible(true);
            // Invoke the same dispatch used by the mouse button, independently of desktop focus.
            typeof(DeveloperCheats).GetMethod("Activate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(cheat, new object[] { 7 });
            yield return 5f;
            for(int i=0;i<120 && SceneManager.GetActiveScene().name!="YamajakiChapter";i++)yield return .3f;
            yield return 1f;
            Require(SceneManager.GetActiveScene().name == "YamajakiChapter", "Defense cheat loads finale scene");
            var siege=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            Require(siege && siege.State==ChapterThreeSiege.Phase.Weapon,"Cheat prepares stored weapon checkpoint");
            Require(siege.entranceBlocker.enabled && siege.additionalShutters.All(s=>s.blocker.enabled) && !siege.BattleCoverVisible,"Shutters closed and combat not started");
            Require(siege.player.View.enabled && siege.player.GetComponent<PlayerMove>().isControllable && !siege.dialogueRoot.activeSelf,"Gameplay camera and controls restored");
            Require(!cheat.IsOpen && Time.timeScale == 1 && !GameModeSession.IsChallenge && !DeveloperCheats.Invincible, "Menu, pause, challenge mode and invincibility are reset");
            ScreenCapture.CaptureScreenshot("Logs/defense-cheat-checkpoint.png");yield return .3f;
            Debug.Log("CHEAT_POSITION player="+siege.player.transform.position+" view="+siege.player.View.transform.position+" forward="+siege.player.View.transform.forward+" target="+siege.weaponPoint.position+" canAct="+siege.player.CanAct+" cameraLocal="+siege.player.View.transform.localEulerAngles);
            var aim=siege.weaponPoint.position-siege.player.View.transform.position;
            if(Physics.Raycast(siege.player.View.transform.position,aim.normalized,out var blocker,aim.magnitude,~0,QueryTriggerInteraction.Ignore))Debug.Log("CHEAT_BLOCKER "+blocker.collider.name+" at "+blocker.point);
            siege.InteractCurrent();yield return 1f;
            Require(siege.State==ChapterThreeSiege.Phase.Call,"Weapon interaction enters phone sequence");
            ((StoryCutscene.LineSkip)typeof(ChapterThreeSiege).GetField("skip",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(siege)).Skipping=true;
            for(int i=0;i<100 && siege.State!=ChapterThreeSiege.Phase.Defending;i++)yield return .2f;
            Require(siege.State==ChapterThreeSiege.Phase.Defending && siege.ActiveAttackers==3,"Checkpoint reaches actual defense battle");
            var source=UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).FirstOrDefault(s=>s.clip && s.clip.name=="ShopDefenseSuspense" && s.isPlaying);
            Require(source && source.loop,"Uploaded music plays and loops in defense");
            typeof(ChapterThreeArmsMission).GetField("purchasedWeapon",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,WeaponKind.Gatling);
            cheat.Open(); Require(cheat.StartChapterThreeDefense(), "Checkpoint restart works during battle");
            Require(!cheat.StartChapterThreeDefense(), "Double activation cannot load the scene twice");
            yield return 5f;
            for(int i=0;i<120 && (!UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>() || UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>().State!=ChapterThreeSiege.Phase.Weapon);i++)yield return .3f;
            siege=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            Require(siege.State==ChapterThreeSiege.Phase.Weapon && siege.gatlingDisplay.activeSelf && !siege.pistolDisplay.activeSelf,"Restart preserves purchased gatling choice and resets fight");
            Debug.Log("YUN_CHAPTER3_CHEAT_PASS");
        }
        static void TickChecks()
        {
            if (EditorApplication.timeSinceStartup < nextCheck || Time.frameCount < nextFrame) return;
            try
            {
                if (EditorApplication.timeSinceStartup - startedCheck > 180) throw new TimeoutException("Pistol smoke test timeout.");
                if (checks.MoveNext()) { nextCheck = EditorApplication.timeSinceStartup + (checks.Current is float seconds ? seconds : .3f); nextFrame = Time.frameCount + 2; return; }
                Debug.Log("YUN_ARMS_PLAY_PASS"); SessionState.SetInt("Yun.Arms.Result", 0);
            }
            catch (Exception ex) { Debug.LogException(ex); Debug.LogError("YUN_ARMS_PLAY_FAIL"); }
            EditorApplication.update -= TickChecks; EditorApplication.ExitPlaymode();
        }
        static void Require(bool condition, string description)
        { if (!condition) throw new InvalidOperationException(description); Debug.Log("YUN_ARMS_CHECK: " + description); }
        static void FocusPlayer(PlayerCombat p)
        {
            var gameView = EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView"));
            if (EditorWindow.focusedWindow != gameView) gameView.Focus();
            if (StoryPhoneInbox.Current) StoryPhoneInbox.Current.AutoOpenEnabled = false;
            UnityEngine.Object.FindFirstObjectByType<PhoneController>()?.ClosePhone();
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            Debug.Log($"YUN_ARMS_PLAYER: enabled={p.isActiveAndEnabled} bike={p.RiddenBike} hit={p.CanReceiveHit} down={p.IsDown} physical={(p.avatar && p.avatar.IsPhysical)} time={Time.timeScale} cursor={Cursor.lockState} controllable={p.GetComponent<PlayerMove>().isControllable}");
        }
        static void UseWorldTarget(PlayerCombat p, Component target)
        {
            FocusPlayer(p);
            var position = target is ChapterThreeArmsMission ? target.transform.position + Vector3.up * 1.5f : target.GetComponent<Collider>().bounds.center;
            var horizontal = position - p.transform.position; horizontal.y = 0; p.transform.rotation = Quaternion.LookRotation(horizontal);
            p.View.transform.LookAt(position); p.GetComponentInChildren<CameraMove>()?.SyncViewFromTransform(); Physics.SyncTransforms();
            var interaction = p.GetComponent<PlayerInteraction>();
            bool hit = Physics.Raycast(p.View.transform.position, p.View.transform.forward, out var result, interaction.InteractionDistance, interaction.InteractionLayers);
            Require(hit && result.collider.GetComponentInParent<IInteractable>() == (IInteractable)target, "Saved collider is reachable by player ray: " + target.name);
            typeof(PlayerInteraction).GetMethod("TryInteract", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(interaction, null);
        }
        static void StandNear(PlayerCombat p, Vector3 target, Vector3 offset)
        {
            var cc = p.GetComponent<CharacterController>();
            float footOffset = p.transform.position.y - p.transform.TransformPoint(cc.center - Vector3.up * cc.height * .5f).y;
            cc.enabled = false;
            p.transform.position = target + offset + Vector3.up * footOffset; cc.enabled = true; FocusPlayer(p);
        }
        static IEnumerator PlayChecks()
        {
            var m = UnityEngine.Object.FindObjectsByType<ChapterThreeArmsMission>(FindObjectsSortMode.None).Single(v => !v.handoffOnly);
            var p = UnityEngine.Object.FindFirstObjectByType<PlayerCombat>();
            var inventory = p.GetComponent<ToppingInventory>();
            Require(!m.Available && m.legacyMerchant.enabled, "Original shop is preserved before chapter three");
            m.enableStandaloneTest = true;
            StandNear(p, m.transform.parent.TransformPoint(new Vector3(.5f, .1f, -1.9f)), Vector3.zero);
            UseWorldTarget(p, m); yield return .4f;
            Require(m.CurrentScreen == ChapterThreeArmsMission.ScreenKind.Dialogue && !m.shade.activeSelf && !m.dialoguePanel.GetComponent<Image>() && !m.nextButton && !m.skipButton, "Dialogue uses plain white subtitles with no panel or buttons");
            Require(m.subtitle.font.name.Contains("NanumGothic") && m.subtitle.fontSize == 34 && Mathf.Approximately(m.subtitle.lineSpacing, 1.15f), "Subtitle uses saved story typography");
            Require(m.subtitle.rectTransform.anchorMin == new Vector2(.1f, .09f) && m.subtitle.rectTransform.anchorMax == new Vector2(.9f, .19f) && m.dialoguePanel.GetComponent<CanvasScaler>().referenceResolution == new Vector2(1920, 1080), "Subtitle uses saved story layout and resolution");
            Require(m.dialoguePanel.GetComponentsInChildren<Image>().Count(v => v.color == Color.black && !v.raycastTarget) == 2, "Dialogue displays two non-interactive letterbox bars");
            Require(m.boxes.Select(v => v.markEuler).Distinct().Count() == 6 && m.boxes.Select(v => v.markPosition).Distinct().Count() == 12, "Twelve saved markings vary across all six box faces");
            ScreenCapture.CaptureScreenshot(Path.Combine(BackupRoot, "puzzle-subtitles.png")); yield return .8f;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var firstLine = m.subtitle.text;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.F)); yield return .3f;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState()); yield return .3f;
            Require(m.subtitle.text != firstLine, "F advances dialogue");
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Space)); yield return .3f;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState()); yield return .3f;
            Require(m.CurrentScreen == ChapterThreeArmsMission.ScreenKind.Candidates && !m.dialoguePanel.activeSelf, "Space skips dialogue and retains its required mission transition");
            m.ChoosePistol(); yield return .3f; m.Skip(); yield return .5f;
            Require(m.boxes.Length == 12 && m.FragmentCount == 0 && !m.InvoiceAssembled, "Twelve boxes start with no invoice knowledge");
            StandNear(p, m.transform.parent.TransformPoint(new Vector3(-1.6f, .1f, -6.2f)), Vector3.zero);
            var look = m.boxes[4].transform.position;
            var horizontal = look - p.transform.position; horizontal.y = 0; p.transform.rotation = Quaternion.LookRotation(horizontal);
            p.View.transform.LookAt(look); p.GetComponentInChildren<CameraMove>()?.SyncViewFromTransform();
            ScreenCapture.CaptureScreenshot(Path.Combine(BackupRoot, "puzzle-boxes-world.png")); yield return .8f;
            FocusPlayer(p); m.slip.Interact(inventory); yield return .3f;
            Require(!m.InvoiceAssembled && m.State == ChapterThreeArmsMission.Stage.ReadSlip, "Counter cannot reveal the full code before all fragments");
            m.Skip(); yield return .5f;
            foreach (int index in new[] { 0, 1, 6, 10 })
            {
                StandNear(p, m.boxes[index].transform.position, m.transform.parent.TransformVector(new Vector3(.55f, .08f, -.55f)));
                UseWorldTarget(p, m.boxes[index]); yield return 1.4f;
                Require(m.CurrentScreen == ChapterThreeArmsMission.ScreenKind.Dialogue, "Shaking a box ends in a search result");
                m.Skip(); yield return .5f;
                if (index == 1)
                {
                    FocusPlayer(p); m.boxes[index].Interact(inventory); yield return .3f;
                    Require(m.FragmentCount == 1, "Rechecking a box cannot duplicate its fragment");
                    m.Skip(); yield return .5f;
                }
            }
            Require(m.FragmentCount == 3 && m.CurrentScreen == ChapterThreeArmsMission.ScreenKind.Slip && !m.InvoiceAssembled, "Three fragments unlock manual assembly, not automatic completion");
            m.PlaceFragment(0); m.PlaceFragment(1); m.PlaceFragment(2);
            Require(!m.InvoiceAssembled, "Wrong piece order is rejected without losing pieces");
            m.ClearAssembly(); m.PlaceFragment(2); m.PlaceFragment(0); m.PlaceFragment(1);
            Require(m.InvoiceAssembled && m.State == ChapterThreeArmsMission.Stage.Compare, "Correct assembly unlocks box comparison");
            ScreenCapture.CaptureScreenshot(Path.Combine(BackupRoot, "puzzle-invoice.png")); yield return .8f;
            m.Close(); yield return .5f;
            StandNear(p, m.boxes[0].transform.position, m.transform.parent.TransformVector(new Vector3(.55f, .08f, -.55f)));
            UseWorldTarget(p, m.boxes[0]); yield return .3f;
            Require(m.previewCode.transform.localPosition == m.boxes[0].markPosition, "Inspection uses the selected box's saved marking position");
            var rotation = m.previewPivot.rotation; m.RotateInspection(new Vector2(1, 1));
            Require(Quaternion.Angle(rotation, m.previewPivot.rotation) > .01f && m.previewStage.activeSelf, "Inspection rotates the saved rendered box");
            Require(m.previewCode.GetComponent<Renderer>().sharedMaterial.shader.name == "DeliveryService/Yun/FadedBoxText", "Faded label uses depth-tested one-sided text");
            ScreenCapture.CaptureScreenshot(Path.Combine(BackupRoot, "puzzle-box-front.png")); yield return .8f;
            m.previewPivot.localRotation = Quaternion.Euler(12, 190, 0);
            ScreenCapture.CaptureScreenshot(Path.Combine(BackupRoot, "puzzle-box-inspection.png")); yield return .8f;
            m.takeButton.onClick.Invoke(); yield return .5f;
            Require(m.State == ChapterThreeArmsMission.Stage.Carry, "Left click selects even an incorrect box for physical handover");
            StandNear(p, m.transform.parent.TransformPoint(new Vector3(.5f, .1f, -1.9f)), Vector3.zero);
            UseWorldTarget(p, m); yield return 1.2f;
            Require(m.State == ChapterThreeArmsMission.Stage.Compare && m.MissionCredit == 0 && m.InvoiceAssembled, "Merchant rejects wrong box and preserves assembled invoice for retry");
            m.Skip(); yield return .5f;
            StandNear(p, m.boxes[4].transform.position, m.transform.parent.TransformVector(new Vector3(.55f, .08f, -.55f)));
            UseWorldTarget(p, m.boxes[4]); yield return .4f; m.takeButton.onClick.Invoke(); yield return .5f;
            StandNear(p, m.transform.parent.TransformPoint(new Vector3(.5f, .1f, -1.9f)), Vector3.zero);
            UseWorldTarget(p, m); yield return 1.2f;
            Require(m.State == ChapterThreeArmsMission.Stage.Purchase && m.MissionCredit == m.pistolPrice, "Only the matching box earns payment");
            m.Skip(); yield return .4f; m.buyButton.onClick.Invoke(); yield return .4f; m.Skip(); yield return .5f;
            Require(m.State == ChapterThreeArmsMission.Stage.Complete && !m.ModalOpen && p.GetComponent<PlayerInteraction>().enabled, "Correct delivery and purchase finish the mission and restore control");
            ChapterThreeArmsMission.PrepareChapterRestart();
            Require(m.FragmentCount == 0 && !m.InvoiceAssembled, "Chapter restart clears fragment and assembly progress");
            Debug.Log("YUN_INVOICE_PUZZLE_PASS");
        }
        public static void RunBatch()
        {
            try { Install(); Debug.Log("YUN_ARMS_SETUP_PASS"); EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }

        [MenuItem("Tools/Yun/Chapter 3/Install pistol mission in saved scenes")]
        public static void Install()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            Directory.CreateDirectory(BackupRoot);
            string backup = Path.Combine(BackupRoot, "backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(backup);
            // Include current unsaved content in the backup before opening either scene.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.isLoaded && open.isDirty && !EditorSceneManager.SaveScene(open, Path.Combine(backup, open.name + "-unsaved.unity"), true))
                    throw new IOException("Could not back up unsaved scene.");
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (string name in new[] { "JJinCity", "NewHarborCity" })
                File.Copy("Assets/Scenes/" + name + ".unity", Path.Combine(backup, name + ".unity"));
            font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BMJUA_ttf.ttf");
            if (!font) throw new InvalidOperationException("Jua font missing.");
            Directory.CreateDirectory(Art); AssetDatabase.Refresh();
            InstallCity();
            InstallHandoff();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");
            File.WriteAllText(Path.Combine(BackupRoot, "setup.txt"), "Saved JJinCity pistol mission and NewHarborCity handoff.\nBackup: " + backup);
        }
        static void InstallHandoff()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/NewHarborCity.unity");
            var intro = UnityEngine.Object.FindObjectsByType<MissionManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            var previous = intro.deliveryCutscene.lines;
            var brokerCamera = previous.First(v => v.cameraPoint && v.text.StartsWith("실장:")).cameraPoint;
            var playerCamera = previous.First(v => v.cameraPoint && !v.text.StartsWith("실장:")).cameraPoint;
            string[] brokerDialogue = {
                "플레이어: 실장?? 살아있던거냐",
                "실장: 어 조직에서 겨우 도망쳐서 아직도 도피 생활중이야 그러던중 너네가 탈옥했다는 뉴스를 보고 놀랐잖아",
                "플레이어: 좀 많은 일이 있었지 그래도 지금은 범죄생활 청산하고 민기랑 새 신원으로 큰 매장을 운영중이야",
                "실장: 알고있어 너네가 어디로간지 찾느라 엄청 힘들었어",
                "플레이어: 왜? 우린 범죄 관련해선 손 땠어 더이상 안해",
                "실장: 그런게 아니야 지금 너네가 위험하단걸 경고하러 왔어",
                "실장: 야마자키파와 박진웅이 엮어져있는 돈을 썼잖아",
                "실장: 지금 야마자키파와 박진웅 두 조직이 너네를 찾겠다고 혈안이 되어있어",
                "실장: 새로운 신분에 지역도 이동했으니 시간이 걸리겠지만 언젠가 들킬거야!",
                "플레이어: ...우린 평범하게 살 수 없는건가",
                "실장: 최소한 대비라도 해놔 내가 잘 알고있는 무기상이 있어 연결해줄게",
                "플레이어: ...알겠어 고마워"
            };
            intro.deliveryCutscene.lines = brokerDialogue.Select(text => new MissionManager.CutsceneLine { text = text, cameraPoint = text.StartsWith("실장:") ? brokerCamera : playerCamera }).ToArray();
            EditorUtility.SetDirty(intro);
            var go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Yun Chapter 3 Arms Handoff") ?? new GameObject("Yun Chapter 3 Arms Handoff");
            var relay = go.GetComponent<ChapterThreeArmsMission>() ?? go.AddComponent<ChapterThreeArmsMission>();
            relay.handoffOnly = true; relay.introduction = intro; relay.enableStandaloneTest = false;
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
        static void InstallCity()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");
            var merchant = UnityEngine.Object.FindObjectsByType<WeaponMerchant>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            var mission = merchant.GetComponent<ChapterThreeArmsMission>() ?? merchant.gameObject.AddComponent<ChapterThreeArmsMission>();
            mission.handoffOnly = false; mission.enableStandaloneTest = false; mission.legacyMerchant = merchant;
            // PlayerInteraction uses the first IInteractable. Non-chapter-three calls are forwarded to the original shop.
            while (merchant.GetComponents<MonoBehaviour>().OfType<IInteractable>().First() != mission)
                if (!UnityEditorInternal.ComponentUtility.MoveComponentUp(mission)) throw new InvalidOperationException("Could not order merchant interaction.");
            var parent = merchant.transform.parent;
            var counter = parent.Find("Countertop");
            if (!counter) throw new InvalidOperationException("Saved weapon shop countertop not found.");
            var oldProps = parent.Find("Yun Changed Invoice Props"); if (oldProps) UnityEngine.Object.DestroyImmediate(oldProps.gameObject);
            var props = new GameObject("Yun Changed Invoice Props"); props.transform.SetParent(parent, false); mission.props = props;
            float top = counter.localPosition.y + counter.localScale.y * .5f;
            mission.slip = Prop(props.transform, mission, "입고 전표", "", "Assets/Synty/PolygonGeneric/Prefabs/Props/SM_Gen_Prop_Papers_01.prefab", new Vector3(.75f, top + .015f, -.45f), new Vector3(.38f, .025f, .28f));
            string[] codes = { "DS-318-8", "DS-381-B", "DS-318-P", "DS-813-B", "DS-318-B", "D5-318-B", "DS-313-B", "DS-318-R", "DS-319-B", "DS-388-B", "DS-318-D", "D8-318-B" };
            mission.boxes = new ChapterThreeArmsPoint[codes.Length];
            for (int i = 0; i < codes.Length; i++)
            {
                var box = Prop(props.transform, mission, "배송 상자 " + (i + 1), codes[i], "Assets/Synty/PolygonGeneric/Prefabs/Props/SM_Gen_Prop_Cardboard_Box_01.prefab", new Vector3(-3.2f + (i % 3) * .8f, .08f, -2.35f - (i / 3) * .8f), new Vector3(.48f, .34f, .44f));
                box.fragment = i == 1 ? 0 : i == 6 ? 1 : i == 10 ? 2 : -1;
                box.transform.localRotation = Quaternion.Euler(0, (i * 37) % 65 - 32, 0);
                box.transform.Find("Label").GetComponent<TextMesh>().text = "배송 상자";
                box.transform.Find("Label").gameObject.SetActive(false);
                mission.boxes[i] = box;
            }
            mission.briefing = new[] { "무기상: 입고 전표가 찢어져서 상자들 사이로 흩어졌어. 옆에 있는 상자를 하나씩 흔들어 봐.", "플레이어: 조각부터 찾으라는 거지?", "무기상: 세 조각이야. 다 찾으면 카운터에서 이어 붙여. 상자 표식도 지워져서 돌려 가며 봐야 할 거야.", "플레이어: 이런 건 우리 가게서도 맨날 하는데.", "무기상: 그럼 오늘은 틀리지 마." };
            mission.wrongBox = new[] { "무기상: 이 상자가 아니야. 돌려줄 테니 다시 확인해.", "직원: 앞번호는 같아요. 끝에 거 보세요." };
            var rest = new GameObject("Handover rest"); rest.transform.SetParent(props.transform, false); rest.transform.localPosition = new Vector3(.25f, top, -.2f); mission.handoverRest = rest.transform;
            props.SetActive(false);
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "Yun Chapter 3 Arms Canvas")) UnityEngine.Object.DestroyImmediate(old);
            BuildUI(mission);
            BuildPreview(mission);
            BuildGatlingDestination(mission);
            foreach (var player in UnityEngine.Object.FindObjectsByType<PlayerCombat>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!player.GetComponent<PlayerWeapon>()) throw new InvalidOperationException("Existing PlayerWeapon required; no teammate rig changed.");
            EditorUtility.SetDirty(mission);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log("Arms mission merchant world position: " + merchant.transform.position + "; props top: " + top);
        }
        static ChapterThreeArmsPoint Prop(Transform parent, ChapterThreeArmsMission mission, string name, string code, string path, Vector3 position, Vector3 size)
        {
            var root = new GameObject(name); root.layer = 13; root.transform.SetParent(parent, false); root.transform.localPosition = position;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new InvalidOperationException("Missing prop: " + path);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab); visual.transform.SetParent(root.transform, false);
            var renders = visual.GetComponentsInChildren<Renderer>();
            var bounds = renders[0].bounds; foreach (var r in renders) bounds.Encapsulate(r.bounds);
            visual.transform.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
            bounds = renders[0].bounds; foreach (var r in renders) bounds.Encapsulate(r.bounds);
            visual.transform.position += root.transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            foreach (var c in visual.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            foreach (var t in visual.GetComponentsInChildren<Transform>()) t.gameObject.layer = 13;
            var collider = root.AddComponent<BoxCollider>(); collider.center = new Vector3(0, size.y / 2, 0); collider.size = new Vector3(size.x, Mathf.Max(.045f, size.y), size.z);
            var point = root.AddComponent<ChapterThreeArmsPoint>(); point.mission = mission; point.code = code;
            var label = new GameObject("Label", typeof(TextMesh)); label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0, size.y * .6f, -size.z * .5f - .006f);
            var tm = label.GetComponent<TextMesh>(); tm.text = string.IsNullOrEmpty(code) ? "입고 전표" : code; tm.font = font; tm.fontSize = 48; tm.characterSize = .027f; tm.anchor = TextAnchor.MiddleCenter; tm.color = Color.white;
            label.GetComponent<Renderer>().sharedMaterial = font.material;
            return point;
        }
        static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 pos)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.sizeDelta = size; r.anchoredPosition = pos; return r;
        }
        static GameObject Panel(string name, Transform parent, Vector2 size, Vector2 pos, Color color)
        {
            var r = Rect(name, parent, size, pos); var image = r.gameObject.AddComponent<Image>(); image.color = color; return r.gameObject;
        }
        static Text Label(string name, Transform parent, string text, Vector2 size, Vector2 pos, int fontSize = 25, Color? color = null)
        {
            var r = Rect(name, parent, size, pos); var t = r.gameObject.AddComponent<Text>(); t.text = text; t.font = font; t.fontSize = fontSize; t.color = color ?? Cream; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }
        static Button Button(string name, Transform parent, string text, Vector2 size, Vector2 pos, Color? color = null)
        {
            var p = Panel(name, parent, size, pos, color ?? Teal); var b = p.AddComponent<Button>(); b.targetGraphic = p.GetComponent<Image>();
            var colors = b.colors; colors.highlightedColor = new Color(.8f, 1, 1); colors.pressedColor = new Color(.6f, .8f, .8f); b.colors = colors;
            Label("Label", p.transform, text, size - new Vector2(12, 4), Vector2.zero, 24); return b;
        }
        static void BuildUI(ChapterThreeArmsMission m)
        {
            var canvasGo = new GameObject("Yun Chapter 3 Arms Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 160;
            var scaler = canvasGo.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = .5f;
            m.objectivePanel = Panel("Mission status", canvasGo.transform, new Vector2(510, 98), new Vector2(-365, 287), new Color(.035f, .065f, .09f, .92f));
            Label("Chapter", m.objectivePanel.transform, "대비 / 무기상 의뢰", new Vector2(470, 25), new Vector2(0, 27), 18, new Color(1, .58f, .25f)).alignment = TextAnchor.MiddleLeft;
            m.objective = Label("Objective", m.objectivePanel.transform, "무기상과 이야기하기", new Vector2(470, 50), new Vector2(0, -13), 22);
            m.objective.alignment = TextAnchor.MiddleLeft; m.objectivePanel.SetActive(false);
            m.prompt = Label("Interaction hint", canvasGo.transform, "", new Vector2(650, 45), new Vector2(0, -265), 24);
            m.ui = Rect("Modal", canvasGo.transform, new Vector2(1280, 720), Vector2.zero).gameObject;
            m.shade = Panel("Dim", m.ui.transform, new Vector2(6000, 4000), Vector2.zero, new Color(0, 0, 0, .55f));
            BuildStorySubtitle(m);
            m.nextButton = null; m.skipButton = null;
            m.candidatesPanel = Panel("Weapon candidates", m.ui.transform, new Vector2(1080, 580), Vector2.zero, Navy);
            Label("Title", m.candidatesPanel.transform, "골목 무기점 · 의뢰 선택", new Vector2(900, 60), new Vector2(0, 235), 36);
            var titles = new[] { "권총", "게틀링건", "기관단총" }; var requests = new[] { "바뀐 전표", "반송된 상자", "거래는 취소야 · 준비 중" };
            var buttons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                var card = Panel(titles[i], m.candidatesPanel.transform, new Vector2(310, 330), new Vector2((i - 1) * 335, 0), new Color(.1f, .17f, .23f));
                var icon = Rect("Placeholder image", card.transform, new Vector2(240, 115), new Vector2(0, 85)).gameObject.AddComponent<Image>(); icon.sprite = Icon(i); icon.preserveAspect = true; icon.raycastTarget = false;
                Label("Name", card.transform, titles[i], new Vector2(280, 45), new Vector2(0, 0), 32);
                Label("Request", card.transform, requests[i], new Vector2(290, 45), new Vector2(0, -48), 22);
                buttons[i] = Button("Select", card.transform, i < 2 ? "의뢰 시작" : "준비 중 · 확인", new Vector2(260, 52), new Vector2(0, -115), i < 2 ? Teal : new Color(.23f, .29f, .34f));
            }
            m.pistolButton = buttons[0]; m.gatlingButton = buttons[1]; m.smgButton = buttons[2];
            m.notice = Label("Notice", m.candidatesPanel.transform, "", new Vector2(990, 65), new Vector2(0, -225), 22);
            m.detailPanel = Panel("Invoice and box inspection", m.ui.transform, new Vector2(750, 470), Vector2.zero, Navy);
            m.detailTitle = Label("Title", m.detailPanel.transform, "", new Vector2(650, 55), new Vector2(0, 170), 35);
            m.detailBody = Label("Body", m.detailPanel.transform, "", new Vector2(650, 90), new Vector2(0, 85), 25);
            m.fragmentButtons = new Button[3];
            for (int i = 0; i < 3; i++) m.fragmentButtons[i] = Button("Fragment " + i, m.detailPanel.transform, m.fragmentTexts[i], new Vector2(180, 75), new Vector2((i - 1) * 210, 0), new Color(.42f, .35f, .22f));
            m.assemblyStatus = Label("Assembly result", m.detailPanel.transform, "", new Vector2(680, 60), new Vector2(0, -90), 23);
            m.clearAssemblyButton = Button("Reset pieces", m.detailPanel.transform, "다시 놓기", new Vector2(230, 45), new Vector2(0, -175));
            m.inspectionPanel = Rect("Rotate box inspection", m.ui.transform, new Vector2(1000, 620), Vector2.zero).gameObject;
            var viewport = Rect("Box image - left click to choose", m.inspectionPanel.transform, new Vector2(670, 460), new Vector2(0, 45));
            var raw = viewport.gameObject.AddComponent<RawImage>(); raw.color = Color.white;
            m.takeButton = viewport.gameObject.AddComponent<Button>(); m.takeButton.targetGraphic = raw;
            m.takeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            m.inspectionHint = Label("Inspection controls", m.inspectionPanel.transform, "", new Vector2(1000, 85), new Vector2(0, -245), 23);
            m.purchasePanel = Panel("Settlement", m.ui.transform, new Vector2(760, 510), Vector2.zero, Navy);
            m.purchaseSummary = Label("Summary", m.purchasePanel.transform, "", new Vector2(660, 335), new Vector2(0, 35), 28);
            m.buyButton = Button("Purchase", m.purchasePanel.transform, "의뢰 대금으로 권총 구매", new Vector2(500, 60), new Vector2(0, -180));
            m.closeButton = Button("Close", m.ui.transform, "닫기 · ESC", new Vector2(160, 45), new Vector2(535, 325), new Color(.16f, .22f, .28f));
            m.ui.SetActive(false);
        }
        static void BuildGatlingDestination(ChapterThreeArmsMission m)
        {
            var scene = m.gameObject.scene;
            var transforms = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var parking = transforms.FirstOrDefault(t => t.name == "Motorcycle parking");
            var entrance = transforms.FirstOrDefault(t => t.name == "West entrance 01");
            if (!parking || !entrance) throw new InvalidOperationException("Existing Seoan parking/delivery entrance missing; do not invent a world position.");
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Yun Gatling Delivery Destination");
            if (old) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject("Yun Gatling Delivery Destination");
            DeliveryService.Mok.Navigation.NavigationPlace Place(string name, Transform anchor, string id)
            {
                var go = new GameObject(name); go.transform.SetParent(root.transform, false); go.transform.position = anchor.position;
                var place = go.AddComponent<DeliveryService.Mok.Navigation.NavigationPlace>();
                place.placeId = id; place.displayName = name; place.mapAnchor = place.entrance = go.transform;
                place.kind = DeliveryService.Mok.Navigation.NavigationPlaceKind.Other;
                return place;
            }
            m.gatlingParking = Place("서안골목 입구 주차장", parking, "yun-gatling-parking");
            m.gatlingDestination = Place("반송 배송지 · 서안골목 01", entrance, "yun-gatling-delivery");
            m.gatlingMerchant = Place("무기상", m.transform, "yun-gatling-return");
            var cargo = new GameObject("Thief chase actors"); cargo.transform.SetParent(root.transform, false);
            m.gatlingCargoRoot = cargo;
            m.gatlingBlockers = Array.Empty<ChapterThreeArmsPoint>(); m.blockerStart = m.blockerEnd = Array.Empty<Vector3>();
            BuildThiefChase(m, root.transform, cargo.transform);
            cargo.SetActive(false);
            m.destinationMarker = Label("Gatling destination marker", m.objectivePanel.transform.parent, "", new Vector2(420, 40), Vector2.zero, 18, new Color(1, .97f, .9f));
            m.destinationMarker.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/NanumGothic-Regular.ttf");
            m.destinationMarker.raycastTarget = false;
            var diamondRect = Rect("Target diamond", m.destinationMarker.transform, new Vector2(22, 22), new Vector2(0, 36));
            var diamond = diamondRect.gameObject.AddComponent<StoryTargetDiamond>(); diamond.color = new Color(1, .43f, .05f); diamond.raycastTarget = false;
            m.destinationMarker.gameObject.SetActive(false);
        }
        static void BuildThiefChase(ChapterThreeArmsMission m, Transform root, Transform actors)
        {
            // The east edge and central market lane are open pedestrian corridors.
            Vector3 Snap(Vector3 position)
            {
                if (!NavMesh.SamplePosition(position, out var hit, 3f, NavMesh.AllAreas)) throw new InvalidOperationException("No walkable chase position: " + position);
                return hit.position;
            }
            Transform Anchor(string name, Vector3 position)
            {
                var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.position = Snap(position); return go.transform;
            }
            var points = new[] { new Vector3(-199, 0, -48), new Vector3(-199, 0, -5), new Vector3(-256, 0, -5), new Vector3(-256, 0, 5), new Vector3(-294, 0, -5) };
            m.chaseRoute = points.Select((p, i) => Anchor("Chase waypoint " + i, p)).ToArray();
            m.chaseRestart = Anchor("Chase retry start", new Vector3(-199, 0, -56));
            m.chaseRestart.rotation = Quaternion.LookRotation(m.chaseRoute[0].position - m.chaseRestart.position);
            m.gatlingDestination.transform.position = m.chaseRestart.position;
            float length = 0;
            for (int i = 1; i < m.chaseRoute.Length; i++)
            {
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(m.chaseRoute[i - 1].position, m.chaseRoute[i].position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) throw new InvalidOperationException("Disconnected chase segment " + i);
                for (int j = 1; j < path.corners.Length; j++) length += Vector3.Distance(path.corners[j - 1], path.corners[j]);
            }
            Debug.Log("YUN_CHASE_ROUTE_METRES: " + length);
            var thiefObject = new GameObject("Seoan cargo thief"); thiefObject.transform.SetParent(actors, false); thiefObject.transform.position = m.chaseRoute[0].position; thiefObject.layer = 13;
            m.thief = thiefObject.AddComponent<ChapterThreeArmsPoint>(); m.thief.mission = m; m.thief.code = "THIEF";
            var capsule = thiefObject.AddComponent<CapsuleCollider>(); capsule.center = Vector3.up * .9f; capsule.height = 1.8f; capsule.radius = .3f;
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Characters/Character_BusinessMan_Shirt.prefab"));
            visual.transform.SetParent(thiefObject.transform, false);
            foreach (var c in visual.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            foreach (var t in visual.GetComponentsInChildren<Transform>()) t.gameObject.layer = 13;
            var animator = visual.GetComponentInChildren<Animator>();
            if (!animator || !animator.avatar || !animator.avatar.isHuman) throw new InvalidOperationException("Thief needs an existing humanoid rig.");
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Scripts/Mok/Art/Robber/Robber.controller"); animator.applyRootMotion = false;
            m.thiefActor = thiefObject.AddComponent<AftermathActor>(); m.thiefActor.animator = animator;
            var mount = new GameObject("Carried parcel mount").transform; mount.SetParent(thiefObject.transform, false); mount.localPosition = new Vector3(0, 1.05f, .4f); m.thiefCarry = mount;
            Transform Contact(string name, float side) { var t = new GameObject(name).transform; t.SetParent(mount, false); t.localPosition = new Vector3(side, .08f, 0); return t; }
            m.thiefActor.leftContact = Contact("Left parcel grip", -.22f); m.thiefActor.rightContact = Contact("Right parcel grip", .22f); m.thiefActor.reach = 1;
            m.thiefAgent = thiefObject.AddComponent<NavMeshAgent>(); m.thiefAgent.radius = .32f; m.thiefAgent.height = 1.8f; m.thiefAgent.speed = m.thiefSpeed; m.thiefAgent.acceleration = 16; m.thiefAgent.angularSpeed = 540; m.thiefAgent.stoppingDistance = .2f;
            m.gatlingCargo = Prop(actors, m, "Stolen return parcel", "RETURN", "Assets/Synty/PolygonGeneric/Prefabs/Props/SM_Gen_Prop_Cardboard_Box_01.prefab", mount.position, new Vector3(.45f, .3f, .35f));
            m.gatlingCargo.transform.Find("Label").gameObject.SetActive(false);
            var camera = new GameObject("Chase introduction camera", typeof(Camera)); camera.transform.SetParent(root, false);
            camera.transform.position = m.chaseRoute[0].position + new Vector3(2.2f, 1.7f, 3.2f); camera.transform.LookAt(m.chaseRoute[0].position + Vector3.up * 1.1f);
            m.chaseCamera = camera.GetComponent<Camera>(); m.chaseCamera.depth = 100; m.chaseCamera.fieldOfView = 55; m.chaseCamera.enabled = false;
        }
        static void BuildStorySubtitle(ChapterThreeArmsMission m)
        {
            // Copy the actual saved story subtitle, including its resolution and anchors.
            // This runs only in the editor; no dialogue UI is generated during Play.
            var destination = m.gameObject.scene;
            var old = destination.GetRootGameObjects().FirstOrDefault(g => g.name == "Yun Chapter 3 Dialogue Canvas");
            if (old) UnityEngine.Object.DestroyImmediate(old);
            var sourceScene = EditorSceneManager.OpenScene("Assets/Scenes/NewHarborCity.unity", OpenSceneMode.Additive);
            try
            {
                var source = sourceScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MissionManager>(true)).Single().deliveryCutscene.dialogueText;
                var sourceCanvas = source.GetComponentInParent<Canvas>(true);
                var go = new GameObject("Yun Chapter 3 Dialogue Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(go, destination);
                EditorUtility.CopySerialized(sourceCanvas, go.GetComponent<Canvas>());
                EditorUtility.CopySerialized(sourceCanvas.GetComponent<CanvasScaler>(), go.GetComponent<CanvasScaler>());
                go.GetComponent<Canvas>().sortingOrder = 161;
                foreach (bool top in new[] { true, false })
                {
                    var bar = new GameObject(top ? "Top letterbox" : "Bottom letterbox", typeof(RectTransform), typeof(Image));
                    bar.transform.SetParent(go.transform, false);
                    var rect = (RectTransform)bar.transform;
                    rect.anchorMin = new Vector2(0, top ? .92f : 0);
                    rect.anchorMax = new Vector2(1, top ? 1 : .08f);
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    var image = bar.GetComponent<Image>(); image.color = Color.black; image.raycastTarget = false;
                }
                m.subtitle = UnityEngine.Object.Instantiate(source, go.transform, false);
                m.subtitle.name = "Subtitle";
                m.subtitle.text = "";
                m.subtitle.gameObject.SetActive(true);
                var controls = Label("Dialogue controls", go.transform, "F [다음 대사] / Space [건너뛰기]", new Vector2(620, 50), Vector2.zero, 24, new Color(.86f, .77f, .53f));
                controls.font = source.font; controls.alignment = TextAnchor.MiddleRight; controls.raycastTarget = false;
                controls.rectTransform.anchorMin = controls.rectTransform.anchorMax = new Vector2(1, 0);
                controls.rectTransform.pivot = new Vector2(1, 0);
                controls.rectTransform.anchoredPosition = new Vector2(-32, 20);
                m.dialoguePanel = go;
                go.SetActive(false);
            }
            finally { EditorSceneManager.CloseScene(sourceScene, true); }
        }
        static void BuildPreview(ChapterThreeArmsMission m)
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "Yun Arms Box Inspection Studio")) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject("Yun Arms Box Inspection Studio"); root.transform.position = new Vector3(0, -2000, 0); m.previewStage = root;
            var pivot = new GameObject("Rotate this box"); pivot.transform.SetParent(root.transform, false); m.previewPivot = pivot.transform;
            var source = m.boxes[0].transform.GetChild(0);
            var visual = UnityEngine.Object.Instantiate(source.gameObject); visual.name = "Synty cardboard box"; visual.transform.SetParent(pivot.transform, false);
            visual.transform.localPosition = source.localPosition - Vector3.up * .17f; visual.transform.localRotation = source.localRotation; visual.transform.localScale = source.localScale;
            pivot.transform.localScale = Vector3.one * 2.7f;
            var renderers = visual.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds; foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            pivot.transform.localScale *= 1.2f / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            bounds = renderers[0].bounds; foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            visual.transform.position += pivot.transform.position - bounds.center;
            var label = new GameObject("Faded mark on back", typeof(TextMesh)); label.transform.SetParent(pivot.transform, false); label.transform.localPosition = new Vector3(0, .02f, bounds.extents.z / pivot.transform.lossyScale.z + .002f); label.transform.localRotation = Quaternion.Euler(0, 180, 0);
            m.previewCode = label.GetComponent<TextMesh>(); m.previewCode.font = font; m.previewCode.fontSize = 64; m.previewCode.characterSize = .008f; m.previewCode.anchor = TextAnchor.MiddleCenter; m.previewCode.color = new Color(.18f, .15f, .12f); m.previewCode.text = "DS-318-B";
            // Stable, saved placements: each box has one marking on a different face/offset.
            var extent = bounds.extents / pivot.transform.lossyScale.x;
            var rotations = new[] { new Vector3(0, 180, 0), new Vector3(0, 90, 0), new Vector3(90, 0, 0), Vector3.zero, new Vector3(0, -90, 0), new Vector3(-90, 0, 0) };
            for (int i = 0; i < m.boxes.Length; i++)
            {
                var rotation = Quaternion.Euler(rotations[i % rotations.Length]);
                var normal = rotation * Vector3.back;
                float distance = Mathf.Abs(normal.x) * extent.x + Mathf.Abs(normal.y) * extent.y + Mathf.Abs(normal.z) * extent.z;
                var offset = new Vector3(i < 6 ? -.018f : .018f, i % 2 == 0 ? .025f : -.025f, 0);
                m.boxes[i].markPosition = normal * (distance + .002f) + rotation * offset;
                m.boxes[i].markEuler = rotations[i % rotations.Length];
                EditorUtility.SetDirty(m.boxes[i]);
            }
            m.previewCode.characterSize = .006f;
            label.name = "Faded box mark";
            label.transform.localPosition = m.boxes[0].markPosition;
            label.transform.localRotation = Quaternion.Euler(m.boxes[0].markEuler);
            string materialPath = Art + "/FadedBoxText.mat";
            var textMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!textMaterial) { textMaterial = new Material(Shader.Find("DeliveryService/Yun/FadedBoxText")); AssetDatabase.CreateAsset(textMaterial, materialPath); }
            label.GetComponent<Renderer>().sharedMaterial = textMaterial;
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = 31;
            var camera = new GameObject("Inspection camera", typeof(Camera)).GetComponent<Camera>(); camera.transform.SetParent(root.transform, false); camera.transform.localPosition = new Vector3(0, .08f, -2.7f); camera.transform.LookAt(root.transform.position);
            camera.fieldOfView = 36; camera.nearClipPlane = .05f; camera.farClipPlane = 6; camera.cullingMask = 1 << 31; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.10f, .13f, .15f); camera.allowHDR = false; camera.allowMSAA = false;
            string path = Art + "/BoxInspection.renderTexture";
            var texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
            if (!texture) { texture = new RenderTexture(1024, 768, 24) { name = "Box inspection" }; AssetDatabase.CreateAsset(texture, path); }
            camera.targetTexture = texture; m.previewCamera = camera; m.takeButton.GetComponent<RawImage>().texture = texture;
            var light = new GameObject("Inspection light", typeof(Light)).GetComponent<Light>(); light.transform.SetParent(root.transform, false); light.transform.localPosition = new Vector3(-1, 1.5f, -1.8f); light.type = LightType.Point; light.intensity = 3; light.range = 6; light.cullingMask = 1 << 31;
            root.SetActive(false);
        }
        static Sprite Icon(int kind)
        {
            if (kind == 1 && AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/Gatling-model.png"))
                return AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/Gatling-model.png");
            string path = Art + "/" + new[] { "Pistol", "Gatling", "SMG" }[kind] + "-placeholder.png";
            var tex = new Texture2D(256, 128, TextureFormat.RGBA32, false); var pixels = new Color[256 * 128];
            void Fill(int x, int y, int w, int h) { for (int py = y; py < y + h; py++) for (int px = x; px < x + w; px++) pixels[py * 256 + px] = new Color(.74f, .86f, .88f); }
            if (kind == 0) { Fill(48, 63, 160, 25); Fill(48, 25, 32, 45); Fill(80, 48, 35, 8); Fill(108, 48, 8, 25); Fill(54, 88, 10, 5); }
            else if (kind == 1) { Fill(48, 40, 62, 57); for (int j = 0; j < 3; j++) Fill(110, 44 + j * 18, 108, 11); Fill(186, 38, 10, 64); Fill(68, 20, 20, 20); }
            else { Fill(40, 60, 135, 28); Fill(175, 66, 48, 13); Fill(75, 23, 22, 39); Fill(130, 20, 18, 40); Fill(26, 50, 18, 45); }
            tex.SetPixels(pixels); tex.Apply(); File.WriteAllBytes(path, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex); AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path); importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.alphaIsTransparency = true; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        public static void RemoveGatlingDisplayBatch()
        {
            try
            {
                const string scenePath = "Assets/Scenes/JJinCity.unity";
                Directory.CreateDirectory(BackupRoot);
                File.Copy(scenePath, Path.Combine(BackupRoot, "JJinCity-before-remove-gatling-display-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity"));
                var scene = EditorSceneManager.OpenScene(scenePath);
                var displays = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                    .Where(t => t.name == "Yun Gatling Display").ToArray();
                foreach (var display in displays) UnityEngine.Object.DestroyImmediate(display.gameObject);
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                Debug.Log("YUN_GATLING_DISPLAY_REMOVED: " + displays.Length);
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }
        public static void ApplyGatlingModelBatch()
        {
            try
            {
                const string scenePath = "Assets/Scenes/JJinCity.unity";
                Directory.CreateDirectory(BackupRoot);
                File.Copy(scenePath, Path.Combine(BackupRoot, "JJinCity-before-gatling-model-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity"));
                var scene = EditorSceneManager.OpenScene(scenePath);
                var m = UnityEngine.Object.FindObjectsByType<ChapterThreeArmsMission>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(v => !v.handoffOnly);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Blasters_RG/Unity FBX/SM_Minigun_A_SW.fbx");
                if (!source) throw new InvalidOperationException("Minigun model missing");
                var root = new GameObject("Yun Gatling Model");
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                model.transform.localRotation = Quaternion.identity;
                var material = AssetDatabase.LoadAssetAtPath<Material>(Art + "/GatlingModel.mat");
                if (!material)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Blasters_RG/Textures/T_Atlas_1.png"));
                    AssetDatabase.CreateAsset(material, Art + "/GatlingModel.mat");
                }
                var renderers = model.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) throw new InvalidOperationException("Model has no renderer");
                Bounds BoundsOf() { var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds); return b; }
                foreach (var r in renderers) r.sharedMaterials = r.sharedMaterials.Select(_ => material).ToArray();
                var bounds = BoundsOf();
                model.transform.localScale *= 1.05f / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                bounds = BoundsOf(); model.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                bounds = BoundsOf();
                // Render the actual imported model for the saved selection card.
                foreach (Transform t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = 30;
                var cameraObject = new GameObject("Temporary model preview", typeof(Camera));
                var camera = cameraObject.GetComponent<Camera>();
                camera.cullingMask = 1 << 30; camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.1f, .17f, .23f); camera.orthographic = true;
                camera.orthographicSize = .72f; camera.nearClipPlane = .01f; camera.farClipPlane = 10;
                camera.transform.position = bounds.center + new Vector3(1.4f, .85f, 1.6f);
                camera.transform.LookAt(bounds.center);
                var rt = new RenderTexture(768, 512, 24); camera.targetTexture = rt; camera.Render();
                var previous = RenderTexture.active; RenderTexture.active = rt;
                var texture = new Texture2D(768, 512, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, 768, 512), 0, 0); texture.Apply();
                string iconPath = Art + "/Gatling-model.png";
                File.WriteAllBytes(iconPath, texture.EncodeToPNG());
                RenderTexture.active = previous; camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(cameraObject);
                AssetDatabase.ImportAsset(iconPath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(iconPath); importer.textureType = TextureImporterType.Sprite; importer.SaveAndReimport();
                foreach (Transform t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = 0;
                // 다른 씬(YamajakiChapter 컷신, 플레이어 무기)에서도 불러오도록 Resources 폴더에 둔다.
                string prefabPath = "Assets/Scripts/Yun/Resources/YunGatlingModel.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                UnityEngine.Object.DestroyImmediate(root);
                var parent = m.transform.parent;
                var old = parent.Find("Yun Gatling Display"); if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var display = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), parent);
                display.name = "Yun Gatling Display";
                var counter = parent.Find("Countertop");
                display.transform.localPosition = new Vector3(-.65f, counter.localPosition.y + counter.localScale.y * .5f + .02f, -.35f);
                display.transform.localRotation = Quaternion.Euler(0, 90, 0);
                var image = m.gatlingButton.transform.parent.Find("Placeholder image").GetComponent<Image>();
                image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath); image.color = Color.white; image.preserveAspect = true;
                EditorUtility.SetDirty(image); AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                Debug.Log("YUN_GATLING_MODEL_PASS: saved display, prefab and selection sprite; bounds=" + bounds.size);
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }
    }
}
#endif
