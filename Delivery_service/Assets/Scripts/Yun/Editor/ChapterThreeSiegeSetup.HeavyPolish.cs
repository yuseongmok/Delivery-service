#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using DeliveryService.Mok;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
 static void PollHeavyGeometry(){
  if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/heavy-geometry.txt"))return;File.Delete("Logs/heavy-geometry.txt");
  try{var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();var scene=m.gameObject.scene;EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-before-m2-geometry.unity",true);
   var root=m.m2Pitch.Find("M2 receiver and barrel");var gun=root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Gun");
   foreach(var r in root.GetComponentsInChildren<Renderer>(true))r.enabled=r.transform.IsChildOf(gun);
   var min=new Vector3(float.MaxValue,float.MaxValue,float.MaxValue);var max=-min;
   foreach(var r in gun.GetComponentsInChildren<Renderer>()){var b=r.localBounds;for(int i=0;i<8;i++){var corner=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));var v=m.m2Pitch.InverseTransformPoint(r.transform.TransformPoint(corner));min=Vector3.Min(min,v);max=Vector3.Max(max,v);}}
   root.localPosition+=new Vector3(-(min.x+max.x)*.5f,-(min.y+max.y)*.5f,-min.z-.25f);
   m.m2Muzzle.localPosition=new Vector3(0,0,max.z-min.z-.23f);m.m2Muzzle.localRotation=Quaternion.identity;
   for(int i=0;i<m.gangCars.Length;i++){m.gangCarStarts[i].position=m.gangCarStops[i].position-Vector3.right*22;foreach(var light in m.gangCars[i].GetComponentsInChildren<Light>()){var pos=light.transform.localPosition;pos.z=-2;light.transform.localPosition=pos;light.transform.localRotation=Quaternion.Euler(0,180,0);}}
   if(!m.m2Crosshair){var cross=new GameObject("M2 aiming reticle",typeof(RectTransform));cross.transform.SetParent(m.m2Hud.transform.parent,false);var rect=cross.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(28,28);m.m2Crosshair=cross;
    for(int i=0;i<4;i++){var mark=new GameObject("Reticle tick",typeof(RectTransform),typeof(UnityEngine.UI.Image));mark.transform.SetParent(cross.transform,false);var r=mark.GetComponent<RectTransform>();r.anchoredPosition=new Vector2(i<2?(i==0?-10:10):0,i>=2?(i==2?-10:10):0);r.sizeDelta=i<2?new Vector2(6,2):new Vector2(2,6);var im=mark.GetComponent<UnityEngine.UI.Image>();im.color=new Color(1,.86f,.55f);im.raycastTarget=false;var outline=mark.AddComponent<UnityEngine.UI.Outline>();outline.effectColor=Color.black;outline.effectDistance=Vector2.one;}cross.SetActive(false);}
   EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllText("Logs/heavy-geometry-result.txt","PASS gun bounds "+min+" "+max+" muzzle "+m.m2Muzzle.localPosition);
  }catch(Exception e){File.WriteAllText("Logs/heavy-geometry-result.txt",e.ToString());}
 }
 static void PollHeavyPolish(){
  if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/heavy-polish.txt"))return;File.Delete("Logs/heavy-polish.txt");
  try{
   var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();var scene=m.gameObject.scene;
   EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-before-heavy-polish.unity",true);
   var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Yun/Art/M2Mount.mat");material.shader=Shader.Find("Universal Render Pipeline/Lit");material.SetColor("_BaseColor",new Color(.11f,.12f,.12f));EditorUtility.SetDirty(material);
   m.gangDoors=new Transform[4];const string art="Assets/Scripts/Mok/Prologue/Art/PartnerPerformance/";
   for(int i=0;i<2;i++){
    var car=m.gangCars[i];
    for(int j=0;j<2;j++){int n=i*2+j;float sign=j==0?-1:1;
     var hinge=new GameObject("Convoy door "+j).transform;hinge.SetParent(car,false);hinge.localPosition=new Vector3(sign*.95f,.65f,.8f);m.gangDoors[n]=hinge;
     foreach(var filter in car.GetComponentsInChildren<MeshFilter>().Where(f=>f.transform==car||f.name=="SM_Veh_Car_Sedan_Glass").ToArray()){
      string prefix=filter.name.Contains("Glass")?"SM_Veh_Car_Sedan_Glass":"SM_Veh_Car_Sedan_01";
      var body=AssetDatabase.LoadAssetAtPath<Mesh>(art+prefix+"_OpenableBody_DriverOpenableBody.asset");
      var door=AssetDatabase.LoadAssetAtPath<Mesh>(art+prefix+(j==0?"_OpenableBody_DriverDoor":"_PassengerDoor")+".asset");
      if(!body||!door)throw new Exception("Missing sedan door mesh "+prefix);
      filter.sharedMesh=body;var panel=new GameObject(prefix+" door",typeof(MeshFilter),typeof(MeshRenderer));panel.transform.SetParent(hinge,false);panel.GetComponent<MeshFilter>().sharedMesh=door;panel.GetComponent<MeshRenderer>().sharedMaterials=filter.GetComponent<MeshRenderer>().sharedMaterials;
     }
     m.gangSeats[n].position=car.TransformPoint(new Vector3(sign*.5f,-.2f,-.1f));m.gangExitStands[n].position=car.TransformPoint(new Vector3(sign*1.8f,.04f,-.1f));m.gangExitStands[n].rotation=Quaternion.LookRotation(new Vector3(0,0,4)-m.gangExitStands[n].position);
    }
    foreach(float x in new[]{-.65f,.65f}){var go=new GameObject("Convoy headlight",typeof(Light));go.transform.SetParent(car,false);go.transform.localPosition=new Vector3(x,.7f,2);var light=go.GetComponent<Light>();light.type=LightType.Spot;light.range=23;light.spotAngle=45;light.intensity=3;light.color=new Color(1,.87f,.64f);}
   }
   m.gangExitSeconds=2.3f;
   var report=new System.Text.StringBuilder();Physics.SyncTransforms();foreach(var c in Physics.OverlapCapsule(m.m2Base.position+Vector3.up*.4f,m.m2Base.position+Vector3.up*1.6f,.9f,~0,QueryTriggerInteraction.Ignore))if(!c.transform.IsChildOf(m.m2Base))report.AppendLine("M2 nearby: "+c.name+" "+c.bounds);
   foreach(var point in m.defenseCoverPoints.Skip(6)){bool found=UnityEngine.AI.NavMesh.SamplePosition(point.position,out var hit,2,UnityEngine.AI.NavMesh.AllAreas);report.AppendLine("Breach nav "+point.position+" = "+found+" "+hit.position);}
   File.WriteAllText("Logs/heavy-clearance.txt",report.ToString());EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();File.WriteAllText("Logs/heavy-polish-result.txt","PASS doors and mount material saved");
  }catch(Exception e){File.WriteAllText("Logs/heavy-polish-result.txt",e.ToString());Debug.LogException(e);}
 }
}}
#endif
