using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using DeliveryService.Woong.Ch4;
using DeliveryService.Yun.Audio;
namespace DeliveryService.Mok {
public sealed partial class PlayerHelicopterController {
 public bool DoorGunnerMode;
 public GameObject doorGunPrefab;

 [Header("옆문 M2")]
 public Transform doorStation;
 public float doorShotInterval=.18f, doorShotDamage=65f;
 Transform doorGun,doorPivot; Light doorFlash;
 float doorYaw,doorPitch=8,routeYaw,doorRecoil,doorBank;
 public Transform[] doorFlybyRoute;
 public float doorFlybyDuration=42;
 public Vector3 DoorFlybyStart => doorFlybyRoute!=null&&doorFlybyRoute.Length>0&&doorFlybyRoute[0]?doorFlybyRoute[0].position:Vector3.zero;
 public Quaternion DoorFlybyStartRotation => doorFlybyRoute!=null&&doorFlybyRoute.Length>0&&doorFlybyRoute[0]?doorFlybyRoute[0].rotation:Quaternion.identity;
 public bool GroundSweepActive => groundSweep;
 Vector3 FlybyPosition(float age){if(doorFlybyRoute==null||doorFlybyRoute.Length<2)return groundCenter+new Vector3(58,24,70-age*9);float u=Mathf.Clamp01(age/doorFlybyDuration)*(doorFlybyRoute.Length-1);int i=Mathf.Min(Mathf.FloorToInt(u),doorFlybyRoute.Length-2);float t=u-i;Vector3 a=doorFlybyRoute[Mathf.Max(0,i-1)].position,b=doorFlybyRoute[i].position,c=doorFlybyRoute[i+1].position,d=doorFlybyRoute[Mathf.Min(doorFlybyRoute.Length-1,i+2)].position;return .5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);}

