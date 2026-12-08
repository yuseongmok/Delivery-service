#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using DeliveryService.Mok;
using DeliveryService.Yun.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeliveryService.Yun.Editor
{
    public static class ChapterThreeFarewellSetup
    {
        public static void InstallMuzzleBatch()
        {
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                Directory.CreateDirectory("Logs/SiegeBackups");EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Farewell-muzzle-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                if(m.farewellMuzzleFlame)UnityEngine.Object.DestroyImmediate(m.farewellMuzzleFlame);
                if(m.farewellMuzzleLight)UnityEngine.Object.DestroyImmediate(m.farewellMuzzleLight.gameObject);
                const string meshPath="Assets/Scripts/Yun/Audio/Clips/FarewellMuzzle.asset";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,meshPath);}mesh.Clear();
                var v=new System.Collections.Generic.List<Vector3>();var tris=new System.Collections.Generic.List<int>();
                for(int j=0;j<4;j++){float a=j*Mathf.PI/4;var side=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);int n=v.Count;v.Add(Vector3.zero);v.Add(side*.038f+Vector3.forward*.045f);v.Add(Vector3.forward*(j%2==0?.19f:.14f));v.Add(-side*.038f+Vector3.forward*.045f);tris.AddRange(new[]{n,n+1,n+2,n,n+2,n+3,n+2,n+1,n,n+3,n+2,n});}
                mesh.SetVertices(v);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();EditorUtility.SetDirty(mesh);
                GameObject Layer(string name,Color color,Transform parent,float scale){string path="Assets/Scripts/Yun/Audio/Clips/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));AssetDatabase.CreateAsset(mat,path);}mat.SetColor("_BaseColor",color);EditorUtility.SetDirty(mat);var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.transform.localScale=Vector3.one*scale;go.GetComponent<MeshFilter>().sharedMesh=mesh;var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return go;}
                m.farewellMuzzleFlame=Layer("FarewellMuzzleAmber",new Color(1,.48f,.08f),m.farewellRoot.transform,1);
                Layer("FarewellMuzzleCore",new Color(1,.94f,.72f),m.farewellMuzzleFlame.transform,.5f);m.farewellMuzzleFlame.SetActive(false);
                var lamp=new GameObject("민기 발사 · 짧은 순간광");lamp.transform.SetParent(m.farewellRoot.transform,false);m.farewellMuzzleLight=lamp.AddComponent<Light>();m.farewellMuzzleLight.type=LightType.Point;m.farewellMuzzleLight.color=new Color(1,.72f,.4f);m.farewellMuzzleLight.range=2.4f;m.farewellMuzzleLight.shadows=LightShadows.None;m.farewellMuzzleLight.enabled=false;
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        public static void InstallNightBatch()
        {
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                Directory.CreateDirectory("Logs/SiegeBackups");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Farewell-night-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                if(m.farewellNightLights)UnityEngine.Object.DestroyImmediate(m.farewellNightLights);
                var root=new GameObject("민기 최후 · 밤 조명 (시네마틱 전용)");root.transform.SetParent(m.transform,false);m.farewellNightLights=root;
                Light Lamp(string name,Vector3 pos,Color color,float intensity,float range){var go=new GameObject(name);go.transform.SetParent(root.transform);go.transform.position=pos;var l=go.AddComponent<Light>();l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;l.shadows=LightShadows.Soft;return l;}
                var moon=Lamp("푸른 달빛",Vector3.zero,new Color(.48f,.62f,1),.35f,30);moon.type=LightType.Directional;moon.transform.rotation=Quaternion.Euler(48,-35,0);
                Lamp("철문과 민기 · 따뜻한 벽등",new Vector3(-4,3.2f,26),new Color(1,.67f,.36f),2.5f,10);
                Lamp("인물 표정 · 벽 반사광",new Vector3(-6,1.9f,27),new Color(.8f,.83f,1),1.2f,7).shadows=LightShadows.None;
                Lamp("골목 코너 · 차가운 보조등",new Vector3(8,3.8f,27),new Color(.5f,.68f,1),2,12);
                Lamp("플레이어 탈출로 · 벽등",new Vector3(-10,3.5f,34),new Color(1,.72f,.44f),1.8f,14);
                const string path="Assets/Scripts/Yun/Audio/Clips/FarewellNightSky.mat";
                var sky=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!sky){sky=new Material(Shader.Find("Skybox/Procedural"));AssetDatabase.CreateAsset(sky,path);}
                sky.SetFloat("_SunDisk",0);sky.SetFloat("_AtmosphereThickness",.2f);sky.SetFloat("_Exposure",.2f);
                sky.SetColor("_SkyTint",new Color(.05f,.09f,.18f));sky.SetColor("_GroundColor",new Color(.015f,.025f,.05f));
                m.farewellNightSky=sky;root.SetActive(false);EditorUtility.SetDirty(sky);EditorUtility.SetDirty(m);
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        public static void InstallAudioBatch()
        {
            try{
                BakeFarewellTinnitus();
                AssetDatabase.Refresh();
                var library=AssetDatabase.LoadAssetAtPath<SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset");
                library.FillMissingEntries();
                ConfigureFarewellAudio(library,SoundId.FarewellLoop,.48f,true,true);
                ConfigureFarewellAudio(library,SoundId.FarewellMingiHeartbeat,.52f,true,false);
                ConfigureFarewellAudio(library,SoundId.FarewellStandoff,.52f,false,true);
                ConfigureFarewellAudio(library,SoundId.FarewellAim,.8f,false,false);
                ConfigureFarewellAudio(library,SoundId.FarewellFinalShot,.5f,false,false);
                ConfigureFarewellAudio(library,SoundId.FarewellAfterMusic,.48f,false,true);
                ConfigureFarewellAudio(library,SoundId.FarewellAfterHeartbeat,.18f,true,false);
                ConfigureFarewellAudio(library,SoundId.FarewellLanding,.7f,false,false);
                ConfigureFarewellAudio(library,SoundId.FarewellTinnitus,.55f,false,false);
                ConfigureFarewellAudio(library,SoundId.FarewellFootstep,.75f,true,false);
                ConfigureFarewellAudio(library,SoundId.FarewellParkFootstep,.6f,false,false);
                EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void BakeFarewellTinnitus()
        {
            // Same soft attack/decay tone as ChapterYamajaki.MakeRinging; baked for SoundLibrary.
            const int rate=22050;const float seconds=3.2f;int count=Mathf.CeilToInt(rate*seconds);
            using(var w=new BinaryWriter(File.Create("Assets/Scripts/Yun/Audio/Clips/FarewellTinnitus.wav"))){
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+count*2);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);
                w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(count*2);
                for(int i=0;i<count;i++){float t=i/(float)rate;float envelope=Mathf.Clamp01(t/.08f)*Mathf.Clamp01((seconds-t)/(seconds*.8f));w.Write((short)(Mathf.Sin(2*Mathf.PI*3100*t)*envelope*.12f*32767));}
            }
        }
        static void ConfigureFarewellAudio(SoundLibrary library,SoundId id,float volume,bool loop,bool music)
        {
            if(!library.TryGetEntry(id,out var entry))throw new Exception("Missing sound: "+id);
            string path=id==SoundId.FarewellLanding?"Assets/Scripts/Mok/Art/SuppliedAudio/bodyFall.wav":
                "Assets/Scripts/Yun/Audio/Clips/"+id+(id==SoundId.FarewellTinnitus||id==SoundId.FarewellFootstep||id==SoundId.FarewellParkFootstep?".wav":".mp3");
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if(!clip)throw new Exception("Missing clip: "+id);
            entry.clips=new[]{clip};entry.volume=volume;entry.loop=loop;
            entry.category=music?SoundCategory.Bgm:SoundCategory.Sfx;
            entry.spatialMode=SoundSpatialMode.TwoDimensional;entry.pitchRange=Vector2.one;
            entry.startSeconds=0;entry.durationSeconds=0;
            // Preserve the supplied MP3, but remove its silent lead-in from playback.
            if(id==SoundId.FarewellFinalShot)entry.startSeconds=1.17f;
            if(id==SoundId.FarewellAim)entry.startSeconds=.15f;
        }
        public static void MoveRunEndBatch()
        {
            try{
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/YamajakiChapter.unity");
                Directory.CreateDirectory("Logs/SiegeBackups");
                EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Farewell-distance-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
                var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
                m.farewellRunEnd.position=new Vector3(-12,1.68f,45);
                EditorUtility.SetDirty(m.farewellRunEnd);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        [MenuItem("Delivery Service/Chapter 3/Install final farewell")]
        public static void Install()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play before installing.");
            const string path="Assets/Scenes/YamajakiChapter.unity";
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!=path){if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;scene=EditorSceneManager.OpenScene(path);}
            Directory.CreateDirectory("Logs/SiegeBackups");
            EditorSceneManager.SaveScene(scene,"Logs/SiegeBackups/Farewell-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
            var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();
            if(m.farewellMingiHand)UnityEngine.Object.DestroyImmediate(m.farewellMingiHand);
            if(m.farewellSupportHand)UnityEngine.Object.DestroyImmediate(m.farewellSupportHand);
            m.mingiHandOffset=new Vector3(-.02f,.11f,-.06f);m.playerHandOffset=new Vector3(.17f,0,-.09f);
            m.gatePlayerSafeStand.position=new Vector3(-9.5f,.08f,27);
            m.gatePushShot.position=new Vector3(-9.5f,2.1f,28.7f);m.gatePushShot.LookAt(new Vector3(-4.6f,1,27));
            if(m.farewellMingiGrip)UnityEngine.Object.DestroyImmediate(m.farewellMingiGrip.gameObject);
            if(m.farewellRoot)UnityEngine.Object.DestroyImmediate(m.farewellRoot);
            var root=new GameObject("민기 최후 · 박진웅과의 마지막 대면");root.transform.SetParent(m.transform,false);m.farewellRoot=root;
            Transform Point(string name,Vector3 position,Vector3? look=null){var t=new GameObject(name).transform;t.SetParent(root.transform);t.position=position;if(look.HasValue)t.LookAt(look.Value);return t;}
            m.farewellGatePlayerShot=Point("철문 너머 플레이어 반응",new Vector3(-5.45f,1.65f,25.7f),new Vector3(-6.6f,1.35f,27));
            m.farewellGateCloseShot=Point("민기 마지막 부탁 클로즈업",new Vector3(-4.85f,1.65f,26.6f),new Vector3(-3.7f,1.45f,27));
            m.gateFarewellShot.position=new Vector3(-4.85f,1.65f,25.6f);m.gateFarewellShot.LookAt(new Vector3(-3.7f,1.3f,27));
            m.farewellEnemyCorner=Point("추격자 · 실제 건물 모퉁이",new Vector3(9.2f,.08f,27));
            m.farewellParkStart=Point("박진웅 골목 진입",new Vector3(9.2f,.08f,23.4f),new Vector3(9.2f,.08f,27));
            m.farewellParkEnd=Point("박진웅 마지막 조준",new Vector3(-1.8f,.08f,27),new Vector3(-3.7f,.08f,27));
            m.farewellGuardStand=Point("첫 조직원 · 모퉁이 밖",new Vector3(9.2f,.08f,24.2f),new Vector3(9.2f,.08f,27));
            m.farewellSecondGuardStart=Point("두 번째 조직원 · 모퉁이 밖",new Vector3(9.2f,.08f,23.1f),new Vector3(9.2f,.08f,27));
            m.farewellFirstGuardEnd=Point("첫 조직원 돌진 위치",new Vector3(-.4f,.08f,26.2f));
            m.farewellSecondGuardEnd=Point("두 번째 조직원 돌진 위치",new Vector3(-.1f,.08f,27.9f));
            m.farewellWideShot=Point("최후 반격 와이드",new Vector3(-4.65f,1.8f,25.55f),new Vector3(2.6f,1.2f,27));
            m.farewellEmptyShot=Point("탄약 소진 손과 얼굴",new Vector3(-1.9f,1.5f,25.8f),new Vector3(-3.25f,1.2f,27));
            m.farewellThreatShot=Point("박진웅 접근 투샷",new Vector3(-.1f,1.65f,25.45f),new Vector3(-2.9f,1.25f,27));
            m.farewellFaceShot=Point("민기 마지막 대사",new Vector3(-2.2f,1.65f,26.25f),new Vector3(-3.7f,1.4f,27));
            m.farewellMovingShot=Point("플레이어 1인칭 연출",m.gatePlayerSafeStand.position+Vector3.up*1.6f);
            m.farewellRunCorner=Point("달리기 모퉁이",new Vector3(-12,1.68f,27.8f));
            m.farewellRunEnd=Point("총성에 멈추는 위치",new Vector3(-12,1.68f,45));
            AftermathActor Actor(AftermathActor source,string name,Transform stand){
                var go=UnityEngine.Object.Instantiate(source.gameObject,root.transform);go.name=name;
                foreach(var agent in go.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))UnityEngine.Object.DestroyImmediate(agent);
                foreach(var b in go.GetComponentsInChildren<MonoBehaviour>(true))if(!(b is AftermathActor))UnityEngine.Object.DestroyImmediate(b);
                foreach(var c in go.GetComponentsInChildren<Collider>(true))c.enabled=false;
                foreach(var r in go.GetComponentsInChildren<Rigidbody>(true)){r.isKinematic=true;r.useGravity=false;}
                var a=go.GetComponent<AftermathActor>();a.reach=0;a.leftContact=null;a.rightContact=null;a.lookTarget=null;a.holdUpperBody=false;
                a.animator.applyRootMotion=false;go.transform.SetPositionAndRotation(stand.position,stand.rotation);go.SetActive(true);return a;
            }
            m.farewellPark=Actor(m.arrivalPark,"박진웅 · 최후",m.farewellParkStart);
            File.WriteAllLines("Logs/FarewellParkRenderers.txt",m.farewellPark.GetComponentsInChildren<Renderer>(true).Select(r=>r.GetType().Name+" "+r.name+" enabled="+r.enabled+" parent="+r.transform.parent.name));
            m.farewellGuard=Actor(m.pursuitGuards[0],"박진웅 옆 조직원 · 피격",m.farewellGuardStand);
            m.farewellSecondGuard=Actor(m.pursuitGuards[0],"돌진 조직원 2 · 피격",m.farewellSecondGuardStart);
            Directory.CreateDirectory("Assets/Scripts/Yun/Art/Farewell");AssetDatabase.Refresh();
            ChapterThreeFarewellRig.Skin(m.previous.chapter.mingiActor.transform,"Assets/Synty/PolygonCity/Prefabs/Characters/Character_Male_Jacket.prefab","Mingi",true,true,true);
            MakeRagdoll(m.farewellGuard);
            MakeRagdoll(m.farewellSecondGuard);
            Transform Grip(AftermathActor a,string name){var t=Point(name,Vector3.zero);t.SetParent(a.transform,false);t.localPosition=new Vector3(.22f,1.3f,.48f);return t;}
            m.farewellMingiGrip=Grip(m.previous.chapter.mingiActor,"최후 민기 권총 손 목표");
            m.farewellParkGrip=Grip(m.farewellPark,"최후 박진웅 권총 손 목표");
            var gun=UnityEngine.Object.Instantiate(m.mingiPistol,m.farewellPark.animator.GetBoneTransform(HumanBodyBones.RightHand));gun.name="박진웅 최후 권총";gun.SetActive(true);m.farewellParkGun=gun;
            m.farewellEnemyGuns=new GameObject[2];
            var enemies=new[]{m.farewellGuard,m.farewellSecondGuard};
            for(int i=0;i<2;i++){
                var enemyGun=UnityEngine.Object.Instantiate(m.mingiPistol,enemies[i].animator.GetBoneTransform(HumanBodyBones.RightHand));enemyGun.name="코너 교전 권총";enemyGun.SetActive(true);m.farewellEnemyGuns[i]=enemyGun;
                enemyGun.transform.SetParent(enemies[i].transform,true);enemyGun.transform.localScale=m.mingiPistol.transform.lossyScale;
            }
            var volume=Point("민기 탈진 · 시야 흐림",Vector3.zero).gameObject.AddComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal=true;volume.priority=100;volume.weight=0;
            const string profilePath="Assets/Scripts/Yun/Art/Farewell/Exhaustion.asset";
            var profile=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(profilePath);
            if(!profile){profile=ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();AssetDatabase.CreateAsset(profile,profilePath);}
            if(!profile.TryGet<UnityEngine.Rendering.Universal.Vignette>(out var vignette)){vignette=profile.Add<UnityEngine.Rendering.Universal.Vignette>(true);AssetDatabase.AddObjectToAsset(vignette,profile);}
            vignette.intensity.Override(.55f);vignette.smoothness.Override(.85f);
            if(!profile.TryGet<UnityEngine.Rendering.Universal.DepthOfField>(out var blur)){blur=profile.Add<UnityEngine.Rendering.Universal.DepthOfField>(true);AssetDatabase.AddObjectToAsset(blur,profile);}
            blur.mode.Override(UnityEngine.Rendering.Universal.DepthOfFieldMode.Gaussian);blur.gaussianStart.Override(0);blur.gaussianEnd.Override(.7f);blur.gaussianMaxRadius.Override(1.5f);
            volume.sharedProfile=profile;m.farewellExhaustionVolume=volume;EditorUtility.SetDirty(profile);
            var cameraData=m.conversationCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();if(cameraData)cameraData.renderPostProcessing=true;
            var mh=ChapterThreeFarewellRig.FittedHand(m.previous.chapter.mingiActor,m.mingiPistol,"Mingi");m.farewellMingiSkin=mh.skin;m.farewellMingiNoHand=mh.masked;m.farewellMingiHand=mh.hand;
            File.WriteAllText("Logs/FarewellGunScale.txt","Mingi gun "+m.mingiPistol.transform.lossyScale+" hand "+mh.hand.transform.lossyScale+"\n"+string.Join("\n",m.farewellEnemyGuns.Select(g=>g.name+" "+g.transform.lossyScale)));
            m.farewellSupportHand=UnityEngine.Object.Instantiate(mh.hand,m.alleyPlayer.transform);m.farewellSupportHand.name="플레이어 부축 손 · 옆구리를 받치는 손";
            m.farewellSupportHand.transform.localScale=new Vector3(-1.3f,1.3f,1.3f);
            UnityEngine.Object.DestroyImmediate(m.farewellSupportHand.transform.Find("Wrist join").gameObject);m.farewellSupportHand.SetActive(false);
            var ph=ChapterThreeFarewellRig.FittedHand(m.farewellPark,gun,"Park");m.farewellParkSkin=ph.skin;m.farewellParkNoHand=ph.masked;m.farewellParkHand=ph.hand;
            m.farewellPlayerSkin=m.alleyPlayer.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.enabled&&r.gameObject.activeSelf&&r.sharedMesh&&r.sharedMesh.boneWeights.Length>0);
            m.farewellPlayerFirstPerson=FirstPersonMesh(m.farewellPlayerSkin,m.alleyPlayer.animator,m.farewellPlayerSkin.sharedMesh,"PlayerFirstPerson");
            m.farewellPlayerSupportArm=SupportArmMesh(m.farewellPlayerSkin,m.alleyPlayer.animator);
            m.farewellMingiFirstPerson=SupportArmMesh(mh.skin,m.previous.chapter.mingiActor.animator,mh.masked,true);
            m.farewellFlash=Point("최후 총구 순간광",Vector3.zero).gameObject.AddComponent<Light>();m.farewellFlash.type=LightType.Point;m.farewellFlash.color=new Color(1,.65f,.2f);m.farewellFlash.range=4;m.farewellFlash.intensity=5;m.farewellFlash.enabled=false;
            var library=AssetDatabase.LoadAssetAtPath<SoundLibrary>("Assets/Scripts/Yun/SoundLibrary.asset");library.FillMissingEntries();
            const string dry="Assets/Scripts/Yun/Audio/Clips/FarewellDryFire.wav";
            using(var w=new BinaryWriter(File.Create(dry))){int rate=44100,n=4410;w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+n*2);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(n*2);var random=new System.Random(17);for(int i=0;i<n;i++){float time=i/(float)rate;float pulse=Mathf.Exp(-time*130)+.5f*Mathf.Exp(-Mathf.Abs(time-.038f)*250);w.Write((short)((random.NextDouble()*2-1)*pulse*16000));}}
            AssetDatabase.ImportAsset(dry);
            void Sound(SoundId id,string clip,float volume){library.TryGetEntry(id,out var e);e.clips=new[]{AssetDatabase.LoadAssetAtPath<AudioClip>(clip)};e.category=SoundCategory.Sfx;e.volume=volume;e.pitchRange=Vector2.one;e.spatialMode=SoundSpatialMode.TwoDimensional;e.loop=false;}
            Sound(SoundId.FarewellDryFire,dry,.7f);Sound(SoundId.FarewellRise,"Assets/Scripts/Mok/Art/SuppliedAudio/escalation.wav",.45f);Sound(SoundId.FarewellFall,"Assets/Scripts/Mok/Art/SuppliedAudio/bodyFall.wav",.6f);
            Sound(SoundId.FarewellPistolStrike,"Assets/Sounds/주먹 피격.mp3",.8f);
            root.SetActive(false);EditorUtility.SetDirty(m);EditorUtility.SetDirty(library);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("FAREWELL_INSTALL_OK");
        }
        public static void InstallBatch(){try{Install();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        static Mesh FirstPersonMesh(SkinnedMeshRenderer skin,Animator animator,Mesh source,string name)
        {
            var mesh=UnityEngine.Object.Instantiate(source);var weights=mesh.boneWeights;
            var neck=animator.GetBoneTransform(HumanBodyBones.Neck)??animator.GetBoneTransform(HumanBodyBones.Head);
            bool Hidden(int v){var w=weights[v];float sum=0;var ids=new[]{w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};var values=new[]{w.weight0,w.weight1,w.weight2,w.weight3};for(int i=0;i<4;i++)if(skin.bones[ids[i]]&&skin.bones[ids[i]].IsChildOf(neck))sum+=values[i];return sum>.25f;}
            for(int s=0;s<mesh.subMeshCount;s++){var tris=mesh.GetTriangles(s);var kept=new System.Collections.Generic.List<int>();for(int i=0;i<tris.Length;i+=3)if(!Hidden(tris[i])&&!Hidden(tris[i+1])&&!Hidden(tris[i+2]))kept.AddRange(new[]{tris[i],tris[i+1],tris[i+2]});mesh.SetTriangles(kept,s);}
            string path="Assets/Scripts/Yun/Art/Farewell/"+name+".asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(saved){EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);return saved;}
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static Mesh SupportArmMesh(SkinnedMeshRenderer skin,Animator animator,Mesh source=null,bool both=false)
        {
            var mesh=UnityEngine.Object.Instantiate(source?source:skin.sharedMesh);var weights=mesh.boneWeights;var arm=animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);var other=animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var hand=animator.GetBoneTransform(HumanBodyBones.LeftHand);
            bool Keep(int v){var w=weights[v];float sum=0,handWeight=0;var ids=new[]{w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};var values=new[]{w.weight0,w.weight1,w.weight2,w.weight3};for(int i=0;i<4;i++)if(skin.bones[ids[i]]){if(skin.bones[ids[i]].IsChildOf(arm)||(both&&skin.bones[ids[i]].IsChildOf(other)))sum+=values[i];if(skin.bones[ids[i]].IsChildOf(hand))handWeight+=values[i];}return sum>.5f&&(both||handWeight<.45f);}
            for(int s=0;s<mesh.subMeshCount;s++){var tris=mesh.GetTriangles(s);var kept=new System.Collections.Generic.List<int>();for(int i=0;i<tris.Length;i+=3)if(Keep(tris[i])&&Keep(tris[i+1])&&Keep(tris[i+2]))kept.AddRange(new[]{tris[i],tris[i+1],tris[i+2]});mesh.SetTriangles(kept,s);}
            string path="Assets/Scripts/Yun/Art/Farewell/"+(both?"MingiViewArms":"PlayerSupportArm")+".asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(saved){EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);return saved;}AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static void MakeRagdoll(AftermathActor actor)
        {
            foreach(var j in actor.GetComponentsInChildren<Joint>(true))UnityEngine.Object.DestroyImmediate(j);
            foreach(var c in actor.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
            foreach(var b in actor.GetComponentsInChildren<Rigidbody>(true))UnityEngine.Object.DestroyImmediate(b);
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Min/Prefab/NPC/Police.prefab");
            var sourceAnimator=source.GetComponentInChildren<Animator>(true);
            var map=new System.Collections.Generic.Dictionary<Transform,Transform>();
            for(int i=0;i<(int)HumanBodyBones.LastBone;i++){var from=sourceAnimator.GetBoneTransform((HumanBodyBones)i);var to=actor.animator.GetBoneTransform((HumanBodyBones)i);if(from&&to)map[from]=to;}
            foreach(var b in source.GetComponentsInChildren<Rigidbody>(true))if(map.TryGetValue(b.transform,out var t)){
                var rb=t.gameObject.AddComponent<Rigidbody>();EditorUtility.CopySerialized(b,rb);rb.isKinematic=true;rb.interpolation=RigidbodyInterpolation.None;rb.solverIterations=24;rb.solverVelocityIterations=12;rb.maxDepenetrationVelocity=2;
            }
            foreach(var c in source.GetComponentsInChildren<Collider>(true))if(map.TryGetValue(c.transform,out var t)){
                var copy=(Collider)t.gameObject.AddComponent(c.GetType());EditorUtility.CopySerialized(c,copy);copy.enabled=false;
            }
            foreach(var j in source.GetComponentsInChildren<CharacterJoint>(true))if(map.TryGetValue(j.transform,out var t)&&j.connectedBody&&map.TryGetValue(j.connectedBody.transform,out var parent)){
                var copy=t.gameObject.AddComponent<CharacterJoint>();EditorUtility.CopySerialized(j,copy);copy.connectedBody=parent.GetComponent<Rigidbody>();copy.enableProjection=true;copy.projectionDistance=.015f;copy.projectionAngle=5;copy.enablePreprocessing=false;
            }
            var rag=actor.gameObject.AddComponent<PrologueRagdoll>();rag.animator=actor.animator;rag.hips=actor.animator.GetBoneTransform(HumanBodyBones.Hips);rag.bodies=actor.GetComponentsInChildren<Rigidbody>(true);rag.boneColliders=actor.GetComponentsInChildren<Collider>(true);
            foreach(var rb in rag.bodies)if(rb.transform!=rag.hips&&!rb.GetComponent<CharacterJoint>()){
                var parent=rb.transform.parent.GetComponentInParent<Rigidbody>();if(!parent)throw new Exception("Disconnected ragdoll body: "+rb.name);
                var j=rb.gameObject.AddComponent<CharacterJoint>();j.connectedBody=parent;j.enableProjection=true;j.projectionDistance=.015f;j.enablePreprocessing=false;j.lowTwistLimit=new SoftJointLimit{limit=-25};j.highTwistLimit=new SoftJointLimit{limit=25};j.swing1Limit=new SoftJointLimit{limit=45};j.swing2Limit=new SoftJointLimit{limit=35};
            }
            if(rag.bodies.Length<6)throw new Exception("Missing farewell ragdoll bones");
        }
    }
}
#endif
