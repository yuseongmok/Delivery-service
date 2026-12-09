using System.Collections;
using DeliveryService.Mok;
using DeliveryService.Yun.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeliveryService.Yun
{
    // ChapterThreeSiege의 마지막 연출. 별도의 미션 상태 관리자를 만들지 않는다.
    public sealed partial class ChapterThreeSiege
    {
        [Header("민기의 마지막 저항 · 씬에 저장된 배우와 카메라")]
        public GameObject farewellRoot;
        public AftermathActor farewellPark, farewellGuard;
        public Transform farewellParkStart, farewellParkEnd, farewellGuardStand;
        public Transform farewellWideShot, farewellEmptyShot, farewellFaceShot, farewellThreatShot;
        public Transform farewellMovingShot, farewellRunCorner, farewellRunEnd;
        public Transform farewellGatePlayerShot, farewellGateCloseShot;
        public Transform farewellMingiGrip, farewellParkGrip;
        public GameObject farewellParkGun;
        public Light farewellFlash;
        public GameObject farewellMuzzleFlame;
        public Light farewellMuzzleLight;
        float farewellMuzzleFired=-100;
        bool farewellHideControls;
        void UpdateFarewellMuzzle()
        {
            if(!farewellMuzzleFlame||!mingiPistol)return;
            float t=Time.time-farewellMuzzleFired;
            farewellMuzzleFlame.SetActive(t>=0&&t<.065f);
            if(farewellMuzzleLight){farewellMuzzleLight.enabled=t>=0&&t<.12f;farewellMuzzleLight.intensity=3.5f*Mathf.Pow(Mathf.Clamp01(1-t/.12f),2);}
            if(t>=.12f)return;
            var muzzle=mingiPistol.transform.TransformPoint(HandgunGeometry.Get(mingiPistol.transform).Muzzle);
            var forward=(farewellAimTarget-muzzle).normalized;
            farewellMuzzleFlame.transform.SetPositionAndRotation(muzzle,Quaternion.LookRotation(forward)*Quaternion.Euler(0,0,37));
            farewellMuzzleFlame.transform.localScale=Vector3.one*Mathf.Lerp(1,.35f,Mathf.Clamp01(t/.065f));
            if(farewellMuzzleLight)farewellMuzzleLight.transform.position=muzzle+forward*.06f;
        }
        [Header("시네마틱 전용 야간 조명")]
        public GameObject farewellNightLights;
        public Material farewellNightSky;
        bool farewellNightActive, farewellOldFog;
        Material farewellOldSky;
        Color farewellOldSkyColor,farewellOldEquator,farewellOldGround,farewellOldFogColor;
        float farewellOldAmbientIntensity,farewellOldReflection,farewellOldFogDensity;
        UnityEngine.Rendering.AmbientMode farewellOldAmbientMode;
        FogMode farewellOldFogMode;
        CameraClearFlags farewellOldClearFlags;
        Color farewellOldCameraBackground;
        readonly System.Collections.Generic.Dictionary<Light,bool> farewellDayLights=new System.Collections.Generic.Dictionary<Light,bool>();
        readonly System.Collections.Generic.Dictionary<Renderer,bool> farewellDaySkies=new System.Collections.Generic.Dictionary<Renderer,bool>();
        void BeginFarewellNight()
        {
            if(farewellNightActive||!farewellNightLights||!farewellNightSky)return;
            farewellNightActive=true;
            foreach(var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))if(r.name.StartsWith("SM_Gen_Env_Skydome_01")){farewellDaySkies[r]=r.enabled;r.enabled=false;}
            farewellOldClearFlags=conversationCamera.clearFlags;farewellOldCameraBackground=conversationCamera.backgroundColor;
            conversationCamera.clearFlags=CameraClearFlags.SolidColor;conversationCamera.backgroundColor=new Color(.012f,.022f,.05f);
            farewellOldSky=RenderSettings.skybox;farewellOldAmbientMode=RenderSettings.ambientMode;
            farewellOldSkyColor=RenderSettings.ambientSkyColor;farewellOldEquator=RenderSettings.ambientEquatorColor;farewellOldGround=RenderSettings.ambientGroundColor;
            farewellOldAmbientIntensity=RenderSettings.ambientIntensity;farewellOldReflection=RenderSettings.reflectionIntensity;
            farewellOldFog=RenderSettings.fog;farewellOldFogMode=RenderSettings.fogMode;farewellOldFogDensity=RenderSettings.fogDensity;farewellOldFogColor=RenderSettings.fogColor;
            foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))if(light.type==LightType.Directional&&!light.transform.IsChildOf(farewellNightLights.transform)){farewellDayLights[light]=light.enabled;light.enabled=false;}
            RenderSettings.skybox=farewellNightSky;RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.2f,.26f,.4f);RenderSettings.ambientEquatorColor=new Color(.09f,.13f,.21f);RenderSettings.ambientGroundColor=new Color(.05f,.06f,.08f);
            RenderSettings.ambientIntensity=1;RenderSettings.reflectionIntensity=.2f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogDensity=.012f;RenderSettings.fogColor=new Color(.025f,.04f,.075f);
            farewellNightLights.SetActive(true);
        }
        void RestoreFarewellNight()
        {
            if(!farewellNightActive)return;farewellNightActive=false;
            if(farewellNightLights)farewellNightLights.SetActive(false);
            if(conversationCamera){conversationCamera.clearFlags=farewellOldClearFlags;conversationCamera.backgroundColor=farewellOldCameraBackground;}
            foreach(var pair in farewellDayLights)if(pair.Key)pair.Key.enabled=pair.Value;farewellDayLights.Clear();
            foreach(var pair in farewellDaySkies)if(pair.Key)pair.Key.enabled=pair.Value;farewellDaySkies.Clear();
            RenderSettings.skybox=farewellOldSky;RenderSettings.ambientMode=farewellOldAmbientMode;
            RenderSettings.ambientSkyColor=farewellOldSkyColor;RenderSettings.ambientEquatorColor=farewellOldEquator;RenderSettings.ambientGroundColor=farewellOldGround;
            RenderSettings.ambientIntensity=farewellOldAmbientIntensity;RenderSettings.reflectionIntensity=farewellOldReflection;
            RenderSettings.fog=farewellOldFog;RenderSettings.fogMode=farewellOldFogMode;RenderSettings.fogDensity=farewellOldFogDensity;RenderSettings.fogColor=farewellOldFogColor;
        }
        public SkinnedMeshRenderer farewellMingiSkin, farewellParkSkin;
        public Mesh farewellMingiNoHand, farewellParkNoHand;
        public GameObject farewellMingiHand, farewellParkHand;
        Mesh originalMingiSkin, originalParkSkin;
        [TextArea] public string[] lastWords = { "민기: 우리 좀… 평범하게 살게 냅둬라…" };
        [Min(.1f)] public float lastWordsSeconds = 4.5f, finalAimSeconds = 1.5f;
        [Min(.1f)] public float finalSilenceSeconds = 2.5f;
        public string farewellNextScene = "Ch_4";
        public bool farewellLoadNextScene = true;
        public bool FarewellRunning { get; private set; }
        public bool FarewellFinished { get; private set; }
        public float FarewellShotTime { get; private set; }
        public int FarewellVisibleEnemyShots { get; private set; }
        SoundHandle farewellRise = SoundHandle.Invalid;
        SoundHandle farewellMusic = SoundHandle.Invalid, farewellHeartbeat = SoundHandle.Invalid;
        SoundHandle farewellAimSound = SoundHandle.Invalid, farewellFinalSound = SoundHandle.Invalid;
        SoundHandle farewellOutgoing = SoundHandle.Invalid, farewellLanding = SoundHandle.Invalid, farewellTinnitus = SoundHandle.Invalid;
        SoundHandle farewellFootstep = SoundHandle.Invalid;
        SoundHandle farewellParkFootstep = SoundHandle.Invalid;
        Coroutine farewellHeartbeatFade;
        [Min(1)] public float farewellHeartbeatFadeSeconds=24f;
        IEnumerator FadeMingiHeartbeat()
        {
            for(float t=0;t<farewellHeartbeatFadeSeconds&&!skip.Skipping;t+=Time.deltaTime){
                farewellHeartbeat.SetVolume(Mathf.Lerp(1,.12f,Mathf.SmoothStep(0,1,t/farewellHeartbeatFadeSeconds)));
                yield return null;
            }
            farewellHeartbeat.SetVolume(.12f);farewellHeartbeatFade=null;
        }
        Coroutine farewellMusicBlend;
        void BeginFarewellMusic()
        {
            if(skip.Skipping || farewellMusic.IsPlaying)return;
            arrivalMusic.Stop();battleMusic.Stop();
            ChangeFarewellMusic(SoundId.FarewellLoop,2.5f);
        }
        void ChangeFarewellMusic(SoundId id,float seconds)
        {
            if(farewellMusicBlend!=null)StopCoroutine(farewellMusicBlend);
            farewellOutgoing.Stop();farewellOutgoing=farewellMusic;
            farewellMusic=SoundHandle.Invalid;
            if(skip.Skipping){farewellOutgoing.Stop();return;}
            farewellMusic=GameplayAudio.FarewellTrack(id);farewellMusic.SetVolume(0);
            farewellMusicBlend=StartCoroutine(BlendFarewellMusic(seconds));
        }
        IEnumerator BlendFarewellMusic(float seconds)
        {
            for(float t=0;t<seconds&&!skip.Skipping;t+=Time.deltaTime){
                float f=Mathf.SmoothStep(0,1,t/seconds);
                farewellOutgoing.SetVolume(1-f);farewellMusic.SetVolume(f);yield return null;
            }
            farewellOutgoing.Stop();farewellMusic.SetVolume(1);farewellMusicBlend=null;
        }
        void StopFarewellAudio()
        {
            if(farewellHeartbeatFade!=null){StopCoroutine(farewellHeartbeatFade);farewellHeartbeatFade=null;}
            if(farewellMusicBlend!=null){StopCoroutine(farewellMusicBlend);farewellMusicBlend=null;}
            farewellOutgoing.Stop();farewellLanding.Stop();farewellTinnitus.Stop();
            farewellFootstep.Stop();
            farewellParkFootstep.Stop();
            farewellMusic.Stop();farewellHeartbeat.Stop();farewellAimSound.Stop();farewellFinalSound.Stop();farewellRise.Stop();
        }
        Coroutine farewellRoutine;
        bool farewellMingiAiming, farewellParkAiming;
        Vector3 farewellAimTarget;

        // 단독 검수용. 게임 플레이에서는 철문 대사의 마지막에 LastStand를 호출한다.
        public void PreviewFarewell()
        {
            if (FarewellRunning || !farewellRoot || !BindGameplayPlayer()) return;
            State=Phase.GateSeparation;busy=true;Lock();skip.Skipping=false;
            BeginDialogueCamera();dialogueRoot.SetActive(true);alleyFilm=true;
            alleyGate.localRotation=Quaternion.Euler(0,-90,0);AlleyGateLocked=false;
            previous.chapter.mingiActor.transform.SetPositionAndRotation(gateInsideStand.position+Vector3.right*3.6f,Quaternion.LookRotation(Vector3.left));
            farewellRoutine=StartCoroutine(PreviewFarewellRoutine());
        }
        IEnumerator PreviewFarewellRoutine()
        {
            HideAlleyPlayer();alleyPlayer.gameObject.SetActive(true);
            var actor=previous.chapter.mingiActor;actor.gameObject.SetActive(true);actor.forwardLean=18;actor.seated=0;
            alleyPlayer.transform.SetPositionAndRotation(actor.transform.position+actor.transform.right*.62f,actor.transform.rotation);
            PlaceSupportGrips(actor);actor.rightContact=supportShoulderGrip;actor.reach=1;alleyPlayer.leftContact=supportWaistGrip;alleyPlayer.reach=1;
            BeginSupportView();
            yield return WalkSupported(gateInsideStand.position);
            yield return GateFarewell();
            yield return LastStand();
            if (!farewellLoadNextScene) { StopFarewell();EndDialogueCamera();dialogueRoot.SetActive(false);RestoreAlleyPlayer();Unlock();busy=false; }
            farewellRoutine=null;
        }

        IEnumerator LastStand()
        {
            FarewellRunning=true;FarewellFinished=false;FarewellShotTime=-1;
            FarewellVisibleEnemyShots=0;
            farewellMingiAiming=false;farewellParkAiming=false;
            StopAlleyPursuers();StopRearEscape();HideCivilians();
            farewellRoot.SetActive(true);HideAlleyPlayer();
            originalMingiSkin=farewellMingiSkin.sharedMesh;originalParkSkin=farewellParkSkin.sharedMesh;
            farewellMingiSkin.sharedMesh=farewellMingiNoHand;farewellParkSkin.sharedMesh=farewellParkNoHand;
            farewellMingiHand.SetActive(true);farewellParkHand.SetActive(true);
            farewellMingiHand.transform.localPosition=HandgunGeometry.Get(mingiPistol.transform).Grip;
            farewellParkHand.transform.localPosition=HandgunGeometry.Get(farewellParkGun.transform).Grip;
            if(escapeMarker)escapeMarker.gameObject.SetActive(false);
            var mingi=previous.chapter.mingiActor;
            mingi.gameObject.SetActive(true);mingi.walkSpeed=0;mingi.seated=0;mingi.forwardLean=16;
            mingi.holdUpperBody=false;mingi.reach=0;mingi.leftContact=null;mingi.rightContact=null;
            if(mingiPistol)mingiPistol.SetActive(true);
            PlaceFarewell(farewellPark,farewellParkStart);
            PlaceFarewell(farewellGuard,farewellGuardStand);
            farewellPark.gameObject.SetActive(false);farewellGuard.gameObject.SetActive(false);farewellSecondGuard.gameObject.SetActive(false);
            farewellParkGun.SetActive(true);farewellFlash.enabled=false;
            subtitle.text="";dialogueSpeaker=null;dialogueRoot.SetActive(true);
            var fade=previous.chapter.blackout;
            stagingFadeOriginal=fade.color;stagingFade=true;fade.color=Color.clear;
            StoryCutscene.Enter(this);

            // 플레이어가 문에서 물러나 등을 돌린다. 이후 카메라만 민기 곁에 남는다.
            alleyActiveShot=farewellMovingShot;conversationCamera.fieldOfView=65;
            var eye=farewellMovingShot.position;
            farewellMovingShot.SetPositionAndRotation(eye,Quaternion.LookRotation(mingi.transform.position+Vector3.up*1.3f-eye));
            yield return FarewellBeat(.65f);
            yield return MoveFarewellView(eye,eye+Vector3.left*.6f,Quaternion.LookRotation(Vector3.left),1.1f,false);
            yield return MoveFarewellView(farewellMovingShot.position,farewellRunCorner.position,Quaternion.LookRotation(Vector3.left),1.5f,true);
            // 플레이어는 모퉁이 너머로 이동한다. 마지막 총성 때 같은 눈높이로 돌아온다.
            WarpAlleyPlayer(farewellRunEnd.position-Vector3.up*1.6f,Quaternion.LookRotation(Vector3.forward));
            if(alleyPlayer)alleyPlayer.gameObject.SetActive(false);

            yield return FirstPersonLastResistance();

            // 발사와 카메라 전환은 같은 프레임. 관객에게 시신은 보여주지 않는다.
            StopFarewellAudio();FarewellShotTime=Time.time;
            if(farewellExhaustionVolume)farewellExhaustionVolume.weight=0;
            alleyActiveShot=farewellMovingShot;conversationCamera.fieldOfView=65;
            farewellMovingShot.SetPositionAndRotation(farewellRunEnd.position,Quaternion.LookRotation(Vector3.forward));
            Shot(farewellMovingShot);
            if(!skip.Skipping){
                farewellFinalSound=GameplayAudio.FarewellTrack(SoundId.FarewellFinalShot);
                farewellMusic=GameplayAudio.FarewellTrack(SoundId.FarewellAfterMusic);
                farewellHeartbeat=GameplayAudio.FarewellTrack(SoundId.FarewellAfterHeartbeat);
            }
            yield return MoveFarewellView(farewellRunEnd.position,farewellRunEnd.position+Vector3.forward*.9f,Quaternion.LookRotation(Vector3.forward),.6f,true);
            yield return FarewellBeat(.5f);
            var stop=farewellMovingShot.position;
            yield return MoveFarewellView(stop,stop,Quaternion.LookRotation(farewellRunCorner.position+Vector3.right*2.1f-stop),1.35f,false);
            yield return FarewellBeat(finalSilenceSeconds);
            for(float t=0;t<1.4f&&!FarewellSkip();t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/1.4f);fade.color=new Color(0,0,0,f);farewellMusic.SetVolume(1-f);farewellHeartbeat.SetVolume(1-f);yield return null;}
            StopFarewellAudio();
            fade.color=Color.black;subtitle.text="";
            FarewellRunning=false;yield return SafehouseBridge();FarewellFinished=true;
            yield return FarewellBeat(.6f);
            if(farewellLoadNextScene && Application.CanStreamedLevelBeLoaded(farewellNextScene)){
                RestoreFarewellNight();
                StoryCutscene.Exit(this);GameEndingCinematic.LoadStorySceneAfterBlack(farewellNextScene);
                // 이전 코루틴이 제어를 풀거나 화면을 밝히지 않도록 씬 전환까지 유지한다.
                while(true)yield return null;
            }
            StoryCutscene.Exit(this);stagingFade=false;
        }
        public void SkipFarewell(){if(FarewellRunning||alleyFilm)skip.Skipping=true;}
        bool FarewellSkip(){if(Time.timeScale>0 && UnityEngine.InputSystem.Keyboard.current!=null && UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame)SkipFarewell();return skip.Skipping;}
        void PoseFarewellWeapons()
        {
            var mingi=previous.chapter.mingiActor;
            if(!farewellMingiView)PoseFarewellGun(mingi.animator,mingiPistol.transform,farewellAimTarget,farewellMingiAiming);
            PoseMingiViewWeapon();
            UpdateFarewellMuzzle();
            // An inactive weapon has not run HandgunGeometry.Awake yet during LastStand.
            // Resolve the visible grip after activation, rather than leaving the hand at the gun origin.
            farewellMingiHand.transform.localPosition=HandgunGeometry.Get(mingiPistol.transform).Grip;
            PoseFarewellEnemies();
            PoseFarewellGun(farewellPark.animator,farewellParkGun.transform,farewellParkAimTarget,farewellParkAiming);
            if(farewellParkStriking){
                var arm=farewellPark.animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                arm.rotation=Quaternion.AngleAxis(-85*farewellStrikeSwing,farewellPark.transform.right)*arm.rotation;
                farewellParkGun.transform.Rotate(Vector3.right,110,Space.Self);
            }
            JoinFarewellWrist(mingi.animator,farewellMingiHand.transform);
            JoinFarewellWrist(farewellPark.animator,farewellParkHand.transform);
            foreach(var pair in farewellRagdollLengths)if(pair.Key)pair.Key.localPosition=pair.Value;
        }
        void JoinFarewellWrist(Animator animator,Transform grip)
        {
            var wrist=grip.Find("Wrist join");if(!wrist)return;
            var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);var lower=animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var start=Vector3.Lerp(lower.position,hand.position,.5f);
            var end=grip.TransformPoint(new Vector3(.008f,-.025f,-.035f));
            wrist.SetPositionAndRotation(start,Quaternion.FromToRotation(Vector3.up,end-start));
            var inherited=grip.lossyScale;
            wrist.localScale=new Vector3(1.15f/Mathf.Abs(inherited.x),Vector3.Distance(start,end)/Mathf.Abs(inherited.y),1.15f/Mathf.Abs(inherited.z));
        }
        // 부상당한 민기는 권총을 한 손으로 든다. 보조 손이 손잡이를 뚫지 않도록 기본 자세를 유지한다.
        void PoseFarewellGun(Animator animator,Transform gun,Vector3 target,bool aiming)
        {
            var upper=animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);var lower=animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);var hand=animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var u=upper.localRotation;var l=lower.localRotation;var h=hand.localRotation;
            ArmedHandPose.Apply(animator,gun,target,aiming,false);
            upper.localRotation=u;lower.localRotation=l;hand.localRotation=h;
        }
        IEnumerator FarewellBeat(float seconds){for(float t=0;t<seconds&&!FarewellSkip();t+=Time.deltaTime)yield return null;}
        void PlaceFarewell(AftermathActor actor,Transform point){actor.gameObject.SetActive(true);actor.transform.SetPositionAndRotation(point.position,point.rotation);actor.walkSpeed=0;actor.reach=0;actor.forwardLean=0;actor.seated=0;}
        void FaceFarewell(AftermathActor actor,Vector3 target){var delta=Vector3.ProjectOnPlane(target-actor.transform.position,Vector3.up);if(delta.sqrMagnitude>.001f)actor.transform.rotation=Quaternion.LookRotation(delta);}
        IEnumerator MoveFarewellView(Vector3 from,Vector3 to,Quaternion rotation,float seconds,bool running)
        {
            var old=farewellMovingShot.rotation;
            for(float t=0;t<seconds&&!FarewellSkip();t+=Time.deltaTime){
                float f=Mathf.Clamp01(t/seconds),ease=Mathf.SmoothStep(0,1,f);
                var bob=running?Vector3.up*Mathf.Sin(t*17)*.028f*Mathf.Sin(f*Mathf.PI):Vector3.zero;
                farewellMovingShot.SetPositionAndRotation(Vector3.Lerp(from,to,ease)+bob,Quaternion.Slerp(old,rotation,ease));
                yield return null;
            }
            farewellMovingShot.SetPositionAndRotation(to,rotation);
        }
        IEnumerator FarewellGunshot(AftermathActor actor,Vector3 target)
        {
            if(skip.Skipping)yield break;
            var muzzle=mingiPistol.transform.TransformPoint(HandgunGeometry.Get(mingiPistol.transform).Muzzle);
            GameplayAudio.AlleyShot(muzzle);farewellMuzzleFired=Time.time;UpdateFarewellMuzzle();
            injuryTracer.gameObject.SetActive(true);injuryTracer.SetPosition(0,muzzle);injuryTracer.SetPosition(1,target);
            var viewRotation=farewellMovingShot.rotation;
            if(farewellMingiView)farewellMovingShot.rotation*=Quaternion.Euler(-2.2f,0,.6f);
            actor.forwardLean=9;yield return FarewellBeat(.07f);
            if(farewellMingiView)farewellMovingShot.rotation=viewRotation;
            farewellFlash.enabled=false;injuryTracer.gameObject.SetActive(false);actor.forwardLean=16;
        }
        IEnumerator FallFarewellGuard(AftermathActor actor)
        {
            actor.reach=0;actor.enabled=false;
            var hips=actor.animator.GetBoneTransform(HumanBodyBones.Hips);
            foreach(var bone in actor.animator.GetComponentsInChildren<Transform>(true))if(bone!=hips)farewellRagdollLengths[bone]=bone.localPosition;
            var rag=actor.GetComponent<PrologueRagdoll>();
            var away=(actor.transform.position-previous.chapter.mingiActor.transform.position).normalized;
            rag.Knock(away*1.2f+Vector3.up*.15f,true);
            var chest=actor.animator.GetBoneTransform(HumanBodyBones.Spine).GetComponent<Rigidbody>();
            if(chest)chest.AddForceAtPosition(away*5,chest.worldCenterOfMass+Vector3.up*.15f,ForceMode.Impulse);
            if(!skip.Skipping && (!SuppliedAudio.Current || !SuppliedAudio.Current.bodyFall))GameplayAudio.FarewellSound(SoundId.FarewellFall,actor.transform.position);
            yield return FarewellBeat(.65f);
        }
        void StopFarewell(){StopSafehouse();StopFarewellAudio();FarewellRunning=false;if(farewellFlash)farewellFlash.enabled=false;
            farewellHideControls=false;farewellMuzzleFired=-100;
            if(farewellMuzzleFlame)farewellMuzzleFlame.SetActive(false);if(farewellMuzzleLight)farewellMuzzleLight.enabled=false;
            RestoreFarewellNight();
            RestoreFirstPersonActors();
            if(originalMingiSkin&&farewellMingiSkin)farewellMingiSkin.sharedMesh=originalMingiSkin;
            if(originalParkSkin&&farewellParkSkin)farewellParkSkin.sharedMesh=originalParkSkin;
            if(farewellMingiHand)farewellMingiHand.SetActive(false);if(farewellParkHand)farewellParkHand.SetActive(false);
        }
    }
}
