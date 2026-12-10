#if UNITY_EDITOR
using System;using System.IO;using System.Linq;using UnityEngine;using UnityEngine.UI;using UnityEngine.SceneManagement;using UnityEditor;using UnityEditor.SceneManagement;using DeliveryService.Woong.Ch4;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad] public static class ChapterFourWeaponSetup {
 static ChapterFourWeaponSetup(){EditorApplication.update+=Poll;}
 static void Poll(){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Logs/ch4-weapon-setup.txt"))return;File.Delete("Logs/ch4-weapon-setup.txt");try{Apply();}catch(Exception e){File.WriteAllText("Logs/ch4-weapon-setup-result.txt",e.ToString());}}
 static void Apply(){
 var current=SceneManager.GetActiveScene();EditorSceneManager.SaveScene(current,"Logs/Before-Ch4Weapons-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
 var scene=EditorSceneManager.OpenScene("Assets/Scripts/Woong/Scripts/4Cp/Ch_4.unity",OpenSceneMode.Additive);
 var roots=scene.GetRootGameObjects();var d=roots.SelectMany(r=>r.GetComponentsInChildren<Ch4MissionDirector>(true)).First();
 var so=new SerializedObject(d);
 var siege=current.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ChapterThreeSiege>(true)).FirstOrDefault();
 if(siege&&siege.safehouseManager){
  var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Woong/Scripts/helicopter/YoutHeli.prefab");var helicopter=UnityEngine.Object.Instantiate(source);helicopter.name="실장의 구조 헬기";helicopter.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
  var pilot=UnityEngine.Object.Instantiate(siege.safehouseManager.gameObject,helicopter.transform);pilot.name="실장 · 조종석";pilot.SetActive(true);pilot.transform.localPosition=new Vector3(0,.15f,2.1f);pilot.transform.localRotation=Quaternion.identity;
  foreach(var c in pilot.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);foreach(var rb in pilot.GetComponentsInChildren<Rigidbody>(true))UnityEngine.Object.DestroyImmediate(rb);
  var actor=pilot.GetComponent<DeliveryService.Mok.AftermathActor>();actor.seated=1;actor.reach=1;actor.walkSpeed=0;actor.lookWeight=0;actor.lookTarget=null;actor.forwardLean=5;
  Transform Contact(string name,Vector3 pos){var t=new GameObject(name).transform;t.SetParent(helicopter.transform,false);t.localPosition=pos;return t;}
  actor.leftContact=Contact("실장 왼손 조종간",new Vector3(-.2f,1.12f,2.62f));actor.rightContact=Contact("실장 오른손 조종간",new Vector3(.2f,1.12f,2.62f));
  Directory.CreateDirectory("Assets/Scripts/Yun/Art/Chapter4");var hp=PrefabUtility.SaveAsPrefabAsset(helicopter,"Assets/Scripts/Yun/Art/Chapter4/ManagerRescueHelicopter.prefab");UnityEngine.Object.DestroyImmediate(helicopter);so.FindProperty("allyRescueHeliPrefab").objectReferenceValue=hp;so.ApplyModifiedPropertiesWithoutUndo();
 }

 foreach(var name in new[]{"allyHeliArrivalRadioLines","allyHeliBoardingLines"}){var list=so.FindProperty(name);for(int i=0;i<list.arraySize;i++){var line=list.GetArrayElementAtIndex(i);var it=line.Copy();var end=line.GetEndProperty();while(it.Next(true)&&!SerializedProperty.EqualContents(it,end)){if(it.propertyType==SerializedPropertyType.String){string v=it.stringValue;v=v.Replace("조종사","실장").Replace("내려갑니다. 이쪽으로 와요!","나야. 헬기 가져왔어. 내려갈 테니 이쪽으로 와!").Replace("빠져나갑니다. 앉아요!","어서 타. 여기서 빠져나가자!").Replace("가까이 붙일 테니까 앞에 있는 장비 잡아요!","알았어. 가까이 붙일 테니까 앞에 있는 장비 잡아!");it.stringValue=v;}}}}
 so.ApplyModifiedPropertiesWithoutUndo();
 var playerSource=so.FindProperty("playerPrefab").objectReferenceValue as GameObject;
 if(playerSource){var copy=UnityEngine.Object.Instantiate(playerSource);copy.name="Chapter4 Player";foreach(var t in copy.GetComponentsInChildren<Transform>(true))if(t.name=="AimdotCanvas")t.gameObject.SetActive(false);Directory.CreateDirectory("Assets/Scripts/Yun/Art/Chapter4");var prefab=PrefabUtility.SaveAsPrefabAsset(copy,"Assets/Scripts/Yun/Art/Chapter4/Chapter4Player.prefab");UnityEngine.Object.DestroyImmediate(copy);so.FindProperty("playerPrefab").objectReferenceValue=prefab;so.ApplyModifiedPropertiesWithoutUndo();}
 var log="";foreach(var img in roots.SelectMany(r=>r.GetComponentsInChildren<Image>(true))){var rt=img.rectTransform;if(rt.sizeDelta.x<=32&&rt.sizeDelta.y<=32)log+="IMAGE "+PathOf(img.transform)+" size="+rt.sizeDelta+" color="+img.color+"\n";}
 var heli=so.FindProperty("allyRescueHeliPrefab").objectReferenceValue;log+="HELI "+AssetDatabase.GetAssetPath(heli)+"\n";
 foreach(var lib in roots.SelectMany(r=>r.GetComponentsInChildren<Ch4WeaponPrefabLibrary>(true))){lib.playerGatlingPrefabOverride=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/MokWeapons/M249.prefab");lib.playerPistolPrefabOverride=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/MokWeapons/M107.prefab");EditorUtility.SetDirty(lib);}
 EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);EditorSceneManager.CloseScene(scene,true);SceneManager.SetActiveScene(current);File.WriteAllText("Logs/ch4-weapon-setup-result.txt",log+"PASS saved Chapter4 dialogue and weapon references");
 }
 static string PathOf(Transform t)=>t.parent?PathOf(t.parent)+"/"+t.name:t.name;
}}
#endif
