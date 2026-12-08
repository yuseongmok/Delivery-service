#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DeliveryService.Mok;
using DeliveryService.Yun.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace DeliveryService.Yun.Editor
{
    // Saves the set, lighting, physical phone and typography. No new runtime manager.
    [InitializeOnLoad] public static class ChapterThreeSafehouseSetup
    {
        static ChapterThreeSafehouseSetup(){EditorApplication.update+=ProcessRequest;}
        static void ProcessRequest(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/safehouse-request.txt"))return;string request=File.ReadAllText("Logs/safehouse-request.txt").Trim();File.Delete("Logs/safehouse-request.txt");if(request=="flow")ChapterThreeFarewellCheck.CheckFlow();else if(request=="sound23")RestoreActorAndAudio();else if(request=="readability")Readability();else if(request=="details")RefineDetails();else if(request=="inspect")InspectDetails();else if(request=="frame")FrameMirror();else if(request=="bridge")ChapterThreeFarewellCapture.CaptureBridge();else if(request=="polish")PolishBatch();else if(request=="install")InstallBatch();else if(request=="capture")ChapterThreeFarewellCapture.Capture();else if(request=="check")ChapterThreeFarewellCheck.CheckNormal();else if(request=="skip")ChapterThreeFarewellCheck.Check();}
        static void InspectDetails(){var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");var m=Object.FindFirstObjectByType<ChapterThreeSiege>();var b=new System.Text.StringBuilder();foreach(var r in m.safehouseManager.GetComponentsInChildren<SkinnedMeshRenderer>(true))b.AppendLine(r.name+" active="+r.gameObject.activeSelf+" mesh="+AssetDatabase.GetAssetPath(r.sharedMesh)+" materials="+string.Join(",",r.sharedMaterials.Select(x=>x?x.name:"null")));foreach(Transform t in m.safehouseRoot.transform)b.AppendLine("ROOT "+t.name+" "+t.localPosition);File.WriteAllText("Logs/Safehouse-inspect.txt",b.ToString());}
        const string Art="Assets/Scripts/Yun/Art/Safehouse";
        static Transform root;static Font font;
        static Material Mat(string name,Color color,bool unlit=false){string p=Art+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);if(!m){m=new Material(Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,p);}m.color=color;if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",0);EditorUtility.SetDirty(m);return m;}
        static GameObject Box(string name,Transform parent,Vector3 pos,Vector3 size,Material mat){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;Object.DestroyImmediate(g.GetComponent<Collider>());return g;}
        static Transform Point(string name,Vector3 pos,Vector3 look){var t=new GameObject(name).transform;t.SetParent(root,false);t.localPosition=pos;t.rotation=Quaternion.LookRotation(root.TransformPoint(look)-t.position);return t;}
        static GameObject Prop(string file,Vector3 center,Vector3 size,float yaw=0){var paths=AssetDatabase.FindAssets(file+" t:Prefab").Select(AssetDatabase.GUIDToAssetPath).Where(p=>Path.GetFileNameWithoutExtension(p)==file&&p.StartsWith("Assets/Synty/"));var path=paths.First();var g=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),root);g.transform.localPosition=center;g.transform.localRotation=Quaternion.Euler(0,yaw,0);var renderers=g.GetComponentsInChildren<Renderer>();var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);g.transform.localScale=Vector3.Scale(g.transform.localScale,new Vector3(size.x/Mathf.Max(.01f,b.size.x),size.y/Mathf.Max(.01f,b.size.y),size.z/Mathf.Max(.01f,b.size.z)));b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);g.transform.position+=root.TransformPoint(center)-b.center;foreach(var c in g.GetComponentsInChildren<Collider>())c.enabled=false;return g;}
        static Text Label(Transform parent,string name,string value,Vector2 pos,Vector2 size,int fs,Color color,TextAnchor align=TextAnchor.MiddleLeft){var g=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));g.transform.SetParent(parent,false);var r=(RectTransform)g.transform;r.sizeDelta=size;r.anchoredPosition=pos;var t=g.GetComponent<Text>();t.font=font;t.fontSize=fs;t.text=value;t.color=color;t.alignment=align;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Overflow;t.raycastTarget=false;return t;}
        static void Panel(Transform parent,Vector2 pos,Vector2 size,Color color){var g=new GameObject("Panel",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));g.transform.SetParent(parent,false);var r=(RectTransform)g.transform;r.sizeDelta=size;r.anchoredPosition=pos;g.GetComponent<Image>().color=color;}
        static void Lamp(string name,Vector3 pos,Color color,float power,float range){var g=new GameObject(name);g.transform.SetParent(root,false);g.transform.localPosition=pos;var l=g.AddComponent<Light>();l.type=LightType.Point;l.color=color;l.intensity=power;l.range=range;l.shadows=LightShadows.Soft;}
        // Continuous low-poly palm, wrist and tapered fingers, matching the game's faceted skin.
        static Transform Hand(string name,Transform parent,Vector3 pos,bool left,bool holding,Material skin,Material sleeve)
        {
            var g=new GameObject(name).transform;g.SetParent(parent,false);g.localPosition=pos;
            var vertices=new List<Vector3>();var tris=new List<int>();
            void Tube(Vector3 a,Vector3 b,float ra,float rb){var d=(b-a).normalized;var x=Vector3.Cross(d,Mathf.Abs(d.y)>.95f?Vector3.forward:Vector3.up).normalized;var y=Vector3.Cross(d,x);int n=vertices.Count;for(int i=0;i<8;i++){float q=i*Mathf.PI/4;var v=x*Mathf.Cos(q)+y*Mathf.Sin(q);vertices.Add(a+v*ra);vertices.Add(b+v*rb);}for(int i=0;i<8;i++){int j=(i+1)%8;tris.AddRange(new[]{n+2*i,n+2*j,n+2*i+1,n+2*j,n+2*j+1,n+2*i+1});}for(int i=1;i<7;i++){tris.AddRange(new[]{n,n+2*(i+1),n+2*i,n+1,n+2*i+1,n+2*(i+1)+1});}}
            Tube(new Vector3(0,-.14f,.04f),new Vector3(0,-.02f,0),.027f,.031f);
            Tube(new Vector3(0,-.024f,0),new Vector3(0,.033f,0),.035f,.038f);
            for(int i=0;i<4;i++){float x=(i-1.5f)*.019f;float length=i==3?.045f:.06f;var a=new Vector3(x,.028f,0);var b=a+new Vector3(0,length*.6f,holding?.025f:.007f);var c=b+new Vector3(0,holding?-.008f:length*.4f,holding?.027f:.004f);Tube(a,b,.010f,.009f);Tube(b,c,.009f,.0065f);}
            float sign=left?1:-1;Tube(new Vector3(sign*.029f,-.014f,-.01f),new Vector3(sign*.046f,.005f,-.018f),.014f,.011f);Tube(new Vector3(sign*.046f,.005f,-.018f),new Vector3(sign*.025f,.035f,-.023f),.011f,.007f);
            var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();string path=Art+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);mesh=old;}else AssetDatabase.CreateAsset(mesh,path);g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;g.gameObject.AddComponent<MeshRenderer>().sharedMaterial=skin;
            var cuff=Box("붉은 후드 소매",g,new Vector3(0,-.19f,.052f),new Vector3(.075f,.16f,.075f),sleeve);cuff.transform.localRotation=Quaternion.Euler(-17,0,0);return g;
        }


        static void RestoreActorAndAudio(){
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++){var open=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(open.isDirty)EditorSceneManager.SaveScene(open,"Logs/SiegeBackups/Unsaved-before-sound23-"+i+".unity",true);}
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Safehouse-before-sound23.unity",true);var m=Object.FindFirstObjectByType<ChapterThreeSiege>();root=m.safehouseRoot.transform;
            var backup=EditorSceneManager.OpenScene("Assets/Scripts/Yun/Art/Safehouse/RestoreBackup.unity",OpenSceneMode.Additive);var prior=Object.FindObjectsByType<ChapterThreeSiege>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(x=>x.gameObject.scene==backup);var restored=Object.Instantiate(prior.safehouseManager.gameObject,root);restored.name="실장 · 기존 외형 복원";restored.transform.SetPositionAndRotation(m.safehouseManager.transform.position,m.safehouseManager.transform.rotation);Object.DestroyImmediate(m.safehouseManager.gameObject);m.safehouseManager=restored.GetComponent<AftermathActor>();EditorSceneManager.CloseScene(backup,true);AssetDatabase.DeleteAsset("Assets/Scripts/Yun/Art/Safehouse/RestoreBackup.unity");UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            var a=m.safehouseManager.animator;var head=a.GetBoneTransform(HumanBodyBones.Head);var r=restored.GetComponentInChildren<SkinnedMeshRenderer>();var baked=new Mesh();r.BakeMesh(baked);var weights=r.sharedMesh.boneWeights;var vertices=baked.vertices;var points=new List<Vector3>();for(int i=0;i<vertices.Length;i++){int bone=weights[i].boneIndex0;if(r.bones[bone]==head||r.bones[bone].IsChildOf(head))points.Add(r.transform.TransformPoint(vertices[i]));}var bounds=new Bounds(points[0],Vector3.zero);foreach(var v in points)bounds.Encapsulate(v);
            var cap=new GameObject("실장 정수리 보완 · 기존 얼굴 유지");cap.transform.SetParent(head,false);cap.transform.position=new Vector3(bounds.center.x,bounds.max.y-.055f,bounds.center.z);cap.transform.rotation=Quaternion.identity;
            var verts=new List<Vector3>();var tris=new List<int>();for(int ring=0;ring<3;ring++){float rad=ring==0?1: ring==1?.78f:.12f;float y=ring==0?-.035f:ring==1?.025f:.055f;for(int j=0;j<12;j++){float angle=j*Mathf.PI/6;verts.Add(new Vector3(Mathf.Cos(angle)*bounds.size.x*.46f*rad,y,Mathf.Sin(angle)*bounds.size.z*.42f*rad));}}for(int ring=0;ring<2;ring++)for(int j=0;j<12;j++){int k=(j+1)%12,b=ring*12;tris.AddRange(new[]{b+j,b+12+j,b+k,b+k,b+12+j,b+12+k});}for(int j=1;j<11;j++)tris.AddRange(new[]{24,24+j+1,24+j});var mesh=new Mesh();mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();AssetDatabase.CreateAsset(mesh,Art+"/BrokerScalp.asset");cap.AddComponent<MeshFilter>().sharedMesh=mesh;cap.AddComponent<MeshRenderer>().sharedMaterial=Mat("BrokerScalp",new Color(.65f,.59f,.45f));Object.DestroyImmediate(baked);
            var library=AssetDatabase.LoadAssetAtPath<SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset");library.FillMissingEntries();void Sound(SoundId id,string path,float volume,bool loop,bool music){if(!library.TryGetEntry(id,out var e))throw new Exception("Missing sound slot");e.clips=new[]{AssetDatabase.LoadAssetAtPath<AudioClip>(path)};if(!e.clips[0])throw new Exception("Missing "+path);e.volume=volume;e.loop=loop;e.pitchRange=Vector2.one;e.category=music?SoundCategory.Bgm:SoundCategory.Sfx;e.spatialMode=SoundSpatialMode.TwoDimensional;e.startSeconds=0;e.durationSeconds=0;}
            Sound(SoundId.SafehouseMusic,"Assets/Scripts/Yun/Audio/Clips/SafehouseMusic.mp3",.27f,true,true);Sound(SoundId.SafehouseRoom,"Assets/Sounds/실내 배경음.mp3",.12f,true,false);Sound(SoundId.SafehouseDrip,"Assets/Scripts/Yun/Audio/Clips/SafehouseDrip.mp3",.3f,false,false);
            EditorUtility.SetDirty(library);EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();File.WriteAllText("Logs/Safehouse-sound23.txt","PASS: restored pre-replacement broker + scalp repair; 3 sound slots installed.");
        }
        static void Readability(){var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");var m=Object.FindFirstObjectByType<ChapterThreeSiege>();m.safehouseMessageText.fontSize=38;m.safehouseMessageText.lineSpacing=1.25f;EditorUtility.SetDirty(m.safehouseMessageText);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllText("Logs/Safehouse-readability.txt","PASS");}
        static void RefineDetails(){
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++){var open=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(open.isDirty)EditorSceneManager.SaveScene(open,"Logs/SiegeBackups/Unsaved-before-details-"+i+".unity",true);}
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Safehouse-before-details.unity",true);
            var m=Object.FindFirstObjectByType<ChapterThreeSiege>();root=m.safehouseRoot.transform;
            var camera=m.safehouseMirrorCamera;camera.transform.localPosition=new Vector3(-2,1.57f,3.53f);camera.transform.localRotation=Quaternion.Euler(0,180,0);camera.nearClipPlane=1.21f;camera.farClipPlane=12;camera.cullingMask=~(1<<28);camera.fieldOfView=55;
            var glass=root.Find("거울 · 플레이어 반사");glass.gameObject.layer=28;var mat=glass.GetComponent<Renderer>().sharedMaterial;mat.SetTextureScale("_BaseMap",new Vector2(-1,1));mat.SetTextureOffset("_BaseMap",new Vector2(1,0));EditorUtility.SetDirty(mat);
            var proxy=root.Find("거울 속 플레이어 · 붉은 후드");proxy.localPosition=new Vector3(-2,0,1.16f);proxy.localRotation=Quaternion.identity;root.Find("거울 속 어두운 벽").gameObject.SetActive(false);
            var old=m.safehouseManager;var manager=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonHeist/Prefab/Characters/SM_Chr_Male_SuitVest_01.prefab"),root);manager.name="실장 · 원본 완전한 모델";manager.transform.SetPositionAndRotation(old.transform.position,old.transform.rotation);var a=manager.GetComponentInChildren<Animator>();a.runtimeAnimatorController=m.arrivalPark.animator.runtimeAnimatorController;a.applyRootMotion=false;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            foreach(var c in manager.GetComponentsInChildren<Collider>())c.enabled=false;
            m.safehouseManager=manager.AddComponent<AftermathActor>();m.safehouseManager.animator=a;m.safehouseManager.lookWeight=.8f;Object.DestroyImmediate(old.gameObject);
            var cv=m.safehousePhoneRig.GetComponentInChildren<Canvas>(true);foreach(Transform child in cv.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
            ((RectTransform)cv.transform).sizeDelta=new Vector2(540,960);cv.transform.localScale=Vector3.one*.00039f;
            var appRoot=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Mok/ShopUI/StoryPhoneApp.prefab"),cv.transform);var app=appRoot.GetComponent<StoryPhoneApp>();var rect=(RectTransform)appRoot.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=Vector2.zero;rect.localScale=Vector3.one;
            foreach(var card in app.cards)card.gameObject.SetActive(false);app.detailPaper.gameObject.SetActive(true);app.heading.text="민기 · 읽음";app.action.text="";app.body.text=m.mingiLastMessage;m.safehouseMessageText=app.body;Object.DestroyImmediate(app);appRoot.SetActive(true);
            m.safehousePlan[m.safehousePlan.Length-1]="플레이어: 상관없어.";
            m.safehouseManagerContact.localPosition=new Vector3(.10f,.025f,.07f);
            EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();File.WriteAllText("Logs/Safehouse-details.txt","PASS: reflected room, original message prefab, complete manager rig, dialogue.");
        }
        static void FrameMirror(){var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Safehouse-before-framing.unity",true);var m=Object.FindFirstObjectByType<ChapterThreeSiege>();m.safehouseMirrorCamera.transform.localPosition=new Vector3(-2,1.62f,2.6f);m.safehouseMirrorCamera.fieldOfView=55;var room=m.safehouseRoot.transform;var glass=room.Find("거울 · 플레이어 반사");glass.localPosition=new Vector3(-2,1.68f,2.345f);glass.localScale=new Vector3(.85f,.88f,1);var frame=room.Find("거울 프레임");frame.localPosition=new Vector3(-2,1.68f,2.38f);frame.localScale=new Vector3(.94f,.97f,.055f);m.safehouseMirrorView.rotation=Quaternion.LookRotation(room.TransformPoint(new Vector3(-2,1.68f,2.345f))-m.safehouseMirrorView.position);EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllText("Logs/Safehouse-framing.txt","PASS");}
        public static void PolishBatch()
        {
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Safehouse-mirror-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=Object.FindFirstObjectByType<ChapterThreeSiege>();root=m.safehouseRoot.transform;
                var dark=Mat("Metal",new Color(.065f,.08f,.09f));var ceramic=Mat("Ceramic",new Color(.67f,.69f,.64f));var metal=Mat("Chrome",new Color(.42f,.48f,.52f));metal.SetFloat("_Metallic",.75f);metal.SetFloat("_Smoothness",.65f);
                foreach(var n in new[]{"물받이","세면대 앞턱","세면대 뒤턱","세면대 측면","수도꼭지","수도 주둥이"})foreach(var t in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name==n).ToArray())Object.DestroyImmediate(t.gameObject);
                m.safehouseWater.SetActive(false);m.safehouseWashHands.SetActive(false);
                var verts=new List<Vector3>();var tri=new List<int>();var rings=new[]{new Vector3(.61f,.91f,.37f),new Vector3(.59f,.95f,.35f),new Vector3(.48f,.95f,.27f),new Vector3(.43f,.86f,.24f),new Vector3(.27f,.77f,.15f)};
                for(int r=0;r<rings.Length;r++)for(int i=0;i<32;i++){float a=i*Mathf.PI/16;verts.Add(new Vector3(-2+Mathf.Cos(a)*rings[r].x,rings[r].y,2+Mathf.Sin(a)*rings[r].z));}
                for(int r=0;r<rings.Length-1;r++)for(int i=0;i<32;i++){int j=(i+1)%32,n=r*32;tri.AddRange(new[]{n+i,n+32+i,n+j,n+j,n+32+i,n+32+j});}
                verts.Add(new Vector3(-2,.77f,2));for(int i=0;i<32;i++)tri.AddRange(new[]{160,128+(i+1)%32,128+i});
                var mesh=new Mesh();mesh.SetVertices(verts);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();string mp=Art+"/CeramicBasin.asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(mp);if(saved){EditorUtility.CopySerialized(mesh,saved);Object.DestroyImmediate(mesh);mesh=saved;}else AssetDatabase.CreateAsset(mesh,mp);
                var basin=new GameObject("모서리가 둥근 도기 세면볼",typeof(MeshFilter),typeof(MeshRenderer));basin.transform.SetParent(root,false);basin.GetComponent<MeshFilter>().sharedMesh=mesh;basin.GetComponent<Renderer>().sharedMaterial=ceramic;
                GameObject Rod(string n,Vector3 a,Vector3 b,float radius,Material mat){var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);g.name=n;g.transform.SetParent(root,false);g.transform.localPosition=(a+b)*.5f;g.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);g.transform.localScale=new Vector3(radius*2,(b-a).magnitude*.5f,radius*2);g.GetComponent<Renderer>().sharedMaterial=mat;Object.DestroyImmediate(g.GetComponent<Collider>());return g;}
                Rod("수도꼭지 받침",new Vector3(-2,.94f,2.29f),new Vector3(-2,.97f,2.29f),.065f,metal);
                Rod("금속 수도관",new Vector3(-2,.96f,2.29f),new Vector3(-2,1.17f,2.29f),.026f,metal);
                Rod("굽은 수도 주둥이",new Vector3(-2,1.17f,2.29f),new Vector3(-2,1.20f,2.03f),.025f,metal);
                Rod("수도 출구",new Vector3(-2,1.20f,2.03f),new Vector3(-2,1.16f,2.02f),.026f,metal);
                Rod("수도 조절 손잡이",new Vector3(-2,1.16f,2.29f),new Vector3(-1.9f,1.16f,2.29f),.016f,metal);
                Rod("배수구",new Vector3(-2,.772f,2),new Vector3(-2,.779f,2),.055f,metal);
                Rod("배수구 어두운 중심",new Vector3(-2,.78f,2),new Vector3(-2,.783f,2),.018f,dark);
                for(int i=0;i<2;i++){Box("하부장 문",root,new Vector3(-2.3f+i*.6f,.4f,1.59f),new Vector3(.56f,.65f,.045f),Mat("Cabinet",new Color(.24f,.26f,.23f)));Rod("하부장 손잡이",new Vector3(-2.1f+i*.2f,.47f,1.55f),new Vector3(-2.1f+i*.2f,.59f,1.55f),.012f,metal);}
                Box("세면 공간 타일 벽",root,new Vector3(-2,1.5f,2.49f),new Vector3(1.65f,2.9f,.12f),Mat("WallTile",new Color(.33f,.38f,.37f)));
                for(int i=0;i<8;i++)Box("타일 줄눈",root,new Vector3(-2,.22f+i*.35f,2.42f),new Vector3(1.6f,.009f,.004f),dark);
                Box("거울 프레임",root,new Vector3(-2,1.78f,2.38f),new Vector3(1.02f,1.08f,.055f),dark);
                var rt=AssetDatabase.LoadAssetAtPath<RenderTexture>(Art+"/Mirror.renderTexture");if(!rt){rt=new RenderTexture(768,768,24);AssetDatabase.CreateAsset(rt,Art+"/Mirror.renderTexture");}
                var mm=Mat("Mirror",Color.white,true);mm.SetTexture("_BaseMap",rt);
                var mirror=GameObject.CreatePrimitive(PrimitiveType.Quad);mirror.name="거울 · 플레이어 반사";mirror.transform.SetParent(root,false);mirror.transform.localPosition=new Vector3(-2,1.78f,2.345f);mirror.transform.localScale=new Vector3(.93f,.99f,1);mirror.GetComponent<Renderer>().sharedMaterial=mm;Object.DestroyImmediate(mirror.GetComponent<Collider>());
                var cg=new GameObject("거울 전용 카메라");cg.transform.SetParent(root,false);cg.transform.localPosition=new Vector3(-2,1.5f,2.6f);cg.transform.localRotation=Quaternion.identity;var camera=cg.AddComponent<Camera>();camera.targetTexture=rt;camera.fieldOfView=48;camera.cullingMask=1<<29;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.07f,.095f,.11f);camera.nearClipPlane=.05f;camera.enabled=false;m.safehouseMirrorCamera=camera;
                var avatar=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Characters/Character_Male_Hoodie.prefab"),root);avatar.name="거울 속 플레이어 · 붉은 후드";avatar.transform.localPosition=new Vector3(-2,0,3.9f);avatar.transform.localRotation=Quaternion.Euler(0,180,0);foreach(var t in avatar.GetComponentsInChildren<Transform>(true))t.gameObject.layer=29;var animator=avatar.GetComponentInChildren<Animator>();animator.runtimeAnimatorController=m.arrivalPark.animator.runtimeAnimatorController;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.applyRootMotion=false;
                var back=Box("거울 속 어두운 벽",root,new Vector3(-2,1.5f,4.7f),new Vector3(3,3,.1f),Mat("ReflectionWall",new Color(.12f,.16f,.17f)));back.layer=29;
                m.safehouseMirrorView=Point("세면대 · 거울로 고개 들기",m.safehouseSinkView.localPosition,new Vector3(-2,1.77f,2.345f));
                var drop=GameObject.CreatePrimitive(PrimitiveType.Sphere);drop.name="간헐적으로 떨어지는 물방울";drop.transform.SetParent(root,false);drop.transform.localScale=new Vector3(.012f,.018f,.012f);drop.GetComponent<Renderer>().sharedMaterial=Mat("WaterDrop",new Color(.45f,.68f,.76f));Object.DestroyImmediate(drop.GetComponent<Collider>());m.safehouseDrop=drop.transform;
                m.safehousePhoneRig.localPosition=new Vector3(.14f,-.025f,.56f);
                foreach(var t in m.safehousePhoneRig.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="PhoneLeft"||t.name=="PhoneRight").ToArray())t.gameObject.SetActive(false);
                m.safehousePhoneTable=Point("휴대폰 내려놓는 테이블 위치",new Vector3(.53f,.833f,2.47f),Vector3.zero);m.safehousePhoneTable.localRotation=Quaternion.Euler(90,0,-12);
                m.safehouseTimeCard="";m.safehouseQuestion="실장: ……민기는..?";m.safehouseDeathReply="플레이어: ……죽었어… 박진웅에게…";m.safehouseCondolence="실장: …유감이야.";
                m.safehousePlan=new[]{"실장: 박진웅 쪽을 알아봤어. 야마자키파와 회담이 잡혀 있더군.","실장: 장소는 여기야.","실장: 하지만 지금 움직이는 건 위험해.","플레이어: ……어디 있는지부터 알려줘."};
                root.gameObject.SetActive(false);EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();File.WriteAllText("Logs/Safehouse-polish.txt","PASS mirror, basin, drip, phone, dialogue order saved");
            }catch(Exception e){File.WriteAllText("Logs/Safehouse-error.txt",e.ToString());Debug.LogException(e);}
        }
        public static void InstallBatch()
        {
            try{
                Directory.CreateDirectory(Art);AssetDatabase.Refresh();font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BMJUA_ttf.ttf");
                for(int i=0;i<EditorSceneManager.sceneCount;i++){var open=EditorSceneManager.GetSceneAt(i);if(open.isDirty){Directory.CreateDirectory("Logs/SiegeBackups");EditorSceneManager.SaveScene(open,"Logs/SiegeBackups/Unsaved-"+open.name+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);}}
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");Directory.CreateDirectory("Logs/SiegeBackups");EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Farewell-safehouse-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=Object.FindFirstObjectByType<ChapterThreeSiege>();if(m.safehouseRoot)Object.DestroyImmediate(m.safehouseRoot);if(m.safehouseTitle)Object.DestroyImmediate(m.safehouseTitle.GetComponentInParent<Canvas>().gameObject);
                root=new GameObject("4챕터 연결 · 실장의 은신처").transform;root.position=new Vector3(800,40,800);m.safehouseRoot=root.gameObject;
                var plaster=Mat("Plaster",new Color(.27f,.3f,.29f));var dark=Mat("Metal",new Color(.035f,.045f,.05f));var timber=Mat("Wood",new Color(.21f,.15f,.1f));var tile=Mat("Tile",new Color(.48f,.51f,.46f));var skin=Mat("Skin",new Color(.74f,.59f,.44f));var red=Mat("Hoodie",new Color(.43f,.08f,.055f));var paper=Mat("Paper",new Color(.73f,.68f,.54f));
                Box("바닥",root,new Vector3(0,-.1f,3),new Vector3(7,.2f,8),timber);Box("천장",root,new Vector3(0,3.1f,3),new Vector3(7,.15f,8),plaster);
                Box("뒷벽",root,new Vector3(0,1.5f,6.7f),new Vector3(7,3,.18f),plaster);Box("왼벽",root,new Vector3(-3.4f,1.5f,3),new Vector3(.18f,3,8),plaster);Box("오른벽",root,new Vector3(3.4f,1.5f,3),new Vector3(.18f,3,8),plaster);Box("앞벽",root,new Vector3(0,1.5f,-.9f),new Vector3(7,3,.18f),plaster);
                for(int i=0;i<15;i++)Box("바닥 판재 이음",root,new Vector3(-3.3f+i*.46f,.007f,3),new Vector3(.012f,.008f,7.7f),dark);
                Prop("SM_Prop_Table_02",new Vector3(0,.4f,2.8f),new Vector3(1.85f,.8f,1.1f));
                Prop("SM_Prop_Couch_01",new Vector3(0,.45f,-.3f),new Vector3(2.4f,.9f,.8f));
                Prop("SM_Gen_Prop_Chair_01",new Vector3(1.4f,.5f,4.1f),new Vector3(.65f,1,.6f),160);
                Prop("SM_Gen_Prop_Shelf_03",new Vector3(2.5f,1.15f,5.9f),new Vector3(1.2f,2.3f,.4f));
                Prop("SM_Prop_Box_01",new Vector3(2.4f,.3f,5.5f),new Vector3(.65f,.6f,.55f));
                Prop("SM_Prop_DeskLight_01",new Vector3(.69f,1.05f,2.95f),new Vector3(.3f,.5f,.3f));
                Prop("SM_Gen_Prop_Mug_01",new Vector3(-.6f,.9f,2.8f),new Vector3(.13f,.17f,.13f));
                Prop("SM_Prop_Door_01",new Vector3(-2,1.1f,6.59f),new Vector3(1,2.2f,.12f));
                // Windows, slats and practical lights give the room a lived-in night silhouette.
                Box("밤 창문",root,new Vector3(0,1.9f,6.58f),new Vector3(1.8f,1.15f,.05f),Mat("WindowNight",new Color(.05f,.11f,.2f),true));
                for(int i=0;i<9;i++)Box("블라인드",root,new Vector3(0,1.38f+i*.13f,6.53f),new Vector3(1.9f,.068f,.065f),timber);
                Lamp("테이블 전등",new Vector3(.5f,1.5f,2.7f),new Color(1,.72f,.42f),3,5);Lamp("창문 푸른 반사",new Vector3(0,2.2f,5.7f),new Color(.39f,.58f,1),1.5f,5);Lamp("손과 얼굴 · 약한 반사광",new Vector3(0,1.8f,.45f),new Color(.76f,.8f,.86f),1.4f,3);Lamp("세면대 전등",new Vector3(-2,2.3f,1.8f),new Color(.85f,.9f,1),2,4);
                // A recessed basin, not a solid cube: the hands rest above the visible water.
                Box("세면대 하부장",root,new Vector3(-2,.38f,2),new Vector3(1.25f,.76f,.8f),timber);
                Box("물받이",root,new Vector3(-2,.79f,2),new Vector3(.8f,.04f,.49f),dark);
                Box("세면대 앞턱",root,new Vector3(-2,.88f,1.64f),new Vector3(1.25f,.17f,.13f),tile);Box("세면대 뒤턱",root,new Vector3(-2,.88f,2.36f),new Vector3(1.25f,.17f,.13f),tile);
                foreach(float x in new[]{-2.57f,-1.43f})Box("세면대 측면",root,new Vector3(x,.88f,2),new Vector3(.12f,.17f,.72f),tile);
                Box("수도꼭지",root,new Vector3(-2,1.02f,2.25f),new Vector3(.045f,.29f,.045f),dark);Box("수도 주둥이",root,new Vector3(-2,1.15f,2.14f),new Vector3(.045f,.045f,.26f),dark);
                m.safehouseWater=Box("흐르는 물",root,new Vector3(-2,.99f,2.02f),new Vector3(.012f,.3f,.012f),Mat("Water",new Color(.39f,.66f,.75f),true));
                var hands=new GameObject("손 씻기 · 떨리는 손").transform;hands.SetParent(root,false);hands.localPosition=new Vector3(-2,.98f,1.86f);m.safehouseWashHands=hands.gameObject;
                var left=Hand("WashLeft",hands,new Vector3(-.065f,0,0),true,false,skin,red);left.localRotation=Quaternion.Euler(65,0,-20);var right=Hand("WashRight",hands,new Vector3(.065f,0,.015f),false,false,skin,red);right.localRotation=Quaternion.Euler(65,0,20);
                m.safehouseSinkView=Point("세면대 · 플레이어 눈높이",new Vector3(-2,1.57f,1.16f),new Vector3(-2,.95f,2));
                m.safehouseSeatView=Point("의자 · 휴대폰을 보는 시선",new Vector3(0,1.2f,1.1f),new Vector3(0,1,3));
                m.safehouseManagerView=Point("의자 · 실장을 보는 시선",new Vector3(0,1.2f,1.1f),new Vector3(.1f,1.48f,3.6f));
                var anchor=new GameObject("플레이어 1인칭 소품 기준").transform;anchor.SetParent(root,false);m.safehouseHandsAnchor=anchor;
                var phone=new GameObject("민기의 마지막 문자 · 손에 든 휴대폰").transform;phone.SetParent(anchor,false);phone.localPosition=new Vector3(.015f,-.01f,.52f);phone.localScale=Vector3.one*.82f;m.safehousePhoneRig=phone;
                Box("휴대폰 케이스",phone,Vector3.zero,new Vector3(.24f,.41f,.018f),dark);
                var cv=new GameObject("실제 휴대폰 화면",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();cv.renderMode=RenderMode.WorldSpace;cv.transform.SetParent(phone,false);cv.transform.localPosition=new Vector3(0,0,-.011f);cv.transform.localScale=Vector3.one*.00054f;((RectTransform)cv.transform).sizeDelta=new Vector2(410,710);
                Panel(cv.transform,Vector2.zero,new Vector2(410,710),new Color(.09f,.12f,.15f));Panel(cv.transform,new Vector2(0,270),new Vector2(410,100),new Color(.14f,.18f,.21f));
                Label(cv.transform,"상대","‹   민기",new Vector2(0,270),new Vector2(355,80),35,Color.white);
                Label(cv.transform,"기록","이전 대화 · 마지막 배달 전",new Vector2(0,186),new Vector2(370,50),23,new Color(.6f,.65f,.67f),TextAnchor.MiddleCenter);
                Panel(cv.transform,new Vector2(-8,-4),new Vector2(366,290),new Color(.24f,.29f,.3f));
                m.safehouseMessageText=Label(cv.transform,"민기 마지막 문자",m.mingiLastMessage,new Vector2(-8,-4),new Vector2(326,267),29,new Color(.96f,.95f,.9f));
                Label(cv.transform,"답장 입력란","메시지 입력…",new Vector2(0,-275),new Vector2(350,60),25,new Color(.48f,.52f,.55f));
                var hold=Hand("PhoneLeft",phone,new Vector3(-.123f,-.10f,-.002f),true,true,skin,red);hold.localRotation=Quaternion.Euler(0,0,-12);
                m.safehouseReplyHand=Hand("PhoneRight",phone,new Vector3(.15f,-.15f,-.015f),false,false,skin,red);m.safehouseReplyHand.localRotation=Quaternion.Euler(0,-15,20);
                // Reuse the actual Chapter 3 manager model, not Park's body.
                var city=EditorSceneManager.OpenScene("Assets/Scenes/NewHarborCity.unity",OpenSceneMode.Additive);
                var intro=Object.FindObjectsByType<MissionManager>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(x=>x.gameObject.scene==city);
                var source=intro.deliveryNpc;if(!source)throw new Exception("Saved Chapter3 broker reference is missing");
                var actor=Object.Instantiate(source,root);actor.name="실장 · 은신처 대화";
                foreach(var b in actor.GetComponentsInChildren<MonoBehaviour>(true))Object.DestroyImmediate(b);
                foreach(var c in actor.GetComponentsInChildren<Collider>(true))c.enabled=false;foreach(var rb in actor.GetComponentsInChildren<Rigidbody>(true)){rb.isKinematic=true;rb.useGravity=false;}
                m.safehouseManager=actor.AddComponent<AftermathActor>();var anim=actor.GetComponentInChildren<Animator>(true);m.safehouseManager.animator=anim;anim.runtimeAnimatorController=m.arrivalPark.animator.runtimeAnimatorController;anim.applyRootMotion=false;anim.enabled=true;anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                actor.SetActive(true);actor.transform.localPosition=new Vector3(.1f,0,3.45f);actor.transform.localRotation=Quaternion.Euler(0,180,0);
                m.safehouseManager.seated=0;
                EditorSceneManager.CloseScene(city,true);UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
                m.safehouseFolder=new GameObject("회담장 정보 봉투").transform;m.safehouseFolder.SetParent(root,false);m.safehouseFolder.localPosition=new Vector3(.05f,.825f,3.07f);Box("봉투",m.safehouseFolder,Vector3.zero,new Vector3(.46f,.015f,.31f),paper);
                var noteCanvas=new GameObject("회담장 정보",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();noteCanvas.renderMode=RenderMode.WorldSpace;noteCanvas.transform.SetParent(m.safehouseFolder,false);noteCanvas.transform.localScale=Vector3.one*.001f;noteCanvas.transform.localPosition=new Vector3(0,.01f,0);noteCanvas.transform.localRotation=Quaternion.Euler(90,0,0);Label(noteCanvas.transform,"정보","야마자키파 회담장\n박진웅 · 참석 예정",Vector2.zero,new Vector2(400,220),38,new Color(.15f,.16f,.15f),TextAnchor.MiddleCenter);
                m.safehouseManagerContact=new GameObject("봉투에 닿는 실장 손").transform;m.safehouseManagerContact.SetParent(m.safehouseFolder,false);m.safehouseManagerContact.localPosition=new Vector3(.1f,.035f,.04f);
                var titleCanvas=new GameObject("4챕터 전환 타이틀",typeof(Canvas),typeof(CanvasScaler));var canvas=titleCanvas.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32767;var scaler=titleCanvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);
                m.safehouseTitle=Label(titleCanvas.transform,"시간 · 챕터 제목","",Vector2.zero,new Vector2(1200,300),52,new Color(.94f,.9f,.8f),TextAnchor.MiddleCenter);m.safehouseTitle.gameObject.SetActive(false);
                root.gameObject.SetActive(false);EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();File.WriteAllText("Logs/Safehouse-setup.txt","PASS: saved interior, actual Chapter3 manager, phone, editable dialogue, first-person views.");if(Application.isBatchMode)EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);File.WriteAllText("Logs/Safehouse-error.txt",e.ToString());if(Application.isBatchMode)EditorApplication.Exit(1);}
        }
    }
}
#endif
