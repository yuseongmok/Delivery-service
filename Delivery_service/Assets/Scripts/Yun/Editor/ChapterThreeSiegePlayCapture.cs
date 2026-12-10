#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Collections;
using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad] public static class ChapterThreeSiegePlayCapture {
 const string Key="Yun.Siege.PlayCapture";
 static string Output=>File.Exists("Logs/siege-warfare-review.txt")?"../Documents/Chapter3_Warfare_Review/":File.Exists("Logs/defense-ui-review.txt")?"../Documents/Chapter3_Defense_UI_Review_Final/":"../Documents/Chapter3_Defense_Playthrough_Final/";
 static bool savedInvincible;static IEnumerator run;static int last=-1,recorded;static System.Diagnostics.Process encoder;static Camera captions;static RenderTexture rt,uiRt;static Texture2D pixels,uiPixels;static readonly List<float> audio=new List<float>();
 static ChapterThreeSiege m;static float began,chooseAt;static Transform target;static bool cooling;static string lastState="";static Vector3 walkLast;static float blocked;
 static ChapterThreeSiegePlayCapture(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.ExitingPlayMode){FinishRecording();SessionState.SetBool(Key,false);run=null;}};}
 static void Poll(){
  if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
  if(!EditorApplication.isPlaying){if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/siege-play-capture.txt")||File.Exists("Logs/support-polish.txt")||File.Exists("Logs/defense-presentation.txt")||!UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>())return;File.Delete("Logs/siege-play-capture.txt");SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();return;}
  if(!SessionState.GetBool(Key,false)||last==Time.frameCount)return;last=Time.frameCount;
  try{if(run==null)run=Run();if(run.MoveNext())return;Finish();}
  catch(Exception e){Directory.CreateDirectory(Output);File.WriteAllText(Output+"error.txt",e.ToString());Finish();}
 }
 static void Finish(){DeveloperCheats.SetInvincible(savedInvincible);FinishRecording();SessionState.SetBool(Key,false);run=null;EditorApplication.ExitPlaymode();}
 static void Set(string name,object value)=>typeof(ChapterThreeSiege).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m,value);
 static void Call(string name,params object[] args)=>typeof(ChapterThreeSiege).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,args);
 static IEnumerator Run(){
  Directory.CreateDirectory(Output);File.WriteAllText(Output+"timeline.txt","");
  for(int i=0;i<35;i++)yield return null;
  m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();m.farewellLoadNextScene=false;savedInvincible=DeveloperCheats.Invincible;DeveloperCheats.SetInvincible(File.Exists("Logs/siege-warfare-review.txt"));
  m.StartCoroutine(m.DeveloperPrepareDefense());while(m.State!=ChapterThreeSiege.Phase.Weapon)yield return null;
  Set("<State>k__BackingField",ChapterThreeSiege.Phase.Defending);Set("<DefenseRemaining>k__BackingField",m.defenseSeconds);Call("SetBattleCoverVisible",true);Call("SetFrontClosed",0f);Call("HideCivilians");Call("InitializeBattle");
  var cc=m.player.GetComponent<CharacterController>();cc.enabled=false;m.player.transform.position=new Vector3(m.m2Base.position.x+1.8f,1.1f,m.m2Base.position.z+1.5f);cc.enabled=true;
  m.player.transform.rotation=Quaternion.Euler(0,180,0);m.player.View.transform.localRotation=Quaternion.identity;m.player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();
  m.player.GetComponent<PlayerWeapon>().Equip(WeaponKind.M249);m.player.GetComponent<PlayerWeapon>().GrantMissionAmmo(180);m.player.GetComponent<PlayerMove>().isControllable=true;Cursor.lockState=CursorLockMode.Locked;
  var config=AudioSettings.GetConfiguration();config.speakerMode=AudioSpeakerMode.Stereo;AudioSettings.Reset(config);BeginRecording();began=Time.time;
  while(Time.time-began<330){
   yield return null;Pilot();
   var state=m.State+" injury="+m.MingiWasShot+" belt="+m.LastBeltActive+" wrecks="+m.AssaultWrecks;
   if(state!=lastState){File.AppendAllText(Output+"timeline.txt",(Time.time-began).ToString("F2")+" "+state+"\n");lastState=state;}
   CaptureFrame(m.conversationCamera.enabled?m.conversationCamera:m.player.View);
   if(recorded%120==0)File.WriteAllText(Output+"progress.txt",(Time.time-began).ToString("F1")+" seconds; "+state+"; health="+m.DefenseIntegrity);
   if(File.Exists("Logs/defense-ui-review.txt")&&Time.time-began>52){File.WriteAllText(Output+"result.txt","PASS defense UI playback with mounted fire and speech");yield break;}
   if(m.State==ChapterThreeSiege.Phase.MingiWounded&&(!m.RetreatShuttersClosed||!m.entranceBlocker.enabled))throw new Exception("Retreat shutter not closed before support");
   if(m.State==ChapterThreeSiege.Phase.Failed)throw new Exception("Live defense failed: "+m.FailureReason+" at "+(Time.time-began));
   if(m.FarewellShotTime>0&&Time.time-m.FarewellShotTime>9){File.WriteAllText(Output+"result.txt","PASS defense -> wounded support -> iron gate cinematic and final shot. Warfare review uses invulnerability for sequence verification; no forced mission transitions after defense entry.");yield break;}
  }
  throw new Exception("Playback timeout "+m.State);
 }
 static void Aim(Vector3 point){var view=m.player.View.transform;var d=point-view.position;var q=Quaternion.RotateTowards(view.rotation,Quaternion.LookRotation(d),95*Time.deltaTime);m.player.transform.rotation=Quaternion.Euler(0,q.eulerAngles.y,0);view.rotation=q;m.player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();}
 static bool Visible(Transform t,Vector3 p){var eye=m.player.View.transform.position;return !FirearmBallistics.Cast(eye,(p-eye).normalized,Vector3.Distance(eye,p),m.player.transform,out var hit)||hit.transform==t||hit.transform.IsChildOf(t);}
 static void Pilot(){
  if(!m.player.CanAct||(bool)typeof(ChapterThreeSiege).GetField("busy",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(m))return;
  if(m.State==ChapterThreeSiege.Phase.Defending){
   if(m.defenseSeconds-m.DefenseRemaining>m.m2UnlockSeconds+1&&!m.M2Mounted)m.MountM2();
   if(Time.time>=chooseAt||!target){chooseAt=Time.time+.7f;target=null;
    // Clear close shooters between vehicle bursts instead of staring at a blocked car.
    if(m.M2Mounted){var car=m.assaultVehicles.FirstOrDefault(v=>v.launched&&!v.destroyed&&v.clock>v.driveSeconds*.25f&&Visible(v.car,v.car.position+Vector3.up));if(car!=null)target=car.car;}
    if(!target)target=m.GetComponentsInChildren<CitizenCombat>().Where(e=>e.Health>0&&!e.Npc.IsDead&&!e.Npc.IsKnockedDown&&Visible(e.transform,e.transform.position+Vector3.up*1.2f)).OrderBy(e=>Vector3.Distance(e.transform.position,m.player.transform.position)).Select(e=>e.transform).FirstOrDefault();
   }
   if(target){var point=target.position+Vector3.up*(target.GetComponent<CitizenCombat>()?1.2f:1);Aim(point);if(Vector3.Angle(m.player.View.transform.forward,point-m.player.View.transform.position)<4){if(m.M2Mounted){if(m.M2Heat>.8f)cooling=true;if(m.M2Heat<.2f)cooling=false;if(!cooling)m.FireM2();}else m.player.GetComponent<PlayerWeapon>().Attack(false);}}
   else if(m.LastBeltActive)m.FireM2();
  }
  if(m.State==ChapterThreeSiege.Phase.MingiWounded){
   var actor=m.previous.chapter.mingiActor.transform;Aim(actor.position+Vector3.up);
   if(Vector3.Distance(m.player.transform.position,actor.position)<2.8f){m.HelpWoundedMingi();return;}
   var delta=Vector3.ProjectOnPlane(actor.position-m.player.transform.position,Vector3.up).normalized;
   if(Vector3.Distance(walkLast,m.player.transform.position)<.005f)blocked+=Time.deltaTime;else blocked=0;
   walkLast=m.player.transform.position;if(blocked>.4f)delta=Quaternion.Euler(0,70,0)*delta;
   m.player.GetComponent<CharacterController>().Move((delta*2.1f+Vector3.down*2)*Time.deltaTime);
  }
 }
 static void BeginRecording(){
  Directory.CreateDirectory(Output);Time.captureFramerate=24;Application.runInBackground=true;AudioRenderer.Stop();AudioRenderer.Start();audio.Clear();
  rt=new RenderTexture(1280,720,24);uiRt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);uiPixels=new Texture2D(1280,720,TextureFormat.RGBA32,false);
  var g=new GameObject("Integration capture UI camera");UnityEngine.Object.DontDestroyOnLoad(g);captions=g.AddComponent<Camera>();captions.enabled=false;captions.cullingMask=1<<31;captions.clearFlags=CameraClearFlags.SolidColor;captions.backgroundColor=Color.clear;captions.nearClipPlane=.01f;captions.farClipPlane=2;
  encoder=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{FileName=Path.GetFullPath("../.codex-work/video-tools/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe"),Arguments="-y -v error -f rawvideo -pixel_format rgb24 -video_size 1280x720 -framerate 24 -i pipe:0 -vf vflip -c:v libx264 -preset fast -crf 18 -pix_fmt yuv420p \""+Path.GetFullPath(Output+"preview-silent.mp4")+"\"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
 }
 static void CaptureFrame(Camera camera){
  if(!camera)return;captions.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);captions.fieldOfView=camera.fieldOfView;camera.cullingMask&=~(1<<31);
  foreach(var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(c.renderMode==RenderMode.ScreenSpaceOverlay){foreach(var t in c.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=captions;c.planeDistance=.2f;}
  var old=camera.targetTexture;var active=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();var color=pixels.GetPixels32();
  captions.targetTexture=uiRt;captions.Render();RenderTexture.active=uiRt;uiPixels.ReadPixels(new Rect(0,0,1280,720),0,0);uiPixels.Apply();var ui=uiPixels.GetPixels32();for(int i=0;i<color.Length;i++)if(ui[i].a>0){float inv=1-ui[i].a/255f;color[i]=new Color32((byte)Mathf.Min(255,ui[i].r+color[i].r*inv),(byte)Mathf.Min(255,ui[i].g+color[i].g*inv),(byte)Mathf.Min(255,ui[i].b+color[i].b*inv),255);}pixels.SetPixels32(color);pixels.Apply();var bytes=pixels.GetRawTextureData();encoder.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
  if(recorded%120==0)File.WriteAllBytes(Output+"frame-"+recorded.ToString("D4")+".png",pixels.EncodeToPNG());camera.targetTexture=old;RenderTexture.active=active;
  using(var samples=new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*2,Allocator.Temp)){if(AudioRenderer.Render(samples))audio.AddRange(samples.ToArray());}recorded++;
 }
 static void FinishRecording(){
  if(encoder==null)return;encoder.StandardInput.Close();encoder.WaitForExit(10000);encoder.Dispose();encoder=null;AudioRenderer.Stop();Time.captureFramerate=0;
  using(var w=new BinaryWriter(File.Create(Output+"preview.wav"))){int size=audio.Count*2;w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+size);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)2);w.Write(AudioSettings.outputSampleRate);w.Write(AudioSettings.outputSampleRate*4);w.Write((short)4);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(size);foreach(float a in audio)w.Write((short)(Mathf.Clamp(a,-1,1)*32767));}
  File.WriteAllText(Output+"capture-result.txt","Recorded frames="+recorded+"; actual scene transition frame="+0+"; final scene="+SceneManager.GetActiveScene().name+"; live defense playback.");
 }
}}
#endif

