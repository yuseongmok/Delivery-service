#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using DeliveryService.Mok;
using UnityEditor;
using UnityEngine;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
    static CitizenCombat heavyTarget;
    static bool convoyCaptured,yawChecked;
    static int heavyStep;static double heavyAt,heavyDeadline;static ChapterThreeSiege heavyMission;
    static void SetHeavyReviewSize(){
        var assembly=typeof(EditorWindow).Assembly;var type=assembly.GetType("UnityEditor.GameViewSizes");var sizes=typeof(ScriptableSingleton<>).MakeGenericType(type).GetProperty("instance").GetValue(null);var group=type.GetMethod("GetGroup").Invoke(sizes,new object[]{GameViewSizeGroupType.Standalone});
        var size=Activator.CreateInstance(assembly.GetType("UnityEditor.GameViewSize"),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{Enum.Parse(assembly.GetType("UnityEditor.GameViewSizeType"),"FixedResolution"),1280,720,"Siege review"},null);group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});int index=(int)group.GetType().GetMethod("GetBuiltinCount").Invoke(group,null)+(int)group.GetType().GetMethod("GetCustomCount").Invoke(group,null)-1;var window=EditorWindow.GetWindow(assembly.GetType("UnityEditor.GameView"));window.GetType().GetProperty("selectedSizeIndex",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(window,index);window.Focus();
    }
    static void PollHeavyCheck(){
        if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(!EditorApplication.isPlaying){if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/heavy-check.txt"))return;File.Delete("Logs/heavy-check.txt");SessionState.SetBool("Siege.Heavy.Check",true);EditorApplication.EnterPlaymode();return;}
        if(!SessionState.GetBool("Siege.Heavy.Check",false)||EditorApplication.timeSinceStartup<heavyAt)return;heavyAt=EditorApplication.timeSinceStartup+.3;
        try{
            if(!heavyMission){heavyMission=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();heavyStep=-5;heavyDeadline=EditorApplication.timeSinceStartup+150;return;}
            var m=heavyMission;var player=m.player;
            void Check(bool pass,string message){File.AppendAllText("Logs/heavy-check-result.txt",(pass?"PASS ":"FAIL ")+message+"\n");if(!pass)throw new Exception(message);}
            if(EditorApplication.timeSinceStartup>heavyDeadline)throw new Exception("Timeout step "+heavyStep+" state "+m.State);
            void Start(string method){m.StartCoroutine((System.Collections.IEnumerator)typeof(ChapterThreeSiege).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,null));}
            switch(heavyStep){
                case -5:
                    File.WriteAllText("Logs/captivity-score-check.txt","");
                    m.previous.StopAllCoroutines();m.previous.enabled=false;m.previous.chapter.StopAllCoroutines();m.previous.chapter.enabled=false;
                    typeof(YamajakiCaptivityMission).GetField("<State>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m.previous,YamajakiCaptivityMission.Phase.Interrogation);
                    heavyStep++;heavyAt+=2.5;break;
                case -4:case -3:case -2:
                    int scoreIndex=heavyStep+4;
                    var handles=(DeliveryService.Yun.Audio.SoundHandle[])typeof(ChapterThreeSiege).GetField("captivityTracks",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(m);
                    var gains=(float[])typeof(ChapterThreeSiege).GetField("captivityGains",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(m);
                    if(!handles[scoreIndex].IsPlaying||gains[scoreIndex]<.99f||gains.Where((g,i)=>i!=scoreIndex).Any(g=>g>.01f)){File.AppendAllText("Logs/captivity-score-check.txt","WAIT "+scoreIndex+" gains="+string.Join(",",gains)+" playing="+handles[scoreIndex].IsPlaying+" state="+m.State+" enabled="+m.enabled+" time="+Time.timeScale+" audio="+(bool)DeliveryService.Yun.Audio.AudioManager.Instance+"\n");return;}
                    if(scoreIndex>0&&RenderSettings.skybox!=m.siegeNightSky)throw new Exception("Escape night missing");
                    File.AppendAllText("Logs/captivity-score-check.txt","PASS stage "+scoreIndex+" correct looping score; previous score faded out"+(scoreIndex>0?"; night sky active":"")+"\n");
                    typeof(YamajakiCaptivityMission).GetField("<State>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m.previous,scoreIndex==0?YamajakiCaptivityMission.Phase.Chase:scoreIndex==1?YamajakiCaptivityMission.Phase.BackDoor:YamajakiCaptivityMission.Phase.Idle);
                    heavyStep++;heavyAt+=2.5;break;
                case -1:
                    var stopped=(DeliveryService.Yun.Audio.SoundHandle[])typeof(ChapterThreeSiege).GetField("captivityTracks",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(m);
                    if(stopped.Any(h=>h.IsPlaying))throw new Exception("Score did not stop on reset");
                    File.AppendAllText("Logs/captivity-score-check.txt","PASS score stops when checkpoint resets\n");heavyStep=0;break;
                case 0:SetHeavyReviewSize();convoyCaptured=false;yawChecked=false;File.WriteAllText("Logs/heavy-check-result.txt","");EditorWindow.GetWindow(typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView")).Focus();DeveloperCheats.SetInvincible(true);m.breachDamage=0;m.StartCoroutine(m.DeveloperPrepareDefense());heavyStep++;heavyAt+=4;break;
                case 1:Check(m.State==ChapterThreeSiege.Phase.Weapon,"checkpoint initializes player and night");Check(RenderSettings.skybox==m.siegeNightSky,"night sky applied");Check(m.m2Base&&m.m2Muzzle&&m.m2Hud,"saved M2 and heat HUD linked");
                    if(File.Exists("Logs/heavy-fire-only.txt")){File.Delete("Logs/heavy-fire-only.txt");typeof(ChapterThreeSiege).GetField("<State>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m,ChapterThreeSiege.Phase.Defending);typeof(ChapterThreeSiege).GetField("<DefenseRemaining>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m,m.defenseSeconds);typeof(ChapterThreeSiege).GetMethod("InitializeBattle",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,null);typeof(ChapterThreeSiege).GetMethod("SetFrontClosed",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,new object[]{0f});player.GetComponent<PlayerWeapon>().Equip(WeaponKind.M107);Cursor.lockState=CursorLockMode.Locked;heavyStep=3;break;}
                    typeof(ChapterThreeSiege).GetField("<State>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m,ChapterThreeSiege.Phase.Idle);
                    typeof(YamajakiCaptivityMission).GetField("<State>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m.previous,YamajakiCaptivityMission.Phase.Complete);
                    m.previous.chapter.blackout.color=Color.clear;m.BeginSiege();heavyStep++;break;
                case 2:if(!convoyCaptured&&m.gangArrivalRoot.activeSelf&&m.gangDoors.Length>0&&Mathf.Abs(Mathf.DeltaAngle(0,m.gangDoors[0].localEulerAngles.y))>50){ScreenCapture.CaptureScreenshot("Logs/heavy-convoy.png");convoyCaptured=true;}if(m.State!=ChapterThreeSiege.Phase.Weapon)return;Check(m.gangCars.All(x=>Vector3.Distance(x.position,m.gangCarStops[Array.IndexOf(m.gangCars,x)].position)<.05f),"convoy reaches stop marks before dialogue");Check(m.entranceBlocker.enabled,"Mingi closes shutter then weapon phase");Check(m.callLines.Any(x=>x.Contains("실장")&&x.Contains("연락처")),"phone contact explanation saved");m.callLines=new[]{"민기: 준비해!"};m.reopenLines=new string[0];Start("PrepareDefense");heavyStep++;break;
                case 3:if(m.State!=ChapterThreeSiege.Phase.Defending)return;Check(!m.MountM2(),"M2 stays unavailable during opening rifle phase");Check(m.ActiveAttackers<=3,"opening pressure limited to three attackers");
                    typeof(ChapterThreeSiege).GetField("<DefenseRemaining>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m,m.defenseSeconds-m.m2UnlockSeconds-1);
                    Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;player.GetComponent<PlayerMove>().isControllable=true;heavyStep++;heavyAt+=1;break;
                case 4:Check(m.MountM2(),"M2 mounts after reinforcement escalation");player.transform.rotation=Quaternion.Euler(0,180,0);player.View.transform.localRotation=Quaternion.identity;player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();heavyStep++;heavyAt+=1;break;
                case 5:ScreenCapture.CaptureScreenshot("Logs/heavy-mounted.png");Check(m.M2Mounted,"mounted state survives update");Check(Vector3.Distance(player.View.transform.position,m.m2Pitch.TransformPoint(m.m2EyeOffset))<.07f,"mounted camera clears receiver at current pitch");Check(m.ActiveAttackers>=6,"reinforcements escalate beyond opening group");heavyStep++;heavyAt+=.5;break;
                case 6:if(!yawChecked){yawChecked=true;player.transform.rotation=Quaternion.Euler(0,350,0);heavyAt+=.5;break;}Check(Mathf.Abs(Mathf.DeltaAngle(m.m2Yaw.eulerAngles.y,player.View.transform.eulerAngles.y))<2,"M2 follows full yaw rotation");UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Mouse.current,new UnityEngine.InputSystem.LowLevel.MouseState{buttons=1});heavyStep++;heavyAt+=6;break;
                case 7:UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Mouse.current,new UnityEngine.InputSystem.LowLevel.MouseState());Check(!m.M2Overheated&&m.M2Heat==0,"continuous M2 fire has no overheating");Check(!player.TryKick(),"mounted melee blocked");
                    heavyTarget=UnityEngine.Object.Instantiate(m.reinforcementPrefab,m.m2Base.position+Vector3.back*2,Quaternion.identity,m.transform);heavyTarget.gameObject.SetActive(true);heavyTarget.gameObject.AddComponent<SiegeCoverActor>().enabled=false;heavyTarget.ExternalAttackControl=true;heavyTarget.Npc.ExternalControl=true;var targetAgent=heavyTarget.GetComponent<UnityEngine.AI.NavMeshAgent>();if(targetAgent)targetAgent.enabled=false;player.transform.rotation=Quaternion.Euler(0,180,0);player.View.transform.LookAt(heavyTarget.transform.position+Vector3.up*1.35f);player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();heavyStep=70;heavyAt+=.5;break;
                case 70:player.View.transform.LookAt(heavyTarget.transform.position+Vector3.up*1.35f);player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();var fired=m.FireM2();FirearmBallistics.Cast(player.View.transform.position,player.View.transform.forward,130,player.transform,out var diagnostic);File.AppendAllText("Logs/heavy-hit.txt","fire="+fired+" health="+heavyTarget.Health+" mounted="+m.M2Mounted+" target="+heavyTarget.transform.position+" ray="+(diagnostic.collider?diagnostic.collider.name:"none")+" muzzle="+m.m2Muzzle.position+" view="+player.View.transform.position+"\n");if(heavyTarget.Health>0)return;Check(true,"mounted M2 raycast kills a hostile with live bullet damage");UnityEngine.Object.Destroy(heavyTarget.gameObject);m.DismountM2();Check(player.GetComponent<CharacterController>().enabled&&player.GetComponent<PlayerMove>().enabled,"dismount restores movement and collisions");Check(player.GetComponent<PlayerWeapon>().Equipped==WeaponKind.M107||player.GetComponent<PlayerWeapon>().Equipped==WeaponKind.M249,"dismount restores rifle");Check(m.MountM2(),"remount works");m.FailDefense("test");Check(!m.M2Mounted,"failure exits mount safely");m.RetryDefense();heavyStep=8;heavyAt+=3;break;
                case 8:Check(m.State==ChapterThreeSiege.Phase.Defending&&!m.M2Mounted&&m.M2Heat==0,"retry resets battle and heat");Check(player.CanAct,"retry restores camera/input conditions");SessionState.SetBool("Siege.Heavy.Check",false);EditorApplication.ExitPlaymode();break;
            }
        }catch(Exception e){Time.timeScale=1;File.AppendAllText("Logs/heavy-check-result.txt",e.ToString());SessionState.SetBool("Siege.Heavy.Check",false);EditorApplication.ExitPlaymode();}
    }
}}
#endif

