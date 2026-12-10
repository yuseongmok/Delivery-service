#if UNITY_EDITOR
using System;using System.IO;using System.Collections;using System.Reflection;using UnityEngine;using UnityEditor;using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
 [InitializeOnLoadMethod]static void RegisterFrontShotCheck(){EditorApplication.update+=PollFrontShotCheck;}
 static bool frontChecking;static void PollFrontShotCheck(){if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;if(!EditorApplication.isPlaying){frontChecking=false;if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists("Logs/siege-front-shots.txt")){File.Delete("Logs/siege-front-shots.txt");SessionState.SetBool("Siege.FrontShots",true);EditorApplication.EnterPlaymode();}return;}if(frontChecking||!SessionState.GetBool("Siege.FrontShots",false))return;var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();if(!m)return;frontChecking=true;m.StartCoroutine(FrontShots(m));}
 static IEnumerator FrontShots(ChapterThreeSiege m){File.WriteAllText("Logs/siege-front-shots-result.txt","");yield return m.DeveloperPrepareDefense();
 void Set(string n,object v)=>typeof(ChapterThreeSiege).GetField(n,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(m,v);
 void Call(string n,params object[] v)=>typeof(ChapterThreeSiege).GetMethod(n,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,v);
 Set("<State>k__BackingField",ChapterThreeSiege.Phase.Defending);Call("InitializeBattle");Call("SetBattleCoverVisible",true);Call("SetFrontClosed",0f);m.m2UnlockSeconds=0;m.MountM2();Set("busy",true);Cursor.lockState=CursorLockMode.Locked;
 foreach(var v in m.assaultVehicles){v.launched=true;v.arrived=true;v.unloaded=true;v.destroyed=false;v.health=770;v.car.position=v.stop.position;v.car.gameObject.SetActive(true);Physics.SyncTransforms();
 for(int i=0;i<12;i++){var q=Quaternion.LookRotation(v.car.position+Vector3.up-m.player.View.transform.position);m.player.transform.rotation=Quaternion.Euler(0,q.eulerAngles.y,0);m.player.View.transform.rotation=q;m.player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();Call("TickHeavyDefense");yield return null;}
 bool fired=false;for(float t=0;t<.45f;t+=Time.deltaTime){fired=m.FireM2()||fired;yield return null;}File.AppendAllText("Logs/siege-front-shots-result.txt",(fired&&v.health<770?"PASS ":"FAIL ")+v.car.name+" actual mounted shot at "+v.stop.position+" health="+v.health+"\n");v.car.gameObject.SetActive(false);yield return new WaitForSeconds(.2f);
 }
 m.DismountM2();SessionState.SetBool("Siege.FrontShots",false);EditorApplication.ExitPlaymode();
 }
}}
#endif
