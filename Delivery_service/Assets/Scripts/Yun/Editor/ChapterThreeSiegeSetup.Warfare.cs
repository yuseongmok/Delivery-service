#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
 [InitializeOnLoadMethod] static void RegisterWarfare(){EditorApplication.update+=PollWarfare;}
 static void PollWarfare(){
  if(EditorApplication.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Logs/siege-warfare-apply.txt"))return;
  var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();if(!m)return;File.Delete("Logs/siege-warfare-apply.txt");
  try{
   var scene=m.gameObject.scene;EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-before-warfare-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
   var palette=AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Mok/Prologue/Art/Yamazaki/62e25ef75a2216f418d06453c9ad15cb.mat");if(!palette)throw new Exception("Tutorial Yamazaki palette missing");
   int skins=0;void Tint(GameObject g){if(!g)return;foreach(var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)){r.sharedMaterials=r.sharedMaterials.Select(mat=>mat&&(mat.name.StartsWith("GangDistinct")||AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mat))=="62e25ef75a2216f418d06453c9ad15cb")?palette:mat).ToArray();if(r.sharedMesh&&r.sharedMesh.name.StartsWith("YamazakiShirt-"))r.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Scripts/Mok/Art/SyntyStory/GangDistinct0.asset");skins++;}}
   var copy=UnityEngine.Object.Instantiate(m.reinforcementPrefab.gameObject);Tint(copy);var prefab=PrefabUtility.SaveAsPrefabAsset(copy,"Assets/Scripts/Yun/ChapterThreeArmsArt/YamazakiSiegeEnemy.prefab");UnityEngine.Object.DestroyImmediate(copy);m.reinforcementPrefab=prefab.GetComponent<CitizenCombat>();
   foreach(var x in m.openingEnemies)if(x)Tint(x.gameObject);foreach(var x in m.yamajakiCrowd)if(x)Tint(x.gameObject);foreach(var x in m.gangPassengers)if(x)Tint(x.gameObject);
   var vehicles=m.assaultVehicles.ToList();
   for(int i=vehicles.Count;i<12;i++){
    int lane=(i-6)/2;bool left=i%2==0;var end=new Vector3(left?-21-lane*6:9+lane*4,.08f,-8-lane*5-(left?0:3));var start=end+Vector3.right*(left?-65:65);var q=Quaternion.LookRotation(end-start);
    var source=vehicles[i%6];var car=UnityEngine.Object.Instantiate(source.car.gameObject,m.vehicleAssaultRoot.transform);car.name="Assault sedan "+(i+1);car.transform.SetPositionAndRotation(end,q);
    Transform Point(string n,Vector3 p){var t=new GameObject(n).transform;t.SetParent(m.vehicleAssaultRoot.transform);t.SetPositionAndRotation(p,q);return t;}
    var v=new ChapterThreeSiege.AssaultVehicle{car=car.transform,approach=Point("Approach "+i,start),stop=Point("Stop "+i,end),driveSeconds=6.2f,hitPoints=770};
    v.doors=car.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Convoy door ")).OrderBy(t=>t.name).ToArray();v.smoke=car.transform.Find("Engine damage smoke").gameObject;v.fire=car.transform.Find("Engine fire").gameObject;v.blast=car.transform.Find("Vehicle explosion burst").gameObject;v.explosionLight=car.transform.Find("Explosion flash").GetComponent<Light>();vehicles.Add(v);car.SetActive(false);
   }
   for(int i=0;i<vehicles.Count;i++)vehicles[i].launchAt=24+i*6;m.assaultVehicles=vehicles.ToArray();
   var cars=m.arrivalVehicles.ToList();var starts=m.arrivalStarts.ToList();
   for(int i=cars.Count;i<8;i++){var car=UnityEngine.Object.Instantiate(cars[0].gameObject,m.transform);car.name="박진웅 증원 차량 "+(i+1);var end=new Vector3(20+(i%4)*6,.05f,i<4?-7:-13);car.transform.SetPositionAndRotation(end,Quaternion.Euler(0,270,0));var t=new GameObject("박진웅 증원 진입 "+i).transform;t.SetParent(m.transform);t.SetPositionAndRotation(end+Vector3.right*32,car.transform.rotation);cars.Add(car.transform);starts.Add(t);car.SetActive(false);}
   m.arrivalVehicles=cars.ToArray();m.arrivalStarts=starts.ToArray();
   for(int i=0;i<cars.Count;i++)starts[i].position=cars[i].position+Vector3.right*38;
   var guards=m.parkFighters.ToList();var covers=m.parkCoverPoints.ToList();
   for(int i=guards.Count;i<10;i++){var point=new Vector3(18+i*1.5f,0,-9-(i%2)*3);if(NavMesh.SamplePosition(point,out var hit,3,NavMesh.AllAreas))point=hit.position;var t=new GameObject("박진웅 증원 엄폐 "+i).transform;t.SetParent(m.arrivalCast.transform);t.position=point;var g=UnityEngine.Object.Instantiate(guards[0],m.arrivalCast.transform);g.name="박진웅 증원 조직원 "+i;g.transform.position=point+Vector3.right;g.GetComponent<SiegeCoverActor>().cover=t;guards.Add(g);covers.Add(t);}
   m.parkFighters=guards.ToArray();m.parkCoverPoints=covers.ToArray();foreach(var g in guards){var sash=g.transform.Find("박진웅파 자주색 식별띠");if(sash)sash.gameObject.SetActive(false);}
   EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
   File.WriteAllText("Logs/siege-warfare-apply-result.txt","Saved: skins="+skins+" attack cars="+vehicles.Count+" Park cars="+cars.Count+" Park fighters="+guards.Count);
  }catch(Exception e){File.WriteAllText("Logs/siege-warfare-apply-result.txt",e.ToString());Debug.LogException(e);}
 }
}}
#endif
