#if UNITY_EDITOR
using System;using System.IO;using System.Collections;using System.Reflection;using UnityEngine;using UnityEditor;using DeliveryService.Mok;using DeliveryService.Yun.Audio;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
 [InitializeOnLoadMethod] static void RegisterFlowCheck(){EditorApplication.update+=PollFlowCheck;}
 static bool flowChecking;static void PollFlowCheck(){if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;if(!EditorApplication.isPlaying){flowChecking=false;if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists("Logs/siege-flow-check.txt")){File.Delete("Logs/siege-flow-check.txt");SessionState.SetBool("Siege.FlowCheck",true);EditorApplication.EnterPlaymode();}return;}if(flowChecking||!SessionState.GetBool("Siege.FlowCheck",false))return;var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();if(!m)return;flowChecking=true;m.StartCoroutine(FlowCheck(m));}
 static void FlowAssert(bool ok,string message){File.AppendAllText("Logs/siege-flow-check-result.txt",(ok?"PASS ":"FAIL ")+message+"\n");if(!ok){SessionState.SetBool("Siege.FlowCheck",false);EditorApplication.ExitPlaymode();throw new Exception(message);}}
 static IEnumerator FlowCheck(ChapterThreeSiege m){File.WriteAllText("Logs/siege-flow-check-result.txt","");yield return m.DeveloperPrepareDefense();SetHeavyReviewSize();
 FlowAssert(GameplayAudio.CaptivityScoreFor(YamajakiCaptivityMission.Phase.BackDoor,false)==SoundId.CaptivityTension,"kidnap track remains selected through return to back door");
 yield return (IEnumerator)typeof(ChapterThreeSiege).GetMethod("MingiCloseShutters",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,null);yield return null;
 FlowAssert(m.State==ChapterThreeSiege.Phase.Weapon&&m.escapeMarker.gameObject.activeSelf&&m.escapeMarker.text.Contains("M107"),"weapon pickup destination marker visible");ScreenCapture.CaptureScreenshot("Logs/siege-flow-weapon-marker.png");
 m.StartCoroutine((IEnumerator)typeof(ChapterThreeSiege).GetMethod("PrepareDefense",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,null));
 Vector3 last=Vector3.zero;string lastLine="";float maxShift=0;bool playerChecked=false;float began=Time.time;
 while(m.State!=ChapterThreeSiege.Phase.Defending&&Time.time-began<100){yield return null;if(m.State!=ChapterThreeSiege.Phase.Call)continue;var line=m.subtitle.text;var p=m.conversationCamera.transform.position;if(line==lastLine&&line.StartsWith("민기:"))maxShift=Mathf.Max(maxShift,Vector3.Distance(last,p));else if(line.StartsWith("민기:"))ScreenCapture.CaptureScreenshot("Logs/siege-flow-phone.png");if(line.StartsWith("플레이어:")&&!playerChecked){var d=Vector3.ProjectOnPlane(m.previous.chapter.mingiActor.transform.position-m.player.transform.position,Vector3.up).normalized;FlowAssert(Vector3.Dot(m.player.transform.forward,d)>.95f,"player faces Mingi for reply");playerChecked=true;ScreenCapture.CaptureScreenshot("Logs/siege-flow-player-reply.png");}last=p;lastLine=line;}
 FlowAssert(maxShift<.002f,"phone shot stays fixed; max frame drift="+maxShift);FlowAssert(playerChecked&&m.State==ChapterThreeSiege.Phase.Defending,"call proceeds into defense");var oldGod=DeveloperCheats.Invincible;DeveloperCheats.SetInvincible(true);
 var point=m.defenseCoverPoints[0];var oldPoint=point.position;point.position=m.weaponPoint.position;
 var e=UnityEngine.Object.Instantiate(m.reinforcementPrefab,m.weaponPoint.position,Quaternion.identity,m.transform);e.gameObject.SetActive(true);var agent=e.GetComponent<UnityEngine.AI.NavMeshAgent>();if(agent)agent.enabled=false;var actor=e.GetComponent<SiegeCoverActor>();if(!actor)actor=e.gameObject.AddComponent<SiegeCoverActor>();actor.cover=point;actor.Tick(true,m.player);
 var map=(System.Collections.Generic.Dictionary<CitizenCombat,SiegeCoverActor>)typeof(ChapterThreeSiege).GetField("coverActors",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(m);map[e]=actor;
 for(int i=0;i<180;i++){yield return null;FlowAssert((e.transform.position-m.ExteriorFiringPoint(e.transform.position)).sqrMagnitude<.0025f,"hostile remains outside shop");}
 FlowAssert(actor.AtCover,"hostile stops at exterior firing line");point.position=oldPoint;map.Remove(e);UnityEngine.Object.Destroy(e.gameObject);DeveloperCheats.SetInvincible(oldGod);
 SessionState.SetBool("Siege.FlowCheck",false);EditorApplication.ExitPlaymode();
 }
}}
#endif
