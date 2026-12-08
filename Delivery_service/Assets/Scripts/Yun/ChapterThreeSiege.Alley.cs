using System.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.Events;

namespace DeliveryService.Yun
{
    public sealed partial class ChapterThreeSiege
    {
        [Header("Saved rear alley sacrifice sequence")]
        public Transform alleyGate, gateButton, gateSwitchStand, gateInsideStand, gateOutsideStand;
        public Transform injuryPoint, injuryShot, supportShot, gatePushShot, gateSwitchShot, gateFarewellShot;
        public Transform gatePlayerSafeStand;
        public Transform alleyShooterStand;
        public Transform shopInjuryStand, shopInjuryShot;
        public Transform shopSupportStand;
        Coroutine alleyPursuitRoutine;
        readonly List<Coroutine> alleyPursuitLegs=new List<Coroutine>();
        public Transform[] woundedRoute;
        public AftermathActor alleyPlayer;
        public LineRenderer injuryTracer;
        public float woundedWalkSpeed=1.15f, gateClosingSeconds=1.6f;
        public UnityEvent onGateSeparationComplete;
        [TextArea] public string[] injuryLines={"플레이어: 야! 괜찮아?","민기: 아.. 총은 다 내가 맞네..","플레이어: 일어나 부축해줄게"};
        [TextArea] public string[] pursuitLines={"조직원: 저기다 저쪽으로 갔어!"};
        [TextArea] public string[] gateLines={"플레이어: 뭐하는거야! 문 열어!","민기: 둘이 가면 둘 다 잡혀.","플레이어: 닥쳐. 널 두고는 안가!","민기: 나도 여기까지 와서 이러고 싶진 않았어.","민기: 누구보다 빨리 달릴 수 있지?"};
        public bool MingiWasShot {get;private set;}
        public bool AlleyGateLocked {get;private set;}
        public bool PlayerPushedDown {get;private set;}
        [Min(.5f)] public float pushFallSeconds=1.25f;
        [Min(.5f)] public float supportTravelSeconds=3.5f;
        [Header("부축 손 위치 (민기 몸 기준 X=오른쪽, Y=위, Z=앞 · 미터) · 플레이 중 바꾸면 바로 반영")]
        [Tooltip("민기 오른손: 플레이어 왼쪽 위팔 뼈에서 얼마나 떨어진 곳을 잡을지")]
        public Vector3 mingiHandOffset=new Vector3(-.02f,.11f,-.06f);
        [Tooltip("플레이어 왼손: 민기 척추(Spine, 허리 바로 위) 뼈에서 얼마나 떨어진 곳을 잡을지")]
        public Vector3 playerHandOffset=new Vector3(.17f,0,-.09f);
        bool alleyFilm;
        Transform alleyActiveShot;
        readonly Dictionary<Renderer,bool> alleyHiddenPlayer=new Dictionary<Renderer,bool>();
        // 플레이어 휴대폰 화면은 Renderer가 아닌 Canvas라 따로 숨긴다.
        readonly Dictionary<Canvas,bool> alleyHiddenCanvas=new Dictionary<Canvas,bool>();
        Transform supportShoulderGrip,supportWaistGrip;
        Audio.SoundHandle gateMotor=Audio.SoundHandle.Invalid;

