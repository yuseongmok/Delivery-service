#if UNITY_EDITOR
using System;using System.IO;using System.Linq;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
 [InitializeOnLoadMethod] static void RegisterNightPolish(){EditorApplication.update+=PollNightPolish;}
 static void PollNightPolish(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/night-polish-apply.txt"))return;File.Delete("Logs/night-polish-apply.txt");try{
 var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();if(!m||!m.siegeNightLights)throw new Exception("Night siege scene missing");EditorSceneManager.SaveScene(m.gameObject.scene,"Logs/Before-night-polish-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
 var report=new System.Text.StringBuilder();var origin=m.entranceShutter.position;
 var lamps=UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(r=>{var n=r.name.ToLowerInvariant();return (n.Contains("streetlight")||n.Contains("street_light")||n.Contains("lamppost")||n.Contains("lamp_post")||n.Contains("streetlamp")||n.Contains("light_attachment")||n.Contains("lightpole_lights"))&&Vector3.Distance(r.bounds.center,origin)<85;}).ToArray();
 var root=m.siegeNightLights.transform.Find("Street lamp pools");if(root)UnityEngine.Object.DestroyImmediate(root.gameObject);root=new GameObject("Street lamp pools").transform;root.SetParent(m.siegeNightLights.transform,false);
 int count=0;foreach(var r in lamps){if(r.bounds.max.y<2)continue;var pos=new Vector3(r.bounds.center.x,r.bounds.min.y-.08f,r.bounds.center.z);if(root.Cast<Transform>().Any(t=>Vector3.Distance(t.position,pos)<2))continue;
 var go=new GameObject("Street lamp warm pool",typeof(Light));go.transform.SetParent(root);go.transform.position=pos;go.transform.rotation=Quaternion.Euler(90,0,0);var light=go.GetComponent<Light>();light.type=LightType.Spot;light.spotAngle=115;light.innerSpotAngle=65;light.range=13;light.intensity=3.2f;light.color=new Color(1,.76f,.48f);light.shadows=count<4?LightShadows.Soft:LightShadows.None;count++;report.AppendLine("Street lamp "+r.name+" "+pos);}
 var cars=m.gangCars.Concat(m.arrivalVehicles).Concat(m.assaultVehicles.Select(v=>v.car)).Where(t=>t).Distinct().ToArray();
 foreach(var car in cars){foreach(var old in car.GetComponentsInChildren<Light>(true).Where(l=>l.name=="Convoy headlight").ToArray())UnityEngine.Object.DestroyImmediate(old.gameObject);var prior=car.Find("Siege headlights");if(prior)UnityEngine.Object.DestroyImmediate(prior.gameObject);var pair=new GameObject("Siege headlights").transform;pair.SetParent(car,false);
 foreach(float x in new[]{-.65f,.65f}){var go=new GameObject("Warm low beam",typeof(Light));go.transform.SetParent(pair,false);go.transform.localPosition=new Vector3(x,.72f,2.03f);go.transform.localRotation=Quaternion.Euler(7,0,0);var l=go.GetComponent<Light>();l.type=LightType.Spot;l.range=27;l.spotAngle=53;l.innerSpotAngle=27;l.intensity=3.8f;l.color=new Color(1,.9f,.74f);l.shadows=LightShadows.Soft;l.shadowResolution=UnityEngine.Rendering.LightShadowResolution.Low;l.shadowBias=.025f;l.shadowNormalBias=.12f;}
 }
 EditorSceneManager.MarkSceneDirty(m.gameObject.scene);EditorSceneManager.SaveScene(m.gameObject.scene);File.WriteAllText("Logs/night-polish-result.txt","PASS saved street lamps="+count+" vehicles="+cars.Length+"\n"+report);
 }catch(Exception e){File.WriteAllText("Logs/night-polish-result.txt",e.ToString());Debug.LogException(e);}}
}}
#endif
