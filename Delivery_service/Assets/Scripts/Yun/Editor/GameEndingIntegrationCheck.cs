#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Unity.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad] public static class GameEndingIntegrationCheck {
 const string Key="Yun.Ending.Integration";static float started;static bool hit;static int frame=-1;
 const string Output="../Documents/Chapter4_Ending_Connection_v9/";static bool recording;static int recorded,endingAt=-1;static System.Diagnostics.Process encoder;static Camera captions;static RenderTexture rt,uiRt;static Texture2D pixels,uiPixels;static readonly List<float> audio=new List<float>();
 static GameEndingIntegrationCheck(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=State;}
 public static void Run(){SessionState.SetBool(Key,true);EditorSceneManager.OpenScene("Assets/Scripts/Woong/Scripts/helicopter/Helicopter.unity");EditorApplication.EnterPlaymode();}
 static void State(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){started=Time.realtimeSinceStartup;hit=false;recorded=0;endingAt=-1;recording=SessionState.GetBool("Yun.Ending.RecordConnection",false);}if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Key,false);SessionState.SetBool("Yun.Ending.RecordConnection",false);EditorSceneManager.OpenScene("Assets/Scenes/GameEnding.unity");}}
 static void Tick(){if(!EditorApplication.isPlaying){if(!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&File.Exists("Logs/ending-record.txt")){File.Delete("Logs/ending-record.txt");SessionState.SetBool("Yun.Ending.RecordConnection",true);Run();}else if(!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&File.Exists("Logs/ending-check.txt")){File.Delete("Logs/ending-check.txt");Run();}return;}if(!SessionState.GetBool(Key,false)||frame==Time.frameCount)return;frame=Time.frameCount;
 try {
  if(SceneManager.GetActiveScene().name=="GameEnding"){
   var ending=UnityEngine.Object.FindFirstObjectByType<GameEndingCinematic>();if(ending&&ending.Stage!=null&&!DeliveryService.Woong.Ch4.Ch4AsyncSceneLoader.IsLoading){File.WriteAllText("Logs/Ending-integration-result.txt","PASS: Helicopter boss received lethal test damage; actual mission director loaded GameEnding. Active cinematic="+ending.Stage+"; camera="+ending.view.enabled+"; timeScale="+Time.timeScale);if(!recording){EditorApplication.ExitPlaymode();return;}if(endingAt<0){endingAt=recorded;File.WriteAllText(Output+"transition.txt","Actual GameEnding scene loaded at recorded frame "+recorded);}ending.Preview=true;CaptureFrame(ending.view);if(recorded-endingAt>=1350){FinishRecording();EditorApplication.ExitPlaymode();}}return;
  }
  if(Keyboard.current!=null)InputSystem.QueueStateEvent(Keyboard.current,!recording||encoder==null?(frame%4==0?new KeyboardState(UnityEngine.InputSystem.Key.F8,UnityEngine.InputSystem.Key.F):new KeyboardState()):new KeyboardState());
  var enemy=UnityEngine.Object.FindFirstObjectByType<EnemyHelicopterAI>();
  if(enemy&&enemy.State!=EnemyHelicopterAI.AIState.IdleWaiting){
   if(recording){var player=UnityEngine.Object.FindFirstObjectByType<PlayerHelicopterController>();if(encoder==null)BeginRecording();if(Mouse.current!=null)InputSystem.QueueStateEvent(Mouse.current,new MouseState{buttons=(ushort)(recorded<180?1:0)});CaptureFrame(player.helicopterCamera);}
   if(!hit&&(!recording||recorded>=180)){enemy.TakeDamage(enemy.maxHealth+1,enemy.transform.position);hit=true;}
  }
  if(Time.realtimeSinceStartup-started>240)throw new Exception("Ending transition did not complete before timeout; killed="+hit);
 }catch(Exception e){File.WriteAllText("Logs/Ending-integration-result.txt","FAIL: "+e);if(encoder!=null)FinishRecording();EditorApplication.ExitPlaymode();}}
 static void BeginRecording(){
  Directory.CreateDirectory(Output);Time.captureFramerate=30;Application.runInBackground=true;AudioRenderer.Start();audio.Clear();
  rt=new RenderTexture(1280,720,24);uiRt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);uiPixels=new Texture2D(1280,720,TextureFormat.RGBA32,false);
  var g=new GameObject("Integration capture UI camera");UnityEngine.Object.DontDestroyOnLoad(g);captions=g.AddComponent<Camera>();captions.enabled=false;captions.cullingMask=1<<31;captions.clearFlags=CameraClearFlags.SolidColor;captions.backgroundColor=Color.clear;captions.nearClipPlane=.01f;captions.farClipPlane=2;
  encoder=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{FileName=Path.GetFullPath("../.codex-work/video-tools/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe"),Arguments="-y -v error -f rawvideo -pixel_format rgb24 -video_size 1280x720 -framerate 30 -i pipe:0 -vf vflip -c:v libx264 -preset fast -crf 18 -pix_fmt yuv420p \""+Path.GetFullPath(Output+"preview-silent.mp4")+"\"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
 }
 static void CaptureFrame(Camera camera){
  if(!camera)return;captions.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);captions.fieldOfView=camera.fieldOfView;camera.cullingMask&=~(1<<31);
  foreach(var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(c.renderMode==RenderMode.ScreenSpaceOverlay){foreach(var t in c.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=captions;c.planeDistance=.2f;}
  var old=camera.targetTexture;var active=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();var color=pixels.GetPixels32();
  captions.targetTexture=uiRt;captions.Render();RenderTexture.active=uiRt;uiPixels.ReadPixels(new Rect(0,0,1280,720),0,0);uiPixels.Apply();var ui=uiPixels.GetPixels32();for(int i=0;i<color.Length;i++)if(ui[i].a>0){float inv=1-ui[i].a/255f;color[i]=new Color32((byte)Mathf.Min(255,ui[i].r+color[i].r*inv),(byte)Mathf.Min(255,ui[i].g+color[i].g*inv),(byte)Mathf.Min(255,ui[i].b+color[i].b*inv),255);}pixels.SetPixels32(color);pixels.Apply();var bytes=pixels.GetRawTextureData();encoder.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
  if(recorded%60==0)File.WriteAllBytes(Output+"frame-"+recorded.ToString("D4")+".png",pixels.EncodeToPNG());camera.targetTexture=old;RenderTexture.active=active;
  using(var samples=new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame()*2,Allocator.Temp)){if(AudioRenderer.Render(samples))audio.AddRange(samples.ToArray());}recorded++;
 }
 static void FinishRecording(){
  if(encoder==null)return;encoder.StandardInput.Close();encoder.WaitForExit(10000);encoder.Dispose();encoder=null;AudioRenderer.Stop();Time.captureFramerate=0;
  using(var w=new BinaryWriter(File.Create(Output+"preview.wav"))){int size=audio.Count*2;w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+size);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)2);w.Write(AudioSettings.outputSampleRate);w.Write(AudioSettings.outputSampleRate*4);w.Write((short)4);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(size);foreach(float a in audio)w.Write((short)(Mathf.Clamp(a,-1,1)*32767));}
  File.WriteAllText(Output+"result.txt","Recorded frames="+recorded+"; actual scene transition frame="+endingAt+"; final scene="+SceneManager.GetActiveScene().name+"; lethal damage injected for connection test only.");
 }
}}
#endif
