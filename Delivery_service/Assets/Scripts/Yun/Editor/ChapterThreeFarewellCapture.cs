#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Collections;
using Object=UnityEngine.Object;
namespace DeliveryService.Yun.Editor
{
    // 저장된 게임 연출을 그대로 재생·녹화하는 에디터 검수 도구. 씬을 저장하지 않는다.
    [InitializeOnLoad] public static class ChapterThreeFarewellCapture
    {
        const string Key="Yun.Farewell.Capture";
        const string Output="../Documents/Chapter3_Farewell_v24/";
        static IEnumerator run; static int last=-1; static bool failed;
        static System.Diagnostics.Process encoder;
        static readonly List<float> audio=new List<float>();
        static ChapterThreeFarewellCapture(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=State;}
        public static void CaptureBridge(){SessionState.SetBool(Key+"Bridge",true);Capture();}
        public static void Capture(){Directory.CreateDirectory(Output);SessionState.SetBool(Key,true);EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");EditorApplication.EnterPlaymode();}
        static void State(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode)run=Run();if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Key,false);if(Application.isBatchMode)EditorApplication.Exit(failed?1:0);}}
        static void Poll(){if(run==null||!EditorApplication.isPlaying||last==Time.frameCount)return;last=Time.frameCount;try{if(run.MoveNext())return;}catch(Exception e){failed=true;Debug.LogException(e);File.WriteAllText(Output+"error.txt",e.ToString());}run=null;Time.captureFramerate=0;AudioRenderer.Stop();if(encoder!=null&&!encoder.HasExited){encoder.StandardInput.Close();encoder.WaitForExit(10000);}EditorApplication.ExitPlaymode();}
        static IEnumerator Run(){
            Application.runInBackground=true;
            for(int i=0;i<40;i++)yield return null;
            var siege=Object.FindFirstObjectByType<ChapterThreeSiege>();
            var prep=siege.DeveloperPrepareDefense();while(prep.MoveNext())yield return null;
            siege.StopAllCoroutines();siege.farewellLoadNextScene=false;
            var config=AudioSettings.GetConfiguration();config.speakerMode=AudioSpeakerMode.Stereo;AudioSettings.Reset(config);
            if(SessionState.GetBool(Key+"Bridge",false)){SessionState.SetBool(Key+"Bridge",false);siege.PreviewSafehouseOnly();}else siege.PreviewFarewell();yield return null;
            var camera=siege.conversationCamera;
            var captionCamera=new GameObject("Capture captions · after scene effects").AddComponent<Camera>();
            captionCamera.CopyFrom(camera);captionCamera.transform.SetParent(camera.transform,false);
            captionCamera.cullingMask=1<<31;captionCamera.nearClipPlane=.01f;captionCamera.farClipPlane=2;
            var captionData=captionCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>()??captionCamera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            captionData.renderType=UnityEngine.Rendering.Universal.CameraRenderType.Base;captionData.renderPostProcessing=false;
            captionCamera.clearFlags=CameraClearFlags.SolidColor;captionCamera.backgroundColor=Color.clear;
            var sceneData=camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camera.cullingMask&=~(1<<31);
            foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                if(canvas.renderMode==RenderMode.ScreenSpaceOverlay){
                    foreach(var child in canvas.GetComponentsInChildren<Transform>(true))child.gameObject.layer=31;
                    canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=captionCamera;canvas.planeDistance=.2f;
                }
            }
            Time.captureFramerate=30;
            AudioRenderer.Start();audio.Clear();
            var rt=new RenderTexture(1280,720,24);var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
            var uiRT=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);var uiPixels=new Texture2D(1280,720,TextureFormat.RGBA32,false);
            encoder=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{
                FileName=Path.GetFullPath("../.codex-work/video-tools/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe"),
                Arguments="-y -v error -f rawvideo -pixel_format rgb24 -video_size 1280x720 -framerate 30 -i pipe:0 -vf vflip -c:v libx264 -preset fast -crf 18 -pix_fmt yuv420p \""+Path.GetFullPath(Output+"preview-silent.mp4")+"\"",
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
            int frame=0;string lastAudio="";var audioReport=new System.Text.StringBuilder();
            while(!siege.FarewellFinished&&frame<6000){
                yield return null;
                var playing=new System.Collections.Generic.List<string>();
                foreach(var source in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))if(source.isPlaying&&!source.mute&&source.clip&&(source.clip.name.StartsWith("Safehouse")||source.clip.name.Contains("실내")||source.clip.name.StartsWith("Farewell")||source.clip.name=="BootStep"))playing.Add(source.clip.name);
                playing.Sort();string currentAudio=string.Join(",",playing);
                if(currentAudio!=lastAudio){audioReport.AppendLine((frame/30f).ToString("F3")+": "+currentAudio);lastAudio=currentAudio;}
                captionCamera.fieldOfView=camera.fieldOfView;
                var old=camera.targetTexture;var active=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();
                var scenePixels=pixels.GetPixels32();
                captionCamera.targetTexture=uiRT;captionCamera.Render();RenderTexture.active=uiRT;
                uiPixels.ReadPixels(new Rect(0,0,1280,720),0,0);uiPixels.Apply();var captions=uiPixels.GetPixels32();
                for(int i=0;i<scenePixels.Length;i++)if(captions[i].a>0){
                    float remaining=1-captions[i].a/255f;
                    scenePixels[i]=new Color32((byte)Mathf.Min(255,captions[i].r+scenePixels[i].r*remaining),(byte)Mathf.Min(255,captions[i].g+scenePixels[i].g*remaining),(byte)Mathf.Min(255,captions[i].b+scenePixels[i].b*remaining),255);
                }
                pixels.SetPixels32(scenePixels);pixels.Apply();
                var bytes=pixels.GetRawTextureData();encoder.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                if(frame%150==0)File.WriteAllBytes(Output+"frame-"+frame.ToString("D4")+".png",pixels.EncodeToPNG());
                if(frame==1380){
                    var report=new System.Text.StringBuilder();
                    foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))if(r.enabled&&r.gameObject.activeInHierarchy&&(r.bounds.size.magnitude>8||Vector3.Distance(r.bounds.center,camera.transform.position)<3))report.AppendLine(r.name+" parent="+(r.transform.parent?r.transform.parent.name:"ROOT")+" size="+r.bounds.size+" center="+r.bounds.center+" scale="+r.transform.lossyScale);
                    report.AppendLine("Mingi hand active="+siege.farewellMingiHand.activeInHierarchy+" renderer="+siege.farewellMingiHand.GetComponent<Renderer>().enabled+" scale="+siege.farewellMingiHand.transform.lossyScale);
                    File.WriteAllText(Output+"geometry.txt",report.ToString());
                }
                camera.targetTexture=old;RenderTexture.active=active;
                int count=AudioRenderer.GetSampleCountForCaptureFrame()*2;using(var samples=new NativeArray<float>(count,Allocator.Temp)){if(AudioRenderer.Render(samples))audio.AddRange(samples.ToArray());}
                frame++;
            }
            encoder.StandardInput.Close();encoder.WaitForExit(30000);encoder.Dispose();encoder=null;AudioRenderer.Stop();
            using(var w=new BinaryWriter(File.Create(Output+"preview.wav"))){int size=audio.Count*2;w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+size);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)2);w.Write(AudioSettings.outputSampleRate);w.Write(AudioSettings.outputSampleRate*4);w.Write((short)4);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(size);foreach(float a in audio)w.Write((short)(Mathf.Clamp(a,-1,1)*32767));}
            File.WriteAllText(Output+"result.txt","Finished="+siege.FarewellFinished+" frames="+frame+" shot="+siege.FarewellShotTime);
            File.WriteAllText(Output+"audio-timeline.txt",audioReport.ToString());
            if(!siege.FarewellFinished)throw new Exception("Farewell did not finish before capture limit.");
            Debug.Log("FAREWELL_CAPTURE_OK "+frame);
        }
    }
}
#endif
