#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
    static void PollVehicleAssaultSetup(){
        if(!EditorApplication.isPlaying&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&File.Exists("Logs/vehicle-assault-audit.txt")){
            File.Delete("Logs/vehicle-assault-audit.txt");
            try{AuditVehicleAssault();}catch(Exception e){File.WriteAllText("Logs/vehicle-assault-audit-result.txt",e.ToString());}
        }
        if(EditorApplication.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Logs/vehicle-assault-setup.txt"))return;
        File.Delete("Logs/vehicle-assault-setup.txt");
        try{BuildVehicleAssault();File.WriteAllText("Logs/vehicle-assault-setup-result.txt","PASS saved six assault vehicles, destruction FX and supported escape route");}catch(Exception e){File.WriteAllText("Logs/vehicle-assault-setup-result.txt",e.ToString());Debug.LogException(e);}
    }
    static void AuditVehicleAssault(){
        var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();var scene=m.gameObject.scene;
        EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-before-route-polish-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
        var route=m.supportedShopRoute.Where(t=>t.position.z<m.previous.mingiInside.position.z-1.1f).ToList();
        var stop=m.transform.Find("Supported pair door approach");if(!stop){stop=new GameObject("Supported pair door approach").transform;stop.SetParent(m.transform);}
        stop.position=m.previous.mingiInside.position+new Vector3(-.31f,.08f,-1.1f);route.Add(stop);m.supportedShopRoute=route.ToArray();
        foreach(var v in m.assaultVehicles.Take(2))v.approach.position=new Vector3(v.approach.position.x,v.approach.position.y,v.stop.position.z-9);
        Physics.SyncTransforms();var report=new List<string>();
        foreach(var v in m.assaultVehicles){var hits=new HashSet<string>();for(float t=0;t<=1;t+=.025f){var p=Vector3.Lerp(v.approach.position,v.stop.position,t)+Vector3.up*.8f;foreach(var c in Physics.OverlapBox(p,new Vector3(.9f,.6f,2.1f),v.approach.rotation,~0,QueryTriggerInteraction.Ignore))if(!c.transform.IsChildOf(m.transform)&&!c.GetComponentInParent<NPCControl>())hits.Add(c.name+" "+c.bounds.center);}report.Add(v.car.name+": "+string.Join("; ",hits));}
        report.Add("Door pair approach="+stop.position+" exterior="+m.injuryPoint.position);
        EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllLines("Logs/vehicle-assault-audit-result.txt",report);
    }
    public static void BuildVehicleAssault(){
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/YamajakiChapter.unity")throw new Exception("Open chapter 3 first");
        EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-before-vehicle-assault-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
        var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();if(m.assaultVehicles.Length>0)throw new Exception("Vehicle assault already authored");
        m.vehicleAssaultRoot=new GameObject("M2 vehicle assault - defense only");m.vehicleAssaultRoot.transform.SetParent(m.transform,false);
        m.assaultVehicles=new ChapterThreeSiege.AssaultVehicle[6];
        Transform Point(string name,Vector3 p,Quaternion r){var t=new GameObject(name).transform;t.SetParent(m.vehicleAssaultRoot.transform);t.SetPositionAndRotation(p,r);return t;}
        GameObject Fx(string path,Transform car,string name,Vector3 offset){var g=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),car);g.name=name;g.transform.localPosition=offset;g.transform.localRotation=Quaternion.identity;foreach(var c in g.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);g.SetActive(false);return g;}
        var report=new List<string>();
        for(int i=0;i<6;i++){
            bool left=i%2==0;float lane=i/2;var end=new Vector3((left?-1:1)*(9+lane*4),.08f,-8-lane*5);var begin=end+Vector3.right*(left?-65:65);var rotation=Quaternion.Euler(0,left?90:270,0);
            var car=UnityEngine.Object.Instantiate(m.gangCars[i%2].gameObject,m.vehicleAssaultRoot.transform);car.name="Assault sedan "+(i+1);car.transform.SetPositionAndRotation(end,rotation);
            foreach(var a in car.GetComponentsInChildren<AudioSource>(true))UnityEngine.Object.DestroyImmediate(a);
            foreach(var c in car.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
            foreach(var body in car.GetComponentsInChildren<Rigidbody>(true))UnityEngine.Object.DestroyImmediate(body);
            var collider=car.AddComponent<BoxCollider>();collider.center=new Vector3(0,.72f,0);collider.size=new Vector3(1.9f,1.45f,4.3f);
            var rb=car.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            var v=new ChapterThreeSiege.AssaultVehicle{car=car.transform,approach=Point("Approach "+i,begin,rotation),stop=Point("Stop "+i,end,rotation),launchAt=24+i*11,driveSeconds=6.2f,hitPoints=770};
            v.doors=car.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Convoy door ")).OrderBy(t=>t.name).ToArray();
            if(v.doors.Length!=2)throw new Exception("Expected two openable sedan doors");
            v.smoke=Fx("Assets/Scripts/Yun/Resources/EndingDamageSmoke.prefab",car.transform,"Engine damage smoke",new Vector3(0,1,1.3f));
            v.fire=Fx("Assets/Scripts/Yun/Resources/EndingEngineFire.prefab",car.transform,"Engine fire",new Vector3(0,.85f,1.25f));
            v.blast=Fx("Assets/Synty/PolygonHeist/Prefab/FX/FX_Explosion_Smoke_01.prefab",car.transform,"Vehicle explosion burst",Vector3.up*.8f);
            var flash=new GameObject("Explosion flash",typeof(Light));flash.transform.SetParent(car.transform,false);flash.transform.localPosition=Vector3.up*1.4f;v.explosionLight=flash.GetComponent<Light>();v.explosionLight.range=12;v.explosionLight.color=new Color(1,.42f,.08f);v.explosionLight.intensity=0;v.explosionLight.shadows=LightShadows.None;
            m.assaultVehicles[i]=v;car.SetActive(false);report.Add("Vehicle "+i+" "+begin+" -> "+end);
        }
        m.vehicleAssaultRoot.SetActive(false);m.m2UnlockSeconds=24;m.defenseSeconds=160;m.finalStandEarliest=100;m.finalStandFallback=145;m.maximumAttackers=9;
        m.supportedShopRoute=m.mingiEscapePath.Where(t=>t&&t.position.z<m.previous.mingiInside.position.z+.25f).ToArray();
        report.Add("Support start="+m.shopSupportStand.position+" inside door="+m.previous.mingiInside.position+" exterior="+m.injuryPoint.position);
        foreach(var p in m.supportedShopRoute)report.Add("Support route "+p.name+" "+p.position);
        foreach(var p in m.arrivalVehicles)report.Add("Park arrival stop "+p.position);
        m.m2Warning=m.assaultWarning;
        m.escapeSignal=new[]{"박진웅: 야 너네는 두 놈 도망가는거 추격해","민기: 저놈들끼리 싸우는 동안… 날 좀 부축해줘. 뒷문으로 가자."};
        m.injuryLines=new[]{"플레이어: 일어나. 내가 부축할게.","민기: 뒷문으로… 지금 빠져야 해."};
        EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();File.WriteAllLines("Logs/vehicle-assault-layout.txt",report);
    }
}
}
#endif
