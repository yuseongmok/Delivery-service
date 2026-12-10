#if UNITY_EDITOR
using System;using System.IO;using System.Collections;using System.Reflection;using UnityEngine;using UnityEditor;
namespace DeliveryService.Yun.Editor { public static partial class ChapterThreeSiegeSetup {
 [InitializeOnLoadMethod] static void RegisterNightCheck(){EditorApplication.update+=PollNightCheck;}
 static bool nightChecking;
 static void PollNightCheck(){if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;if(!EditorApplication.isPlaying){nightChecking=false;if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists("Logs/night-play-check.txt")){File.Delete("Logs/night-play-check.txt");SessionState.SetBool("Siege.NightCheck",true);EditorApplication.EnterPlaymode();}return;}if(nightChecking||!SessionState.GetBool("Siege.NightCheck",false))return;var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();if(!m)return;nightChecking=true;m.StartCoroutine(NightCheck(m));}
 static IEnumerator NightCheck(ChapterThreeSiege m){yield return m.DeveloperPrepareDefense();SetHeavyReviewSize();
 var type=typeof(ChapterThreeSiege);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
 type.GetField("<State>k__BackingField",flags).SetValue(m,ChapterThreeSiege.Phase.Defending);type.GetMethod("InitializeBattle",flags).Invoke(m,null);type.GetMethod("SetFrontClosed",flags).Invoke(m,new object[]{0f});m.m2UnlockSeconds=0;
 yield return null;yield return null;
 bool shown=m.escapeMarker.gameObject.activeSelf&&m.escapeMarker.text.Contains("M2");File.WriteAllText("Logs/night-play-result.txt",(shown?"PASS":"FAIL")+" M2 ready marker\n");
 m.MountM2();yield return null;yield return null;File.AppendAllText("Logs/night-play-result.txt",(!m.escapeMarker.gameObject.activeSelf?"PASS":"FAIL")+" marker hidden while mounted\n");
 var car=m.assaultVehicles[0];car.car.gameObject.SetActive(true);car.car.SetPositionAndRotation(car.stop.position,car.stop.rotation);
 var q=Quaternion.LookRotation(car.car.position+Vector3.up-m.player.View.transform.position);m.player.transform.rotation=Quaternion.Euler(0,q.eulerAngles.y,0);m.player.View.transform.rotation=q;m.player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();
 yield return new WaitForSeconds(1);ScreenCapture.CaptureScreenshot("Logs/night-defense-preview.png");yield return null;yield return null;
 m.DismountM2();SessionState.SetBool("Siege.NightCheck",false);EditorApplication.ExitPlaymode();
 }
}}
#endif