 bool groundSweep;Vector3 groundCenter;float sweepAngle,sweepClock;
 public void BeginGroundSweep(Vector3 center){groundSweep=true;groundCenter=center;sweepAngle=currentYaw;sweepClock=0;doorYaw=0;doorPitch=28;}
 public void EndGroundSweep(){groundSweep=false;}
 void NotifyDoorMissile(string pattern){var hud=Object.FindFirstObjectByType<DeliveryService.Woong.Helicopter.HelicopterHudUI>();if(!hud)return;string line=pattern.Contains("부채")?"넓게 퍼져 온다! F로 플레어를 쏘거나 기총으로 막아!":pattern.Contains("급강하")?"위에서 내려온다! 미사일을 봐!":pattern.Contains("포위")?"양쪽에서 온다! 플레어 준비해!":"미사일 온다! F로 플레어를 쏴!";hud.ShowCombatRadio(line,4f);}
 void EnsureDoorGun(){
  if(doorGun||!helicopterCamera)return;
  if(!doorStation)doorStation=transform.Find("Door gun station");
  if(!doorStation)return;
  doorPivot=doorStation.Find("Traverse pivot");
  doorGun=doorPivot.Find("M2 recoil assembly");
  leftMuzzle=doorGun.Find("Door gun muzzle");
  doorFlash=doorGun.GetComponentInChildren<Light>(true);
 }
 readonly RaycastHit[] doorAimHits=new RaycastHit[64];
 Vector3 DoorAimPoint(out bool hitTarget){hitTarget=false;var ray=helicopterCamera.ViewportPointToRay(new Vector3(.5f,.5f,0));int count=Physics.RaycastNonAlloc(ray,doorAimHits,600,~0,QueryTriggerInteraction.Ignore);float nearest=600;Vector3 point=ray.GetPoint(600);for(int i=0;i<count;i++){var hit=doorAimHits[i];var projectile=hit.collider.GetComponentInParent<HelicopterCombatProjectile>();if((projectile&&projectile.fromPlayer)||hit.collider.GetComponentInParent<PlayerHelicopterController>()==this||hit.distance>=nearest)continue;nearest=hit.distance;point=hit.point;hitTarget=hit.collider.GetComponentInParent<EnemyHelicopterAI>()||hit.collider.GetComponentInParent<DeliveryService.Yun.HelicopterGroundTarget>();}return point;}
 void DoorShot(){doorRecoil=1;if(doorFlash){doorFlash.enabled=true;doorFlash.intensity=3.5f;}GameplayAudio.HelicopterM2Shot(gameObject);}
 void UpdateDoorGunner(){
  EnsureDoorGun();CurrentRpm=1;float previousRouteYaw=currentYaw;
  var delta=Mouse.current!=null?Mouse.current.delta.ReadValue():Vector2.zero;
  if(Cursor.lockState==CursorLockMode.Locked){doorYaw=Mathf.Clamp(doorYaw+delta.x*mouseLookSensitivity*Ch4Input.SettingsMouseSensitivity(),-48,48);doorPitch=Mathf.Clamp(doorPitch-delta.y*mouseLookSensitivity*Ch4Input.SettingsMouseSensitivity(),-28,58);}
  if(groundSweep){
   sweepClock+=Time.deltaTime;var desired=FlybyPosition(sweepClock);var tangent=FlybyPosition(Mathf.Min(doorFlybyDuration,sweepClock+.4f))-FlybyPosition(Mathf.Max(0,sweepClock-.2f));if(tangent.sqrMagnitude>.01f)sweepAngle=Mathf.Atan2(tangent.x,tangent.z)*Mathf.Rad2Deg;currentVelocity=Vector3.Lerp(currentVelocity,Vector3.ClampMagnitude((desired-transform.position)*2.5f,25),Time.deltaTime*3);currentYaw=Mathf.MoveTowardsAngle(currentYaw,sweepAngle,Time.deltaTime*25);
  }else if(enemyHelicopter&&enemyHelicopter.gameObject.activeInHierarchy&&!enemyHelicopter.IsDead){
   var travel=enemyHelicopter.CurrentVelocity;if(travel.sqrMagnitude>25)routeYaw=Mathf.MoveTowardsAngle(routeYaw,Mathf.Atan2(travel.x,travel.z)*Mathf.Rad2Deg,12*Time.deltaTime);
   var route=Quaternion.Euler(0,routeYaw,0);
   // Broadside formation keeps the fight outside the open door, with the city below.
   float distance=68+Mathf.Sin(Time.time*.14f)*7;
   Vector3 desired=enemyHelicopter.transform.position-route*Vector3.right*distance-route*Vector3.forward*8+Vector3.up*14;
   desired.y=Mathf.Clamp(desired.y,minAltitude+25,maxAltitude-5);
   Vector3 error=desired-transform.position;Vector3 velocity=Vector3.ClampMagnitude(error*.75f,50);
   currentVelocity=Vector3.Lerp(currentVelocity,velocity,1-Mathf.Exp(-2*Time.deltaTime));
   var bearing=enemyHelicopter.transform.position-transform.position;float broadsideYaw=Mathf.Atan2(bearing.x,bearing.z)*Mathf.Rad2Deg-90;currentYaw=Mathf.LerpAngle(currentYaw,broadsideYaw,1-Mathf.Exp(-2.2f*Time.deltaTime));
  }else currentVelocity=Vector3.Lerp(currentVelocity,Vector3.zero,Time.deltaTime*2);
  float turnRate=Mathf.DeltaAngle(previousRouteYaw,currentYaw)/Mathf.Max(.001f,Time.deltaTime);
  doorBank=Mathf.Lerp(doorBank,Mathf.Clamp(-turnRate*.22f-Vector3.Dot(currentVelocity,transform.right)*.12f,-6,6),Time.deltaTime*2);
  UpdateSpringVisualTilt(0,doorBank,0,Time.deltaTime);
 }
 public void EnterDoorFormation(){if(!DoorGunnerMode||!enemyHelicopter)return;Vector3 pos=enemyHelicopter.transform.position-enemyHelicopter.transform.right*68-enemyHelicopter.transform.forward*8+Vector3.up*14;transform.position=pos;if(rb)rb.position=pos;currentYaw=enemyHelicopter.transform.eulerAngles.y;routeYaw=currentYaw;doorYaw=-7;doorPitch=10;currentVelocity=Vector3.zero;UpdateDoorCamera();}
 void UpdateDoorCamera(){
  EnsureDoorGun();if(!doorStation||!doorGun)return;
  helicopterCamera.nearClipPlane=.04f;
  doorStation.localRotation=Quaternion.Euler(0,90,doorBank*.5f);
  doorRecoil=Mathf.MoveTowards(doorRecoil,0,Time.deltaTime*6.5f);
  float tremor=(Mathf.Sin(Time.time*37)+.3f*Mathf.Sin(Time.time*53))*.0025f;
  var head=doorStation.TransformPoint(new Vector3(0,.62f,-.25f));
  helicopterCamera.transform.SetPositionAndRotation(head+doorStation.up*(tremor+Mathf.Sin(Time.time*2.2f)*.004f)+doorStation.right*Mathf.Sin(Time.time*1.3f)*.003f,
   doorStation.rotation*Quaternion.Euler(doorPitch-doorRecoil*.7f,doorYaw,Mathf.Sin(Time.time*.9f)*.4f+doorBank*.15f));
  float blast=Mathf.Clamp01(cameraShakePower);float phase=Time.time*47;
  helicopterCamera.transform.position+=doorStation.TransformDirection(new Vector3(Mathf.Sin(phase)*.065f,Mathf.Sin(phase*1.37f)*.085f,0))*blast;
  helicopterCamera.transform.rotation*=Quaternion.Euler(Mathf.Sin(phase*1.1f)*1.25f*blast,Mathf.Cos(phase*.83f)*.65f*blast,Mathf.Sin(phase*.7f)*.8f*blast);
  // Gun traverses around a fixed pintle; the camera stays at the gunner's head.
  Vector3 aim=DoorAimPoint(out _);
  doorPivot.rotation=Quaternion.LookRotation(aim-doorPivot.position,doorStation.up);
  doorGun.localPosition=new Vector3(0,0,-.3f-doorRecoil*.045f);
  for(int i=0;i<2;i++)doorPivot.rotation=Quaternion.FromToRotation(leftMuzzle.forward,(aim-leftMuzzle.position).normalized)*doorPivot.rotation;
  if(doorFlash)doorFlash.intensity=Mathf.MoveTowards(doorFlash.intensity,0,Time.deltaTime*65);
  helicopterCamera.fieldOfView=Mathf.Lerp(helicopterCamera.fieldOfView,isHoldingRightClickLock?59:(groundSweep?65:72),Time.deltaTime*8);
 }

}
}
namespace DeliveryService.Woong.Helicopter {
public sealed partial class HelicopterMissionDirector {
 SoundHandle gunnerMusic=SoundHandle.Invalid;
 IEnumerator RunDoorGunnerTutorial(){
  gunnerMusic=GameplayAudio.StartHelicopterMusic();
  var targets=FindObjectsByType<DeliveryService.Yun.HelicopterGroundTarget>(FindObjectsSortMode.None);
  if(targets.Length>0){
   Vector3 center=Vector3.zero;int centerCount=0;foreach(var target in targets)if(target.required){center+=target.transform.position;centerCount++;}center/=Mathf.Max(1,centerCount);
   playerHeli.BeginGroundSweep(center);
   hud.SetObjective("박진웅 추격", "회담장 저공 통과 · [좌클릭] M2 사격\n[우클릭] 미사일 락온 · [F] 플레어");
   float elapsed=0;while(elapsed<playerHeli.doorFlybyDuration){
    if(playerHeli.IsDestroyed){playerHeli.ControlsLocked=true;yield return hud.FadeOut(.4f);playerHeli.ResetForBossFight(playerHeli.DoorFlybyStart,playerHeli.DoorFlybyStartRotation);playerHeli.BeginGroundSweep(center);elapsed=0;playerHeli.ControlsLocked=false;yield return hud.FadeIn(.4f);}
    if(Time.timeScale>0&&!Ch4SharedAssets.IsBlockingOverlayOpen())elapsed+=Time.deltaTime;
    yield return null;
   }
   playerHeli.EndGroundSweep();
  }else{
   hud.SetObjective("헬기 기총 사격", "실장이 자동 조종합니다. [좌클릭] 기총 · 적 미사일 요격\n[우클릭] 미사일 락온 · [F] 플레어");
   yield return new WaitForSeconds(10);
  }
 }

