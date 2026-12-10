using System.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
using DeliveryService.Yun.Audio;
using UnityEngine;

namespace DeliveryService.Yun
{
    public sealed partial class ChapterThreeSiege
    {
        [Header("철문 탈출 · 두 사람의 1인칭 시점")]
        public SkinnedMeshRenderer farewellPlayerSkin;
        public Mesh farewellPlayerFirstPerson, farewellMingiFirstPerson;
        public Mesh farewellPlayerSupportArm;
        public GameObject farewellSupportHand;
        public AftermathActor farewellSecondGuard;
        public Transform farewellSecondGuardStart, farewellFirstGuardEnd, farewellSecondGuardEnd;
        [TextArea] public string[] farewellRunLines={"민기: 뛰어!","플레이어: 총 구해서 올 테니까 기다려!!"};
        public float farewellApproachSpeed=2.5f, farewellGroundHold=1.1f;
        public float farewellRunLineSeconds=2.4f;
        [Header("최후 교전 · 코너 진입과 탈진")]
        public Transform farewellEnemyCorner;
        public GameObject[] farewellEnemyGuns;
        public UnityEngine.Rendering.Volume farewellExhaustionVolume;
        [TextArea] public string[] farewellParkReply={"박진웅: 그러게 적당히 까불었어야지."};
        public float farewellExhaustionSeconds=3.2f;
        bool farewellEnemiesFiring;
        bool farewellTurningView, farewellWoundedView;
        float farewellWoundedStart;
        Mesh farewellPlayerOriginal;
        bool farewellSupportView, farewellParkStriking, farewellMingiView;
        float farewellStrikeSwing;
        float farewellEyeContact;
        bool farewellEyeContactActive;
        Vector3 farewellParkAimTarget;
        readonly Dictionary<Renderer,bool> farewellHidden=new Dictionary<Renderer,bool>();
        readonly Dictionary<Transform,Vector3> farewellRagdollLengths=new Dictionary<Transform,Vector3>();

