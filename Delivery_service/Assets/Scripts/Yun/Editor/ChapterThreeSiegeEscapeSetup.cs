#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.AI;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace DeliveryService.Yun.Editor
{
    public static partial class ChapterThreeSiegeSetup
    {
        public static void InspectAlleyBatch(){
            EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
            var all=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            System.IO.File.WriteAllLines("Logs/siege-alley-layout.txt",all.Where(t=>t.name.Contains("철문")||t.name.Contains("철창")||t.name.Contains("스위치")||t.name.Contains("잠금")||t.name.Contains("민기 부상")||t.name.Contains("밀려나는")||t.name.Contains("닫힌 문"))
                .Select(t=>t.name+" id="+GlobalObjectId.GetGlobalObjectIdSlow(t)+" pos="+t.position+" rot="+t.eulerAngles+" parent="+(t.parent?t.parent.name:"")+" collider="+t.GetComponents<Collider>().Length));
            EditorApplication.Exit(0);
        }
        public static void InstallPursuitOrderBatch()
        {
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                System.IO.Directory.CreateDirectory("Logs/SiegeBackups");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-pursuit-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                m.arrivalPark.animator.applyRootMotion=false;m.arrivalCha.animator.applyRootMotion=false;
                foreach(var surface in UnityEngine.Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsSortMode.None))surface.AddData();
                var old=m.arrivalCast.transform.Find("박진웅 추격 지시 연출");if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
                var root=new GameObject("박진웅 추격 지시 연출").transform;root.SetParent(m.arrivalCast.transform);
                Transform Point(string name,Vector3 p){var t=new GameObject(name).transform;t.SetParent(root);t.position=p;return t;}
                m.pursuitGuards=new AftermathActor[2];
                for(int i=0;i<2;i++){
                    var start=m.arrivalPark.transform.position+new Vector3(-2.2f,0,i==0?1:-1.2f);
                    Require(NavMesh.SamplePosition(start,out var first,3,NavMesh.AllAreas),"Pursuer start navigation");
                    var path=new NavMeshPath();bool found=false;
                    foreach(var offset in new[]{Vector3.right*2,Vector3.right,Vector3.zero,Vector3.right*4}){
                        if(!NavMesh.SamplePosition(m.escapeExit.position+offset,out var end,2,NavMesh.AllAreas))continue;
                        if(NavMesh.CalculatePath(first.position,end.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete){found=true;break;}
                    }
                    Require(found,"Pursuer complete route "+i);
                    var route=path.corners.Select((p,n)=>Point("추격병 "+(i+1)+" 경로 "+n,p)).ToArray();
                    Require(route.Length>1,"Pursuer non-empty route");if(i==0)m.pursuitRouteA=route;else m.pursuitRouteB=route;
                    var guard=UnityEngine.Object.Instantiate(m.parkFighters[i].gameObject,root);guard.name="박진웅 지시를 받는 추격병 "+(i+1);
                    var sash=guard.transform.Find("박진웅파 자주색 식별띠");if(sash)UnityEngine.Object.DestroyImmediate(sash.gameObject);
                    foreach(var behaviour in guard.GetComponentsInChildren<MonoBehaviour>(true))behaviour.enabled=false;
                    foreach(var agent in guard.GetComponentsInChildren<NavMeshAgent>(true))agent.enabled=false;
                    foreach(var body in guard.GetComponentsInChildren<Rigidbody>(true)){body.isKinematic=true;body.useGravity=false;}
                    foreach(var collider in guard.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                    var actor=guard.AddComponent<AftermathActor>();actor.animator=guard.GetComponentInChildren<Animator>(true);actor.animator.enabled=true;actor.animator.applyRootMotion=false;
                    actor.animator.runtimeAnimatorController=m.arrivalPark.animator.runtimeAnimatorController;
                    guard.transform.position=first.position;guard.transform.LookAt(new Vector3(m.arrivalPark.transform.position.x,first.position.y,m.arrivalPark.transform.position.z));
                    m.pursuitGuards[i]=actor;guard.SetActive(false);
                }
                m.pursuitPoint=Point("박진웅 추격 방향 손짓",m.arrivalPark.transform.position+new Vector3(-.65f,1.35f,.1f));
                m.pursuitOrderShot=Point("박진웅과 두 추격병 대화 카메라",m.arrivalPark.transform.position+new Vector3(-4,2.2f,-5));
                m.pursuitOrderShot.LookAt(m.arrivalPark.transform.position+new Vector3(-1.1f,1.1f,0));
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                Debug.Log("YUN_PURSUIT_INSTALL_PASS");EditorApplication.Exit(0);
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void PolishArrivalBatch()
        {
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-arrival-polish-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                var probe=new GameObject("Shot validation").AddComponent<Camera>();probe.enabled=false;probe.fieldOfView=75;probe.aspect=16f/9;
                var targets=m.defenseCoverPoints.Take(3).Concat(m.parkCoverPoints).Select(p=>p.position+Vector3.up*1.4f).ToArray();
                float best=-1;Vector3 chosen=Vector3.zero;Quaternion rotation=Quaternion.identity;
                foreach(float x in new[]{-16f,-10f,-4f,2f,8f,14f,20f,26f})foreach(float z in new[]{-25f,-22f,-19f,-3f})foreach(float y in new[]{2.6f,3.5f}){
                    var p=new Vector3(x,y,z);probe.transform.position=p;probe.transform.LookAt(new Vector3(8,1.1f,-10));
                    bool Visible(Vector3 target){var v=probe.WorldToViewportPoint(target);if(v.z<=0||v.x<.08f||v.x>.92f||v.y<.16f||v.y>.84f)return false;
                        return !Physics.RaycastAll(p,(target-p).normalized,Vector3.Distance(p,target)-.2f,~0,QueryTriggerInteraction.Ignore).Any(h=>!h.transform.GetComponentInParent<NPCControl>()&&!h.transform.GetComponentInParent<AftermathActor>()&&!h.transform.GetComponentInParent<PlayerCombat>());}
                    int left=targets.Take(3).Count(Visible),right=targets.Skip(3).Count(Visible);
                    if(left<2||right<2)continue;float score=left+right-Vector3.Distance(p,new Vector3(8,1,-10))*.015f;
                    if(score>best){best=score;chosen=p;rotation=probe.transform.rotation;}
                }
                UnityEngine.Object.DestroyImmediate(probe.gameObject);Require(best>0,"Unobstructed street shot sees both factions");
                m.factionShot.SetPositionAndRotation(chosen,rotation);m.factionShotSeconds=7;
                const string audioPath="Assets/Scripts/Yun/Audio/Clips/ShopArrivalThriller.mp3";AssetDatabase.ImportAsset(audioPath,ImportAssetOptions.ForceSynchronousImport);
                var library=AssetDatabase.LoadAssetAtPath<Audio.SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset");library.FillMissingEntries();library.TryGetEntry(Audio.SoundId.ShopArrivalMusic,out var entry);
                entry.clips=new[]{AssetDatabase.LoadAssetAtPath<AudioClip>(audioPath)};Require(entry.clips[0],"Arrival MP3 imported");entry.category=Audio.SoundCategory.Bgm;entry.loop=true;entry.volume=.65f;entry.spatialMode=Audio.SoundSpatialMode.TwoDimensional;
                EditorUtility.SetDirty(library);EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                Debug.Log("ARRIVAL_SHOT "+chosen);SessionState.SetBool("Yun.Siege.ArrivalRecovery",true);EscapeOnlyTestBatch();
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void InstallEscapeBatch()
        {
            try {
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                System.IO.Directory.CreateDirectory("Logs/SiegeBackups");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-escape-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                foreach(var surface in UnityEngine.Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsSortMode.None))surface.AddData();
                if(m.arrivalCast)UnityEngine.Object.DestroyImmediate(m.arrivalCast);
                Transform Point(string name,Transform parent,Vector3 p){var t=new GameObject(name).transform;t.SetParent(parent);t.position=p;return t;}
                var root=Point("박진웅 도착과 두 조직 교전",m.transform,Vector3.zero);m.arrivalCast=root.gameObject;
                m.factionShot=Point("두 조직 교전 전경",root,new Vector3(2,2.6f,-22));m.factionShot.LookAt(new Vector3(8,1.1f,-10));
                AftermathActor Leader(string name,string asset,Vector3 p,Vector3 forward){
                    var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(asset),scene);go.name=name;go.transform.SetParent(root);go.transform.position=p;go.transform.forward=forward;
                    var a=go.AddComponent<AftermathActor>();a.animator=go.GetComponentInChildren<Animator>();a.animator.runtimeAnimatorController=m.previous.boss.animator.runtimeAnimatorController;return a;
                }
                m.arrivalPark=Leader("박진웅","Assets/Synty/PolygonCity/Prefabs/Characters/Character_BusinessMan_Suit.prefab",new Vector3(18,.08f,-5),Vector3.left);
                // Preserve the established Cha character and rig from the kidnapping scene.
                m.arrivalCha=UnityEngine.Object.Instantiate(m.previous.boss,root);m.arrivalCha.name="이현우 · 매장 앞";
                m.arrivalCha.transform.SetPositionAndRotation(new Vector3(5,.08f,-10),Quaternion.LookRotation(Vector3.right));
                m.arrivalCha.gameObject.SetActive(true);m.arrivalCha.reach=0;m.arrivalCha.seated=0;m.arrivalCha.walkSpeed=0;m.arrivalCha.leftContact=null;m.arrivalCha.rightContact=null;m.arrivalCha.lookTarget=null;
                m.parkFighters=new CitizenCombat[3];m.parkCoverPoints=new Transform[3];
                for(int i=0;i<3;i++){
                    var p=new Vector3(14+i*2,0,-10-i*2);
                    Require(NavMesh.SamplePosition(p,out var hit,4,NavMesh.AllAreas),"Park cover navigation "+i);
                    m.parkCoverPoints[i]=Point("박진웅파 엄폐 위치 "+i,root,hit.position);
                    var f=UnityEngine.Object.Instantiate(m.reinforcementPrefab,root);f.name="박진웅파 사수 "+(i+1);f.transform.position=hit.position+Vector3.right*3;f.missionEnemy=true;f.usesFirearm=true;
                    var actor=f.GetComponent<SiegeCoverActor>();if(!actor)actor=f.gameObject.AddComponent<SiegeCoverActor>();actor.cover=m.parkCoverPoints[i];actor.phase=i*.7f;
                    m.parkFighters[i]=f;f.gameObject.SetActive(true);
                    // A saved burgundy shoulder sash distinguishes this faction without changing its rig.
                    var sash=GameObject.CreatePrimitive(PrimitiveType.Cube);sash.name="박진웅파 자주색 식별띠";sash.transform.SetParent(f.transform);sash.transform.localPosition=new Vector3(0,1.25f,0);sash.transform.localScale=new Vector3(.53f,.14f,.3f);UnityEngine.Object.DestroyImmediate(sash.GetComponent<Collider>());
                    const string matPath="Assets/Scripts/Yun/ChapterThreeArmsArt/ParkFaction.mat";
                    var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.color=new Color(.35f,.025f,.1f);AssetDatabase.CreateAsset(mat,matPath);}sash.GetComponent<Renderer>().sharedMaterial=mat;
                    var crate=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonGeneric/Prefabs/Props/SM_Gen_Prop_Crate_01.prefab"),scene);crate.name="박진웅파 엄폐 상자 "+i;crate.transform.SetParent(root);crate.transform.position=hit.position+Vector3.left*.9f;crate.transform.localScale=Vector3.one;
                }
                var old=m.transform.Find("민기 뒷문 탈출 경로");if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
                var pathRoot=Point("민기 뒷문 탈출 경로",m.transform,Vector3.zero);
                m.previous.backDoorLeaf.localRotation=Quaternion.Euler(0,m.previous.backDoorClosedYaw,0);
                var goal=new Vector3(10.35f,.08f,17.35f);
                var route=ShopWalkRoute(m.mingiBattleStand.position,goal);
                m.mingiEscapePath=route.Select((p,i)=>Point("탈출 경로 "+i,pathRoot,p)).ToArray();
                m.escapeExit=Point("골목 합류 · 이번 구현 종료",pathRoot,m.previous.backDoorKnock.position-m.previous.backDoorKnock.forward*3);
                if(m.escapeDoorHandle)UnityEngine.Object.DestroyImmediate(m.escapeDoorHandle.gameObject);
                m.escapeDoorHandle=Point("뒷문 손잡이 접촉",m.previous.backDoorLeaf,new Vector3(10.7f,1.1f,17.94f));
                var grip=GameObject.CreatePrimitive(PrimitiveType.Cube);grip.name="탈출 뒷문 손잡이";grip.transform.SetParent(m.escapeDoorHandle,false);grip.transform.localScale=new Vector3(.18f,.045f,.055f);UnityEngine.Object.DestroyImmediate(grip.GetComponent<Collider>());
                if(m.escapeMarker)UnityEngine.Object.DestroyImmediate(m.escapeMarker.gameObject);
                m.escapeMarker=UnityEngine.Object.Instantiate(m.previous.backDoorMarker?m.previous.backDoorMarker:m.previous.chapter.marker,m.dialogueRoot.transform.parent);m.escapeMarker.name="뒷문 탈출 목표 마커";
                var cue=m.escapeMarker.GetComponent<StoryInteractionCue>();if(cue)UnityEngine.Object.DestroyImmediate(cue);
                m.escapeMarker.text="매장 뒷문";m.escapeMarker.gameObject.SetActive(false);
                var library=AssetDatabase.LoadAssetAtPath<Audio.SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset");library.FillMissingEntries();
                library.TryGetEntry(Audio.SoundId.RearEscapeDoor,out var doorSound);doorSound.clips=new[]{AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/차문 열기.mp3")};doorSound.category=Audio.SoundCategory.Sfx;doorSound.spatialMode=Audio.SoundSpatialMode.ThreeDimensional;doorSound.volume=.45f;EditorUtility.SetDirty(library);
                root.gameObject.SetActive(false);
                Debug.Log("ESCAPE_POINTS inside="+goal+" knock="+m.previous.backDoorKnock.position+" exit="+m.escapeExit.position+" leaf="+m.previous.backDoorLeaf.position+" route="+route.Length);
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                Debug.Log("YUN_ESCAPE_INSTALL_PASS");EditorApplication.Exit(0);
            } catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void EscapeTestBatch(){SessionState.SetBool("Yun.Siege.Escape",true);TestBatch();}
        public static void EscapeOnlyTestBatch(){SessionState.SetBool("Yun.Siege.EscapeOnly",true);EscapeTestBatch();}
        public static void ArrivalRecoveryTestBatch(){SessionState.SetBool("Yun.Siege.ArrivalRecovery",true);EscapeOnlyTestBatch();}
        public static void EscapeSkipTestBatch(){SessionState.SetBool("Yun.Siege.EscapeSkip",true);ArrivalRecoveryTestBatch();}
        static IEnumerator CheckRearEscape(ChapterThreeSiege m)
        {
            typeof(ChapterThreeSiege).GetField("<DefenseRemaining>k__BackingField",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(m,1f);
            bool captured=false,fightCaptured=false,musicChecked=false;int parkShots=0,otherShots=0;
            bool commandCaptured=false;var parkPosition=m.arrivalPark.transform.position;var chaPosition=m.arrivalCha.transform.position;
            bool heldDialogueChecked=false;
            for(int i=0;i<180 && m.State!=ChapterThreeSiege.Phase.RearEscape;i++){
                if(!heldDialogueChecked&&!SessionState.GetBool("Yun.Siege.EscapeSkip",false)&&m.subtitle.text.Contains("박진웅:")&&(bool)typeof(ChapterThreeSiege).GetField("arrivalDialoguePaused",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(m)){
                    yield return .1f;
                    var bodies=m.GetComponentsInChildren<SiegeCoverActor>().Select(a=>a.transform).Concat(m.pursuitGuards.Where(g=>g.gameObject.activeInHierarchy).Select(g=>g.transform)).Distinct().ToArray();
                    var positions=bodies.Select(t=>t.position).ToArray();
                    yield return .25f;
                    Require(bodies.Select((t,n)=>Vector3.Distance(t.position,positions[n])<.025f).All(v=>v),"Gang members remain stationary during boss dialogue");heldDialogueChecked=true;
                }
                if(m.State==ChapterThreeSiege.Phase.Arrival && SessionState.GetBool("Yun.Siege.EscapeSkip",false))
                    ((StoryCutscene.LineSkip)typeof(ChapterThreeSiege).GetField("skip",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(m)).Skipping=true;
                if(m.subtitle.text.Contains("박진웅:") && !captured){Require(m.DialogueCameraClear && m.dialogueHint.enabled,"Arrival speaker camera clear with subtitle hint");ScreenCapture.CaptureScreenshot("Logs/siege-arrival-park.png");captured=true;}
                if(m.ShowingFactionFight && !fightCaptured){
                    Require(!m.arrivalPark.gameObject.activeSelf&&!m.arrivalCha.gameObject.activeSelf,"Leaders hidden only for faction shot");
                    ScreenCapture.CaptureScreenshot("Logs/siege-faction-street.png");fightCaptured=true;
                }
                if(m.ShowingPursuitOrder&&!commandCaptured){
                    Require(m.pursuitGuards.Length==2&&m.pursuitGuards.All(g=>g.gameObject.activeInHierarchy),"Two guards present for Park order");
                    ScreenCapture.CaptureScreenshot("Logs/siege-pursuit-order.png");commandCaptured=true;
                }
                if(m.ShowingFactionFight){parkShots=m.parkFighters.Where(f=>f).Sum(f=>f.GetComponent<SiegeCoverActor>().Shots);otherShots=m.FactionShots-parkShots;}
                if(m.subtitle.text.Contains("박진웅:")&&!musicChecked){Require(UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s=>s.isPlaying&&s.clip&&s.clip.name=="ShopArrivalThriller"),"New arrival BGM plays during dialogue");musicChecked=true;}
                yield return .2f;
            }
            Require(m.State==ChapterThreeSiege.Phase.RearEscape,"Arrival hands control to rear escape");
            Require(Vector3.Distance(parkPosition,m.arrivalPark.transform.position)<.01f&&Vector3.Distance(chaPosition,m.arrivalCha.transform.position)<.01f,"Leader positions preserved Park="+parkPosition+" -> "+m.arrivalPark.transform.position+" Cha="+chaPosition+" -> "+m.arrivalCha.transform.position);
            Require(m.arrivalPark.gameObject.activeSelf&&m.arrivalCha.gameObject.activeSelf,"Leaders restored after faction shot");
            Require(m.PursuersDispatched==2,"Both pursuers dispatched even on skip");
            Require(commandCaptured||SessionState.GetBool("Yun.Siege.EscapeSkip",false),"Pursuit command shown");
            Require(captured || SessionState.GetBool("Yun.Siege.EscapeSkip",false),"Normal arrival displays Park dialogue");
            Require(SessionState.GetBool("Yun.Siege.EscapeSkip",false) || parkShots>0&&otherShots>0,"Both factions visibly fire during the establishing shot: "+parkShots+"/"+otherShots);
            Require(m.FactionFightActive && m.arrivalCast.activeSelf && m.HiddenCivilianCount>0,"Faction fight active and civilians remain hidden");
            for(int n=0;n<20&&(!m.player.GetComponent<PlayerMove>().isControllable||m.dialogueRoot.activeSelf);n++)yield return .1f;
            Require(m.player.View.enabled && !m.dialogueRoot.activeSelf && m.player.GetComponent<PlayerMove>().isControllable,"Dialogue camera and controls released");
            yield return .3f;
            Require(Vector3.Distance(m.pursuitGuards[0].transform.position,m.pursuitRouteA[0].position)>.1f&&Vector3.Distance(m.pursuitGuards[1].transform.position,m.pursuitRouteB[0].position)>.1f,"Both guards physically leave their command positions");
            var look=m.player.GetComponentInChildren<CameraMove>(true);Require(look.enabled && look.isControllable && Cursor.lockState==CursorLockMode.Locked && !m.player.IsDown,"Mouse look restored after last-second knockdown and cinematic");
            Require(!UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s=>s.isPlaying&&s.clip&&s.clip.name=="ShopArrivalThriller"),"Cutscene BGM stops on gameplay handoff");
            var mingi=m.previous.chapter.mingiActor;
            var pausedPosition=mingi.transform.position;var pausedGuards=m.pursuitGuards.Select(g=>g.transform.position).ToArray();Time.timeScale=0;yield return .5f;
            Require(Vector3.Distance(pausedPosition,mingi.transform.position)<.01f,"Pause freezes escape movement");
            Require(m.pursuitGuards.Select((g,i)=>Vector3.Distance(g.transform.position,pausedGuards[i])<.01f).All(v=>v),"Pause freezes both pursuers");Time.timeScale=1;
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            var testKeyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();testKeyboard.MakeCurrent();
            var cc=m.player.GetComponent<CharacterController>();
            bool injurySeen=false,supportSeen=false,gateSeen=false,fallSeen=false,discoverySeen=false;float supportStart=-1;bool alleyPauseChecked=false;
            for(int i=0;i<650 && m.State!=ChapterThreeSiege.Phase.RearEscapeComplete;i++){
                if(SessionState.GetBool("Yun.Siege.EscapeSkip",false)&&m.dialogueRoot.activeSelf)
                    ((StoryCutscene.LineSkip)typeof(ChapterThreeSiege).GetField("skip",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(m)).Skipping=true;
                if(m.State==ChapterThreeSiege.Phase.RearEscape){
                    cc.enabled=false;m.player.transform.position=mingi.transform.position-mingi.transform.forward*1.4f+Vector3.up*.1f;cc.enabled=true;
                    if(m.shopInjuryStand){
                        var direction=Quaternion.AngleAxis(90,Vector3.up)*Vector3.ProjectOnPlane(m.player.View.transform.forward,Vector3.up).normalized;
                        cc.enabled=false;m.player.transform.position=mingi.transform.position-direction*2+Vector3.up*.1f;m.player.transform.rotation=Quaternion.LookRotation(direction);cc.enabled=true;
                        m.player.View.transform.LookAt(mingi.transform.position+Vector3.up*1.1f);m.player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
                    }
                }
                if(m.State==ChapterThreeSiege.Phase.MingiWounded){
                    if(!injurySeen&&m.subtitle.text.Contains("괜찮아")){ScreenCapture.CaptureScreenshot("Logs/siege-mingi-wounded.png");injurySeen=true;}
                    if(!m.dialogueRoot.activeSelf){
                        cc.enabled=false;m.player.transform.position=mingi.transform.position+Vector3.back*1.2f+Vector3.up*.5f;cc.enabled=true;
                        for(int ready=0;ready<20&&!m.prompt.text.Contains("부축");ready++)yield return .1f;
                        Require(m.prompt.text.Contains("부축"),"Support interaction ready after dialogue releases controls");
                        m.HelpWoundedMingi();
                        yield return .15f;
                        UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                        Require(m.State==ChapterThreeSiege.Phase.SupportingMingi,"Support interaction starts without skipping the cinematic");
                        Require(!((StoryCutscene.LineSkip)typeof(ChapterThreeSiege).GetField("skip",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(m)).Skipping,"Help key is not reused as skip");
                    }
                }
                if(m.State==ChapterThreeSiege.Phase.SupportingMingi){
                    if(!discoverySeen&&m.subtitle.text.Contains("저기다")){
                        if(m.shopSupportStand){
                            foreach(var body in new[]{mingi.transform,m.alleyPlayer.transform}){
                                var p=body.position;
                                var blocked=Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*1.5f,.32f,~0,QueryTriggerInteraction.Ignore).Where(c=>!c.GetComponentInParent<AftermathActor>()&&!c.GetComponentInParent<NPCControl>()&&!c.GetComponentInParent<PlayerCombat>()).ToArray();
                                Require(blocked.Length==0,"Support body clear of cover: "+body.name+" "+string.Join(",",blocked.Select(c=>c.name)));
                            }
                            ScreenCapture.CaptureScreenshot("Logs/siege-shop-support-clear.png");
                        }
                        var eye=m.pursuitGuards[0].transform.position+Vector3.up*1.5f;var target=mingi.transform.position+Vector3.up*1.4f;
                        Require(!Physics.RaycastAll(eye,(target-eye).normalized,Vector3.Distance(eye,target),~0,QueryTriggerInteraction.Ignore).Any(h=>!h.transform.GetComponentInParent<AftermathActor>()&&!h.transform.GetComponentInParent<NPCControl>()&&!h.transform.GetComponentInParent<PlayerCombat>()),"Pursuer has direct sight before discovery line");
                        ScreenCapture.CaptureScreenshot("Logs/siege-alley-discovery.png");discoverySeen=true;
                    }
                    if(supportStart<0)supportStart=Time.time;
                    if(!supportSeen&&Time.time-supportStart>2){ScreenCapture.CaptureScreenshot("Logs/siege-mingi-support.png");supportSeen=true;}
                    if(!alleyPauseChecked){var before=mingi.transform.position;var beforeGate=m.alleyGate.rotation;Time.timeScale=0;yield return .4f;Require(Vector3.Distance(before,mingi.transform.position)<.01f&&Quaternion.Angle(beforeGate,m.alleyGate.rotation)<.01f,"Pause freezes support and gate sequence");Time.timeScale=1;alleyPauseChecked=true;}
                }
                if(m.AlleyGateLocked&&!gateSeen&&m.subtitle.text.Contains("문 열어")){ScreenCapture.CaptureScreenshot("Logs/siege-gate-closed.png");gateSeen=true;}
                if(m.PlayerPushedDown&&!m.AlleyGateLocked&&!fallSeen){
                    Require(m.alleyPlayer.walkSpeed==0&&Vector3.Dot(m.alleyPlayer.transform.up,Vector3.up)<.4f,"Player remains fallen outside gate before it closes");
                    ScreenCapture.CaptureScreenshot("Logs/siege-gate-push-fall.png");fallSeen=true;
                }
                yield return .2f;
            }
            if(m.alleyGate){
                Require(m.MingiWasShot&&m.AlleyGateLocked,"Injury and locked gate are required before completion");
                Require(m.PlayerPushedDown,"Push ends in a fall, not a walk");
                Require(m.pursuitGuards.All(g=>!g.gameObject.activeSelf&&g.walkSpeed==0),"Both pursuers hidden and stopped for gate farewell");
                Require(m.player.transform.position.x<m.alleyGate.position.x&&mingi.transform.position.x>m.alleyGate.position.x,"Player and Mingi finish on opposite sides");
                Require(Quaternion.Angle(m.alleyGate.localRotation,Quaternion.identity)<.1f,"Existing gate physically closed");
                Require(Physics.RaycastAll(new Vector3(-6,1.5f,27),Vector3.right,2).Any(h=>h.transform.IsChildOf(m.alleyGate)),"Closed gate blocks return through doorway");
                Require(!m.alleyPlayer.gameObject.activeSelf&&m.player.View.enabled&&m.player.GetComponent<PlayerMove>().isControllable,"Real player restored after separation");
                Debug.Log("YUN_ALLEY_PLAY_PASS");
            }
            Require(m.EscapeDoorOpen,"Companion opens saved rear door");
            Require(m.State==ChapterThreeSiege.Phase.RearEscapeComplete,"Both characters reach alley");
            Require(!m.escapeMarker.gameObject.activeSelf,"Escape objective marker cleared");
            Require(m.FactionShots>0,"Both faction firing controllers run during escape");
            ScreenCapture.CaptureScreenshot("Logs/siege-rear-escape.png");yield return .3f;
            Debug.Log("YUN_REAR_ESCAPE_PASS shots="+m.FactionShots);
        }
    }
}
#endif