 IEnumerator PlayDoorPursuit(){
  // A stationary sky camera watches the fleeing boss, then the pursuing ally cross the frame.
  // Keep the authored city/ocean anchors intact. Both helicopters travel toward the real city.
  Vector3 city=enemyHeli.phase1Center?enemyHeli.phase1Center.position:Vector3.zero;
  Vector3 departure=playerHeli.transform.position;
  Vector3 path=Vector3.ProjectOnPlane(city-departure,Vector3.up).normalized;Quaternion heading=Quaternion.LookRotation(path);
  Vector3 center=Vector3.Lerp(departure,city,.45f);center.y=95;
  enemyHeli.gameObject.SetActive(true);enemyHeli.PrepareForAirborneArrival(center-path*160,heading);SetupEnemyRotorAudio();
  ActivateBossIntroCamera(center);cutsceneCamera.transform.SetPositionAndRotation(center+Vector3.right*9+Vector3.up*3,Quaternion.LookRotation(path));cutsceneCamera.fieldOfView=65;
  Vector3 cameraPosition=cutsceneCamera.transform.position;
  hud.SetObjective("박진웅 추격", "");
  var line=StartCoroutine(hud.PlayDialogueSequence(new[]{new Ch4DialogueLine("실장 [무전]","꽉 잡아! 바로 뒤까지 붙는다!","",4.8f)},keepLetterboxAfter:false));
  playerHeli.enabled=false;var body=playerHeli.GetComponent<Rigidbody>();bool wasKinematic=body.isKinematic;body.isKinematic=true;
  if(playerRotorAudio){playerRotorAudio.spatialBlend=1;playerRotorAudio.minDistance=15;playerRotorAudio.maxDistance=250;playerRotorAudio.dopplerLevel=1.2f;}
  float age=0;while(age<5.4f){if(Time.timeScale<=0){yield return null;continue;}age+=Time.deltaTime;if(playerHeli.mainRotor)playerHeli.mainRotor.Rotate(playerHeli.transform.up,1350*Time.deltaTime,Space.World);if(playerHeli.tailRotor)playerHeli.tailRotor.Rotate(playerHeli.transform.right,2000*Time.deltaTime,Space.World);enemyHeli.transform.position=center+path*((age-1.65f)*95);playerHeli.transform.SetPositionAndRotation(center+path*((age-3.05f)*95)+Vector3.up*2,heading*Quaternion.Euler(0,0,Mathf.Sin(age*3)*2));float shake=Mathf.Exp(-Mathf.Abs(age-1.65f)*9)+Mathf.Exp(-Mathf.Abs(age-3.05f)*9);cutsceneCamera.transform.SetPositionAndRotation(cameraPosition+Random.insideUnitSphere*shake*.22f,Quaternion.LookRotation(path)*Quaternion.Euler(Mathf.Sin(age*48)*shake*1.1f,Mathf.Sin(age*31)*shake*.7f,Mathf.Sin(age*39)*shake*1.8f));yield return null;}
  // Reposition outside the fixed shot; the next cut is directly back into the gunner seat.
  Vector3 combat=city-path*70;combat.y=enemyHeli.targetCruiseAltitude;
  enemyHeli.PrepareForAirborneArrival(combat,heading);body.isKinematic=wasKinematic;playerHeli.enabled=true;if(playerRotorAudio)playerRotorAudio.spatialBlend=0;
  yield return line;
 }
 bool scoreHandedToEnding;
 void CarryScoreIntoEnding(){if(scoreHandedToEnding)return;scoreHandedToEnding=true;GameplayAudio.CarryHelicopterScore(gunnerMusic);}
 void OnDisable(){if(!scoreHandedToEnding)gunnerMusic.Stop();}
}
}

namespace DeliveryService.Woong.Helicopter {
public sealed partial class HelicopterHudUI {
 float nextCombatRadio;Coroutine combatRadio;
 public void ShowCombatRadio(string text,float seconds=4,bool important=false){if(IsCutscenePlaying||!isActiveAndEnabled||(!important&&Time.time<nextCombatRadio))return;nextCombatRadio=Time.time+seconds+4;if(combatRadio!=null)StopCoroutine(combatRadio);combatRadio=StartCoroutine(CombatRadio(text,seconds));}
 IEnumerator CombatRadio(string text,float seconds){subtitleRoot.SetActive(true);controlsHintRoot.SetActive(false);speakerText.gameObject.SetActive(false);bodyText.supportRichText=true;bodyText.color=Color.white;DeliveryService.Mok.StorySpeakerColors.ApplySize(bodyText);bodyText.text=DeliveryService.Mok.StorySpeakerColors.Format("실장: "+text);for(float age=0;age<seconds;age+=Time.deltaTime){if(IsCutscenePlaying){combatRadio=null;yield break;}yield return null;}subtitleRoot.SetActive(false);combatRadio=null;}
}
}
