#if UNITY_EDITOR
using System;using System.IO;using System.Collections;using System.Reflection;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine.InputSystem;using UnityEngine.InputSystem.LowLevel;using DeliveryService.Mok;using DeliveryService.Woong.Ch4;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad]public static class ChapterFourAbilityCheck {
 static IEnumerator run;static int frame;static double began;
 static ChapterFourAbilityCheck(){EditorApplication.update+=Poll;}
 static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
 if(!EditorApplication.isPlaying){run=null;if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists("Logs/ch4-ability-check.txt")){File.Delete("Logs/ch4-ability-check.txt");SessionState.SetString("Ch4.PreviousScene",UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);EditorSceneManager.OpenScene("Assets/Scripts/Woong/Scripts/4Cp/Ch_4.unity");SessionState.SetBool("Ch4.AbilityCheck",true);EditorApplication.EnterPlaymode();}else if(!EditorApplication.isPlayingOrWillChangePlaymode&&SessionState.GetBool("Ch4.Restore",false)){SessionState.SetBool("Ch4.Restore",false);EditorSceneManager.OpenScene(SessionState.GetString("Ch4.PreviousScene","Assets/Scenes/YamajakiChapter.unity"));}return;}
 if(!SessionState.GetBool("Ch4.AbilityCheck",false))return;if(run==null){run=Run();began=EditorApplication.timeSinceStartup;}if(frame==Time.frameCount)return;frame=Time.frameCount;
 try{if(EditorApplication.timeSinceStartup-began>180)throw new Exception("Timeout");if(run.MoveNext())return;Log("PASS completed");}catch(Exception e){Log(e.ToString());}SessionState.SetBool("Ch4.AbilityCheck",false);SessionState.SetBool("Ch4.Restore",true);run=null;EditorApplication.ExitPlaymode();}
 static void Log(string s)=>File.AppendAllText("Logs/ch4-ability-result.txt",s+"\n");static void Require(bool b,string s){if(!b)throw new Exception(s);Log("PASS "+s);}
 static void Press(Key key){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(key));}static void Release(){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());}
 static IEnumerator Run(){
 File.WriteAllText("Logs/ch4-ability-result.txt","");Ch4PlayerWeaponController w=null;while(!w){w=UnityEngine.Object.FindFirstObjectByType<Ch4PlayerWeaponController>();yield return null;}var m=w.GetComponent<Ch4PlayerMotor>();while(m.ControlLocked)yield return null;
 var d=UnityEngine.Object.FindFirstObjectByType<Ch4MissionDirector>();d.StopAllCoroutines();typeof(Ch4MissionDirector).GetField("<CurrentPhase>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(d,Ch4MissionPhase.CombatPart1);
 var c=Ch4CombatCoordinator.Instance;yield return null;yield return null;Require(c.CanUseBulletTime,"available during meeting hall combat");Press(Key.F);yield return null;yield return null;Release();Require(c.BulletTimeActive&&Mathf.Abs(Time.timeScale-.3f)<.01f,"F starts bullet time");
 Directory.CreateDirectory("../Documents/Chapter4_Gunner");ScreenCapture.CaptureScreenshot("../Documents/Chapter4_Gunner/BulletTime.png");yield return null;
 float remain=c.BulletTimeRemaining;Time.timeScale=0;float t=Time.realtimeSinceStartup;while(Time.realtimeSinceStartup-t<.5f)yield return null;Require(Mathf.Abs(c.BulletTimeRemaining-remain)<.05f,"pause preserves ability timer");Time.timeScale=.3f;
 while(c.BulletTimeActive)yield return null;Require(Mathf.Abs(Time.timeScale-1)<.01f&&c.BulletTimeCooldownRemaining>17,"time restored and cooldown starts");Require(!c.TryBulletTime(),"cooldown blocks repeated use");
 Require(d.allyHeliBoardingLines[2].text.Contains("따라가")&&!d.allyHeliBoardingLines[2].text.Contains("요"),"saved boarding dialogue informal");Require(d.allyHeliArrivalRadioLines[0].text.Contains("포기"),"saved surprise rescue dialogue");
 var field=typeof(Ch4CombatCoordinator).GetField("combatMusic",BindingFlags.Instance|BindingFlags.NonPublic);Require(((DeliveryService.Yun.Audio.SoundHandle)field.GetValue(c)).IsPlaying,"combat music playing");
 }
}}
#endif
