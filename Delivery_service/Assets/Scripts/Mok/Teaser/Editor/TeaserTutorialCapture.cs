#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Collections;
using Object=UnityEngine.Object;
namespace DeliveryService.Mok.Editor
{
    [InitializeOnLoad] public static partial class TeaserFilmCapture
    {
        const string TutorialKey="Mok.TeaserTutorialV10";
        static IEnumerator tutorial;
        static int lastTutorialFrame=-1;
        static readonly List<float> tutorialAudio=new List<float>();
        static TeaserFilmCapture(){EditorApplication.update+=TutorialPoll;EditorApplication.playModeStateChanged+=TutorialState;}
        public static void CaptureActualTutorial()
        {
            Directory.CreateDirectory(Output);SessionState.SetBool(TutorialKey,true);
            EditorSceneManager.OpenScene("Assets/Scenes/BankPrologue.unity");EditorApplication.EnterPlaymode();
        }
        static void TutorialState(PlayModeStateChange state)
        {
            if(!SessionState.GetBool(TutorialKey,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode){Application.runInBackground=true;tutorial=TutorialRun();}
            if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(TutorialKey,false);EditorApplication.Exit(File.Exists(Output+"tutorial-error.txt")?1:0);}
        }
        static void TutorialPoll()
        {
            if(tutorial==null||!EditorApplication.isPlaying||Time.frameCount==lastTutorialFrame)return;
            lastTutorialFrame=Time.frameCount;
            try{if(tutorial.MoveNext())return;}
            catch(Exception e){File.WriteAllText(Output+"tutorial-error.txt",e.ToString());Debug.LogException(e);}
            tutorial=null;Time.captureFramerate=0;EditorApplication.ExitPlaymode();
        }
        static IEnumerator TutorialRun()
        {
            for(int n=0;n<35;n++)yield return null;
            var bank=Object.FindFirstObjectByType<BankPrologue>();bank.StopAllCoroutines();bank.autoEnterGame=false;
            bank.player.view.enabled=false;bank.filmCamera.enabled=true;bank.accomplice.Board();
            typeof(BankPrologue).GetMethod("BeginDriving",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(bank,null);
            bank.drive.ExternalInput=true;bank.drive.ResetToRoad();bank.drive.SetInput(1,0);
            // Capture at a finer physics step: high-speed vehicle impacts must not
            // pull connected limbs apart between solver updates.
            Time.fixedDeltaTime=1f/120f;
            foreach(var rag in Object.FindObjectsByType<PrologueRagdoll>(FindObjectsSortMode.None)){
                foreach(var body in rag.bodies){
                    body.solverIterations=24;body.solverVelocityIterations=12;
                    body.maxDepenetrationVelocity=3;
                }
                foreach(var joint in rag.GetComponentsInChildren<CharacterJoint>(true)){
                    joint.enableProjection=true;joint.projectionDistance=.015f;joint.projectionAngle=5;
                    joint.enablePreprocessing=false;
                }
            }
            camera=bank.filmCamera;Time.captureFramerate=30;
            foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))canvas.enabled=false;
            var config=AudioSettings.GetConfiguration();config.speakerMode=AudioSpeakerMode.Stereo;AudioSettings.Reset(config);AudioRenderer.Start();tutorialAudio.Clear();
            var log=new System.Text.StringBuilder("Actual BankPrologue gameplay, external throttle only. Original roadblocks and collision logic.\n");
            var seen=new HashSet<int>();Open("02-actual-tutorial-full");
            for(int i=0;i<450;i++)
            {
                yield return null;
                foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))canvas.enabled=false;
                bank.drive.SetInput(1,0);Frame("actual-tutorial");
                foreach(var guard in bank.roadPolice)if(guard.VehicleStruck&&seen.Add(guard.GetInstanceID()))log.AppendLine("guard "+i/30f+" "+guard.name);
                foreach(var car in Object.FindObjectsByType<PrologueRoadblockCar>(FindObjectsSortMode.None))if(car.Cleared&&seen.Add(car.GetInstanceID()))log.AppendLine("car "+i/30f+" "+car.name);
                int count=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                using(var samples=new NativeArray<float>(count,Allocator.Temp)){if(AudioRenderer.Render(samples))tutorialAudio.AddRange(samples.ToArray());}
            }
            Close();AudioRenderer.Stop();
            using(var writer=new BinaryWriter(File.Create(Output+"tutorial-audio.wav"))){int bytes=tutorialAudio.Count*2;writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+bytes);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)2);writer.Write(AudioSettings.outputSampleRate);writer.Write(AudioSettings.outputSampleRate*4);writer.Write((short)4);writer.Write((short)16);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(bytes);foreach(float s in tutorialAudio)writer.Write((short)(Mathf.Clamp(s,-1,1)*32767));}
            log.AppendLine("Final position "+bank.getawayCar.position);File.WriteAllText(Output+"tutorial-events.txt",log.ToString());
        }
    }
}
#endif
