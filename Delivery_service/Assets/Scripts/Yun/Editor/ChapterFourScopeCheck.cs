#if UNITY_EDITOR
using System;using System.IO;using System.Collections;using System.Reflection;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine.InputSystem;using UnityEngine.InputSystem.LowLevel;using DeliveryService.Mok;using DeliveryService.Woong.Ch4;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad]public static class ChapterFourScopeCheck {
 static IEnumerator run;static int frame;static double began;
 static ChapterFourScopeCheck(){EditorApplication.update+=Poll;}
 static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
 if(!EditorApplication.isPlaying){run=null;if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists("Logs/ch4-scope-check.txt")){File.Delete("Logs/ch4-scope-check.txt");SessionState.SetString("Ch4.PreviousScene",UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);EditorSceneManager.OpenScene("Assets/Scripts/Woong/Scripts/4Cp/Ch_4.unity");SessionState.SetBool("Ch4.ScopeCheck",true);EditorApplication.EnterPlaymode();}else if(!EditorApplication.isPlayingOrWillChangePlaymode&&SessionState.GetBool("Ch4.Restore",false)){SessionState.SetBool("Ch4.Restore",false);EditorSceneManager.OpenScene(SessionState.GetString("Ch4.PreviousScene","Assets/Scenes/YamajakiChapter.unity"));}return;}
 if(!SessionState.GetBool("Ch4.ScopeCheck",false))return;if(run==null){run=Run();began=EditorApplication.timeSinceStartup;}if(frame==Time.frameCount)return;frame=Time.frameCount;
 try{if(EditorApplication.timeSinceStartup-began>180)throw new Exception("Timeout");if(run.MoveNext())return;Log("PASS completed");}catch(Exception e){Log(e.ToString());}SessionState.SetBool("Ch4.ScopeCheck",false);SessionState.SetBool("Ch4.Restore",true);run=null;EditorApplication.ExitPlaymode();}
 static void Log(string s)=>File.AppendAllText("Logs/ch4-scope-result.txt",s+"\n");static void Require(bool b,string s){if(!b)throw new Exception(s);Log("PASS "+s);}
 static void Press(Key key){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(key));}static void Release(){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());}
 static IEnumerator Run(){
 File.WriteAllText("Logs/ch4-scope-result.txt","");Ch4PlayerWeaponController w=null;while(!w){w=UnityEngine.Object.FindFirstObjectByType<Ch4PlayerWeaponController>();yield return null;}var m=w.GetComponent<Ch4PlayerMotor>();while(m.ControlLocked)yield return null;
 Cursor.lockState=CursorLockMode.Locked;w.SelectRifle(WeaponKind.M107);float t=Time.time;while(Time.time-t<.6f)yield return null;
 InputSystem.QueueStateEvent(Mouse.current,new MouseState().WithButton(MouseButton.Right));t=Time.time;while(Time.time-t<1)yield return null;
 Require(w.SniperScopeVisible,"M107 scope visible when aiming");Require(m.PlayerCamera.fieldOfView<24,"scope magnifies view");Directory.CreateDirectory("../Documents/Chapter4_Scope");ScreenCapture.CaptureScreenshot("../Documents/Chapter4_Scope/M107_Scope.png");yield return null;yield return null;
 Time.timeScale=0;Require(!w.SniperScopeVisible,"pause hides scope");Time.timeScale=1;
 var fire=typeof(Ch4PlayerWeaponController).GetMethod("FireRifle",BindingFlags.Instance|BindingFlags.NonPublic);var clock=typeof(Ch4PlayerWeaponController).GetField("weaponClock",BindingFlags.Instance|BindingFlags.NonPublic);fire.Invoke(w,new object[]{(float)clock.GetValue(w)});w.BeginRifleReload();Require(w.IsReloading&&!w.SniperScopeVisible,"reload hides scope");
 InputSystem.QueueStateEvent(Mouse.current,new MouseState());w.SelectRifle(WeaponKind.M249);Require(!w.SniperScopeVisible,"switch removes scope");
 var d=UnityEngine.Object.FindFirstObjectByType<Ch4MissionDirector>();d.StopAllCoroutines();var e=UnityEngine.Object.FindFirstObjectByType<Ch4EnemyUnit>();var vit=UnityEngine.Object.FindFirstObjectByType<Ch4PlayerVitality>();int hp=vit.CurrentHealth;
 var shot=typeof(Ch4EnemyUnit).GetMethod("FireProjectileTracer",BindingFlags.Instance|BindingFlags.NonPublic);for(int i=0;i<30;i++)shot.Invoke(e,new object[]{m.transform.position+Vector3.up,5,0f,.95f,Color.yellow,false});Require(vit.CurrentHealth==hp,"30 deliberately missed enemy shots cause no damage");yield return null;
 }
}}
#endif
