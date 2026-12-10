using System.Collections;
using DeliveryService.Mok;
using DeliveryService.Yun.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace DeliveryService.Yun {
[DefaultExecutionOrder(21000)] public sealed class GameEndingCinematic:MonoBehaviour {
 public Camera view; public GameObject coast,cemetery,city,playerBody,playerGun,parkGun;
 public Transform playerGrip;public SkinnedMeshRenderer parkSkin;public Mesh parkMasked;public AftermathActor park,walker; public Transform helicopter,rotor,parkGrip;
 public Transform[] graveExitPoints;
 public RectTransform creditRoll; public float creditRollHeight;
 public RawImage castImage;public Text castCaption;public Texture2D[] castPictures;public string[] castLabels;
 public GameObject epilogue;public AftermathActor reopeningPlayer;public Transform reopeningShot,shutterLeft,shutterRight;public Transform[] reopeningSlats;
 public Transform landingStart,landingEnd,wideShot,approachShot,confrontShot,graveShot,rearShot,pizzaShot,cityShot;
 public Image blackout;public Text subtitle,credits,returnHint;public RawImage logo;public Light flash;public ParticleSystem smoke;
 [Header("격추 · 충돌 · 생존 연출")]
 public GameObject impactExplosion;public Light[] fireLights;public float[] fireLightLevels;public Material daylightSky,eveningSky;public Light endingSun;
 public void SetCoastalEvening(bool evening){if(!eveningSky)return;RenderSettings.skybox=evening?eveningSky:daylightSky;RenderSettings.reflectionIntensity=evening?.20f:1;RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;RenderSettings.ambientSkyColor=evening?new Color(.13f,.16f,.23f):new Color(.48f,.57f,.65f);RenderSettings.ambientEquatorColor=evening?new Color(.10f,.105f,.14f):new Color(.32f,.39f,.44f);RenderSettings.ambientGroundColor=evening?new Color(.055f,.05f,.065f):new Color(.15f,.16f,.17f);RenderSettings.fogColor=evening?new Color(.16f,.18f,.24f):new Color(.60f,.70f,.75f);if(endingSun){endingSun.intensity=evening?.20f:1.2f;endingSun.color=evening?new Color(.60f,.68f,.9f):new Color(1,.84f,.64f);endingSun.transform.rotation=Quaternion.Euler(evening?7:24,-35,0);}}
 public GameObject engineFire,wreckFire;public ParticleSystem impactDust,impactFragments;public Light impactFlash;public Transform parkExit,parkWoundContact;
 public float descentSeconds=4.2f,impactSlideSeconds=1.6f,escapeSeconds=4.5f;
 public Transform arrivalHelicopter,arrivalRotor,arrivalSeat,arrivalGround,crawlLeft,crawlRight;public GameObject arrivalCabin;
 [System.Serializable] public class WreckPiece { public Transform part;public Vector3 origin,destination;public Quaternion rotation;public float arc; }
 public GameObject brokenHelicopter;public WreckPiece[] wreckPieces;public Renderer[] intactRenderers;
 void BreakHelicopter(Vector3 offset){if(!brokenHelicopter)return;foreach(var r in intactRenderers)if(r)r.enabled=false;brokenHelicopter.SetActive(true);foreach(var p in wreckPieces)p.part.SetPositionAndRotation(p.origin+offset,Quaternion.identity);}
 void MoveWreck(float f,Vector3 offset){if(!brokenHelicopter)return;float ease=1-Mathf.Pow(1-f,2);foreach(var p in wreckPieces){var pos=Vector3.Lerp(p.origin+offset,p.destination,ease)+Vector3.up*(Mathf.Sin(f*Mathf.PI)*p.arc);p.part.SetPositionAndRotation(pos,Quaternion.Slerp(Quaternion.identity,p.rotation,ease));}}
 void PrepareSurvivor(){park.transform.SetPositionAndRotation(parkExit.position+Vector3.down*.64f,Quaternion.Euler(0,180,0));park.seated=0;park.forwardLean=0;park.reach=0;park.walkSpeed=0;park.lookWeight=0;park.gameObject.SetActive(true);crawling=true;var origin=parkExit.position;crawlLeft.position=origin+park.transform.forward*.65f-park.transform.right*.3f+Vector3.up*.09f;crawlRight.position=origin+park.transform.forward*.65f+park.transform.right*.3f+Vector3.up*.09f;}
 public Transform grabHand,grabForearm,grabSleeve;public GameObject groundWreck;
 [TextArea] public string accusation="플레이어: 우리한테 왜 그랬어!!!";
 [TextArea] public string rejectionLine="플레이어: 개소리 집어치워";
 [TextArea] public string lastPlea="박진웅: ㅈ..잠깐! 살려줘!";
 [TextArea] public string revengeLine="플레이어: 이건 민기의 복수다...";
 bool grabbing;float grabWeight;bool crawling;float crawlPhase,arrivalRpm;AudioSource arrivalAudio;
 void PoseGrab(){if(!grabHand)return;grabHand.gameObject.SetActive(grabbing);grabForearm.gameObject.SetActive(grabbing);grabSleeve.gameObject.SetActive(grabbing);if(!grabbing)return;
 var chest=park.animator.GetBoneTransform(HumanBodyBones.Chest);var head=park.animator.GetBoneTransform(HumanBodyBones.Head);var target=Vector3.Lerp(chest.position,head.position,.2f)+park.transform.forward*.13f+park.transform.right*.13f;
 grabHand.SetPositionAndRotation(Vector3.Lerp(view.transform.TransformPoint(new Vector3(-.25f,-.5f,.25f)),target,grabWeight),Quaternion.LookRotation(-park.transform.forward,Vector3.up)*Quaternion.Euler(0,0,-65));
 var wrist=grabHand.TransformPoint(new Vector3(.008f,-.022f,-.030f));var elbow=view.transform.TransformPoint(new Vector3(-.33f,-.38f,.12f));var middle=Vector3.Lerp(elbow,wrist,.45f);
 grabForearm.SetPositionAndRotation(middle,Quaternion.FromToRotation(Vector3.up,wrist-middle));grabForearm.localScale=new Vector3(1.5f,Vector3.Distance(middle,wrist),1.5f);
 grabSleeve.SetPositionAndRotation(elbow,Quaternion.FromToRotation(Vector3.up,middle-elbow));grabSleeve.localScale=new Vector3(2.3f,Vector3.Distance(elbow,middle)+.025f,2.3f);
 }
 [TextArea] public string[] parkLines={"박진웅: 하하..이런다고 니 친구가 살아돌아오진 않아","박진웅: 돈은 얼마든지 주고 조직에 한자리 내어주지 다시 돌아와라"};
 [TextArea] public string graveLine="플레이어: 거기선 평범하게 살아…";
 public const string DefaultCredits="프로그래밍\n이민기\n박진웅\n염윤태\n유승목\n\n기획\n염윤태\n유승목\n\n시네마틱\n유승목\n\n\n출연\n\n최형욱 / 영감죄수역\n\n김평오 / 박진웅오른팔역\n\n김정민 / 운동장의 주먹역\n\n이현우 / 야마자키파 간부역\n\n염윤태 / 간수장역\n\n박진웅 / 박진웅역\n\n이민기 / 이민기역\n\n박희연 / 실장역\n\n윤소연 / 야마자키파 보스역\n\n\n작중 희생된 이민기를 추모하며..\n플레이 해주셔서 감사합니다.";
 [TextArea(8,40)]public string creditText=DefaultCredits;
 public float creditsSeconds=58;public bool Finished{get;private set;}public bool Preview;public string Stage{get;private set;}
 SoundHandle birds=SoundHandle.Invalid,fireSound=SoundHandle.Invalid,steps=SoundHandle.Invalid;
 AudioSource rotorAudio; SoundHandle music=SoundHandle.Invalid,room=SoundHandle.Invalid;bool aiming,dead;float rotorSpeed=600;Coroutine routine;
 void Start(){
#if UNITY_EDITOR
 if(UnityEditor.SessionState.GetBool("Yun.Ending.Capture",false)||UnityEditor.SessionState.GetBool("Yun.Ending.LobbyTest",false))return;
#endif
 BeginFilm();}
 // Only called after the outgoing cinematic has fully faded to black. No preload holds memory during gameplay.
 public static bool LoadStorySceneAfterBlack(string scene){
  double started=Time.realtimeSinceStartupAsDouble;var priority=Application.backgroundLoadingPriority;
  bool accepted=DeliveryService.Woong.Ch4.Ch4AsyncSceneLoader.ActivatePreloadedOrLoad(scene,"다음 이야기","장면을 준비하고 있습니다",true,success=>{
   Debug.Log("[StoryTransition] "+scene+" success="+success+" seconds="+(Time.realtimeSinceStartupAsDouble-started).ToString("F3")+" priorityRestored="+(Application.backgroundLoadingPriority==priority));
  });
  if(!accepted)Debug.LogError("[StoryTransition] Unable to start transition to "+scene);
  return accepted;
 }
 public void BeginFilm(){GameplayAudio.FadeHelicopterScoreIntoCrash();routine=StartCoroutine(Film());}
 // Called by the actual boss victory branch before the coastal scene is loaded.
 public static IEnumerator PursueDisabledHelicopter(EnemyHelicopterAI enemy,PlayerHelicopterController player,MonoBehaviour hud){
  enemy.StopAllCoroutines();enemy.enabled=false;player.ControlsLocked=true;player.enabled=false;if(player.doorStation)player.doorStation.gameObject.SetActive(false);
  var body=player.GetComponent<Rigidbody>();if(body)body.isKinematic=true;
  hud.enabled=false;foreach(var canvas in hud.GetComponentsInChildren<Canvas>(true))if(canvas.name=="Helicopter_GameplayHUD")canvas.gameObject.SetActive(false);
  foreach(var r in hud.GetComponentsInChildren<RectTransform>(true))if(r.name=="TopLetterbox"||r.name=="BottomLetterbox")r.sizeDelta=new Vector2(0,80);
  var firePrefab=Resources.Load<GameObject>("EndingEngineFire");if(firePrefab){var fx=Instantiate(firePrefab,enemy.transform);fx.transform.localPosition=new Vector3(0,2,-1);fx.transform.localScale=Vector3.one*.7f;}
  if(!enemy.transform.Find("Engine smoke")){var smoke=HelicopterBattleEffects.Plume(enemy.transform,"Engine smoke",new Vector3(0,2,-1),true);var emission=smoke.emission;emission.rateOverTime=24;}if(enemy.phase2SmokeEffect)enemy.phase2SmokeEffect.SetActive(false);
  var start=enemy.transform.position;var rot=enemy.transform.rotation;var forward=Vector3.ProjectOnPlane(enemy.transform.forward,Vector3.up).normalized;var p0=player.transform.position;var c0=player.helicopterCamera.transform.position;var cr=player.helicopterCamera.transform.rotation;
  for(float t=0;t<4.8f;t+=Time.deltaTime){float f=t/4.8f;enemy.transform.SetPositionAndRotation(start+forward*(75*f)+Vector3.down*(7*f+19*f*f),rot*Quaternion.Euler(14*f,Mathf.Sin(t*1.1f)*6,Mathf.Sin(t*2.2f)*12+18*f));
   player.transform.position=Vector3.Lerp(p0,enemy.transform.position-forward*43+Vector3.up*9,Mathf.SmoothStep(0,1,f));player.transform.rotation=Quaternion.Slerp(player.transform.rotation,Quaternion.LookRotation(forward),Time.deltaTime*2);
   if(player.mainRotor)player.mainRotor.Rotate(player.transform.up,1350*Time.deltaTime,Space.World);if(player.tailRotor)player.tailRotor.Rotate(player.transform.right,2000*Time.deltaTime,Space.World);
   if(enemy.mainRotor)enemy.mainRotor.Rotate(enemy.transform.up,850*Time.deltaTime,Space.World);if(enemy.tailRotor)enemy.tailRotor.Rotate(enemy.transform.right,1400*Time.deltaTime,Space.World);
   var camera=player.helicopterCamera;var target=player.transform.position-forward*16+Vector3.up*6;camera.transform.SetPositionAndRotation(Vector3.Lerp(c0,target,Mathf.SmoothStep(0,1,Mathf.Min(1,f*2))),Quaternion.Slerp(cr,Quaternion.LookRotation(enemy.transform.position+Vector3.up*1-camera.transform.position),Mathf.SmoothStep(0,1,Mathf.Min(1,f*2))));
   if(Keyboard.current!=null&&Keyboard.current.spaceKey.wasPressedThisFrame)break;yield return null;
  }
 }
 void Update(){if(Keyboard.current==null)return;if(!Finished&&Keyboard.current.spaceKey.wasPressedThisFrame){StopAllCoroutines();routine=StartCoroutine(SkipToCredits());}if(Finished&&!Preview&&Keyboard.current.enterKey.wasPressedThisFrame)SceneManager.LoadScene("Lobby");}
 void LateUpdate(){
 if(coast.activeSelf&&fireLights!=null)for(int i=0;i<fireLights.Length;i++)if(fireLights[i])fireLights[i].intensity=fireLightLevels[i]*(1+Mathf.Sin(Time.time*7.2f+i*2.3f)*.12f+Mathf.Sin(Time.time*12.1f+i)*.07f);
 if(arrivalRotor&&arrivalRpm>0)arrivalRotor.Rotate(arrivalHelicopter.up,arrivalRpm*Time.deltaTime,Space.World);
 if(crawling){
  var a=park.animator;var spine=a.GetBoneTransform(HumanBodyBones.Spine);spine.rotation=Quaternion.AngleAxis(75,park.transform.right)*spine.rotation;
  foreach(var pair in new[]{(HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,0f),(HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,Mathf.PI)}){a.GetBoneTransform(pair.Item1).localRotation*=Quaternion.Euler(-65+Mathf.Sin(crawlPhase+pair.Item3)*6,0,0);a.GetBoneTransform(pair.Item2).localRotation*=Quaternion.Euler(150-Mathf.Sin(crawlPhase+pair.Item3)*6,0,0);}
  PlaceCrawlArm(HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,crawlLeft.position);PlaceCrawlArm(HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,crawlRight.position);
 }
 PoseGrab();
 if(rotorAudio){rotorAudio.volume=.2f*Mathf.Clamp01(rotorSpeed/600f);rotorAudio.pitch=Mathf.Lerp(.65f,1,Mathf.Clamp01(rotorSpeed/600f));}
 if(rotor)rotor.Rotate(helicopter.up,rotorSpeed*Time.deltaTime,Space.World);
 if(playerGun.activeSelf&&playerGrip){var g=HandgunGeometry.Get(playerGun.transform);playerGrip.localPosition=g.Grip;}
 if(!parkGun.activeSelf)return;
 var hand=park.animator.GetBoneTransform(HumanBodyBones.RightHand);
 if(!dead){var lu=park.animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);var ll=park.animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);var lh=park.animator.GetBoneTransform(HumanBodyBones.LeftHand);var ur=lu.localRotation;var lr=ll.localRotation;var hr=lh.localRotation;ArmedHandPose.Apply(park.animator,parkGun.transform,view.transform.position,aiming,false);lu.localRotation=ur;ll.localRotation=lr;lh.localRotation=hr;}
 else {parkGun.transform.rotation=hand.rotation;parkGun.transform.position=hand.position-parkGun.transform.TransformVector(HandgunGeometry.Get(parkGun.transform).Grip);}
 if(parkGrip){parkGrip.localPosition=HandgunGeometry.Get(parkGun.transform).Grip;var wrist=parkGrip.Find("Wrist join");if(wrist){var lower=park.animator.GetBoneTransform(HumanBodyBones.RightLowerArm);var start=Vector3.Lerp(lower.position,hand.position,.5f);var end=parkGrip.TransformPoint(new Vector3(.008f,-.025f,-.035f));wrist.SetPositionAndRotation(start,Quaternion.FromToRotation(Vector3.up,end-start));var scale=parkGrip.lossyScale;wrist.localScale=new Vector3(1.15f/Mathf.Abs(scale.x),Vector3.Distance(start,end)/Mathf.Abs(scale.y),1.15f/Mathf.Abs(scale.z));}}
 }
 void PlaceCrawlArm(HumanBodyBones uId,HumanBodyBones lId,HumanBodyBones hId,Vector3 end){var a=park.animator;var u=a.GetBoneTransform(uId);var l=a.GetBoneTransform(lId);var h=a.GetBoneTransform(hId);float x=Vector3.Distance(u.position,l.position),y=Vector3.Distance(l.position,h.position);var delta=end-u.position;float d=Mathf.Clamp(delta.magnitude,.05f,x+y-.003f);var dir=delta.normalized;float along=(x*x-y*y+d*d)/(2*d);var bend=Vector3.ProjectOnPlane(-park.transform.forward,dir).normalized;var elbow=u.position+dir*along+bend*Mathf.Sqrt(Mathf.Max(0,x*x-along*along));u.rotation=Quaternion.FromToRotation(l.position-u.position,elbow-u.position)*u.rotation;l.rotation=Quaternion.FromToRotation(h.position-l.position,end-l.position)*l.rotation;}

 IEnumerator Film(){
  if(epilogue)epilogue.SetActive(false);if(castImage)castImage.gameObject.SetActive(false);if(castCaption)castCaption.gameObject.SetActive(false);SetCoastalEvening(true);if(impactExplosion)impactExplosion.SetActive(false);Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;Stage="불시착";blackout.color=Color.black;coast.SetActive(true);park.gameObject.SetActive(false);cemetery.SetActive(false);city.SetActive(false);playerBody.SetActive(false);playerGun.SetActive(false);parkGun.SetActive(false);credits.gameObject.SetActive(false);logo.gameObject.SetActive(false);returnHint.gameObject.SetActive(false);Shot(wideShot);helicopter.SetPositionAndRotation(landingStart.position,landingStart.rotation);smoke.Play();rotorAudio=GameplayAudio.StartEndingRotor(helicopter.gameObject);
  yield return CrashAndEscape();yield return ConfrontSurvivor();
  SetCoastalEvening(false);Stage="민기의 묘";cemetery.SetActive(true);playerBody.SetActive(true);walker.walkSpeed=0;Shot(rearShot);yield return Fade(false,2);yield return Wait(3);yield return Line(graveLine,4);yield return Wait(2);
  music=GameplayAudio.EndingTrack(SoundId.EndingMusic);StartCoroutine(FadeSound(music,0,.6f,2,false));steps=GameplayAudio.EndingTrack(SoundId.EndingSteps);steps.SetVolume(.25f);walker.walkSpeed=1.15f;if(graveExitPoints!=null&&graveExitPoints.Length>0){foreach(var exit in graveExitPoints)while(Vector3.Distance(walker.transform.position,exit.position)>.05f){var direction=exit.position-walker.transform.position;walker.transform.rotation=Quaternion.Slerp(walker.transform.rotation,Quaternion.LookRotation(direction),Time.deltaTime*4);float alignment=Mathf.Clamp01(Vector3.Dot(walker.transform.forward,direction.normalized));walker.walkSpeed=Mathf.Lerp(.45f,1.15f,alignment);walker.animator.speed=walker.walkSpeed*.65f;walker.transform.position+=walker.transform.forward*(walker.walkSpeed*Time.deltaTime);yield return null;}}else for(float t=0;t<7;t+=Time.deltaTime){walker.transform.position+=Vector3.back*1.15f*Time.deltaTime;yield return null;}walker.walkSpeed=0;steps.Stop();playerBody.SetActive(false);yield return Move(pizzaShot,3);yield return Wait(4);StartCoroutine(FadeSound(birds,.3f,0,2,true));yield return Fade(true,2);yield return CreditSequence();
 }
 IEnumerator CrashAndEscape(){
  if(groundWreck)groundWreck.SetActive(false);if(brokenHelicopter)brokenHelicopter.SetActive(false);if(intactRenderers!=null)foreach(var r in intactRenderers)if(r)r.enabled=true;
  if(engineFire)engineFire.SetActive(true);if(wreckFire)wreckFire.SetActive(false);if(impactFlash)impactFlash.enabled=false;
  Stage="고정 시점 · 고속 추락";if(arrivalHelicopter)arrivalHelicopter.gameObject.SetActive(false);Shot(wideShot);
  var near=landingEnd.position+new Vector3(-9,43,32);var touch=landingEnd.position+new Vector3(-1,0,8);var rot=landingEnd.rotation;helicopter.SetPositionAndRotation(near,rot);yield return Fade(false,.35f);
  for(float t=0;t<descentSeconds;t+=Time.deltaTime){float f=Mathf.Clamp01(t/descentSeconds);float drop=.35f*f+.65f*f*f;helicopter.SetPositionAndRotation(Vector3.Lerp(near,touch,drop),rot*Quaternion.Euler(14*(1-f),Mathf.Sin(t*4)*6,Mathf.Sin(t*9)*12*(1-f)));rotorSpeed=Mathf.Lerp(480,100,f);yield return null;}
  if(impactExplosion){impactExplosion.transform.position=touch+Vector3.up;impactExplosion.SetActive(true);foreach(var ps in impactExplosion.GetComponentsInChildren<ParticleSystem>())ps.Play();}
  if(impactDust){impactDust.transform.position=touch;impactDust.Play();}if(impactFragments){impactFragments.transform.position=touch+Vector3.up;impactFragments.Play();}if(wreckFire)wreckFire.SetActive(true);GameplayAudio.EndingCrashImpact();fireSound=GameplayAudio.EndingTrack(SoundId.EndingFire);fireSound.SetVolume(.35f);
  BreakHelicopter(touch-landingEnd.position);if(groundWreck)groundWreck.SetActive(true);PrepareSurvivor();if(engineFire)engineFire.SetActive(false);if(wreckFire)wreckFire.SetActive(false);
  var vp=wideShot.position;var vr=wideShot.rotation;
  for(float t=0;t<impactSlideSeconds;t+=Time.deltaTime){float f=t/impactSlideSeconds;MoveWreck(f,touch-landingEnd.position);float ease=1-(1-f)*(1-f);helicopter.SetPositionAndRotation(Vector3.Lerp(touch,landingEnd.position,ease)+Vector3.up*(Mathf.Sin(f*Mathf.PI)*.32f),rot*Quaternion.Euler(Mathf.Sin(f*Mathf.PI*3)*3*(1-f),0,Mathf.Sin(f*Mathf.PI*4)*7*(1-f)));view.transform.SetPositionAndRotation(vp+new Vector3(Mathf.Sin(t*51),Mathf.Cos(t*43),0)*(.09f*(1-f)),vr*Quaternion.Euler(Mathf.Sin(t*49)*.7f*(1-f),0,Mathf.Cos(t*34)*.5f*(1-f)));if(impactFlash){impactFlash.enabled=t<.55f;impactFlash.intensity=Mathf.Lerp(28,0,Mathf.Clamp01(t/.55f));}rotorSpeed=Mathf.Lerp(80,0,ease);yield return null;}
  MoveWreck(1,Vector3.zero);helicopter.SetPositionAndRotation(landingEnd.position,landingEnd.rotation);rotorSpeed=0;if(impactFlash)impactFlash.enabled=false;Shot(wideShot);yield return Wait(1.7f);
  yield return PlayerLandingAndExit();
  Stage="불타는 잔해에서 발견한 박진웅";yield return Wait(.7f);
 }
 IEnumerator ConfrontSurvivor(){
  Stage="박진웅을 붙잡아 일으키기";var start=view.transform.position;var facing=view.transform.rotation;var low=parkExit.position+new Vector3(0,.95f,-1.4f);
  for(float t=0;t<2;t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/2);view.transform.position=Vector3.Lerp(start,low,f);view.transform.rotation=Quaternion.Slerp(facing,Quaternion.LookRotation(park.animator.GetBoneTransform(HumanBodyBones.Head).position-view.transform.position),f);yield return null;}
  grabbing=true;for(float t=0;t<.65f;t+=Time.deltaTime){grabWeight=Mathf.SmoothStep(0,1,t/.65f);yield return null;}grabWeight=1;yield return Wait(.2f);
  crawling=false;park.leftContact=null;park.rightContact=null;park.reach=0;var prone=park.transform.position;var upright=parkExit.position+Vector3.back*.3f;
  for(float t=0;t<1.35f;t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/1.35f);park.transform.position=Vector3.Lerp(prone,upright,f);park.forwardLean=Mathf.Lerp(75,12,f);park.seated=Mathf.Lerp(.8f,.04f,f);view.transform.position=Vector3.Lerp(low,new Vector3(low.x,1.65f,low.z),f);view.transform.LookAt(park.animator.GetBoneTransform(HumanBodyBones.Head).position-Vector3.up*.14f);yield return null;}
  park.lookWeight=1;var basePosition=park.transform.position;var cameraPosition=view.transform.position;subtitle.text=accusation;
  for(float t=0;t<2.8f;t+=Time.deltaTime){float kick=Mathf.Sin(Mathf.Min(1,t/.35f)*Mathf.PI)*.07f;park.transform.position=basePosition+Vector3.back*kick;view.transform.position=cameraPosition+view.transform.right*((Mathf.Sin(t*27)+.35f*Mathf.Sin(t*43))*(.004f+.011f*Mathf.Exp(-t*2))*Mathf.Clamp01((2.8f-t)/.35f));view.transform.LookAt(park.animator.GetBoneTransform(HumanBodyBones.Head).position-Vector3.up*.14f);yield return null;}subtitle.text="";park.transform.position=basePosition;view.transform.position=cameraPosition;
  foreach(var line in parkLines)yield return EmotionalLine(line,4.8f,.003f,.16f);
  yield return EmotionalLine(rejectionLine,2.2f,.011f,.55f);
  for(float t=0;t<.45f;t+=Time.deltaTime){grabWeight=1-Mathf.SmoothStep(0,1,t/.45f);yield return null;}grabbing=false;park.leftContact=parkWoundContact;park.reach=.8f;park.forwardLean=18;
  Stage="박진웅에게 총을 겨누기";playerGun.SetActive(true);var geometry=HandgunGeometry.Get(playerGun.transform);var initial=view.transform.TransformPoint(new Vector3(.23f,-.52f,.30f));
  for(float t=0;t<1.8f;t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/1.8f);var face=park.animator.GetBoneTransform(HumanBodyBones.Head).position;var hand=view.transform.TransformPoint(new Vector3(.18f,-.10f,.45f));var grip=Vector3.Lerp(initial,hand,f);playerGun.transform.rotation=Quaternion.LookRotation(face-grip);playerGun.transform.position=grip-playerGun.transform.TransformVector(geometry.Grip);yield return null;}
  yield return EmotionalLine(revengeLine,3,.0025f,.12f);yield return EmotionalLine(lastPlea,1.6f,.002f,.10f);
  // One frame/event: the shot and complete blackout occur together, before the grave transition.
  GameplayAudio.EndingTrack(SoundId.FarewellFinalShot);blackout.color=Color.black;music.Stop();StartCoroutine(FadeSound(fireSound,.35f,0,.5f,true));birds=GameplayAudio.EndingTrack(SoundId.EndingBirds);StartCoroutine(FadeSound(birds,0,.3f,1.5f,false));subtitle.text="";playerGun.SetActive(false);grabbing=false;crawling=false;coast.SetActive(false);if(rotorAudio)rotorAudio.Stop();room.Stop();yield return Wait(2.2f);
 }
 IEnumerator PlayerLandingAndExit(){
  Stage="플레이어 1인칭 · 헬기 착륙";yield return Fade(true,.35f);arrivalHelicopter.gameObject.SetActive(true);arrivalCabin.SetActive(true);arrivalHelicopter.SetPositionAndRotation(arrivalGround.position+new Vector3(0,10,-14),arrivalGround.rotation);arrivalRpm=950;arrivalAudio=GameplayAudio.StartEndingRotor(arrivalHelicopter.gameObject);view.cullingMask&=~(1<<28);view.transform.SetPositionAndRotation(arrivalSeat.position,arrivalSeat.rotation);yield return Fade(false,.45f);
  var air=arrivalHelicopter.position;for(float t=0;t<4;t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/4);arrivalHelicopter.position=Vector3.Lerp(air,arrivalGround.position,f);view.transform.SetPositionAndRotation(arrivalSeat.position+Vector3.up*(Mathf.Sin(t*44)*.012f),arrivalSeat.rotation);yield return null;}arrivalHelicopter.position=arrivalGround.position;
  for(float t=0;t<.55f;t+=Time.deltaTime){view.transform.position=arrivalSeat.position+Vector3.up*(-Mathf.Sin(t/.55f*Mathf.PI)*.08f);yield return null;}
  music=GameplayAudio.EndingTrack(SoundId.EndingLanding);StartCoroutine(FadeSound(music,0,.38f,1.5f,false));Stage="플레이어 1인칭 · 하차";var start=view.transform.position;var look=view.transform.rotation;var side=arrivalHelicopter.TransformPoint(new Vector3(3.1f,1.75f,3.0f));
  for(float t=0;t<1.3f;t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/1.3f);view.transform.SetPositionAndRotation(Vector3.Lerp(start,side,f),Quaternion.Slerp(look,Quaternion.LookRotation(arrivalHelicopter.right+arrivalHelicopter.forward*.5f-Vector3.up*.25f),f));yield return null;}
  view.cullingMask|=1<<28;arrivalCabin.SetActive(false);var ground=new Vector3(side.x,1.65f,side.z);for(float t=0;t<.7f;t+=Time.deltaTime){view.transform.position=Vector3.Lerp(side,ground,Mathf.SmoothStep(0,1,t/.7f));yield return null;}
  Stage="플레이어 1인칭 · 잔해 접근";var p0=view.transform.position;var r0=view.transform.rotation;var walkSound=GameplayAudio.EndingTrack(SoundId.EndingSteps);walkSound.SetVolume(.22f);
  for(float t=0;t<5;t+=Time.deltaTime){float f=t/5;var p=Vector3.Lerp(p0,approachShot.position,f);p.y+=Mathf.Sin(t*10)*.025f;view.transform.SetPositionAndRotation(p,Quaternion.Slerp(r0,approachShot.rotation,Mathf.SmoothStep(0,1,Mathf.Min(1,f*3))));arrivalRpm=Mathf.Lerp(950,120,f);arrivalAudio.volume=.2f*(1-f*.85f);yield return null;}Shot(approachShot);walkSound.Stop();arrivalRpm=0;arrivalAudio.Stop();
 }

 IEnumerator FadeSound(SoundHandle handle,float from,float to,float seconds,bool stop){handle.SetVolume(from);for(float t=0;t<seconds;t+=Time.deltaTime){handle.SetVolume(Mathf.Lerp(from,to,t/seconds));yield return null;}handle.SetVolume(to);if(stop)handle.Stop();}
 IEnumerator SkipToCredits(){birds.Stop();fireSound.Stop();steps.Stop();if(castImage)castImage.gameObject.SetActive(false);if(castCaption)castCaption.gameObject.SetActive(false);grabbing=false;crawling=false;view.cullingMask|=1<<28;if(arrivalAudio)arrivalAudio.Stop();arrivalRpm=0;subtitle.text="";flash.enabled=false;playerGun.SetActive(false);room.Stop();music.Stop();yield return Fade(true,.5f);yield return CreditSequence();}
 IEnumerator CreditSequence(){SetCoastalEvening(false);Stage="제작진 크레딧";coast.SetActive(false);cemetery.SetActive(false);city.SetActive(false);if(epilogue)epilogue.SetActive(false);blackout.color=Color.black;
  credits.gameObject.SetActive(false);if(castImage)castImage.gameObject.SetActive(false);if(castCaption)castCaption.gameObject.SetActive(false);
  if(!music.IsPlaying){music=GameplayAudio.EndingTrack(SoundId.EndingMusic);music.SetVolume(.6f);}
  if(creditRoll){Stage="제작진과 출연진 · 스크롤 크레딧";creditRoll.gameObject.SetActive(true);float start=-620,end=creditRollHeight+620;for(float t=0;t<creditsSeconds;t+=Time.deltaTime){creditRoll.anchoredPosition=new Vector2(0,Mathf.Lerp(start,end,t/creditsSeconds));yield return null;}creditRoll.gameObject.SetActive(false);}
  Stage="도시와 로고";city.SetActive(true);RenderSettings.fog=false;view.farClipPlane=1500;view.fieldOfView=58;Shot(cityShot);yield return Fade(false,2);yield return Wait(2);logo.gameObject.SetActive(true);for(float t=0;t<2;t+=Time.deltaTime){logo.color=new Color(1,1,1,t/2);yield return null;}logo.color=Color.white;yield return Wait(4);yield return Fade(true,1.5f);logo.gameObject.SetActive(false);city.SetActive(false);
 if(epilogue){Stage="다시 문을 여는 이얏호 피자";epilogue.SetActive(true);Shot(reopeningShot);reopeningPlayer.gameObject.SetActive(true);reopeningPlayer.walkSpeed=0;reopeningPlayer.leftContact=shutterLeft;reopeningPlayer.rightContact=shutterRight;reopeningPlayer.reach=1;reopeningPlayer.forwardLean=25;var starts=System.Array.ConvertAll(reopeningSlats,t=>t.position);var left=shutterLeft.position;var right=shutterRight.position;yield return Fade(false,1.5f);yield return Wait(.7f);var shutter=GameplayAudio.EndingTrack(SoundId.EndingShutter);for(float t=0;t<4.5f;t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/4.5f);for(int i=0;i<reopeningSlats.Length;i++)reopeningSlats[i].position=starts[i]+Vector3.up*Mathf.Min(2.7f*f,2.98f-(starts[i].y-epilogue.transform.position.y));shutterLeft.position=left+Vector3.up*(1.3f*f);shutterRight.position=right+Vector3.up*(1.3f*f);reopeningPlayer.forwardLean=25*(1-f);reopeningPlayer.reach=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((f-.65f)/.35f));yield return null;}shutter.Stop();yield return Wait(2);reopeningPlayer.walkSpeed=.8f;for(float t=0;t<1.8f;t+=Time.deltaTime){reopeningPlayer.transform.position+=reopeningPlayer.transform.forward*.65f*Time.deltaTime;yield return null;}reopeningPlayer.walkSpeed=0;}
 StartCoroutine(FadeSound(music,.6f,0,2,true));yield return Fade(true,2);Finished=true;Stage="완료";if(!Preview){PlayerPrefs.SetInt("Yun.GameEndingSeen",1);PlayerPrefs.Save();SceneManager.LoadScene("Lobby");}}
 IEnumerator Fade(bool black,float seconds){var from=blackout.color.a;for(float t=0;t<seconds;t+=Time.deltaTime){blackout.color=new Color(0,0,0,Mathf.Lerp(from,black?1:0,Mathf.SmoothStep(0,1,t/seconds)));yield return null;}blackout.color=black?Color.black:Color.clear;}
 IEnumerator Wait(float s){for(float t=0;t<s;t+=Time.deltaTime)yield return null;}
 IEnumerator EmotionalLine(string line,float seconds,float distance,float angle){
  var origin=view.transform.position;var rotation=view.transform.rotation;subtitle.text=line;
  for(float t=0;t<seconds;t+=Time.deltaTime){float envelope=Mathf.Clamp01(t/.12f)*Mathf.Clamp01((seconds-t)/.3f);float pulse=Mathf.Sin(t*23)+.35f*Mathf.Sin(t*37);float breath=Mathf.Sin(t*7);
   view.transform.SetPositionAndRotation(origin+rotation*new Vector3(pulse*distance,breath*distance*.45f,0)*envelope,rotation*Quaternion.Euler(breath*angle*.45f*envelope,pulse*angle*.3f*envelope,pulse*angle*envelope));
   if(t>.5f&&Keyboard.current!=null&&Keyboard.current.fKey.wasPressedThisFrame)break;yield return null;}
  view.transform.SetPositionAndRotation(origin,rotation);subtitle.text="";
 }
 IEnumerator Line(string line,float s){subtitle.text=line;for(float t=0;t<s;t+=Time.deltaTime){if(t>.5f&&Keyboard.current!=null&&Keyboard.current.fKey.wasPressedThisFrame)break;yield return null;}subtitle.text="";}
 void Shot(Transform p){view.transform.SetPositionAndRotation(p.position,p.rotation);}
 IEnumerator Move(Transform p,float seconds){var from=view.transform.position;var rot=view.transform.rotation;for(float t=0;t<seconds;t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/seconds);view.transform.SetPositionAndRotation(Vector3.Lerp(from,p.position,f),Quaternion.Slerp(rot,p.rotation,f));yield return null;}Shot(p);}
 void OnDisable(){birds.Stop();fireSound.Stop();steps.Stop();if(arrivalAudio)arrivalAudio.Stop();music.Stop();room.Stop();if(rotorAudio)rotorAudio.Stop();}
}
}
