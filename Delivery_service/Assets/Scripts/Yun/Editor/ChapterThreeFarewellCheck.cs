#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace DeliveryService.Yun.Editor
{
    [InitializeOnLoad] public static class ChapterThreeFarewellCheck
    {
        const string Key="Yun.Farewell.Check";static IEnumerator run;static int last=-1;static bool failed;
        static ChapterThreeFarewellCheck(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=State;}
        public static void Check(){Directory.CreateDirectory("../Documents/Chapter3_Farewell_v24");SessionState.SetBool(Key,true);EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");EditorApplication.EnterPlaymode();}
        public static void CheckFlow(){SessionState.SetBool(Key+"Flow",true);CheckNormal();}
        public static void CheckNormal(){SessionState.SetBool(Key+"Normal",true);Check();}
        static void State(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode)run=Run();if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Key,false);if(Application.isBatchMode)EditorApplication.Exit(failed?1:0);}}
        static void Poll(){if(run==null||!EditorApplication.isPlaying||last==Time.frameCount)return;last=Time.frameCount;try{if(run.MoveNext())return;}catch(Exception e){failed=true;Debug.LogException(e);}run=null;Time.timeScale=1;EditorApplication.ExitPlaymode();}
        static IEnumerator MissionEntry(ChapterThreeSiege m){
            float lines=m.lineSeconds;m.lineSeconds=.3f;m.defenseSeconds=3;m.InteractCurrent();bool defended=false;int frame=0;
            while(m.State!=ChapterThreeSiege.Phase.RearEscape&&frame++<2400){defended|=m.State==ChapterThreeSiege.Phase.Defending;yield return null;}
            if(!defended||m.State!=ChapterThreeSiege.Phase.RearEscape)throw new Exception("Defense -> escape failed: "+m.State);
            for(int i=0;i<30;i++)yield return null;
            var actor=m.previous.chapter.mingiActor;
            m.player.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(actor.transform.position-m.player.transform.position,Vector3.up));m.player.View.transform.LookAt(actor.transform.position+Vector3.up*1.1f);m.player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
            frame=0;while(!m.MingiWasShot&&frame++<180)yield return null;
            if(!m.MingiWasShot)throw new Exception("Looking at Mingi did not trigger injury");
            frame=0;while((m.dialogueRoot.activeSelf||!m.player.GetComponent<PlayerMove>().isControllable)&&frame++<900)yield return null;
            m.lineSeconds=lines;var cc=m.player.GetComponent<CharacterController>();if(cc)cc.enabled=false;m.player.transform.position=actor.transform.position+Vector3.back*1.4f+Vector3.up*.1f;if(cc)cc.enabled=true;Physics.SyncTransforms();
            m.HelpWoundedMingi();frame=0;while(!m.FarewellRunning&&frame++<2400)yield return null;
            if(!m.FarewellRunning||!m.AlleyGateLocked)throw new Exception("Supported escape did not start final stand: "+m.State);
        }
        static IEnumerator Run(){
            Time.captureFramerate=30;
            for(int i=0;i<40;i++)yield return null;
            var siege=Object.FindFirstObjectByType<ChapterThreeSiege>();var prep=siege.DeveloperPrepareDefense();while(prep.MoveNext())yield return null;
            bool flow=SessionState.GetBool(Key+"Flow",false);SessionState.SetBool(Key+"Flow",false);
            siege.farewellLoadNextScene=true;
            if(flow){var entry=MissionEntry(siege);while(entry.MoveNext())yield return null;}else{siege.StopAllCoroutines();siege.PreviewFarewell();}
            for(int i=0;i<5;i++)yield return null;
            if(siege.dialogueHint&&siege.dialogueHint.enabled)throw new Exception("Farewell control hint still visible");
            if(!siege.farewellNightLights||!siege.farewellNightLights.activeInHierarchy)throw new Exception("Cinematic night lights are not active");
            var nightSky=siege.farewellNightSky;
            if(Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Any(r=>r.name.StartsWith("SM_Gen_Env_Skydome_01")&&r.enabled))throw new Exception("Daytime sky still visible");
            float sweep=0;
            foreach(var mesh in siege.alleyGate.GetComponentsInChildren<MeshFilter>(true))if(mesh.sharedMesh){
                var b=mesh.sharedMesh.bounds;
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){
                    var corner=mesh.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z)));
                    sweep=Mathf.Max(sweep,Vector3.ProjectOnPlane(corner-siege.alleyGate.position,Vector3.up).magnitude);
                }
            }
            float safe=Vector3.ProjectOnPlane(siege.gatePlayerSafeStand.position-siege.alleyGate.position,Vector3.up).magnitude;
            if(safe<sweep+.2f)throw new Exception("Landing is inside gate sweep: "+safe+" / "+sweep);
            Time.timeScale=0;yield return null;var p=siege.conversationCamera.transform.position;
            for(int i=0;i<15;i++)yield return null;
            if(Vector3.Distance(p,siege.conversationCamera.transform.position)>.001f)throw new Exception("Camera moved while paused");
            Time.timeScale=1;
            bool normal=SessionState.GetBool(Key+"Normal",false),shotChecked=false;SessionState.SetBool(Key+"Normal",false);
            float heartStart=-1,heartEnd=-1,parkMin=1,parkMax=0;
            int muzzlePulses=0;bool muzzleWasVisible=false,safehouseSeen=false;
            if(!normal){
                // Interrupt the initial fade-in, not only the silent prelude.
                for(int i=0;i<600&&!siege.AlleyGateLocked;i++)yield return null;
                if(!siege.AlleyGateLocked)throw new Exception("Gate never closed before audio skip check");
                for(int i=0;i<4;i++)yield return null;
                siege.SkipFarewell();
            }
            for(int i=0;i<5100&&SceneManager.GetActiveScene().name!="Ch_4";i++){
                if(siege&&siege.SafehouseRunning){safehouseSeen=true;foreach(var source in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))if(source.isPlaying&&!source.mute&&source.volume>.001f&&!source.GetComponentInParent<DeliveryService.Yun.Audio.AudioManager>())throw new Exception("External audio leaked into safehouse: "+source.name);if(siege.safehouseMessageText.text!=siege.mingiLastMessage)throw new Exception("Last message is not bound to editable text");if(siege.dialogueHint.enabled)throw new Exception("Controls returned in safehouse");}
                if(siege){bool visible=siege.farewellMuzzleFlame&&siege.farewellMuzzleFlame.activeInHierarchy;if(visible&&!muzzleWasVisible)muzzlePulses++;muzzleWasVisible=visible;}
                if(normal)foreach(var s in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))if(s.isPlaying&&s.clip){
                    if(s.clip.name=="FarewellMingiHeartbeat"){if(heartStart<0)heartStart=s.volume;heartEnd=s.volume;}
                    if(s.clip.name=="FarewellParkFootstep"){parkMin=Mathf.Min(parkMin,s.volume);parkMax=Mathf.Max(parkMax,s.volume);}
                }
                if(siege&&!siege.AlleyGateLocked&&Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s=>s.isPlaying&&s.clip&&s.clip.name=="FarewellLoop"))throw new Exception("Music started before the gate closed");
                if(normal&&siege&&siege.farewellPark.gameObject.activeInHierarchy&&(siege.farewellGuard.animator.enabled||siege.farewellSecondGuard.animator.enabled))throw new Exception("Park appeared before both guards fell");
                if(normal&&siege&&siege.FarewellShotTime>0&&!shotChecked){
                    if(Vector3.Distance(siege.conversationCamera.transform.position,siege.farewellRunEnd.position)>1)throw new Exception("Final shot was not in player's view");
                    if(siege.farewellGuard.animator.enabled||siege.farewellSecondGuard.animator.enabled)throw new Exception("Both charging guards must be down");
                    if(siege.FarewellVisibleEnemyShots!=3)throw new Exception("Cinematic guards were hidden while firing: "+siege.FarewellVisibleEnemyShots);
                    shotChecked=true;
                }
                yield return null;
            }
            if(normal&&!safehouseSeen)throw new Exception("Safehouse bridge was skipped during normal playback");
            if(normal&&!shotChecked)throw new Exception("Normal finale never reached final shot");
            if(normal&&muzzlePulses!=2)throw new Exception("Expected two Mingi muzzle flashes, got "+muzzlePulses);
            if(normal){
                if(heartStart<=0||heartEnd>heartStart*.2f)throw new Exception("Mingi heartbeat did not diminish");
                if(parkMax<=parkMin*2||parkMax>.301f)throw new Exception("Park footsteps did not grow with distance or exceeded half volume");
                File.WriteAllText("../Documents/Chapter3_Farewell_v24/volume-check.txt","Heartbeat: "+heartStart+" -> "+heartEnd+"; Park footsteps: "+parkMin+" -> "+parkMax);
            }
            if(SceneManager.GetActiveScene().name!="Ch_4")throw new Exception("Skip did not load Chapter 4");
            for(int i=0;i<90;i++)yield return null;
            if(!Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).Any(t=>t.text.Contains("회담장 입구로 이동")))throw new Exception("Chapter4 first objective missing");
            var motor=Object.FindFirstObjectByType<DeliveryService.Woong.Ch4.Ch4PlayerMotor>();if(!motor||motor.ControlLocked||motor.MovementLocked||!motor.PlayerCamera.enabled)throw new Exception("Chapter4 camera/control not released");
            if(RenderSettings.skybox==nightSky)throw new Exception("Cinematic night sky leaked into Chapter 4");
            if(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s=>s.isPlaying&&s.clip&&s.clip.name.StartsWith("Farewell")))throw new Exception("Farewell audio leaked into Chapter 4");
            if(!Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Any(c=>c.enabled&&c.gameObject.activeInHierarchy))throw new Exception("No active camera in Chapter 4");
            if(Time.timeScale<=0)throw new Exception("Pause leaked into Chapter 4");
            Time.captureFramerate=0;
            File.WriteAllText("../Documents/Chapter3_Farewell_v24/"+(normal?"normal-check.txt":"skip-check.txt"),"PASS: landing outside gate sweep ("+safe+"m / "+sweep+"m); paused camera fixed; "+(normal?"Park hidden until two guards down; final shot switches to player view; complete sequence":"skip handler")+" transitions to Ch_4; active camera and time scale restored. Keyboard delivery is not asserted in batch mode.");if(flow)File.WriteAllText("../Documents/Chapter3_Farewell_v24/mission-entry-check.txt","PASS: Weapon interaction -> defense timer expiry -> Arrival -> look back at Mingi -> injury -> HelpWoundedMingi -> supported alley -> gate -> LastStand -> safehouse -> Ch_4 objective/camera/control. Scripted gameplay integration; defense duration shortened to 3 seconds, no PreviewFarewell call.");Debug.Log("FAREWELL_CHECK_OK "+(normal?"NORMAL":"SKIP"));
        }
    }
}
#endif
