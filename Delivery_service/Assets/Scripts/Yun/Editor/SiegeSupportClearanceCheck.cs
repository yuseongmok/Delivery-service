#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad] public static class SiegeSupportClearanceCheck {
 static SiegeSupportClearanceCheck(){EditorApplication.update+=Poll;}
 static void Poll(){
  if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||!File.Exists("Logs/support-clearance.txt"))return;
  if(!Object.FindFirstObjectByType<ChapterThreeSiege>())return;
  File.Delete("Logs/support-clearance.txt");
  if(File.Exists("Logs/support-polish.txt")){
   File.Delete("Logs/support-polish.txt");
   var m=Object.FindFirstObjectByType<ChapterThreeSiege>();var scene=m.gameObject.scene;
   EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-before-support-polish-"+System.DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
   var points=new[]{new Vector3(10.7f,.08f,7),new Vector3(10.85f,.08f,8.8f),new Vector3(10.95f,.08f,9.3f),new Vector3(10.95f,.08f,11.85f),new Vector3(9.19f,.08f,12.5f),new Vector3(9.19f,.08f,15.3f)};
   m.supportedShopRoute=points.Select((p,i)=>{var t=m.transform.Find("Supported wide route "+i);if(!t){t=new GameObject("Supported wide route "+i).transform;t.SetParent(m.transform);}t.position=p;return t;}).ToArray();
   var plant=Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).FirstOrDefault(r=>r.name=="SM_Prop_PotPlant_01"&&Vector3.Distance(r.bounds.center,new Vector3(10.8f,.74f,9.5f))<.2f);
   if(plant)plant.transform.position+=new Vector3(-4,0,-1.9f);
   EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  }
  var lines=Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.bounds.center.x>7&&r.bounds.center.x<14&&r.bounds.center.z>6&&r.bounds.center.z<18&&r.bounds.center.y<3).Select(r=>r.name+" center="+r.bounds.center+" size="+r.bounds.size+" parent="+(r.transform.parent?r.transform.parent.name:""));
  File.WriteAllLines("Logs/support-clearance-result.txt",lines);
 }
}
}
#endif
