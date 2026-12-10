#if UNITY_EDITOR
using System;using System.IO;using System.Collections;using System.Reflection;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine.InputSystem;using UnityEngine.InputSystem.LowLevel;using DeliveryService.Mok;using DeliveryService.Woong.Ch4;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad]public static class ChapterFourPresentationCheck {
 static IEnumerator run;static int frame;static double began;
 static ChapterFourPresentationCheck(){EditorApplication.update+=Poll;}
 static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
 if(!EditorApplication.isPlaying){run=null;if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists("Logs/ch4-presentation-check.txt")){File.Delete("Logs/ch4-presentation-check.txt");SessionState.SetString("Ch4.PreviousScene",UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);EditorSceneManager.OpenScene("Assets/Scripts/Woong/Scripts/4Cp/Ch_4.unity");SessionState.SetBool("Ch4.PresentationCheck",true);EditorApplication.EnterPlaymode();}else if(!EditorApplication.isPlayingOrWillChangePlaymode&&SessionState.GetBool("Ch4.Restore",false)){SessionState.SetBool("Ch4.Restore",false);EditorSceneManager.OpenScene(SessionState.GetString("Ch4.PreviousScene","Assets/Scenes/YamajakiChapter.unity"));}return;}
 if(!SessionState.GetBool("Ch4.PresentationCheck",false))return;if(run==null){run=Run();began=EditorApplication.timeSinceStartup;}if(frame==Time.frameCount)return;frame=Time.frameCount;
 try{if(EditorApplication.timeSinceStartup-began>180)throw new Exception("Timeout");if(run.MoveNext())return;Log("PASS completed");}catch(Exception e){Log(e.ToString());}SessionState.SetBool("Ch4.PresentationCheck",false);SessionState.SetBool("Ch4.Restore",true);run=null;EditorApplication.ExitPlaymode();}
 static void Log(string s)=>File.AppendAllText("Logs/ch4-presentation-result.txt",s+"\n");static void Require(bool b,string s){if(!b)throw new Exception(s);Log("PASS "+s);}
 static void Press(Key key){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(key));}static void Release(){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());}
 static IEnumerator Run(){
 File.WriteAllText("Logs/ch4-presentation-result.txt","");Ch4PlayerWeaponController w=null;while(!w){w=UnityEngine.Object.FindFirstObjectByType<Ch4PlayerWeaponController>();yield return null;}var m=w.GetComponent<Ch4PlayerMotor>();while(m.ControlLocked)yield return null;
 var d=UnityEngine.Object.FindFirstObjectByType<Ch4MissionDirector>();d.StopAllCoroutines();var film=UnityEngine.Object.FindFirstObjectByType<Ch4CutscenePlayer>();var enemy=UnityEngine.Object.FindFirstObjectByType<Ch4EnemyUnit>();Require(enemy!=null,"enemy exists");enemy.SetCombatActive(true);
 var r=enemy.GetComponentInChildren<SkinnedMeshRenderer>();Require(r!=null,"enemy skinned renderer");var block=new MaterialPropertyBlock();r.GetPropertyBlock(block,0);bool empty=block.isEmpty;
 enemy.ReceiveCh4Damage(new Ch4DamageInfo{Damage=1,Direction=Vector3.forward,WeaponKind=WeaponKind.M249});yield return null;yield return null;r.GetPropertyBlock(block,0);Require(block.HasColor("_BaseColor")&&block.GetColor("_BaseColor").r>block.GetColor("_BaseColor").g,"actual bullet damage flashes red");
 float t=Time.time;while(Time.time-t<.3f)yield return null;r.GetPropertyBlock(block,0);Require(block.isEmpty==empty,"original property block restored");
 film.ActivateCutsceneCamera(m.PlayerCamera,enemy.transform.position+enemy.transform.forward*3+Vector3.up*1.5f,Quaternion.LookRotation(-enemy.transform.forward),52);
 bool done=false;film.StartCoroutine(CheckDialogue(film,()=>done=true));yield return null;yield return null;
 var f=typeof(Ch4CutscenePlayer).GetField("bodyText",BindingFlags.Instance|BindingFlags.NonPublic);var body=(UnityEngine.UI.Text)f.GetValue(film);Require(body.text.Contains("<color=")&&body.text.Contains("플레이어:"),"full sentence with speaker colour");Require(body.fontSize==30,"chapter one 30px subtitles");
 var hint=(GameObject)typeof(Ch4CutscenePlayer).GetField("controlsHintRoot",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(film);Require(!hint.activeSelf,"skip instruction hidden");Directory.CreateDirectory("../Documents/Chapter4_Presentation");t=Time.time;while(Time.time-t<.5f)yield return null;ScreenCapture.CaptureScreenshot("../Documents/Chapter4_Presentation/Dialogue.png");
 string pausedLine=body.text;Time.timeScale=0;t=Time.realtimeSinceStartup;while(Time.realtimeSinceStartup-t<.5f)yield return null;Require(body.text==pausedLine,"pause preserves current dialogue");Time.timeScale=1;
 while(!done)yield return null;Require(!film.IsPlaying,"automatic dialogue ends and releases overlay");
 int beats=0;film.StartCoroutine(film.PlayDialogueSequence(new[]{new Ch4DialogueLine("실장","여기서 기다릴게.","",3,"one"),new Ch4DialogueLine("플레이어","알았어.","",3,"two")},(tag,skip)=>beats++));t=Time.time;while(Time.time-t<.6f)yield return null;Press(Key.Space);yield return null;yield return null;Release();t=Time.time;while(Time.time-t<.5f)yield return null;Require(beats==2&&!film.IsPlaying,"skip preserves remaining action beats and releases overlay");
 enemy.SetCombatActive(true);enemy.ReceiveCh4Damage(new Ch4DamageInfo{Damage=1,Direction=Vector3.forward,WeaponKind=WeaponKind.M249});yield return null;yield return null;ScreenCapture.CaptureScreenshot("../Documents/Chapter4_Presentation/HitFlash.png");yield return null;yield return null;
 
 }
 static IEnumerator CheckDialogue(Ch4CutscenePlayer film,Action done){yield return film.PlayDialogueSequence(new[]{new Ch4DialogueLine("플레이어","여기서 끝내자."),new Ch4DialogueLine("실장","조심해. 내가 기다리고 있을게.")});done();}
}}
#endif