        IEnumerator MingiInjury()
        {
            MingiWasShot=true;State=Phase.MingiWounded;busy=true;Lock();skip.Skipping=false;
            var actor=previous.chapter.mingiActor;actor.walkSpeed=0;actor.rightContact=null;actor.leftContact=null;actor.reach=0;
            if(shopInjuryStand)actor.transform.SetPositionAndRotation(shopInjuryStand.position,shopInjuryStand.rotation);
            var facing=Vector3.ProjectOnPlane(actor.transform.position-player.transform.position,Vector3.up);
            if(facing.sqrMagnitude>.01f)player.transform.rotation=Quaternion.LookRotation(facing);
            if(pursuitRoutine!=null){StopCoroutine(pursuitRoutine);pursuitRoutine=null;}
            foreach(var guard in pursuitGuards){
                guard.walkSpeed=0;
                // Spawn-time NPC initialization can re-enable navigation. Cinematics own these actors.
                foreach(var behaviour in guard.GetComponentsInChildren<MonoBehaviour>(true))if(behaviour!=guard)behaviour.enabled=false;
                foreach(var agent in guard.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))agent.enabled=false;
                foreach(var body in guard.GetComponentsInChildren<Rigidbody>(true)){body.isKinematic=true;body.useGravity=false;}
                guard.animator.applyRootMotion=false;
            }
            var shooter=pursuitGuards[0];shooter.walkSpeed=0;shooter.transform.SetPositionAndRotation(alleyShooterStand.position,alleyShooterStand.rotation);
            if(pursuitGuards.Length>1)pursuitGuards[1].transform.SetPositionAndRotation(alleyShooterStand.position+Vector3.back*1.3f-Vector3.right*.6f,alleyShooterStand.rotation);
            shooter.rightContact=actor.animator.GetBoneTransform(HumanBodyBones.Chest);shooter.reach=1;
            BeginDialogueCamera();dialogueRoot.SetActive(true);subtitle.text="";alleyFilm=true;alleyActiveShot=shopInjuryShot?shopInjuryShot:injuryShot;Shot(alleyActiveShot);
            if(mingiPistol)mingiPistol.SetActive(false);
            yield return null;
            var origin=alleyShooterStand.position+Vector3.up*1.5f;
            Audio.GameplayAudio.AlleyShot(origin);
            if(injuryTracer){injuryTracer.gameObject.SetActive(true);injuryTracer.SetPosition(0,origin);injuryTracer.SetPosition(1,actor.transform.position+Vector3.up*1.4f);}
            var standing=actor.transform.position;
            for(float t=0;t<.65f&&!SkipAction();t+=Time.deltaTime){
                float f=Mathf.SmoothStep(0,1,t/.65f);actor.seated=f;actor.forwardLean=32*f;actor.transform.position=standing-Vector3.up*.35f*f;
                if(t>.09f&&injuryTracer)injuryTracer.gameObject.SetActive(false);yield return null;
            }
            if(injuryTracer)injuryTracer.gameObject.SetActive(false);
            actor.seated=1;actor.forwardLean=32;actor.transform.position=standing-Vector3.up*.35f;
            actor.leftContact=actor.animator.GetBoneTransform(HumanBodyBones.Spine);actor.reach=.8f;
            yield return Dialogue(injuryLines,false,false);
            alleyFilm=false;alleyActiveShot=null;EndDialogueCamera();dialogueRoot.SetActive(false);subtitle.text="";
            SetObjective("뒷골목 탈출 · 다친 민기에게 다가가 부축하세요.");yield return Release();busy=false;
        }
        public void HelpWoundedMingi()
        {
            if(State!=Phase.MingiWounded||busy||Vector3.Distance(player.transform.position,previous.chapter.mingiActor.transform.position)>3)return;
            busy=true;StartCoroutine(SupportAndSeparate());
        }
        void WarpAlleyPlayer(Vector3 ground,Quaternion rotation)
        {
            var cc=player.GetComponent<CharacterController>();bool enabled=cc&&cc.enabled;if(cc)cc.enabled=false;
            float foot=cc?cc.height*.5f-cc.center.y+cc.skinWidth+.02f:0;
            player.transform.SetPositionAndRotation(ground+Vector3.up*foot,rotation);
            if(cc)cc.enabled=enabled;
        }
        void HideAlleyPlayer()
        {
            foreach(var renderer in player.GetComponentsInChildren<Renderer>(true)){alleyHiddenPlayer[renderer]=renderer.enabled;renderer.enabled=false;}
            foreach(var canvas in player.GetComponentsInChildren<Canvas>(true)){alleyHiddenCanvas[canvas]=canvas.enabled;canvas.enabled=false;}
            if(mingiPhone)mingiPhone.SetActive(false);
        }
        // 부축 손 위치: 두 관절 IK는 몸을 돌아 감을 수 없어, 반대쪽 어깨·등 뒤를 잡으면 팔이 목과 몸통을 뚫는다.
        // 그래서 서로 가까운 쪽만 잡는다. 민기 오른손은 플레이어 왼어깨 위(조금 뒤), 플레이어 왼손은 민기 오른쪽 옆구리 뒤.
        void PlaceSupportGrips(AftermathActor actor)
        {
            Transform Grip(ref Transform grip,string name,Transform bone,Vector3 world)
            {
                if(!grip)grip=new GameObject(name).transform;
                grip.SetParent(bone,false);grip.position=world;return grip;
            }
            var pa=alleyPlayer.animator;var ma=actor.animator;
            var shoulder=pa.GetBoneTransform(HumanBodyBones.LeftUpperArm);var hips=ma.GetBoneTransform(HumanBodyBones.Spine);
            if(!shoulder||!hips){supportShoulderGrip=pa.GetBoneTransform(HumanBodyBones.LeftShoulder);supportWaistGrip=ma.GetBoneTransform(HumanBodyBones.Spine);return;}
            var body=actor.transform;
            Grip(ref supportShoulderGrip,"Mingi support shoulder grip",shoulder,shoulder.position+body.TransformVector(mingiHandOffset));
            Grip(ref supportWaistGrip,"Player support waist grip",hips,hips.position+body.TransformVector(playerHandOffset)); // 척추는 상체 고정 대상이라 걸을 때 흔들리지 않는다.
        }
        IEnumerator SupportAndSeparate()
        {
            State=Phase.SupportingMingi;Lock();skip.Skipping=false;alleyFilm=true;
            // The F press which starts helping must not also skip the cinematic.
            yield return null;
            BeginDialogueCamera();dialogueRoot.SetActive(true);subtitle.text="";alleyActiveShot=shopInjuryShot?shopInjuryShot:supportShot;Shot(alleyActiveShot);
            var actor=previous.chapter.mingiActor;
            // Reframe the lift on the clear indoor side of the cover, under a short fade.
            var liftFade=previous.chapter.blackout;var liftColor=liftFade?liftFade.color:Color.clear;
            stagingFadeOriginal=liftColor;stagingFade=true;
            for(float t=0;t<.15f&&!skip.Skipping;t+=Time.deltaTime){if(liftFade)liftFade.color=Color.Lerp(liftColor,Color.black,t/.15f);yield return null;}
            if(liftFade)liftFade.color=Color.black;
            HideAlleyPlayer();alleyPlayer.gameObject.SetActive(true);
            actor.transform.rotation=Quaternion.LookRotation(Vector3.forward);actor.transform.position=shopSupportStand?shopSupportStand.position:shopInjuryStand?shopInjuryStand.position:injuryPoint.position;
            alleyPlayer.transform.SetPositionAndRotation(actor.transform.position+Vector3.right*.62f,actor.transform.rotation);
            WarpAlleyPlayer(alleyPlayer.transform.position,alleyPlayer.transform.rotation);
            yield return null;
            for(float t=0;t<.15f&&!skip.Skipping;t+=Time.deltaTime){if(liftFade)liftFade.color=Color.Lerp(Color.black,liftColor,t/.15f);yield return null;}
            if(liftFade)liftFade.color=liftColor;stagingFade=false;
            PlaceSupportGrips(actor);
            // 부축 자세(손 위치)가 걷기 애니메이션에 흔들리지 않도록 두 사람의 상체를 지금 자세로 고정한다.
            actor.holdUpperBody=alleyPlayer.holdUpperBody=true;
            actor.rightContact=supportShoulderGrip;
            alleyPlayer.leftContact=supportWaistGrip;alleyPlayer.reach=1;
            for(float t=0;t<1&&!SkipAction();t+=Time.deltaTime){actor.seated=1-t;actor.reach=t;actor.forwardLean=Mathf.Lerp(32,22,t);yield return null;}
            actor.seated=0;actor.reach=1;actor.forwardLean=22;
            // The attacker sees the pair from the front entrance, never appearing at the rear door.
            pursuitGuards[0].lookTarget=actor.transform;pursuitGuards[0].lookWeight=1;
            yield return Dialogue(pursuitLines,false,false);subtitle.text="";
            // Elide the indoor carry; retain the established short rear-alley sequence.
            var indoorFade=previous.chapter.blackout;var indoorColor=indoorFade?indoorFade.color:Color.clear;
            stagingFadeOriginal=indoorColor;stagingFade=true;
            for(float t=0;t<.2f&&!skip.Skipping;t+=Time.deltaTime){if(indoorFade)indoorFade.color=Color.Lerp(indoorColor,Color.black,t/.2f);yield return null;}
            if(indoorFade)indoorFade.color=Color.black;
            previous.backDoorLeaf.localRotation=Quaternion.Euler(0,previous.backDoorOpenYaw,0);EscapeDoorOpen=true;
            actor.transform.SetPositionAndRotation(injuryPoint.position,Quaternion.LookRotation(Vector3.forward));
            alleyPlayer.transform.SetPositionAndRotation(actor.transform.position+Vector3.right*.62f,actor.transform.rotation);
            WarpAlleyPlayer(alleyPlayer.transform.position,alleyPlayer.transform.rotation);
            alleyActiveShot=supportShot;Shot(supportShot);
            yield return null;
            for(float t=0;t<.2f&&!skip.Skipping;t+=Time.deltaTime){if(indoorFade)indoorFade.color=Color.Lerp(Color.black,indoorColor,t/.2f);yield return null;}
            if(indoorFade)indoorFade.color=indoorColor;stagingFade=false;
            alleyPursuitRoutine=StartCoroutine(PursueFromFront());
            yield return WalkSupported(actor.transform.position+Vector3.forward*(woundedWalkSpeed*supportTravelSeconds));
            // Elide the long alley under a short fade, then show only the final steps.
            var fade=previous.chapter.blackout;var fadeColor=fade?fade.color:Color.clear;
            stagingFadeOriginal=fadeColor;stagingFade=true;
            for(float t=0;t<.15f&&!skip.Skipping;t+=Time.deltaTime){if(fade)fade.color=Color.Lerp(fadeColor,Color.black,t/.15f);yield return null;}
            if(fade)fade.color=Color.black;
            StopAlleyPursuers();
            actor.transform.SetPositionAndRotation(gateInsideStand.position+Vector3.right*1.7f,Quaternion.LookRotation(Vector3.left));
            alleyPlayer.transform.SetPositionAndRotation(actor.transform.position+actor.transform.right*.62f,actor.transform.rotation);
            alleyActiveShot=gatePushShot;Shot(gatePushShot);yield return null;
            for(float t=0;t<.15f&&!skip.Skipping;t+=Time.deltaTime){if(fade)fade.color=Color.Lerp(Color.black,fadeColor,t/.15f);yield return null;}
            if(fade)fade.color=fadeColor;
            stagingFade=false;
            yield return WalkSupported(gateInsideStand.position);
            State=Phase.GateSeparation;
            actor.reach=0;actor.rightContact=null;alleyPlayer.reach=0;alleyPlayer.leftContact=null;actor.holdUpperBody=alleyPlayer.holdUpperBody=false;
            alleyActiveShot=gatePushShot;Shot(gatePushShot);
            // Face-to-face contact before pushing; the player crosses while the gate is still open.
            actor.transform.SetPositionAndRotation(gateInsideStand.position,Quaternion.LookRotation(Vector3.left));
            alleyPlayer.transform.SetPositionAndRotation(gateInsideStand.position+Vector3.left*.65f,Quaternion.LookRotation(Vector3.right));
            actor.rightContact=alleyPlayer.animator.GetBoneTransform(HumanBodyBones.Chest);actor.reach=1;
            var pushStart=alleyPlayer.transform.position;
            var upright=Quaternion.LookRotation(Vector3.right);
            var fallen=upright*Quaternion.Euler(-78,0,0);
            var landing=gatePlayerSafeStand.position+Vector3.up*.12f;
            for(float t=0;t<pushFallSeconds&&!SkipAction();t+=Time.deltaTime){
                float f=Mathf.Clamp01(t/pushFallSeconds);
                alleyPlayer.transform.position=Vector3.Lerp(pushStart,landing,1-(1-f)*(1-f))+Vector3.up*(Mathf.Sin(f*Mathf.PI)*.18f);
                alleyPlayer.transform.rotation=Quaternion.Slerp(upright,fallen,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.85f,f)));
                alleyPlayer.walkSpeed=0;actor.reach=1-Mathf.Clamp01(f*3);yield return null;
            }
            alleyPlayer.transform.SetPositionAndRotation(landing,fallen);alleyPlayer.forwardLean=0;alleyPlayer.walkSpeed=0;PlayerPushedDown=true;actor.reach=0;actor.rightContact=null;
            WarpAlleyPlayer(gatePlayerSafeStand.position,upright);
            yield return WalkAlleyActor(actor,gateSwitchStand.position,1.35f);
            alleyActiveShot=gateSwitchShot;Shot(gateSwitchShot);
            actor.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(gateButton.position-actor.transform.position,Vector3.up));
            actor.rightContact=gateButton;
            for(float t=0;t<.45f&&!SkipAction();t+=Time.deltaTime){actor.reach=t/.45f;yield return null;}
            actor.reach=1;Audio.GameplayAudio.AlleyLatch(gateButton.position);
            for(float t=0;t<.25f&&!SkipAction();t+=Time.deltaTime)yield return null;
            yield return CloseAlleyGate();
            // Remain on the ground until the gate is shut; no walking out of its sweep.
            for(float t=0;t<1&&!SkipAction();t+=Time.deltaTime){alleyPlayer.transform.rotation=Quaternion.Slerp(fallen,upright,Mathf.SmoothStep(0,1,t));alleyPlayer.transform.position=Vector3.Lerp(landing,gatePlayerSafeStand.position,t);yield return null;}
            alleyPlayer.transform.SetPositionAndRotation(gatePlayerSafeStand.position,upright);
            actor.reach=0;actor.rightContact=null;
            yield return WalkAlleyActor(actor,gateInsideStand.position,1.15f);
            actor.transform.rotation=Quaternion.LookRotation(Vector3.left);actor.forwardLean=18;
            alleyActiveShot=gateFarewellShot;Shot(gateFarewellShot);
            if(mingiPistol)mingiPistol.SetActive(true);
            yield return Dialogue(gateLines,false,false);
            alleyFilm=false;alleyActiveShot=null;RestoreAlleyPlayer();
            player.View.transform.localRotation=Quaternion.identity;
            player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
            EndDialogueCamera();dialogueRoot.SetActive(false);subtitle.text="";
            State=Phase.RearEscapeComplete;SetObjective("뒷골목 탈출 · 민기가 철창을 잠갔습니다. 확보된 길로 이동하세요.");
            if(escapeMarker)escapeMarker.gameObject.SetActive(false);
            yield return Release();busy=false;onRearEscapeComplete?.Invoke();onGateSeparationComplete?.Invoke();
        }
        IEnumerator WalkSupported(Vector3 goal)
        {
            var actor=previous.chapter.mingiActor;
            while(Vector3.Distance(actor.transform.position,goal)>.05f&&!SkipAction()){
                var heading=Vector3.ProjectOnPlane(goal-actor.transform.position,Vector3.up);
                actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(heading),120*Time.deltaTime);
                actor.transform.position=Vector3.MoveTowards(actor.transform.position,goal,woundedWalkSpeed*Time.deltaTime);
                actor.walkSpeed=woundedWalkSpeed;alleyPlayer.walkSpeed=woundedWalkSpeed;
                alleyPlayer.transform.SetPositionAndRotation(actor.transform.position+actor.transform.right*.62f,actor.transform.rotation);
                WarpAlleyPlayer(alleyPlayer.transform.position,alleyPlayer.transform.rotation);yield return null;
            }
            actor.transform.position=goal;actor.walkSpeed=0;alleyPlayer.walkSpeed=0;
            alleyPlayer.transform.SetPositionAndRotation(goal+actor.transform.right*.62f,actor.transform.rotation);
        }
        IEnumerator AdvanceAlleyPursuer(AftermathActor guard,int index)
        {
            yield return WalkAlleyActor(guard,injuryPoint.position+Vector3.back*index,.9f);
            yield return WalkAlleyActor(guard,woundedRoute[0].position+Vector3.back*.35f*index,.9f);
            yield return WalkAlleyActor(guard,new Vector3(1+index,injuryPoint.position.y,27-.35f*index),.9f);
            guard.walkSpeed=0;
        }
        IEnumerator PursueFromFront()
        {
            yield return RunPursuers();
            for(int i=0;i<pursuitGuards.Length;i++)alleyPursuitLegs.Add(StartCoroutine(AdvanceAlleyPursuer(pursuitGuards[i],i)));
        }
        void StopAlleyPursuers()
        {
            if(alleyPursuitRoutine!=null){StopCoroutine(alleyPursuitRoutine);alleyPursuitRoutine=null;}
            if(pursuitRoutine!=null){StopCoroutine(pursuitRoutine);pursuitRoutine=null;}
            foreach(var routine in alleyPursuitLegs)if(routine!=null)StopCoroutine(routine);
            alleyPursuitLegs.Clear();
            foreach(var guard in pursuitGuards)if(guard){guard.walkSpeed=0;guard.gameObject.SetActive(false);}
        }
        IEnumerator WalkAlleyActor(AftermathActor actor,Vector3 goal,float speed)
        {
            while(Vector3.ProjectOnPlane(actor.transform.position-goal,Vector3.up).sqrMagnitude>.04f*.04f&&!SkipAction()){
                actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(Vector3.ProjectOnPlane(goal-actor.transform.position,Vector3.up)),180*Time.deltaTime);
                actor.transform.position=Vector3.MoveTowards(actor.transform.position,goal,speed*Time.deltaTime);actor.walkSpeed=speed;yield return null;
            }
            actor.transform.position=goal;actor.walkSpeed=0;
        }
        IEnumerator CloseAlleyGate()
        {
            var open=alleyGate.localRotation;gateMotor=Audio.GameplayAudio.AlleyGateMotor(gateButton.position);
            alleyActiveShot=gatePushShot;Shot(gatePushShot);
            for(float t=0;t<gateClosingSeconds&&!SkipAction();t+=Time.deltaTime){alleyGate.localRotation=Quaternion.Slerp(open,Quaternion.identity,Mathf.SmoothStep(0,1,t/gateClosingSeconds));yield return null;}
            alleyGate.localRotation=Quaternion.identity;Physics.SyncTransforms();AlleyGateLocked=true;
            gateMotor.Stop();Audio.GameplayAudio.AlleyLatch(gateButton.position);
        }
        void RestoreAlleyPlayer(){
            foreach(var pair in alleyHiddenPlayer)if(pair.Key)pair.Key.enabled=pair.Value;alleyHiddenPlayer.Clear();
            foreach(var pair in alleyHiddenCanvas)if(pair.Key)pair.Key.enabled=pair.Value;alleyHiddenCanvas.Clear();
            if(alleyPlayer){alleyPlayer.walkSpeed=0;alleyPlayer.reach=0;alleyPlayer.holdUpperBody=false;alleyPlayer.gameObject.SetActive(false);}
        }
        void StopAlleySequence(){
            StopAlleyPursuers();
            gateMotor.Stop();RestoreAlleyPlayer();alleyFilm=false;alleyActiveShot=null;if(injuryTracer)injuryTracer.gameObject.SetActive(false);
            if(previous&&previous.chapter&&previous.chapter.mingiActor){var actor=previous.chapter.mingiActor;actor.seated=0;actor.forwardLean=0;actor.leftContact=null;actor.rightContact=null;actor.holdUpperBody=false;}
        }
    }
}
