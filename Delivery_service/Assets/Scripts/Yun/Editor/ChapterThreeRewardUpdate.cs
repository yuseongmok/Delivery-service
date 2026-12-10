#if UNITY_EDITOR
using System;using System.IO;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;
namespace DeliveryService.Yun.Editor {
[InitializeOnLoad] public static class ChapterThreeRewardUpdate {
 static ChapterThreeRewardUpdate(){EditorApplication.update+=Poll;}
 static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/arms-bundle-apply.txt"))return;
 File.Delete("Logs/arms-bundle-apply.txt");try{
 var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeArmsMission>(FindObjectsInactive.Include);if(!m)throw new Exception("Arms mission missing");
 EditorSceneManager.SaveScene(m.gameObject.scene,"Logs/Before-arms-bundle-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
 m.greeting=new[]{"무기상: 실장이 보냈지? 도난당한 무기 화물을 되찾아 줘.","플레이어: 그 일을 끝내면 무기를 주는 거지?","무기상: 그래. M107 저격총, M249, M2 중기관총 세 개 모두. 거치대와 탄약도 매장으로 보내 주지."};
 EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(m.gameObject.scene);EditorSceneManager.SaveScene(m.gameObject.scene);
 var field=typeof(ChapterThreeArmsMission).GetField("progress",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);var old=field.GetValue(null);
 try{field.SetValue(null,ChapterThreeArmsMission.Stage.GatlingComplete);foreach(var kind in new[]{DeliveryService.Mok.WeaponKind.M107,DeliveryService.Mok.WeaponKind.M249,DeliveryService.Mok.WeaponKind.M2_50cal})if(!ChapterThreeArmsMission.Owns(kind))throw new Exception("Missing bundle reward: "+kind);}finally{field.SetValue(null,old);}
 File.WriteAllText("Logs/arms-bundle-result.txt","PASS saved editable briefing; scene backup preserved; assembly compiled; all 3 rewards owned at completed checkpoint (original progress restored)");
 }catch(Exception e){File.WriteAllText("Logs/arms-bundle-result.txt",e.ToString());}}
}}
#endif
