#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
    static ChapterThreeSiege assaultCheck;
    static int assaultStep;
    static double assaultAt,assaultDeadline;
    static void PollAssaultCheck(){
        if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(!EditorApplication.isPlaying){if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/assault-check.txt"))return;File.Delete("Logs/assault-check.txt");SessionState.SetBool("Siege.Assault.Check",true);EditorApplication.EnterPlaymode();return;}
        if(!SessionState.GetBool("Siege.Assault.Check",false)||EditorApplication.timeSinceStartup<assaultAt)return;
        assaultAt=EditorApplication.timeSinceStartup+.2;
        try{
            if(!assaultCheck){assaultCheck=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();assaultStep=0;assaultDeadline=EditorApplication.timeSinceStartup+240;File.WriteAllText("Logs/assault-check-result.txt","");return;}
            var m=assaultCheck;
            void Check(bool pass,string message){File.AppendAllText("Logs/assault-check-result.txt",(pass?"PASS ":"FAIL ")+message+"\n");if(!pass)throw new Exception(message);}
            void Set(string field,object value)=>typeof(ChapterThreeSiege).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m,value);
            void Call(string method)=>typeof(ChapterThreeSiege).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,null);
            if(EditorApplication.timeSinceStartup>assaultDeadline)throw new Exception("Timeout step "+assaultStep+" phase "+m.State+" rounds "+m.M2Rounds);
            switch(assaultStep){
            case 0:
                SetHeavyReviewSize();DeveloperCheats.SetInvincible(true);m.breachDamage=0;m.StartCoroutine(m.DeveloperPrepareDefense());assaultStep++;assaultAt+=4;break;
            case 1:
                Check(m.State==ChapterThreeSiege.Phase.Weapon,"defense checkpoint initializes");
                Set("<State>k__BackingField",ChapterThreeSiege.Phase.Defending);Set("<DefenseRemaining>k__BackingField",m.defenseSeconds);Call("InitializeBattle");typeof(ChapterThreeSiege).GetMethod("SetFrontClosed",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,new object[]{0f});
                m.player.GetComponent<PlayerWeapon>().Equip(WeaponKind.M107);Cursor.lockState=CursorLockMode.Locked;m.player.GetComponent<PlayerMove>().isControllable=true;
                Check(!m.MountM2(),"rifle opening gates M2");
                Set("<DefenseRemaining>k__BackingField",m.defenseSeconds-25);assaultStep++;assaultAt+=1;break;
            case 2:
                typeof(ChapterThreeSiege).GetMethod("SetBattleCoverVisible",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,new object[]{true});
                Check(m.MountM2(),"M2 mounts during vehicle assault");m.player.transform.rotation=Quaternion.Euler(0,180,0);m.player.View.transform.localRotation=Quaternion.identity;m.player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();assaultStep++;assaultAt+=8;break;
            case 3:
                if(!m.assaultVehicles[0].unloaded)return;Check(m.assaultVehicles[0].arrived,"first car drives in and two occupants alight");
                Check(m.assaultVehicles[0].passengers.All(p=>p&&p.gameObject.activeInHierarchy&&p.GetComponentsInChildren<Renderer>().Any(r=>r.enabled)),"passengers remain visible");
                ScreenCapture.CaptureScreenshot("Logs/assault-arrival.png");assaultStep++;break;
            case 4:
                var target=m.assaultVehicles.FirstOrDefault(v=>v.launched&&!v.destroyed);
                if(target!=null){var delta=target.car.position+Vector3.up*.9f-m.player.View.transform.position;m.player.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(delta,Vector3.up));m.player.View.transform.rotation=Quaternion.LookRotation(delta);m.player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();m.FireM2();FirearmBallistics.Cast(m.player.View.transform.position,delta.normalized,130,m.player.transform,out var hit);File.AppendAllText("Logs/assault-rays.txt","hp="+target.health+" view="+m.player.View.transform.position+" gun="+m.m2Pitch.position+" muzzle="+m.m2Muzzle.position+" hit="+(hit.collider?hit.collider.name:"none")+" active="+m.m2Pitch.gameObject.activeInHierarchy+"\n");}
                if(m.AssaultWrecks<2)return;
                Check(true,"live M2 raycast destroys two vehicles");ScreenCapture.CaptureScreenshot("Logs/assault-wrecks.png");
                if(File.Exists("Logs/assault-visual-only.txt")){File.Delete("Logs/assault-visual-only.txt");assaultStep=41;assaultAt+=1;break;}
                Set("<DefenseRemaining>k__BackingField",m.defenseSeconds-105);assaultStep++;break;
            case 41:
                ScreenCapture.CaptureScreenshot("Logs/assault-final-view.png");m.FailDefense("검사");m.RetryDefense();assaultStep=42;assaultAt+=3;break;
            case 42:
                if(m.State!=ChapterThreeSiege.Phase.Defending)return;
                Check(!m.M2Mounted&&!m.LastBeltActive&&!m.MingiWasShot&&m.AssaultWrecks==0&&m.M2Rounds==m.m2BeltCapacity,"retry resets ammunition, vehicles and Mingi injury");
                Check(m.player.CanAct&&m.player.GetComponent<CharacterController>().enabled,"retry restores camera and movement");
                SessionState.SetBool("Siege.Assault.Check",false);EditorApplication.ExitPlaymode();break;
            case 5:
                if(!m.LastBeltActive)return;Check(m.MingiWasShot,"Mingi wounded before last belt");ScreenCapture.CaptureScreenshot("Logs/assault-last-belt.png");assaultStep++;break;
            case 6:
                m.FireM2();if(m.M2Rounds>0)return;Check(true,"last belt depletes without reload");assaultStep++;break;
            case 7:
                if(m.State!=ChapterThreeSiege.Phase.MingiWounded)return;Check(!m.M2Mounted&&m.player.CanAct,"Park arrival ends with wounded Mingi and restored controls");ScreenCapture.CaptureScreenshot("Logs/assault-escape.png");
                m.StartCoroutine((System.Collections.IEnumerator)typeof(ChapterThreeSiege).GetMethod("SupportAndSeparate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,null));assaultStep++;break;
            case 8:
                if(m.State!=ChapterThreeSiege.Phase.GateSeparation)return;
                Check(true,"supported rear-door escape reaches existing iron-gate cinematic");ScreenCapture.CaptureScreenshot("Logs/assault-gate.png");SessionState.SetBool("Siege.Assault.Check",false);EditorApplication.ExitPlaymode();break;
            }
        }catch(Exception e){File.AppendAllText("Logs/assault-check-result.txt",e.ToString());SessionState.SetBool("Siege.Assault.Check",false);EditorApplication.ExitPlaymode();}
    }
}}
#endif
