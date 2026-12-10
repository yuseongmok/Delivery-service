#if UNITY_EDITOR
using System;using System.IO;using System.Collections;using System.Reflection;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine.InputSystem;using UnityEngine.InputSystem.LowLevel;using DeliveryService.Mok;using DeliveryService.Woong.Ch4;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad]public static class ChapterFourWeaponCheck {
 static IEnumerator run;static int frame;static double began;
 static ChapterFourWeaponCheck(){EditorApplication.update+=Poll;}
 static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
 if(!EditorApplication.isPlaying){run=null;if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists("Logs/ch4-weapon-check.txt")){File.Delete("Logs/ch4-weapon-check.txt");SessionState.SetString("Ch4.PreviousScene",UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);EditorSceneManager.OpenScene("Assets/Scripts/Woong/Scripts/4Cp/Ch_4.unity");SessionState.SetBool("Ch4.WeaponsCheck",true);EditorApplication.EnterPlaymode();}else if(!EditorApplication.isPlayingOrWillChangePlaymode&&SessionState.GetBool("Ch4.Restore",false)){SessionState.SetBool("Ch4.Restore",false);EditorSceneManager.OpenScene(SessionState.GetString("Ch4.PreviousScene","Assets/Scenes/YamajakiChapter.unity"));}return;}
 if(!SessionState.GetBool("Ch4.WeaponsCheck",false))return;if(run==null){run=Run();began=EditorApplication.timeSinceStartup;}if(frame==Time.frameCount)return;frame=Time.frameCount;
 try{if(EditorApplication.timeSinceStartup-began>180)throw new Exception("Timeout");if(run.MoveNext())return;Log("PASS completed");}catch(Exception e){Log(e.ToString());}SessionState.SetBool("Ch4.WeaponsCheck",false);SessionState.SetBool("Ch4.Restore",true);run=null;EditorApplication.ExitPlaymode();}
 static void Log(string s)=>File.AppendAllText("Logs/ch4-weapons-result.txt",s+"\n");static void Require(bool b,string s){if(!b)throw new Exception(s);Log("PASS "+s);}
 static void Press(Key key){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(key));}static void Release(){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());}
 static IEnumerator Run(){File.WriteAllText("Logs/ch4-weapons-result.txt","");Ch4PlayerWeaponController w=null;while(!w){w=UnityEngine.Object.FindFirstObjectByType<Ch4PlayerWeaponController>();yield return null;}var m=w.GetComponent<Ch4PlayerMotor>();while(m.ControlLocked)yield return null;float t=Time.time;while(Time.time-t<1)yield return null;Cursor.lockState=CursorLockMode.Locked;
 Require(GameObject.Find("Crosshair")!=null,"crosshair constructed");
 Require(w.SelectedWeapon==WeaponKind.M249&&w.MagazineAmmo==100,"M249 equipped with full magazine");foreach(var tr in w.GetComponentsInChildren<Transform>(true))if(tr.name=="AimdotCanvas")Require(!tr.gameObject.activeInHierarchy,"black aim dot hidden");
 Directory.CreateDirectory("../Documents/Chapter4_Weapons");ScreenCapture.CaptureScreenshot("../Documents/Chapter4_Weapons/M249.png");yield return null;yield return null;
 Press(Key.Digit1);yield return null;yield return null;Release();yield return null;Require(w.SelectedWeapon==WeaponKind.M107,"1 selects M107");t=Time.time;while(Time.time-t<.6f)yield return null;ScreenCapture.CaptureScreenshot("../Documents/Chapter4_Weapons/M107.png");yield return null;yield return null;
 InputSystem.QueueStateEvent(Mouse.current,new MouseState().WithButton(MouseButton.Right));t=Time.time;while(Time.time-t<1)yield return null;Require(m.PlayerCamera.fieldOfView<24,"M107 aim zoom");ScreenCapture.CaptureScreenshot("../Documents/Chapter4_Weapons/M107_Aim.png");yield return null;yield return null;InputSystem.QueueStateEvent(Mouse.current,new MouseState());t=Time.time;while(Time.time-t<.5f)yield return null;
 var fire=typeof(Ch4PlayerWeaponController).GetMethod("FireRifle",BindingFlags.Instance|BindingFlags.NonPublic);var clock=typeof(Ch4PlayerWeaponController).GetField("weaponClock",BindingFlags.Instance|BindingFlags.NonPublic);
 var coordinator=Ch4CombatCoordinator.Instance;var remaining=typeof(Ch4CombatCoordinator).GetField("<BulletTimeRemaining>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic);float oldScale=Time.timeScale;bool wasEnabled=coordinator.enabled;
 try{coordinator.enabled=false;remaining.SetValue(coordinator,4f);Time.timeScale=.3f;float before=(float)clock.GetValue(w),real=Time.unscaledTime;while(Time.unscaledTime-real<1f)yield return null;float elapsed=Time.unscaledTime-real,advance=(float)clock.GetValue(w)-before;Require(Mathf.Abs(advance-elapsed)<.15f,"bullet time: weapon clock advances at real-time rate while world runs at 0.3x");}
 finally{Time.timeScale=oldScale;remaining.SetValue(coordinator,0f);coordinator.enabled=wasEnabled;}
 for(int i=0;i<10;i++){fire.Invoke(w,new object[]{(float)clock.GetValue(w)});t=Time.time;while(Time.time-t<1.2f)yield return null;}
 Require(w.MagazineAmmo==0&&w.IsReloading,"empty M107 automatically reloads");while(w.IsReloading)yield return null;Require(w.MagazineAmmo==10,"M107 reload supplies 10 rounds");
 Press(Key.Digit2);yield return null;yield return null;Release();yield return null;Require(w.SelectedWeapon==WeaponKind.M249,"2 selects M249");t=Time.time;while(Time.time-t<.6f)yield return null;
 fire.Invoke(w,new object[]{(float)clock.GetValue(w)});Require(w.MagazineAmmo==99,"M249 shot consumes round");Press(Key.R);yield return null;yield return null;Release();yield return null;Require(w.IsReloading,"R starts M249 reload");ScreenCapture.CaptureScreenshot("../Documents/Chapter4_Weapons/Reload.png");
 InputSystem.QueueStateEvent(Mouse.current,new MouseState{scroll=new Vector2(0,-120)});yield return null;yield return null;InputSystem.QueueStateEvent(Mouse.current,new MouseState());yield return null;Require(w.SelectedWeapon==WeaponKind.M107&&!w.IsReloading,"wheel switches and cancels reload safely");
 t=Time.time;while(Time.time-t<.6f)yield return null;w.SelectRifle(WeaponKind.M249);Require(w.MagazineAmmo==99,"switch preserves magazine");t=Time.time;while(Time.time-t<.6f)yield return null;w.BeginRifleReload();while(w.IsReloading)yield return null;Require(w.MagazineAmmo==100,"M249 reload supplies 100 rounds");
 m.SetControlLocked(true);w.SelectRifle(WeaponKind.M107);Require(w.SelectedWeapon==WeaponKind.M249,"cinematic lock blocks switch");m.SetControlLocked(false);w.ResetWeaponStateForRetry();Require(!w.IsReloading&&!w.IsSwitching&&w.MagazineAmmo==100,"retry restores usable weapon state");
 var d=UnityEngine.Object.FindFirstObjectByType<Ch4MissionDirector>();Require(d.allyHeliArrivalRadioLines[0].speaker.Contains("실장"),"saved rescue dialogue uses manager");
 // Exercise the real rescue arrival routine with the saved manager helicopter.
 d.StopAllCoroutines();var stage=typeof(Ch4MissionDirector).GetMethod("Phase_AllyHeliBoardingAndFlyaway",BindingFlags.Instance|BindingFlags.NonPublic);d.StartCoroutine((IEnumerator)stage.Invoke(d,null));
 t=Time.time;while(Time.time-t<10)yield return null;
 var heli=GameObject.Find("Ch4_AllyRescueHeli");Require(heli!=null,"rescue helicopter spawned");var pilot=heli.transform.Find("실장 · 조종석");Require(pilot!=null&&pilot.gameObject.activeInHierarchy,"manager present in cockpit");
 var film=UnityEngine.Object.FindFirstObjectByType<Ch4CutscenePlayer>();var focus=heli.transform.TransformPoint(new Vector3(0,1.5f,2.1f));var view=focus+heli.transform.forward*4+heli.transform.right*2;
 film.ActivateCutsceneCamera(m.PlayerCamera,view,Quaternion.LookRotation(focus-view),48);t=Time.time;while(Time.time-t<1)yield return null;ScreenCapture.CaptureScreenshot("../Documents/Chapter4_Weapons/ManagerHelicopter.png");yield return null;yield return null;
 d.RequestSkipCurrentPhase();t=Time.time;while(Time.time-t<3)yield return null;Require(d.CurrentPhase==Ch4MissionPhase.Cutscene4_BoardingAndFlyaway,"rescue boarding cinematic starts");d.StopAllCoroutines();
 yield return null;}
}}
#endif

