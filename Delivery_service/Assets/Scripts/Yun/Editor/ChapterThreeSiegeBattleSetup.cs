#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using DeliveryService.Mok;
using DeliveryService.Yun.Audio;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace DeliveryService.Yun.Editor
{
    public static partial class ChapterThreeSiegeSetup
    {
        public static void ReplaceDefenseMusicBatch()
        {
            try{
                const string path="Assets/Scripts/Yun/Audio/Clips/ShopDefenseSuspense.mp3";
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);Require(clip,"Uploaded suspense MP3 imported");
                var library=AssetDatabase.LoadAssetAtPath<SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset");
                Require(library.TryGetEntry(SoundId.ShopDefenseMusic,out var music),"Existing defense music slot");
                music.clips=new[]{clip};music.loop=true;music.category=SoundCategory.Bgm;music.spatialMode=SoundSpatialMode.TwoDimensional;music.startSeconds=0;music.durationSeconds=0;
                EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();
                Debug.Log("YUN_DEFENSE_MUSIC_REPLACED");ChapterThreeArmsSetup.RunCheatBatch();
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void InstallModernBattleBatch()
        {
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                System.IO.Directory.CreateDirectory("Logs/SiegeBackups");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-modern-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                foreach(var surface in UnityEngine.Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsSortMode.None))surface.AddData();
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                var outside=m.transform.Find("Yun 매장 외부 총격전 엄폐물");
                foreach(Transform child in outside.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
                var positions=new[]{new Vector3(-3.5f,0,-6),new Vector3(0,0,-7),new Vector3(3.5f,0,-6),new Vector3(-5,0,-17),new Vector3(5,0,-17),new Vector3(22,0,7)};
                m.defenseCoverPoints=new Transform[6];
                Transform Anchor(string name,Transform parent,Vector3 p){var t=new GameObject(name).transform;t.SetParent(parent);t.position=p;return t;}
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonGeneric/Prefabs/Props/SM_Gen_Prop_Crate_01.prefab");
                void Crate(string name,Transform parent,Vector3 center,Vector3 size){
                    var prop=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);prop.name=name;prop.transform.SetParent(parent);
                    var rs=prop.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);
                    prop.transform.localScale=Vector3.Scale(prop.transform.localScale,new Vector3(size.x/b.size.x,size.y/b.size.y,size.z/b.size.z));
                    b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);prop.transform.position+=center-b.center;
                    foreach(var c in prop.GetComponentsInChildren<Collider>())c.enabled=false;
                    var solid=Anchor(name+" 충돌",parent,center).gameObject;solid.AddComponent<BoxCollider>().size=size;
                    var obstacle=solid.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Box;obstacle.size=size;obstacle.carving=true;
                }
                for(int i=0;i<6;i++){
                    Require(NavMesh.SamplePosition(positions[i],out var hit,3,NavMesh.AllAreas),"Battle cover on navmesh "+i);
                    var marker=Anchor(i<3?"정면 사수 "+i:i<5?"원거리 사수 "+i:"측면 사수",outside,hit.position);
                    marker.forward=i==5?Vector3.left:Vector3.forward;m.defenseCoverPoints[i]=marker;
                    Crate("조직원 엄폐물 "+i,outside,hit.position+marker.forward*.85f+Vector3.up*.55f,i==5?new Vector3(.6f,1.1f,1.2f):new Vector3(1.2f,1.1f,.6f));
                }
                var inside=m.transform.Find("Yun 플레이어 매장 엄폐물");
                if(m.mingiBattleStand)UnityEngine.Object.DestroyImmediate(m.mingiBattleStand.gameObject);
                m.mingiBattleStand=Anchor("민기 측면 방어 위치",inside,new Vector3(10.4f,.08f,7));m.mingiBattleStand.rotation=Quaternion.Euler(0,90,0);
                if(!inside.Find("민기 측면 엄폐물"))Crate("민기 측면 엄폐물",inside,new Vector3(11.25f,.6f,7),new Vector3(.6f,1.1f,1.4f));
                m.retryStand=m.playerCoverStand;
                var canvas=m.dialogueRoot.transform.parent;
                if(m.battleHud)UnityEngine.Object.DestroyImmediate(m.battleHud);
                RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return r;}
                Image Panel(string name,Transform parent,Vector2 min,Vector2 max,Color color){var r=Rect(name,parent,min,max);var im=r.gameObject.AddComponent<Image>();im.color=color;im.raycastTarget=false;return im;}
                Text Label(string name,Transform parent,Vector2 min,Vector2 max,string content,int size,Color color){var t=UnityEngine.Object.Instantiate(m.subtitle,parent);t.name=name;t.text=content;t.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BMJUA_ttf.ttf");t.fontSize=size;t.alignment=TextAnchor.MiddleCenter;t.color=color;t.raycastTarget=false;t.gameObject.SetActive(true);var r=t.rectTransform;r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return t;}
                m.battleHud=Rect("Shop Defense HUD",canvas,Vector2.zero,Vector2.one).gameObject;
                m.dangerTint=Panel("Danger pulse",m.battleHud.transform,Vector2.zero,Vector2.one,Color.clear);
                var card=Panel("Top center defense",m.battleHud.transform,new Vector2(.30f,.78f),new Vector2(.70f,.97f),new Color(.035f,.055f,.07f,.92f));
                Panel("Accent",card.transform,new Vector2(0,.97f),Vector2.one,new Color(1,.5f,.16f));
                m.battleTitle=Label("Mission",card.transform,new Vector2(.04f,.65f),new Vector2(.72f,.95f),"매장 방어",34,new Color(1,.6f,.22f));
                m.battleClock=Label("Time",card.transform,new Vector2(.73f,.60f),new Vector2(.97f,.95f),"01:30",42,Color.white);
                m.battleStatus=Label("Integrity and knockdowns",card.transform,new Vector2(.04f,.38f),new Vector2(.96f,.63f),"방어력 100 / 100    피격 0 / 7",23,Color.white);
                var track=Panel("Defense track",card.transform,new Vector2(.06f,.25f),new Vector2(.94f,.33f),new Color(.2f,.25f,.28f));
                m.defenseFill=Panel("Defense fill",track.transform,Vector2.zero,Vector2.one,new Color(.1f,.75f,.78f));
                m.defenseFill.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");m.defenseFill.type=Image.Type.Filled;m.defenseFill.fillMethod=Image.FillMethod.Horizontal;m.defenseFill.fillOrigin=0;
                m.battleWarning=Label("Tactical warning",m.battleHud.transform,new Vector2(.18f,.71f),new Vector2(.82f,.77f),"정면을 막으세요",27,new Color(1,.78f,.43f));
                m.failurePanel=Panel("Failure panel",m.battleHud.transform,new Vector2(.28f,.31f),new Vector2(.72f,.63f),new Color(.035f,.045f,.06f,.97f)).gameObject;
                Label("Failure heading",m.failurePanel.transform,new Vector2(.05f,.68f),new Vector2(.95f,.95f),"방어 실패",40,new Color(1,.35f,.22f));
                m.failureText=Label("Failure reason",m.failurePanel.transform,new Vector2(.06f,.32f),new Vector2(.94f,.69f),"",25,Color.white);
                var button=Panel("Retry",m.failurePanel.transform,new Vector2(.22f,.08f),new Vector2(.78f,.29f),new Color(.06f,.56f,.62f));button.raycastTarget=true;
                m.retryButton=button.gameObject.AddComponent<Button>();m.retryButton.targetGraphic=button;Label("Label",button.transform,Vector2.zero,Vector2.one,"총격전 다시 시작",27,Color.white);
                m.failurePanel.SetActive(false);m.battleHud.SetActive(false);
                var library=AssetDatabase.LoadAssetAtPath<SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset");library.FillMissingEntries();
                Require(library.TryGetEntry(SoundId.ShopDefenseMusic,out var music),"Defense music slot");
                music.clips=new[]{AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Scripts/Yun/Audio/Clips/ShopDefenseSuspense.mp3")};music.category=SoundCategory.Bgm;music.spatialMode=SoundSpatialMode.TwoDimensional;music.loop=true;music.volume=.65f;
                Require(music.clips[0],"Existing mission music assigned");
                library.TryGetEntry(SoundId.ShopDefenseWarning,out var warning);warning.clips=new[]{AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/PrisonDetailAudio/Message.wav")};warning.category=SoundCategory.Sfx;warning.spatialMode=SoundSpatialMode.TwoDimensional;warning.volume=.5f;
                EditorUtility.SetDirty(library);EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                ModernBattleTestBatch();
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void ModernBattleTestBatch(){SessionState.SetBool("Yun.Siege.Modern",true);TestBatch();}
        public static void PolishBattleWarningBatch(){
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-hud-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                if(!m.battleHud.transform.Find("Warning background")){
                    var panel=new GameObject("Warning background",typeof(RectTransform),typeof(Image));var r=panel.GetComponent<RectTransform>();r.SetParent(m.battleHud.transform,false);r.anchorMin=new Vector2(.18f,.705f);r.anchorMax=new Vector2(.82f,.775f);r.offsetMin=r.offsetMax=Vector2.zero;r.SetSiblingIndex(m.battleWarning.transform.GetSiblingIndex());
                    var image=panel.GetComponent<Image>();image.color=new Color(.025f,.035f,.045f,.94f);image.raycastTarget=false;
                }
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Debug.Log("YUN_BATTLE_HUD_POLISH_PASS");EditorApplication.Exit(0);
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void ModernGatlingTestBatch(){SessionState.SetBool("Yun.Siege.Gatling",true);ModernBattleTestBatch();}
        public static void SaveHitBalanceBatch(){
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-seven-hits-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();m.battleStatus.text="방어력 100 / 100    피격 0 / 7";
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);ModernGatlingTestBatch();
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void SaveMingiBattleRouteBatch(){
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Yamajaki-route-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                var route=ShopWalkRoute(m.switchStand.position,m.mingiBattleStand.position);
                var parent=new GameObject("민기 측면 방어 이동 경로").transform;parent.SetParent(m.transform);
                m.mingiBattlePath=route.Select((p,i)=>{var t=new GameObject("이동 "+i).transform;t.SetParent(parent);t.position=p;return t;}).ToArray();
                var start=m.mingiBattleStand.position+Vector3.up*1.5f;var end=m.defenseCoverPoints[5].position+Vector3.up*1.5f;
                foreach(var hit in Physics.RaycastAll(start,(end-start).normalized,Vector3.Distance(start,end),~0,QueryTriggerInteraction.Ignore))Debug.Log("SIDE_LINE "+hit.collider.name+" bounds="+hit.collider.bounds);
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);ModernBattleTestBatch();
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        static IEnumerator CheckModernBattle(ChapterThreeSiege m)
        {
            SessionState.SetBool("Yun.Siege.Modern",false);
            Require(m.battleHud.activeSelf && !m.objectiveCard.activeSelf,"Saved central battle HUD replaces corner objective");
            Require(AudioManager.Instance && AudioManager.Instance.Library.TryGetEntry(SoundId.ShopDefenseMusic,out var music) && music.clips[0],"BGM uses sound library");
            m.breachDamage=0;Time.timeScale=3;
            for(int n=0;n<140 && m.DefenseRemaining>34;n++){
                Require(m.GetComponentsInChildren<SiegeCoverActor>().Count(c=>!c.SideGuard && c.CanFire)<=2,"At most two player-facing attackers exposed");
                yield return .2f;
            }
            Time.timeScale=1;
            Require(m.ActiveAttackers<=6 && m.GetComponentsInChildren<SiegeCoverActor>().Any(c=>c.SideGuard),"Side and distant roles join progressively");
            Require(!m.additionalShutters[0].blocker.enabled,"Side shutter opens for Mingi defense");
            for(int n=0;n<70 && m.MingiShots<1;n++){
                if(n%10==0){var actor=m.previous.chapter.mingiActor;var target=m.GetComponentsInChildren<SiegeCoverActor>().FirstOrDefault(c=>c.SideGuard);var muzzle=m.mingiPistol.transform.TransformPoint(HandgunGeometry.Get(m.mingiPistol.transform).Muzzle);var ray=target?target.transform.position+Vector3.up*1.5f-muzzle:Vector3.zero;Debug.Log("MINGI_DIAG position="+actor.transform.position+" stand="+m.mingiBattleStand.position+" target="+(target?target.transform.position.ToString():"none")+" reload="+m.MingiReloading+" block="+(FirearmBallistics.Cast(muzzle,ray.normalized,ray.magnitude,actor.transform,out var hit)?hit.collider.name:"clear"));}
                yield return .2f;
            }
            Require(m.MingiShots>0,"Mingi actually fires at side attacker");
            Require(m.Breaches>0,"Unopposed close attackers advance breach deadlines");
            m.player.View.transform.LookAt(m.defenseCoverPoints[1].position+Vector3.up);m.player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
            ScreenCapture.CaptureScreenshot("Logs/siege-modern-hud.png");
            yield return .3f;
            foreach(var actor in m.GetComponentsInChildren<SiegeCoverActor>()){actor.Stop();actor.enabled=false;}
            CheckExpandedHit(m);
            // Keep the encounter active while exercising all seven real recovery cycles.
            typeof(ChapterThreeSiege).GetField("<DefenseRemaining>k__BackingField",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(m,90f);
            int money=MoneyManager.Instance?MoneyManager.Instance.currentMoney:0;
            DeveloperCheats.SetInvincible(false);
            for(int hit=0;hit<ChapterThreeSiege.PlayerHitLimit;hit++){
                for(int n=0;n<160 && !m.player.CanReceiveBullet;n++)yield return .05f;
                Require(m.player.ReceiveBullet(Vector3.back),"Real player bullet accepted "+hit);
                Require(m.PlayerKnockdowns==hit+1,"Player knockdown count tracks accepted hits");
                if(hit<ChapterThreeSiege.PlayerHitLimit-1)Require(m.State==ChapterThreeSiege.Phase.Defending && m.player.Health>0,"Nonfinal hit continues battle without hospital");
            }
            Require(m.State==ChapterThreeSiege.Phase.Failed && !m.player.IsDown && m.PlayerKnockdowns==7 && (!MoneyManager.Instance || money==MoneyManager.Instance.currentMoney),"Seventh hit fails without hospital respawn or money loss");
            DeveloperCheats.SetInvincible(true);
            Require(m.State==ChapterThreeSiege.Phase.Failed && m.failurePanel.activeSelf,"Failure panel and retry shown");
            float remaining=m.DefenseRemaining;yield return .5f;Require(m.DefenseRemaining==remaining,"Failed mission clock stops");
            m.retryButton.onClick.Invoke();yield return .8f;
            Require(m.State==ChapterThreeSiege.Phase.Defending && m.PlayerKnockdowns==0 && m.DefenseIntegrity==100 && m.ActiveAttackers==3,"Retry restores checkpoint without cutscene");
            m.breachDamage=25;for(int i=0;i<4;i++)m.ApplyBreach();
            Require(m.State==ChapterThreeSiege.Phase.Failed && m.DefenseIntegrity==0,"Four breaches cause defense failure");
            m.retryButton.onClick.Invoke();yield return .8f;m.breachDamage=0;Time.timeScale=5;
            for(int n=0;n<160 && m.State==ChapterThreeSiege.Phase.Defending;n++)yield return .2f;
            Time.timeScale=1;yield return 5;
            Require(m.State==ChapterThreeSiege.Phase.OpeningSecured,"Successful survival reaches arrival after retries");
            Require(!m.battleHud.activeSelf && !m.BattleCoverVisible && m.HiddenCivilianCount==0,"Battle presentation and civilians restore after success");
            DeveloperCheats.SetInvincible(false);
        }
        static void CheckExpandedHit(ChapterThreeSiege m){
            var actor=m.GetComponentsInChildren<SiegeCoverActor>().First(a=>a.GetComponent<CitizenCombat>().Health>0);
            var original=actor.transform.position;var agent=actor.GetComponent<NavMeshAgent>();bool agentEnabled=agent && agent.enabled;
            if(agent)agent.enabled=false;actor.enabled=true;actor.transform.position=new Vector3(500,50,500);Physics.SyncTransforms();
            Vector3 testOrigin=default;bool assisted=false;
            for(float x=-1.2f;x<=1.2f;x+=.025f){
                var origin=actor.transform.position+new Vector3(x,1.2f,-5);
                bool exact=FirearmBallistics.Cast(origin,Vector3.forward,10,m.player.transform,out var raw) && raw.collider.GetComponentInParent<SiegeCoverActor>()==actor;
                if(!exact && SiegeCoverActor.CastPlayerShot(origin,Vector3.forward,10,m.player.transform,out var enlarged) && enlarged.collider.GetComponentInParent<SiegeCoverActor>()==actor){assisted=true;testOrigin=origin;break;}
            }
            Require(assisted,"Near-miss within expanded shot radius hits live gunman");
            var wall=new GameObject("Test bullet wall");wall.transform.position=actor.transform.position+new Vector3(0,1,-2);wall.AddComponent<BoxCollider>().size=new Vector3(4,3,.2f);Physics.SyncTransforms();
            Require(SiegeCoverActor.CastPlayerShot(testOrigin,Vector3.forward,10,m.player.transform,out var blocked) && blocked.collider.gameObject==wall,"Expanded hit does not pass through walls");
            UnityEngine.Object.DestroyImmediate(wall);actor.transform.position=original;actor.enabled=false;if(agent && agentEnabled){agent.enabled=true;agent.Warp(original);}Physics.SyncTransforms();
        }
    }
}
#endif