        void BeginSupportView()
        {
            farewellHideControls=true;
            BeginFarewellNight();
            arrivalMusic.Stop();battleMusic.Stop();
            HideCivilians();
            var captions=dialogueRoot.GetComponentInParent<Canvas>();
            if(captions){captions.renderMode=RenderMode.ScreenSpaceOverlay;captions.sortingOrder=32760;}
            // The full third-person avatar intersects a shoulder-height camera.
            // Keep its rig for the support contacts but hide its renderers in first person.
            HideFarewellBody(alleyPlayer);
            if(farewellPlayerSkin && farewellPlayerFirstPerson){
                if(!farewellPlayerOriginal)farewellPlayerOriginal=farewellPlayerSkin.sharedMesh;
                farewellPlayerSkin.sharedMesh=farewellPlayerSupportArm?farewellPlayerSupportArm:farewellPlayerFirstPerson;
                farewellPlayerSkin.enabled=true;
            }
            farewellSupportView=true;alleyActiveShot=farewellMovingShot;
            if(farewellSupportHand){farewellSupportHand.SetActive(true);foreach(var r in farewellSupportHand.GetComponentsInChildren<Renderer>(true))r.enabled=true;}
            conversationCamera.fieldOfView=72;conversationCamera.nearClipPlane=.035f;
            UpdateSupportView();
        }
        void UpdateSupportView()
        {
            if(!farewellSupportView || !alleyPlayer || !farewellMovingShot)return;
            var body=alleyPlayer.transform;
            // Rest Mingi's hand ahead of the player's shoulder, below the sightline.
            // A literal shoulder-bone target puts the curled hand directly inside the lens.
            if(supportShoulderGrip)supportShoulderGrip.position=body.position+Vector3.up*1.23f+body.forward*.28f+body.right*.08f;
            float shoulderOffset=HasVehicleAssault && body.position.z<18 ? .1f : .3f;
            var eye=body.position+Vector3.up*1.65f+body.right*shoulderOffset;
            float bob=Mathf.Sin(Time.time*7)*.012f*Mathf.Clamp01(alleyPlayer.walkSpeed);
            farewellMovingShot.SetPositionAndRotation(eye+Vector3.up*bob,body.rotation*Quaternion.Euler(18,-55,0));
            alleyActiveShot=farewellMovingShot;
            var mingi=previous.chapter.mingiActor;
            var fingers=mingi.animator.GetComponent<SyntyGripFingers>();if(fingers)fingers.Apply(null,false);
            ReachSupportArm(mingi.animator,true,body.position+Vector3.up*1.12f+body.forward*.3f+body.right*.05f,body.forward);
            ReachSupportArm(alleyPlayer.animator,false,mingi.transform.position+Vector3.up*1.05f+mingi.transform.right*.18f-mingi.transform.forward*.1f,body.forward);
            if(farewellSupportHand){
                var wrist=alleyPlayer.animator.GetBoneTransform(HumanBodyBones.LeftHand);
                var inward=Vector3.ProjectOnPlane(mingi.transform.position-wrist.position,Vector3.up).normalized;
                farewellSupportHand.transform.SetPositionAndRotation(wrist.position+inward*.06f,Quaternion.LookRotation(inward,Vector3.up));
            }
        }
        void ReachSupportArm(Animator a,bool right,Vector3 target,Vector3 forward)
        {
            var upper=a.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);
            var lower=a.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);
            var hand=a.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
            float first=Vector3.Distance(upper.position,lower.position),second=Vector3.Distance(lower.position,hand.position);
            var delta=target-upper.position;float d=Mathf.Clamp(delta.magnitude,.01f,first+second-.005f);var dir=delta.normalized;
            float along=(first*first-second*second+d*d)/(2*d);
            var bend=Vector3.ProjectOnPlane(Vector3.down+forward*.25f,dir).normalized;
            var elbow=upper.position+dir*along+bend*Mathf.Sqrt(Mathf.Max(0,first*first-along*along));
            upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-upper.position)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,target-lower.position)*lower.rotation;
        }
        void PoseFarewellEyeContact()
        {
            if(!farewellEyeContactActive)return;
            var actor=previous.chapter.mingiActor;var head=actor.animator.GetBoneTransform(HumanBodyBones.Head);
            head.rotation=Quaternion.AngleAxis(-20*farewellEyeContact,actor.transform.right)*head.rotation;
        }
        void HideFarewellBody(AftermathActor actor)
        {
            foreach(var r in actor.GetComponentsInChildren<Renderer>(true)){
                if(!farewellHidden.ContainsKey(r))farewellHidden[r]=r.enabled;
                r.enabled=false;
            }
        }
        void RestoreFirstPersonActors()
        {
            farewellSupportView=false;farewellParkStriking=false;farewellMingiView=false;farewellEyeContactActive=false;
            farewellEnemiesFiring=false;
            farewellTurningView=false;farewellWoundedView=false;
            if(farewellExhaustionVolume)farewellExhaustionVolume.weight=0;
            if(farewellSupportHand)farewellSupportHand.SetActive(false);
            foreach(var pair in farewellHidden)if(pair.Key)pair.Key.enabled=pair.Value;
            farewellHidden.Clear();farewellRagdollLengths.Clear();
            if(farewellPlayerOriginal&&farewellPlayerSkin)farewellPlayerSkin.sharedMesh=farewellPlayerOriginal;
            farewellPlayerOriginal=null;
        }
        IEnumerator FirstPersonGateFarewell()
        {
            State=Phase.GateSeparation;
            var mingi=previous.chapter.mingiActor;
            mingi.holdUpperBody=alleyPlayer.holdUpperBody=false;
            mingi.walkSpeed=alleyPlayer.walkSpeed=0;
            mingi.leftContact=null;alleyPlayer.leftContact=null;alleyPlayer.reach=0;
            mingi.transform.SetPositionAndRotation(gateInsideStand.position,Quaternion.LookRotation(alleyPlayer.transform.position-gateInsideStand.position));
            mingi.rightContact=alleyPlayer.animator.GetBoneTransform(HumanBodyBones.Chest);
            for(float t=0;t<.4f&&!FarewellSkip();t+=Time.deltaTime){mingi.reach=Mathf.SmoothStep(0,1,t/.4f);yield return null;}
            farewellSupportView=false;alleyActiveShot=farewellMovingShot;
            if(farewellSupportHand)farewellSupportHand.SetActive(false);
            yield return MoveFarewellView(farewellMovingShot.position,farewellMovingShot.position,alleyPlayer.transform.rotation,.3f,false);
            var from=farewellMovingShot.position;var facing=farewellMovingShot.rotation;
            var ground=gatePlayerSafeStand.position+Vector3.up*.38f;
            var groundLook=Quaternion.LookRotation(mingi.transform.position+Vector3.up*.9f-ground)*Quaternion.Euler(0,0,-14);
            HideFarewellBody(alleyPlayer);
            for(float t=0;t<pushFallSeconds&&!FarewellSkip();t+=Time.deltaTime){
                float f=t/pushFallSeconds;float drop=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,1,f));
                var p=Vector3.Lerp(from,ground,Mathf.SmoothStep(0,1,f));p.y=Mathf.Lerp(from.y,ground.y,drop);
                farewellMovingShot.SetPositionAndRotation(p,Quaternion.Slerp(facing,groundLook,Mathf.SmoothStep(0,1,f)));
                mingi.reach=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.5f,f));yield return null;
            }
            farewellMovingShot.SetPositionAndRotation(ground,groundLook);PlayerPushedDown=true;
            WarpAlleyPlayer(gatePlayerSafeStand.position,Quaternion.LookRotation(Vector3.right));
            mingi.reach=0;mingi.rightContact=null;
            if(!skip.Skipping)farewellLanding=GameplayAudio.FarewellTrack(SoundId.FarewellLanding);
            yield return WalkAlleyActor(mingi,gateSwitchStand.position,1.35f);
            FaceFarewell(mingi,gateButton.position);mingi.rightContact=gateButton;
            for(float t=0;t<.4f&&!FarewellSkip();t+=Time.deltaTime){mingi.reach=t/.4f;yield return null;}
            mingi.reach=1;GameplayAudio.AlleyLatch(gateButton.position);
            yield return FarewellBeat(.2f);
            yield return CloseAlleyGate();
            BeginFarewellMusic();
            mingi.reach=0;mingi.rightContact=null;
            yield return WalkAlleyActor(mingi,gateInsideStand.position,1.15f);
            FaceFarewell(mingi,gatePlayerSafeStand.position);mingi.forwardLean=18;
            yield return FarewellBeat(.3f);
            var standing=gatePlayerSafeStand.position+Vector3.up*1.62f;
            yield return MoveFarewellView(ground,standing,Quaternion.LookRotation(mingi.transform.position+Vector3.up*1.4f-standing),1.25f,false);
            var nearGate=new Vector3(-5.65f,standing.y,26.8f);
            yield return MoveFarewellView(standing,nearGate,Quaternion.LookRotation(mingi.transform.position+Vector3.up*1.45f-nearGate),1.65f,true);
            WarpAlleyPlayer(nearGate-Vector3.up*1.62f,Quaternion.LookRotation(Vector3.right));
            if(mingiPistol)mingiPistol.SetActive(false);
            for(int i=0;i<gateLines.Length&&!skip.Skipping;i++){
                if(i==gateLines.Length-1){
                    farewellEyeContactActive=true;mingi.lookTarget=farewellMovingShot;mingi.lookWeight=1;
                    for(float t=0;t<.65f&&!FarewellSkip();t+=Time.deltaTime){farewellEyeContact=Mathf.SmoothStep(0,1,t/.65f);mingi.forwardLean=Mathf.Lerp(18,5,farewellEyeContact);yield return null;}
                    farewellEyeContact=1;mingi.forwardLean=5;
                }
                yield return Dialogue(new[]{gateLines[i]},false,false);
            }
            float normalLineTime=lineSeconds;
            for(int i=0;i<farewellRunLines.Length&&!skip.Skipping;i++){
                lineSeconds=i==0?.9f:farewellRunLineSeconds;
                yield return Dialogue(new[]{farewellRunLines[i]},false,false);
            }
            lineSeconds=normalLineTime;
            subtitle.text="";
        }
        IEnumerator FirstPersonLastResistance()
        {
            var mingi=previous.chapter.mingiActor;
            // A short cut switches owner explicitly: the green sleeve and pistol are now Mingi's.
            var fade=previous.chapter.blackout;
            for(float t=0;t<.16f&&!FarewellSkip();t+=Time.deltaTime){fade.color=new Color(0,0,0,t/.16f);yield return null;}
            farewellEyeContactActive=false;
            farewellMingiSkin.sharedMesh=farewellMingiFirstPerson;
            farewellMingiView=true;
            ChangeFarewellMusic(SoundId.FarewellStandoff,1.2f);
            if(!skip.Skipping){
                farewellHeartbeat=GameplayAudio.FarewellTrack(SoundId.FarewellMingiHeartbeat);
                farewellHeartbeatFade=StartCoroutine(FadeMingiHeartbeat());
            }
            farewellTurningView=true;farewellWoundedView=true;farewellWoundedStart=Time.time;
            FaceFarewell(mingi,gatePlayerSafeStand.position);
            var eye=mingi.transform.position+Vector3.up*1.48f+Vector3.right*.12f;
            alleyActiveShot=farewellMovingShot;conversationCamera.fieldOfView=68;
            farewellMovingShot.SetPositionAndRotation(eye,Quaternion.LookRotation(farewellRunCorner.position-eye));
            farewellPark.gameObject.SetActive(false);
            farewellGuard.gameObject.SetActive(false);farewellSecondGuard.gameObject.SetActive(false);
            // See the red-hooded player receding through the gate before looking at our own green sleeve.
            if(farewellPlayerOriginal)farewellPlayerSkin.sharedMesh=farewellPlayerOriginal;
            foreach(var r in alleyPlayer.GetComponentsInChildren<Renderer>(true))if(farewellHidden.TryGetValue(r,out var wasEnabled))r.enabled=wasEnabled;
            alleyPlayer.gameObject.SetActive(true);alleyPlayer.reach=0;alleyPlayer.leftContact=null;
            alleyPlayer.transform.SetPositionAndRotation(farewellRunCorner.position-Vector3.up*1.6f+Vector3.right*1.2f,Quaternion.LookRotation(Vector3.left));
            for(float t=0;t<.18f&&!FarewellSkip();t+=Time.deltaTime){fade.color=new Color(0,0,0,1-t/.18f);yield return null;}fade.color=Color.clear;
            yield return WalkAlleyActor(alleyPlayer,farewellRunCorner.position-Vector3.up*1.6f,2.8f);
            yield return WalkAlleyActor(alleyPlayer,farewellRunCorner.position-Vector3.up*1.6f+Vector3.forward*1.5f,2.8f);
            alleyPlayer.gameObject.SetActive(false);
            farewellMingiAiming=true;farewellAimTarget=eye+Vector3.left*3-Vector3.up*1.4f;
            yield return MoveFarewellView(eye,eye,Quaternion.LookRotation(farewellAimTarget-eye),.65f,false);
            yield return FarewellBeat(.55f);
            farewellAimTarget=farewellGuardStand.position+Vector3.up*1.25f;
            yield return MoveFarewellView(eye,eye,Quaternion.LookRotation(farewellAimTarget-eye),1.45f,false);
            farewellTurningView=false;
            PlaceFarewell(farewellGuard,farewellGuardStand);
            PlaceFarewell(farewellSecondGuard,farewellSecondGuardStart);
            farewellEnemiesFiring=true;
            var firstRun=StartCoroutine(EnterFarewellCorner(farewellGuard,farewellFirstGuardEnd.position,0));
            var secondRun=StartCoroutine(EnterFarewellCorner(farewellSecondGuard,farewellSecondGuardEnd.position,.4f));
            farewellMingiAiming=true;mingi.rightContact=farewellMingiGrip;mingi.reach=1;
            yield return FarewellBeat(1.4f);
            yield return EnemyNearMiss(farewellGuard,0,-1);
            yield return FarewellBeat(.3f);
            yield return EnemyNearMiss(farewellSecondGuard,1,1);
            yield return AimAndShoot(farewellGuard,firstRun,eye,.55f);
            yield return EnemyNearMiss(farewellSecondGuard,1,-1);
            yield return AimAndShoot(farewellSecondGuard,secondRun,eye,.45f);
            farewellEnemiesFiring=false;
            PlaceFarewell(farewellPark,farewellParkStart);
            yield return WalkAlleyActor(farewellPark,farewellEnemyCorner.position,1.5f);
            farewellAimTarget=farewellPark.transform.position+Vector3.up*1.3f;
            yield return MoveFarewellView(eye,eye,Quaternion.LookRotation(farewellAimTarget-eye),.4f,false);
            for(int i=0;i<2;i++){
                if(!skip.Skipping)GameplayAudio.FarewellSound(SoundId.FarewellDryFire,eye);
                mingi.reach=.93f;yield return FarewellBeat(.12f);mingi.reach=1;yield return FarewellBeat(.42f);
            }
            farewellMingiAiming=false;mingi.reach=.35f;
            farewellWoundedView=false;
            farewellPark.lookTarget=farewellMovingShot;farewellPark.lookWeight=.8f;
            var approach=StartCoroutine(WalkAlleyActor(farewellPark,mingi.transform.position+Vector3.right*1.8f,1.8f));
            var exhaustedRotation=farewellMovingShot.rotation;
            for(float t=0;t<farewellExhaustionSeconds&&!FarewellSkip();t+=Time.deltaTime){
                float f=t/farewellExhaustionSeconds;
                if(farewellExhaustionVolume)farewellExhaustionVolume.weight=Mathf.SmoothStep(0,1,f);
                farewellMovingShot.SetPositionAndRotation(eye-Vector3.up*f*.3f+Vector3.right*Mathf.Sin(t*2.3f)*.025f,exhaustedRotation*Quaternion.Euler(f*16,Mathf.Sin(t*1.4f)*2,Mathf.Sin(t*2)*3));
                fade.color=new Color(0,0,0,Mathf.Sin(f*Mathf.PI)*.35f);yield return null;
            }
            fade.color=Color.clear;
            farewellMingiView=false;
            HideFarewellBody(mingi);mingiPistol.SetActive(false);farewellMingiHand.SetActive(false);
            var down=mingi.transform.position+Vector3.left*.5f+Vector3.up*.28f;
            var lowered=Quaternion.LookRotation(Vector3.right*.8f+Vector3.down*.8f)*Quaternion.Euler(0,0,22);
            if(!skip.Skipping)farewellTinnitus=GameplayAudio.FarewellTrack(SoundId.FarewellTinnitus);
            yield return MoveFarewellView(farewellMovingShot.position,down,lowered,.85f,false);
            if(!skip.Skipping)GameplayAudio.FarewellSound(SoundId.FarewellFall,down);
            if(farewellExhaustionVolume)farewellExhaustionVolume.weight=.5f;
            yield return FarewellBeat(.55f);
            if(approach!=null)StopCoroutine(approach);farewellPark.walkSpeed=0;
            yield return WalkAlleyActor(farewellPark,new Vector3(down.x+.8f,farewellPark.transform.position.y,down.z),2.2f);
            farewellPark.forwardLean=26;
            if(farewellExhaustionVolume)farewellExhaustionVolume.weight=.45f;
            var face=farewellPark.animator.GetBoneTransform(HumanBodyBones.Head);
            // Complete the threat while Mingi is still looking down. The first
            // upward glimpse should already reveal the muzzle aimed at his face.
            farewellParkAimTarget=down+Vector3.up*.12f;
            farewellParkAiming=true;farewellPark.rightContact=farewellParkGrip;
            if(!skip.Skipping)farewellAimSound=GameplayAudio.FarewellTrack(SoundId.FarewellAim);
            for(float t=0;t<1.1f&&!FarewellSkip();t+=Time.deltaTime){farewellPark.reach=Mathf.SmoothStep(0,1,t/1.1f);yield return null;}
            farewellPark.reach=1;
            yield return MoveFarewellView(down,down+Vector3.up*.12f,Quaternion.LookRotation(face.position-(down+Vector3.up*.12f))*Quaternion.Euler(0,0,6),1.6f,false);
            var muzzle=farewellParkGun.transform.TransformPoint(HandgunGeometry.Get(farewellParkGun.transform).Muzzle);
            yield return MoveFarewellView(farewellMovingShot.position,farewellMovingShot.position,Quaternion.LookRotation(muzzle-farewellMovingShot.position)*Quaternion.Euler(0,0,4),.65f,false);
            float old=lineSeconds;lineSeconds=lastWordsSeconds;yield return Dialogue(lastWords,false,false);lineSeconds=old;
            yield return Dialogue(farewellParkReply,false,false);
            subtitle.text="";
            yield return FarewellBeat(finalAimSeconds);
        }
        IEnumerator EnterFarewellCorner(AftermathActor actor,Vector3 end,float delay)
        {
            yield return FarewellBeat(delay);
            yield return WalkAlleyActor(actor,farewellEnemyCorner.position,2.7f);
            yield return WalkAlleyActor(actor,end,1.8f);
        }
        IEnumerator EnemyNearMiss(AftermathActor actor,int index,float side)
        {
            if(skip.Skipping||!actor.animator.enabled)yield break;
            foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())if(skin.enabled&&skin.gameObject.activeInHierarchy){FarewellVisibleEnemyShots++;break;}
            var gun=farewellEnemyGuns[index].transform;
            var muzzle=gun.TransformPoint(HandgunGeometry.Get(gun).Muzzle);
            var view=farewellMovingShot;
            var near=view.position+view.right*side*.22f-view.up*.06f;
            GameplayAudio.AlleyShot(muzzle);
            farewellFlash.transform.position=muzzle;farewellFlash.enabled=true;
            injuryTracer.gameObject.SetActive(true);injuryTracer.SetPosition(0,muzzle);injuryTracer.SetPosition(1,near+(near-muzzle).normalized*1.2f);
            injuryTracer.startWidth=.012f;injuryTracer.endWidth=.006f;
            var rotation=view.rotation;view.rotation*=Quaternion.Euler(.35f,side*.6f,side*.5f);
            yield return FarewellBeat(.07f);
            view.rotation=rotation;farewellFlash.enabled=false;injuryTracer.gameObject.SetActive(false);
        }
        void PoseFarewellEnemies()
        {
            if(!farewellEnemiesFiring||farewellEnemyGuns==null)return;
            var actors=new[]{farewellGuard,farewellSecondGuard};
            for(int i=0;i<actors.Length;i++)if(actors[i].animator.enabled&&actors[i].gameObject.activeInHierarchy)
                ArmedHandPose.Apply(actors[i].animator,farewellEnemyGuns[i].transform,farewellMovingShot.position,true,false);
        }
        IEnumerator AimAndShoot(AftermathActor enemy,Coroutine run,Vector3 eye,float seconds)
        {
            for(float t=0;t<seconds&&!FarewellSkip();t+=Time.deltaTime){
                farewellAimTarget=enemy.transform.position+Vector3.up*1.25f;
                farewellMovingShot.rotation=Quaternion.Slerp(farewellMovingShot.rotation,Quaternion.LookRotation(farewellAimTarget-eye),Time.deltaTime*7);yield return null;
            }
            if(run!=null)StopCoroutine(run);enemy.walkSpeed=0;
            farewellAimTarget=enemy.transform.position+Vector3.up*1.25f;
            yield return FarewellGunshot(previous.chapter.mingiActor,farewellAimTarget);
            yield return FallFarewellGuard(enemy);
        }
        void PoseMingiViewWeapon()
        {
            if(!farewellMingiView)return;
            if(farewellTurningView){
                var actor=previous.chapter.mingiActor.transform;
                var facing=Vector3.ProjectOnPlane(farewellMovingShot.forward,Vector3.up);
                if(facing.sqrMagnitude>.01f)actor.rotation=Quaternion.LookRotation(facing);
            }
            var a=previous.chapter.mingiActor.animator;
            var upper=a.GetBoneTransform(HumanBodyBones.RightUpperArm);var lower=a.GetBoneTransform(HumanBodyBones.RightLowerArm);var hand=a.GetBoneTransform(HumanBodyBones.RightHand);
            var view=farewellMovingShot;var target=view.position+view.forward*.46f+view.right*.21f-view.up*(farewellMingiAiming?.16f:.29f);
            float first=Vector3.Distance(upper.position,lower.position),second=Vector3.Distance(lower.position,hand.position);
            var delta=target-upper.position;float distance=Mathf.Clamp(delta.magnitude,.01f,first+second-.005f);var direction=delta.normalized;
            float along=(first*first-second*second+distance*distance)/(2*distance);
            var bend=Vector3.ProjectOnPlane(view.right-Vector3.up,direction).normalized;
            var elbow=upper.position+direction*along+bend*Mathf.Sqrt(Mathf.Max(0,first*first-along*along));
            var wrist=hand.rotation;
            upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-upper.position)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,target-lower.position)*lower.rotation;hand.rotation=wrist;
            // During the owner switch and turn, carry the gun with the view instead of
            // aiming behind the camera at the next shot's target.
            var rotation=farewellTurningView?view.rotation*Quaternion.Euler(9,0,-4):Quaternion.LookRotation(farewellAimTarget-hand.position);
            hand.rotation=rotation*Quaternion.LookRotation(Vector3.up,Vector3.forward);
            var gun=mingiPistol.transform;gun.rotation=rotation;
            gun.position=hand.position+rotation*new Vector3(.015f,-.015f,.065f)-gun.TransformVector(HandgunGeometry.Get(gun).Grip);
        }
        void WoundedFarewellCamera()
        {
            if(!farewellWoundedView||!farewellMingiView)return;
            float t=Time.time-farewellWoundedStart;
            float strain=farewellTurningView?1f:.45f;
            float breath=Mathf.Sin(t*2.2f);
            conversationCamera.transform.position+=Vector3.up*(breath*.016f*strain);
            conversationCamera.transform.rotation*=Quaternion.Euler((1+breath)*.6f*strain,0,Mathf.Sin(t*1.25f)*.9f*strain);
            if(farewellExhaustionVolume)farewellExhaustionVolume.weight=(.28f+.09f*(.5f+.5f*breath))*strain;
        }
    }
}
