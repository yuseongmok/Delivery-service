using System.Collections;
using DeliveryService.Yun.Audio;
using DeliveryService.Woong.Ch4;
using UnityEngine;
using UnityEngine.InputSystem;
namespace DeliveryService.Yun {
// Scene handoff stays part of the existing cinematic owner; no second mission manager.
public sealed partial class ChapterThreeSiege {
 [Header("은신처 출발 · 회담장 도착")]
 public Transform safehouseDossierView, safehouseStandView, safehouseExitView, safehouseExitDoor;
 public GameObject safehouseTravelDossierPrefab;
 [TextArea] public string safehouseDepartureLine="실장: 박진웅은 거기 있을 거야. …돌아올 생각도 하고 가.";
 public static bool ChapterFourArrivalPending {get;private set;}
 static GameObject arrivalDossierPrefab;
 Quaternion departureDoorRest;bool departureDoorOpened;
 void CloseDepartureDoor(){if(departureDoorOpened&&safehouseExitDoor){safehouseExitDoor.localRotation=departureDoorRest;GameplayAudio.RearEscapeDoor(safehouseExitDoor.position);}departureDoorOpened=false;}
 static SoundHandle departureCity=SoundHandle.Invalid;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetChapterArrival(){ChapterFourArrivalPending=false;arrivalDossierPrefab=null;departureCity=SoundHandle.Invalid;}
 IEnumerator SafehouseDeparture(){
  if(!safehouseDossierView||!safehouseStandView||!safehouseExitView)yield break;
  yield return MoveFarewellView(farewellMovingShot.position,safehouseDossierView.position,safehouseDossierView.rotation,1.2f,false);
  yield return FarewellBeat(1.4f);
  yield return MoveFarewellView(farewellMovingShot.position,safehouseStandView.position,safehouseStandView.rotation,1.1f,false);
  yield return SafehouseLine(safehouseDepartureLine,3.8f);
  var steps=GameplayAudio.FarewellTrack(SoundId.FarewellParkFootstep);steps.SetVolume(.28f);
  yield return MoveFarewellView(farewellMovingShot.position,safehouseExitView.position,safehouseExitView.rotation,2.6f,false);steps.Stop();
  GameplayAudio.RearEscapeDoor(safehouseExitView.position);
  if(safehouseExitDoor){var rest=safehouseExitDoor.localRotation;departureDoorRest=rest;departureDoorOpened=true;for(float t=0;t<.5f&&!FarewellSkip();t+=Time.deltaTime){safehouseExitDoor.localRotation=rest*Quaternion.Euler(0,-25*Mathf.SmoothStep(0,1,t/.5f),0);yield return null;}}
  departureCity.Stop();departureCity=GameplayAudio.SafehouseSound(SoundId.CityNightAmbienceLoop);departureCity.SetVolume(.35f);
  if(farewellLoadNextScene&&!FarewellSkip()){arrivalDossierPrefab=safehouseTravelDossierPrefab;ChapterFourArrivalPending=true;}
 }
 public static IEnumerator PlayChapterFourArrival(Ch4PlayerMotor motor,Ch4CutscenePlayer film,Transform destination){
  ChapterFourArrivalPending=false;GameObject paper=null;var city=departureCity;departureCity=SoundHandle.Invalid;
  Canvas hud=null;foreach(var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))if(c.name=="Ch4_GameplayHUD")hud=c;bool hudEnabled=hud&&hud.enabled;if(hud)hud.enabled=false;
  motor.SetControlLocked(true);while(Ch4AsyncSceneLoader.IsLoading)yield return null;film.SetLetterbox(true,true);var view=motor.PlayerCamera;var pos=view.transform.position;var oldRotation=view.transform.rotation;
  var heading=destination?destination.position+Vector3.up*1.5f-pos:view.transform.forward;var rot=Quaternion.LookRotation(heading.normalized,Vector3.up);
  try{
   film.ActivateCutsceneCamera(view,pos,rot,52);
   if(arrivalDossierPrefab){paper=Object.Instantiate(arrivalDossierPrefab,film.cutsceneCamera.transform);paper.transform.localPosition=new Vector3(.06f,-.08f,.5f);paper.transform.localRotation=Quaternion.Euler(-78,0,0);paper.transform.localScale=Vector3.one;}
   if(!city.IsValid){city=GameplayAudio.SafehouseSound(SoundId.CityNightAmbienceLoop);city.SetVolume(.35f);}
   yield return film.FadeIn(1.2f);
   for(float t=0;t<3.8f;t+=Time.deltaTime){if(Time.timeScale>0&&Keyboard.current!=null&&Keyboard.current.spaceKey.wasPressedThisFrame)break;
    float lower=Mathf.SmoothStep(0,1,Mathf.Clamp01((t-1.1f)/1.5f));if(paper)paper.transform.localPosition=new Vector3(.06f,-.08f-.65f*lower,.5f);
    float glance=t>2.6f?Mathf.Sin((t-2.6f)/1.2f*Mathf.PI)*2.5f:0;film.MoveCutsceneCamera(pos,rot*Quaternion.Euler(0,glance,0),52);yield return null;
   }
   // Match the existing player camera exactly before releasing mouse control.
   for(float t=0;t<.6f;t+=Time.deltaTime){film.MoveCutsceneCamera(pos,Quaternion.Slerp(rot,oldRotation,Mathf.SmoothStep(0,1,t/.6f)),Mathf.Lerp(52,view.fieldOfView,t/.6f));city.SetVolume(.35f*(1-t/.6f));yield return null;}
  }finally{if(hud)hud.enabled=hudEnabled;if(paper)Object.Destroy(paper);arrivalDossierPrefab=null;city.Stop();film.RestorePlayerCamera();film.SetLetterbox(false);motor.SetControlLocked(false);}
 }
}}
