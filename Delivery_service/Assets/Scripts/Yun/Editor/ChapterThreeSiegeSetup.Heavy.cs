#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using DeliveryService.Mok;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
    public static void InspectM2Original(){
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Low Poly Weapons VOL.1/Prefabs/M2_50cal.prefab");
        var go=UnityEngine.Object.Instantiate(prefab);
        var lines=go.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.name+" mesh="+f.sharedMesh.name+" local="+f.sharedMesh.bounds+" world="+f.GetComponent<Renderer>().bounds);
        File.WriteAllLines("Logs/m2-original-inspection.txt",lines);
        UnityEngine.Object.DestroyImmediate(go);
    }
    static void PollOriginalMount(){
        if(!EditorApplication.isPlaying&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&File.Exists("Logs/defense-props-apply.txt")){
            File.Delete("Logs/defense-props-apply.txt");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/YamajakiChapter.unity")return;
            EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-user-defense-layout-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
            var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            var cover=m.transform.Find("Yun 플레이어 매장 엄폐물");
            var outside=m.transform.Find("Yun 매장 외부 총격전 엄폐물");
            var roots=new[]{m.m2Base,cover,outside};var active=roots.Select(t=>t.gameObject.activeSelf).ToArray();
            var transforms=roots.SelectMany(t=>t.GetComponentsInChildren<Transform>(true)).Distinct().ToArray();
            var positions=transforms.Select(t=>t.position).ToArray();var scales=transforms.Select(t=>t.localScale).ToArray();var rotations=transforms.Select(t=>t.rotation).ToArray();
            var toggle=typeof(ChapterThreeSiege).GetMethod("SetBattleCoverVisible",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            try{
                foreach(bool visible in new[]{false,true,false}){toggle.Invoke(m,new object[]{visible});if(roots.Any(t=>t.gameObject.activeSelf!=visible))throw new Exception("Defense visibility mismatch");}
                for(int i=0;i<transforms.Length;i++)if(transforms[i].position!=positions[i]||transforms[i].localScale!=scales[i]||transforms[i].rotation!=rotations[i])throw new Exception("User layout changed");
                File.WriteAllText("Logs/defense-props-result.txt","PASS hidden before defense; visible with defense cover; hidden on rear escape. User positions, rotations and scales preserved. M2="+m.m2Base.position);
            }finally{for(int i=0;i<roots.Length;i++)roots[i].gameObject.SetActive(active[i]);}
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        if(!EditorApplication.isPlaying&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&File.Exists("Logs/defense-props-inspect.txt")){
            File.Delete("Logs/defense-props-inspect.txt");
            var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            string Path(Transform t)=>t.parent?Path(t.parent)+"/"+t.name:t.name;
            File.WriteAllLines("Logs/defense-props-inspection.txt",UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(t=>t.gameObject.scene==m.gameObject.scene&&(Vector3.Distance(t.position,m.m2Base.position)<3||Selection.transforms.Contains(t))).Select(t=>t.GetInstanceID()+" | "+Path(t)+" | "+t.position+" | active="+t.gameObject.activeSelf));
        }
        if(!EditorApplication.isPlaying&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&File.Exists("Logs/m2-audio-root.txt")){
            File.Delete("Logs/m2-audio-root.txt");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/YamajakiChapter.unity")return;
            EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-before-audio-root-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
            foreach(var audio in UnityEngine.Object.FindObjectsByType<DeliveryService.Yun.Audio.AudioManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(audio.gameObject.scene==scene){audio.transform.SetParent(null,true);audio.gameObject.SetActive(true);EditorUtility.SetDirty(audio);}
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            var go=new GameObject("M2 review camera");var camera=go.AddComponent<Camera>();camera.transform.position=m.m2Base.position+new Vector3(1.5f,1.4f,2.1f);camera.transform.LookAt(m.m2Base.position+Vector3.up*.3f);camera.fieldOfView=42;
            var rt=new RenderTexture(1280,720,24);camera.targetTexture=rt;camera.Render();var prior=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes("Logs/m2-original-preview.png",tex.EncodeToPNG());RenderTexture.active=prior;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);
        }
        if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/m2-original-apply.txt"))return;
        File.Delete("Logs/m2-original-apply.txt");
        try{ApplyOriginalMount();File.WriteAllText("Logs/m2-original-result.txt","PASS original tripod saved; yaw/pitch separated; score entries verified");}catch(Exception e){File.WriteAllText("Logs/m2-original-result.txt",e.ToString());Debug.LogException(e);}
    }
    public static void ApplyOriginalMount(){
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/YamajakiChapter.unity")throw new Exception("Open YamajakiChapter before applying; no other scene changed.");
        EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-before-original-mount-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
        var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
        if(!m||!m.m2Base)throw new Exception("Missing saved M2 emplacement");
        var old=m.m2Base.Find("Original M2 tripod");if(old)throw new Exception("Already installed");
        var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Low Poly Weapons VOL.1/Prefabs/M2_50cal.prefab"),m.m2Base);
        PrefabUtility.UnpackPrefabInstance(root,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        root.name="Original M2 tripod";root.transform.localPosition=Vector3.zero;root.transform.localRotation=Quaternion.identity;root.transform.localScale=Vector3.one*.87417847f;
        var stand=root.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="M2");
        var swivel=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="1");
        var gun=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Gun");
        var standRenderer=stand.GetComponent<Renderer>();root.transform.position+=Vector3.up*(m.m2Base.position.y-standRenderer.bounds.min.y);
        foreach(var camera in root.GetComponentsInChildren<Camera>(true))UnityEngine.Object.DestroyImmediate(camera.gameObject);
        foreach(var c in root.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
        var previousGun=m.m2Pitch.Find("M2 receiver and barrel");if(previousGun)UnityEngine.Object.DestroyImmediate(previousGun.gameObject);
        foreach(var t in m.m2Base.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Mount post"||t.name.StartsWith("Tripod leg ")).ToArray())UnityEngine.Object.DestroyImmediate(t.gameObject);
        var gunPosition=gun.position;var swivelPosition=swivel.position;
        m.m2Yaw.SetPositionAndRotation(swivelPosition,Quaternion.Euler(0,180,0));
        m.m2Pitch.SetPositionAndRotation(gunPosition,m.m2Yaw.rotation);
        gun.SetParent(m.m2Pitch,true);swivel.SetParent(m.m2Yaw,true);
        var b=gun.GetComponent<Renderer>().bounds;
        m.m2Muzzle.position=new Vector3(gun.position.x,gun.position.y+.025f,b.min.z-.015f);
        m.m2Muzzle.rotation=m.m2Yaw.rotation;
        var library=AssetDatabase.LoadAssetAtPath<DeliveryService.Yun.Audio.SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset");
        foreach(var id in new[]{DeliveryService.Yun.Audio.SoundId.CaptivityTension,DeliveryService.Yun.Audio.SoundId.CaptivityEscape,DeliveryService.Yun.Audio.SoundId.CaptivityReturn})if(!library.TryGetEntry(id,out var entry)||!entry.PickClip())throw new Exception("Missing score: "+id);
        EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        File.WriteAllText("Logs/m2-original-layout.txt","stand="+standRenderer.bounds+" yaw="+m.m2Yaw.position+" gun="+b+" muzzle="+m.m2Muzzle.position);
        Selection.activeGameObject=m.m2Base.gameObject;SceneView.lastActiveSceneView?.Frame(new Bounds(m.m2Yaw.position,Vector3.one*2.3f),false);
    }
    static void PollHeavySetup(){
        if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/heavy-setup.txt"))return;
        File.Delete("Logs/heavy-setup.txt");
        try{BuildHeavySiege();File.WriteAllText("Logs/heavy-setup-result.txt","PASS saved night siege, mounted M2, convoy and UI");}catch(Exception e){File.WriteAllText("Logs/heavy-setup-result.txt",e.ToString());Debug.LogException(e);}
    }
    static void BuildHeavySiege(){
        var current=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(current.isDirty)EditorSceneManager.SaveScene(current,"Assets/_Recovery/BeforeHeavySiege.unity",true);
        File.Copy("Assets/Scenes/YamajakiChapter.unity","Logs/Yamajaki-before-heavy-siege.unity",true);
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
        if(m.m2Base)throw new Exception("Already installed; preserve saved staging.");
        var group=new GameObject("Night siege staging").transform;group.SetParent(m.transform,false);
        Transform Point(string name,Vector3 position,Transform parent=null){var t=new GameObject(name).transform;t.SetParent(parent?parent:group);t.position=position;return t;}
        // Central clear floor between the front dining tables, seen from the counter.
        var center=new Vector3(0,.08f,4.3f);
        m.m2Base=Point("M2 fixed floor mount",center);m.m2Yaw=Point("M2 360 yaw",center+Vector3.up*1.32f,m.m2Base);m.m2Yaw.rotation=Quaternion.Euler(0,180,0);m.m2Pitch=Point("M2 elevation",m.m2Yaw.position,m.m2Yaw);m.m2Pitch.localRotation=Quaternion.identity;
        var gun=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/MokWeapons/M2_50cal.prefab"),m.m2Pitch);gun.name="M2 receiver and barrel";gun.transform.localPosition=new Vector3(0,0,-.36f);gun.transform.localRotation=Quaternion.identity;
        foreach(var collider in gun.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        var renderers=gun.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
        m.m2Muzzle=Point("M2 muzzle",m.m2Pitch.position+m.m2Pitch.forward*(bounds.size.z-.36f),m.m2Pitch);
        m.m2Operator=Point("M2 operator",center+Vector3.forward*.7f);
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=new Color(.11f,.12f,.12f)};AssetDatabase.CreateAsset(mat,"Assets/Scripts/Yun/Art/M2Mount.mat");
        void Metal(string name,Vector3 a,Vector3 b,float radius){var o=GameObject.CreatePrimitive(PrimitiveType.Cylinder);o.name=name;o.transform.SetParent(m.m2Base);o.transform.position=(a+b)*.5f;o.transform.up=(b-a).normalized;o.transform.localScale=new Vector3(radius,(b-a).magnitude*.5f,radius);o.GetComponent<Renderer>().sharedMaterial=mat;UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());}
        Metal("Mount post",center,center+Vector3.up*1.32f,.12f);
        for(int i=0;i<3;i++){var foot=center+Quaternion.Euler(0,i*120,0)*new Vector3(0,.03f,.56f);Metal("Tripod leg "+i,center+Vector3.up*.65f,foot,.065f);}
        var old=GameObject.Find("M2_50cal - mandatory shop equipment");if(old)old.SetActive(false);
        var lights=new GameObject("Night siege practical lights");lights.transform.SetParent(group);m.siegeNightLights=lights;
        foreach(var pos in new[]{new Vector3(-3,3,5),new Vector3(3,3,8),new Vector3(0,4,-5)}){var l=Point("Warm shop light",pos,lights.transform).gameObject.AddComponent<Light>();l.type=LightType.Point;l.range=13;l.intensity=pos.z<0?2:1.5f;l.color=pos.z<0?new Color(.65f,.75f,1):new Color(1,.72f,.43f);l.shadows=LightShadows.Soft;}lights.SetActive(false);
        var sky=new Material(Shader.Find("Skybox/Procedural"));sky.SetFloat("_Exposure",.23f);sky.SetColor("_SkyTint",new Color(.12f,.20f,.4f));sky.SetColor("_GroundColor",new Color(.02f,.025f,.04f));sky.SetFloat("_SunSize",.015f);AssetDatabase.CreateAsset(sky,"Assets/Scripts/Yun/Art/SiegeNightSky.mat");m.siegeNightSky=sky;
        m.gangArrivalRoot=new GameObject("Yamazaki arriving convoy");m.gangArrivalRoot.transform.SetParent(group);m.gangCars=new Transform[2];m.gangCarStarts=new Transform[2];m.gangCarStops=new Transform[2];m.gangPassengers=new AftermathActor[4];m.gangSeats=new Transform[4];m.gangExitStands=new Transform[4];
        var carPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Vehicles/SM_Veh_Car_Sedan_01.prefab");
        for(int i=0;i<2;i++){
            var car=(GameObject)PrefabUtility.InstantiatePrefab(carPrefab,m.gangArrivalRoot.transform);car.name="Yamazaki sedan "+i;car.transform.SetPositionAndRotation(new Vector3(-7+i*9,.08f,-9),Quaternion.Euler(0,270,0));m.gangCars[i]=car.transform;m.gangCarStops[i]=Point("Convoy stop "+i,car.transform.position);m.gangCarStarts[i]=Point("Convoy approach "+i,car.transform.position+Vector3.right*22);
            for(int j=0;j<2;j++){
                int n=i*2+j;var actorObject=UnityEngine.Object.Instantiate(m.reinforcementPrefab.gameObject,m.gangArrivalRoot.transform);actorObject.name="Yamazaki passenger "+n;
                foreach(var behaviour in actorObject.GetComponentsInChildren<MonoBehaviour>(true))behaviour.enabled=false;
                foreach(var c in actorObject.GetComponentsInChildren<Collider>(true))c.enabled=false;
                foreach(var rb in actorObject.GetComponentsInChildren<Rigidbody>(true)){rb.isKinematic=true;rb.useGravity=false;}
                var agent=actorObject.GetComponent<UnityEngine.AI.NavMeshAgent>();if(agent)agent.enabled=false;
                var actor=actorObject.AddComponent<AftermathActor>();actor.animator=actorObject.GetComponentInChildren<Animator>();actor.animator.runtimeAnimatorController=m.previous.chapter.mingiActor.animator.runtimeAnimatorController;actor.animator.enabled=true;
                var side=car.transform.position+new Vector3(j==0?-.65f:.65f,0,1.05f);m.gangSeats[n]=Point("Passenger exit start "+n,side);m.gangExitStands[n]=Point("Passenger exit end "+n,side+Vector3.forward*1.35f);m.gangExitStands[n].rotation=Quaternion.identity;actor.transform.position=side;m.gangPassengers[n]=actor;actorObject.SetActive(false);
            }
        }
        m.gangArrivalShot=Point("Convoy shot",new Vector3(6,2.2f,-2));m.gangArrivalShot.LookAt(new Vector3(-1,1,-9));m.gangArrivalRoot.SetActive(false);
        m.openingLines=new[]{"플레이어: 앞도 뒤도 막혔어.. 지금 나가면 바로 보여.","민기: 얼른 셔터부터 내릴게. 준비한 무기 꺼내!"};
        if(!m.callLines.Any(x=>x.Contains("연락처"))){var lines=m.callLines.ToList();lines.Insert(1,"민기: 실장한테 박진웅 연락처를 받아놨어. 저놈들을 서로 부딪치게 만드는 거야.");m.callLines=lines.ToArray();m.phoneDownLine++;}
        m.reopenLines=new[]{"민기: M107은 멀리 있는 놈들, M249는 몰려오는 놈들한테 써. 난 옆을 맡을게.","민기: 중기관총 급탄도 준비해 둘게. 우선 소총으로 버텨!"};
        m.maximumAttackers=9;m.defenseSeconds=115;m.finalPressure=85;m.m2UnlockSeconds=35;
        var covers=m.defenseCoverPoints.ToList();foreach(var p in new[]{new Vector3(-1.2f,.08f,1),new Vector3(1.4f,.08f,2),new Vector3(0,.08f,3.1f)})covers.Add(Point("Breach destination "+covers.Count,p));m.defenseCoverPoints=covers.ToArray();
        var canvas=m.battleHud.transform.parent;var hud=new GameObject("M2 heat HUD",typeof(RectTransform),typeof(Image));hud.transform.SetParent(canvas,false);var rt=hud.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=new Vector2(.5f,.12f);rt.sizeDelta=new Vector2(390,68);hud.GetComponent<Image>().color=new Color(.025f,.04f,.055f,.94f);hud.GetComponent<Image>().raycastTarget=false;m.m2Hud=hud;
        var label=new GameObject("Label",typeof(RectTransform),typeof(Text));label.transform.SetParent(hud.transform,false);var tx=label.GetComponent<Text>();tx.font=MokUIFont.Font;tx.fontSize=23;tx.color=new Color(1,.76f,.4f);tx.alignment=TextAnchor.MiddleCenter;tx.raycastTarget=false;tx.rectTransform.anchorMin=new Vector2(0,.4f);tx.rectTransform.anchorMax=Vector2.one;tx.rectTransform.offsetMin=tx.rectTransform.offsetMax=Vector2.zero;m.m2Label=tx;
        var bar=new GameObject("Heat",typeof(RectTransform),typeof(Image));bar.transform.SetParent(hud.transform,false);var im=bar.GetComponent<Image>();im.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");im.type=Image.Type.Filled;im.fillMethod=Image.FillMethod.Horizontal;im.fillAmount=0;im.raycastTarget=false;im.rectTransform.anchorMin=new Vector2(.04f,.13f);im.rectTransform.anchorMax=new Vector2(.96f,.3f);im.rectTransform.offsetMin=im.rectTransform.offsetMax=Vector2.zero;m.m2HeatFill=im;hud.SetActive(false);
        EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        File.WriteAllText("Logs/heavy-layout.txt","M2 "+m.m2Base.position+" entrance "+m.entranceShutter.position+" intro "+m.introPlayerStand.position);
    }
}}
#endif
