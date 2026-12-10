#if UNITY_EDITOR
using System;using System.IO;using System.Collections;using UnityEngine;using UnityEngine.SceneManagement;using UnityEditor;using DeliveryService.Woong.Ch4;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad] public static class ChapterThreeDepartureCheck {
 static IEnumerator run;static double began;static int frame;
 static ChapterThreeDepartureCheck(){EditorApplication.update+=Poll;}
 static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
 if(!EditorApplication.isPlaying){run=null;if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists("Logs/departure-check.txt")){File.Delete("Logs/departure-check.txt");SessionState.SetBool("Departure.Check",true);EditorApplication.EnterPlaymode();}return;}
 if(!SessionState.GetBool("Departure.Check",false))return;if(run==null){run=Run();began=EditorApplication.timeSinceStartup;}
 if(frame==Time.frameCount)return;frame=Time.frameCount;try{if(EditorApplication.timeSinceStartup-began>600)throw new Exception("Transition timeout");if(run.MoveNext())return;File.AppendAllText("Logs/departure-check-result.txt","PASS completed\n");}catch(Exception e){File.AppendAllText("Logs/departure-check-result.txt",e+"\n");Debug.LogException(e);}SessionState.SetBool("Departure.Check",false);run=null;EditorApplication.ExitPlaymode();}
 static IEnumerator Run(){File.WriteAllText("Logs/departure-check-result.txt","");for(int i=0;i<20;i++)yield return null;var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();var prep=m.DeveloperPrepareDefense();while(prep.MoveNext())yield return null;
 if(File.Exists("Logs/departure-arrival-only.txt")){File.Delete("Logs/departure-arrival-only.txt");typeof(ChapterThreeSiege).GetField("<ChapterFourArrivalPending>k__BackingField",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).SetValue(null,true);typeof(ChapterThreeSiege).GetField("arrivalDossierPrefab",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).SetValue(null,AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Yun/Art/Safehouse/TravelDossier.prefab"));}
 else {if(File.Exists("Logs/departure-record.txt")){File.Delete("Logs/departure-record.txt");ChapterFourBridgeRecording.Begin();}m.PreviewSafehouseOnly();m.farewellLoadNextScene=true;float start=Time.time;int shot=0;
 while(!m.SafehouseFinished){if(Time.time-start>55+shot*3){ScreenCapture.CaptureScreenshot("Logs/departure-"+shot+".png");shot++;}yield return null;}
 if(!ChapterThreeSiege.ChapterFourArrivalPending)throw new Exception("Arrival not armed");File.AppendAllText("Logs/departure-check-result.txt","PASS safehouse departure finished and arrival armed\n");
 }
 GameEndingCinematic.LoadStorySceneAfterBlack("Ch_4");while(SceneManager.GetActiveScene().name!="Ch_4")yield return null;
 Ch4PlayerMotor motor=null;while(!motor){motor=UnityEngine.Object.FindFirstObjectByType<Ch4PlayerMotor>();yield return null;}
 bool locked=false;float t=Time.time;int capture=0;while(Time.time-t<9){locked|=motor.ControlLocked;if(Time.time-t>capture*.6f){ScreenCapture.CaptureScreenshot("Logs/arrival-frame-"+capture+".png");var paper=GameObject.Find("TravelDossier(Clone)");File.AppendAllText("Logs/departure-check-result.txt","Frame "+capture+" paper="+(paper?paper.transform.position.ToString():"none")+"\n");capture++;}if(Time.time-t>2&&Time.time-t<2.1f)ScreenCapture.CaptureScreenshot("Logs/arrival-dossier.png");yield return null;}
 if(!locked||motor.ControlLocked||!motor.PlayerCamera.enabled||ChapterThreeSiege.ChapterFourArrivalPending)throw new Exception("Arrival camera/control handoff failed");ScreenCapture.CaptureScreenshot("Logs/arrival-gameplay.png");File.AppendAllText("Logs/departure-check-result.txt","PASS Ch4 arrival locked during reveal; player camera/control restored; first mission active\n");yield return null;
 }
}}
#endif
