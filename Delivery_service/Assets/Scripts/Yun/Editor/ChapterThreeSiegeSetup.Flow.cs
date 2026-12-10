#if UNITY_EDITOR
using System;using System.IO;using System.Linq;using System.Collections;using System.Collections.Generic;using System.Reflection;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
 [InitializeOnLoadMethod] static void RegisterFlowPolish(){EditorApplication.update+=PollFlowPolish;}
 static void PollFlowPolish(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/siege-flow-apply.txt"))return;File.Delete("Logs/siege-flow-apply.txt");try{
 var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();if(!m)throw new Exception("Scene missing");EditorSceneManager.SaveScene(m.gameObject.scene,"Logs/Before-defense-flow-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
 var flags=m.GetComponentsInChildren<Collider>(true).ToDictionary(c=>c,c=>c.enabled);var active=m.assaultVehicles.Select(v=>v.car.gameObject.activeSelf).ToArray();
 var candidates=new List<Vector3>();
 try{
 foreach(var c in flags.Keys)if(c.transform.IsChildOf(m.m2Base)||c==m.entranceBlocker||c.name.IndexOf("shutter",StringComparison.OrdinalIgnoreCase)>=0||c.name.Contains("셔터"))c.enabled=false;
 foreach(var v in m.assaultVehicles)v.car.gameObject.SetActive(false);Physics.SyncTransforms();
 var observer=m.player?m.player:UnityEngine.Object.FindFirstObjectByType<PlayerCombat>();var eye=m.m2Yaw.position+Vector3.up*.2f+Vector3.forward*.95f;var muzzle=m.m2Muzzle.position;
 bool Clear(Vector3 from,Vector3 to){var d=to-from;return !Physics.RaycastAll(from,d.normalized,d.magnitude,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider&&h.transform&&(!observer||!h.transform.IsChildOf(observer.transform))&&!h.transform.GetComponentInParent<NPCControl>()&&!h.transform.IsChildOf(m.m2Base));}
 foreach(float z in new[]{-6f,-9f,-12f,-15f,-18f})foreach(float x in new[]{-2.75f,2.75f,-8.25f,8.25f,-13.75f,13.75f}){
 var p=new Vector3(x,.08f,z);if(!Clear(eye,p+Vector3.up)||!Clear(muzzle,p+Vector3.up))continue;
 if(Physics.OverlapBox(p+Vector3.up*.8f,new Vector3(2.2f,.6f,1f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore).Any(c=>c&&!c.transform.IsChildOf(m.transform)&&!c.GetComponentInParent<NPCControl>()))continue;
 candidates.Add(p);
 }
 }finally{foreach(var p in flags)if(p.Key)p.Key.enabled=p.Value;for(int i=0;i<active.Length;i++)m.assaultVehicles[i].car.gameObject.SetActive(active[i]);}
 candidates=candidates.Where(p=>p.z<=-9 && (Mathf.Abs(p.x)<3||p.z<=-15)).ToList();File.WriteAllLines("Logs/siege-front-candidates.txt",candidates.Select(p=>p.ToString()));if(candidates.Count<12)throw new Exception("Only "+candidates.Count+" clear frontal stops; scene unchanged");
 var chosen=candidates.Take(12).OrderBy(p=>p.z).ThenBy(p=>Mathf.Abs(p.x)).ToArray();
 for(int i=0;i<m.assaultVehicles.Length;i++){var v=m.assaultVehicles[i];var end=chosen[i];var begin=end+Vector3.right*(end.x<0?-60:60);v.stop.position=end;v.approach.position=begin;var q=Quaternion.LookRotation(end-begin);v.approach.rotation=v.stop.rotation=q;v.car.SetPositionAndRotation(end,q);}
 EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(m.gameObject.scene);EditorSceneManager.SaveScene(m.gameObject.scene);File.WriteAllText("Logs/siege-flow-result.txt","PASS 12 frontal stops clear from M2 eye and muzzle. Saved marker reused; scene backed up.");
 }catch(Exception e){File.WriteAllText("Logs/siege-flow-result.txt",e.ToString());Debug.LogException(e);}}
}}
#endif
