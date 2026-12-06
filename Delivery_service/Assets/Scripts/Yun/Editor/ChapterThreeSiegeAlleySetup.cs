#if UNITY_EDITOR
using System;
using System.Linq;
using DeliveryService.Mok;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeliveryService.Yun.Editor
{
    public static partial class ChapterThreeSiegeSetup
    {
        public static void FixShopSupportBatch(){
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                System.IO.Directory.CreateDirectory("Logs/SiegeBackups");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-support-clearance-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                var point=m.transform.Find("상자 안쪽 부축 위치");
                if(!point){point=new GameObject("상자 안쪽 부축 위치").transform;point.SetParent(m.transform);}
                point.position=m.shopInjuryStand.position+Vector3.left*1.5f;point.rotation=Quaternion.identity;m.shopSupportStand=point;
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                ArrivalRecoveryTestBatch();
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void InstallShopInjuryBatch(){
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                System.IO.Directory.CreateDirectory("Logs/SiegeBackups");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-shop-injury-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                Transform Point(string name,Vector3 p){var t=m.transform.Find(name);if(!t){t=new GameObject(name).transform;t.SetParent(m.transform);}t.position=p;return t;}
                m.shopInjuryStand=Point("옆 셔터 민기 피격 위치",m.mingiBattleStand.position);
                m.shopInjuryStand.rotation=m.mingiBattleStand.rotation;
                m.alleyShooterStand.name="민기 피격 사수 · 정문 바깥";
                m.alleyShooterStand.position=new Vector3(1f,.08f,-1f);m.alleyShooterStand.LookAt(m.shopInjuryStand.position);
                m.shopInjuryShot=Point("정문 사격과 민기 피격 카메라",new Vector3(7,2,10));
                m.shopInjuryShot.LookAt(m.shopInjuryStand.position+Vector3.up*.9f);
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                ArrivalRecoveryTestBatch();
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void PolishAlleyFallBatch(){
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-push-fall-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                m.gatePlayerSafeStand.position=new Vector3(-7.7f,.08f,28.5f);
                m.gatePushShot.position=new Vector3(-12.8f,2.7f,27.4f);m.gatePushShot.LookAt(new Vector3(-6.5f,.8f,27.7f));
                m.supportTravelSeconds=3.5f;m.pushFallSeconds=1.25f;
                Require(Vector2.Distance(new Vector2(-5,25.1f),new Vector2(-7.7f,28.5f))>4.1f,"Fallen player outside full gate sweep");
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                ArrivalRecoveryTestBatch();
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        static int RemoveOversizedAlleyGun(ChapterThreeSiege m){
            var guns=m.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="민기 피격 사수 권총").ToArray();
            foreach(var gun in guns)UnityEngine.Object.DestroyImmediate(gun.gameObject);
            return guns.Length;
        }
        public static void RemoveAlleyGunBatch(){
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                System.IO.Directory.CreateDirectory("Logs/SiegeBackups");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-remove-alley-gun-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                int count=RemoveOversizedAlleyGun(m);
                Require(m.alleyShooterStand&&m.injuryTracer,"Shot effect references preserved");
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                EditorSceneManager.OpenScene(scene.path);
                Require(!UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Any(t=>t.name=="민기 피격 사수 권총"),"Oversized gun absent from saved scene");
                Debug.Log("YUN_ALLEY_GUN_REMOVED count="+count);EditorApplication.Exit(0);
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void InstallAlleyBatch()
        {
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                System.IO.Directory.CreateDirectory("Logs/SiegeBackups");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-alley-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                var all=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None);
                m.alleyGate=all.Single(t=>t.name.StartsWith("철문 회전축"));
                foreach(var part in m.alleyGate.GetComponentsInChildren<Transform>(true))GameObjectUtility.SetStaticEditorFlags(part.gameObject,0);
                var passage=m.alleyGate.parent;
                var old=m.transform.Find("민기 피격과 철창 이별");if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
                var root=new GameObject("민기 피격과 철창 이별").transform;root.SetParent(m.transform);
                Transform Point(string name,Vector3 p){var t=new GameObject(name).transform;t.SetParent(root);t.position=p;return t;}
                Transform Shot(string name,Vector3 p,Vector3 look){var t=Point(name,p);t.LookAt(look);return t;}
                m.injuryPoint=Point("뒷문 직후 민기 피격",new Vector3(9.2f,.08f,20.7f));
                m.gateInsideStand=Point("민기 철창 안쪽",new Vector3(-3.7f,.08f,27));
                m.gateOutsideStand=Point("플레이어 밀려나는 위치",new Vector3(-6.5f,.08f,27));
                m.gatePlayerSafeStand=Point("플레이어 철창 회전 범위 밖",new Vector3(-7.7f,.08f,28.5f));
                m.gateSwitchStand=Point("민기 안쪽 스위치 조작",new Vector3(-4.15f,.08f,28.55f));
                var existing=passage.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="안쪽 철창 닫기 스위치");
                if(!existing){
                    var button=GameObject.CreatePrimitive(PrimitiveType.Cube);button.name="안쪽 철창 닫기 스위치";button.transform.SetParent(passage);button.transform.position=new Vector3(-4.78f,1.25f,28.85f);button.transform.localScale=new Vector3(.12f,.24f,.2f);
                    var red=AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Yun/ChapterThreeArmsArt/AlleySwitchRed.mat");
                    if(!red){red=new Material(Shader.Find("Universal Render Pipeline/Lit"));red.color=new Color(.65f,.08f,.04f);AssetDatabase.CreateAsset(red,"Assets/Scripts/Yun/ChapterThreeArmsArt/AlleySwitchRed.mat");}
                    button.GetComponent<Renderer>().sharedMaterial=red;existing=button.transform;
                }
                m.gateButton=existing;
                var nearby=passage.GetComponentsInChildren<Renderer>(true).Where(r=>r.gameObject.activeInHierarchy&&r.transform!=existing&&!r.transform.IsChildOf(m.alleyGate)&&r.bounds.size.magnitude<.7f&&Vector3.Distance(r.bounds.center,existing.position)<.8f&&r.sharedMaterial&&r.sharedMaterial.color.r>r.sharedMaterial.color.g*1.7f).FirstOrDefault();
                if(nearby){UnityEngine.Object.DestroyImmediate(existing.gameObject);m.gateButton=nearby.transform;m.gateSwitchStand.position=new Vector3(m.gateButton.position.x+.65f,.08f,m.gateButton.position.z-.25f);}
                m.alleyShooterStand=Point("민기 피격 사수 · 뒷문 안쪽",new Vector3(9.9f,.08f,18.9f));m.alleyShooterStand.LookAt(m.injuryPoint.position);
                RemoveOversizedAlleyGun(m);
                m.injuryShot=Shot("민기 피격 카메라",new Vector3(10.5f,1.9f,23.7f),new Vector3(9.2f,.95f,20.7f));
                m.supportShot=Shot("민기 부축 카메라",new Vector3(10.55f,2.1f,26.8f),new Vector3(9.1f,1.1f,23.8f));
                m.gatePushShot=Shot("밀치기와 철창 닫힘 카메라",new Vector3(-12.8f,2.7f,27.4f),new Vector3(-6.5f,.8f,27.7f));
                m.gateSwitchShot=Shot("안쪽 스위치 접촉 카메라",new Vector3(-2.5f,1.8f,27),new Vector3(-4.5f,1.3f,28.65f));
                m.gateFarewellShot=Shot("철창 사이 이별 카메라",new Vector3(-7.3f,1.65f,27.7f),new Vector3(-3.7f,1.35f,27));
                m.woundedRoute=new[]{Point("부축 경로 1",new Vector3(9.2f,.08f,27)),Point("부축 경로 2",new Vector3(-3.7f,.08f,27))};
                var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Characters/Character_Male_Hoodie.prefab"),scene);
                model.name="플레이어 · 민기 부축 연출";model.transform.SetParent(root);model.transform.position=m.injuryPoint.position+Vector3.right*.62f;
                m.alleyPlayer=model.AddComponent<AftermathActor>();m.alleyPlayer.animator=model.GetComponentInChildren<Animator>();m.alleyPlayer.animator.runtimeAnimatorController=m.arrivalPark.animator.runtimeAnimatorController;m.alleyPlayer.animator.applyRootMotion=false;
                foreach(var collider in model.GetComponentsInChildren<Collider>())collider.enabled=false;model.SetActive(false);
                var tracer=Point("민기 피격 탄도",m.injuryPoint.position).gameObject.AddComponent<LineRenderer>();tracer.positionCount=2;tracer.useWorldSpace=true;tracer.widthMultiplier=.025f;
                const string tracerPath="Assets/Scripts/Yun/ChapterThreeArmsArt/AlleyTracer.mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(tracerPath);if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));material.color=new Color(1,.75f,.25f);AssetDatabase.CreateAsset(material,tracerPath);}
                tracer.sharedMaterial=material;m.injuryTracer=tracer;tracer.gameObject.SetActive(false);
                m.alleyGate.localRotation=Quaternion.Euler(0,-90,0);
                var library=AssetDatabase.LoadAssetAtPath<Audio.SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset");library.FillMissingEntries();
                void Sound(Audio.SoundId id,string path,float volume){library.TryGetEntry(id,out var e);e.clips=new[]{AssetDatabase.LoadAssetAtPath<AudioClip>(path)};Require(e.clips[0],"Alley sound "+id);e.category=Audio.SoundCategory.Sfx;e.spatialMode=Audio.SoundSpatialMode.ThreeDimensional;e.volume=volume;e.loop=false;}
                Sound(Audio.SoundId.AlleyShot,"Assets/Sounds/총소리.mp3",.6f);Sound(Audio.SoundId.AlleyGateMotor,"Assets/Sounds/매장 셔터.mp3",.45f);Sound(Audio.SoundId.AlleyLatch,"Assets/Sounds/차문 닫기.mp3",.5f);
                Physics.SyncTransforms();
                var a=m.injuryPoint.position;
                foreach(var b in m.woundedRoute.Select(t=>t.position)){
                    var direction=(b-a).normalized;var side=Vector3.Cross(Vector3.up,direction)*.62f;
                    foreach(float offset in new[]{0f,1f})for(int i=0;i<=20;i++){
                        var p=Vector3.Lerp(a,b,i/20f)+side*offset;
                        Require(!Physics.OverlapCapsule(p+Vector3.up*.45f,p+Vector3.up*1.5f,.23f,~0,QueryTriggerInteraction.Ignore).Any(c=>!c.GetComponentInParent<AftermathActor>()&&!c.GetComponentInParent<NPCControl>()&&!c.GetComponentInParent<PlayerCombat>()),"Support route clearance");
                    }
                    a=b;
                }
                EditorUtility.SetDirty(library);EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                Debug.Log("YUN_ALLEY_INSTALL_PASS");EditorApplication.Exit(0);
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
    }
}
#endif
