#if UNITY_EDITOR
using System;using System.IO;using System.Linq;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine.SceneManagement;using DeliveryService.Woong.Ch4;using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad]public static class ChapterFourOverhaulSetup {
 static ChapterFourOverhaulSetup(){EditorApplication.update+=Poll;}
 static void Poll(){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Logs/ch4-overhaul-setup.txt"))return;File.Delete("Logs/ch4-overhaul-setup.txt");try{Apply();}catch(Exception e){File.WriteAllText("Logs/ch4-overhaul-setup-result.txt",e.ToString());}}
 static void Apply(){
 var rescuePath="Assets/Scripts/Yun/Art/Chapter4/ManagerRescueHelicopter.prefab";
 var rescue=PrefabUtility.LoadPrefabContents(rescuePath);foreach(var tr in rescue.GetComponentsInChildren<Transform>(true))if(tr.name.Contains("정수리 보완"))tr.gameObject.SetActive(false);PrefabUtility.SaveAsPrefabAsset(rescue,rescuePath);PrefabUtility.UnloadPrefabContents(rescue);
 var current=SceneManager.GetActiveScene();EditorSceneManager.SaveScene(current,"Logs/Before-Ch4Overhaul-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
 var scene=EditorSceneManager.OpenScene("Assets/Scripts/Woong/Scripts/4Cp/Ch_4.unity",OpenSceneMode.Additive);var d=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Ch4MissionDirector>(true)).First();
 EditorSceneManager.SaveScene(scene,"Logs/Before-Ch4Overhaul-Saved-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
 var so=new SerializedObject(d);var prop=so.GetIterator();while(prop.Next(true)){if(prop.propertyType!=SerializedPropertyType.String)continue;prop.stringValue=prop.stringValue.Replace("조종사","실장").Replace("아니요. 저 헬기 따라가요.","아니. 저 헬기 따라가.").Replace("따라가요!","따라가!").Replace("알겠습니다! ","").Replace("실장. 헬기 어디야.","젠장… 저걸 어떻게 쫓아가…").Replace("아직 착륙하지 못했어 아직 못 내려. 그쪽부터 정리해야 해!","일단 살아남아.").Replace("나야. 헬기 가져왔어. 내려갈 테니 이쪽으로 와!","포기하긴 아직 일러. 어서 타!").Replace("알았어. 가까이 붙일 테니까 앞에 있는 장비 잡아!","알았어. 조종은 내가 할게. 넌 옆문 기총 잡아!");}so.ApplyModifiedPropertiesWithoutUndo();
 d.parkHeliEscapeLines=new[]{new Ch4DialogueLine("상황","박진웅을 태운 헬기가 회담장을 벗어난다.","",3.8f,"Scene04_ParkHeliTakeoff"),new Ch4DialogueLine("플레이어","안 돼… 여기까지 왔는데…","",3.4f)};
 d.allyHeliArrivalRadioLines=new[]{new Ch4DialogueLine("실장 [무전]","포기하긴 아직 일러. 어서 타!","",3.6f),new Ch4DialogueLine("플레이어","실장…? 이걸 어떻게…","",3.2f),new Ch4DialogueLine("실장","얘기는 나중에. 박진웅 잡으러 가자!","",3.6f)};
 EnsureAudio(scene);EditorUtility.SetDirty(d);EditorSceneManager.SaveScene(scene);EditorSceneManager.CloseScene(scene,true);
 var heliScene=EditorSceneManager.OpenScene("Assets/Scripts/Woong/Scripts/helicopter/Helicopter.unity",OpenSceneMode.Additive);
 EditorSceneManager.SaveScene(heliScene,"Logs/Before-Gunner-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
 var h=heliScene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<PlayerHelicopterController>(true)).FirstOrDefault();
 if(h){
 var gun=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/MokWeapons/M2_50cal.prefab"));gun.name="DoorGunWithArms";
 // The ground tripod is replaced by its upper mounting head for the aircraft door mount.
 foreach(var mf in gun.GetComponentsInChildren<MeshFilter>())if(mf.name=="M2"&&mf.sharedMesh){var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);var vertices=mesh.vertices;for(int sub=0;sub<mesh.subMeshCount;sub++){var src=mesh.GetTriangles(sub);var tris=new System.Collections.Generic.List<int>();for(int i=0;i<src.Length;i+=3){bool keep=true;for(int j=0;j<3;j++)if(gun.transform.InverseTransformPoint(mf.transform.TransformPoint(vertices[src[i+j]])).y<.015f)keep=false;if(keep){tris.Add(src[i]);tris.Add(src[i+1]);tris.Add(src[i+2]);}}mesh.SetTriangles(tris,sub);}mesh.RecalculateBounds();string path="Assets/Scripts/Yun/Art/Chapter4/DoorMount.asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(saved){EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);mf.sharedMesh=saved;}else{AssetDatabase.CreateAsset(mesh,path);mf.sharedMesh=mesh;}}
 var arms=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Characters/Character_Male_Hoodie.prefab"),gun.transform);arms.name="Player red hoodie arms";arms.transform.localPosition=new Vector3(0,-1.4f,-.1f);arms.transform.localRotation=Quaternion.identity;
 var anim=arms.GetComponentInChildren<Animator>();anim.enabled=false;
 var armMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Scripts/Mok/Art/SyntyStory/DriverArms-Character_Male_Hoodie.asset");foreach(var renderer in arms.GetComponentsInChildren<SkinnedMeshRenderer>()){if(armMesh)renderer.sharedMesh=armMesh;renderer.updateWhenOffscreen=true;}
 foreach(var c in arms.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);
 var pose=arms.AddComponent<AftermathActor>();pose.animator=anim;pose.reach=1;
 Transform Grip(string name,float x){var grip=new GameObject(name).transform;grip.SetParent(gun.transform,false);grip.localPosition=new Vector3(x,.12f,.34f);grip.localRotation=Quaternion.Euler(0,0,x<0?90:-90);return grip;}
 pose.leftContact=Grip("Left spade grip",-.08f);pose.rightContact=Grip("Right spade grip",.08f);
 foreach(var bone in arms.GetComponentsInChildren<Transform>())if(bone.name=="Finger.L"||bone.name=="Finger.R")bone.localRotation=Quaternion.Euler(-65,0,0);
 File.WriteAllText("Logs/gun-meshes.txt","");foreach(var mr in gun.GetComponentsInChildren<MeshRenderer>())File.AppendAllText("Logs/gun-meshes.txt",mr.name+" "+gun.transform.InverseTransformPoint(mr.bounds.center)+" size "+mr.bounds.size+"\n");
 var gunPrefab=PrefabUtility.SaveAsPrefabAsset(gun,"Assets/Scripts/Yun/Art/Chapter4/DoorGunWithArms.prefab");UnityEngine.Object.DestroyImmediate(gun);
 h.DoorGunnerMode=true;h.doorGunPrefab=gunPrefab;
 if(!h.transform.Find("실장 · 조종석")){var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Yun/Art/Chapter4/ManagerRescueHelicopter.prefab");var pilotSource=source.transform.Find("실장 · 조종석");if(pilotSource){var pilot=UnityEngine.Object.Instantiate(pilotSource.gameObject,h.transform);pilot.name="실장 · 조종석";pilot.transform.localPosition=pilotSource.localPosition;pilot.transform.localRotation=pilotSource.localRotation;}}
 foreach(var t in h.GetComponentsInChildren<Transform>(true))if(t.name.Contains("정수리 보완")||t.name.StartsWith("Bag ")||t.name.Contains("strap")||t.name=="Carry handle"||t.name=="Zipper seam")t.gameObject.SetActive(false);
 File.WriteAllText("Logs/gunner-geometry.txt","HELI scale "+h.transform.lossyScale+"\n");foreach(var renderer in h.GetComponentsInChildren<MeshRenderer>())File.AppendAllText("Logs/gunner-geometry.txt",renderer.name+" "+h.transform.InverseTransformPoint(renderer.bounds.center)+" size "+renderer.bounds.size+"\n");
 EditorUtility.SetDirty(h);}

 EnsureAudio(heliScene);EditorSceneManager.SaveScene(heliScene);EditorSceneManager.CloseScene(heliScene,true);SceneManager.SetActiveScene(current);File.WriteAllText("Logs/ch4-overhaul-setup-result.txt","PASS saved dialogue, surprise rescue, door gunner scene");
 }
 static void EnsureAudio(Scene scene){var manager=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<DeliveryService.Yun.Audio.AudioManager>(true)).FirstOrDefault();if(!manager){var go=new GameObject("Chapter 4 Audio");SceneManager.MoveGameObjectToScene(go,scene);manager=go.AddComponent<DeliveryService.Yun.Audio.AudioManager>();}manager.SetLibrary(AssetDatabase.LoadAssetAtPath<DeliveryService.Yun.Audio.SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset"));EditorUtility.SetDirty(manager);}
}}
#endif
