using System.Collections;
using System.Linq;
using DeliveryService.Mok;
using DeliveryService.Yun.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace DeliveryService.Yun {
// Same siege manager: saved staging and mounted-weapon state, no independent mission owner.
public sealed partial class ChapterThreeSiege {
    [Header("Night siege / editable pacing")]
    public Material siegeNightSky;
    public GameObject siegeNightLights, gangArrivalRoot;
    public Transform[] gangCars, gangCarStarts, gangCarStops;
    public AftermathActor[] gangPassengers;
    public Transform[] gangSeats, gangExitStands, gangDoors;
    public Transform gangArrivalShot;
    public float gangDriveSeconds=3.8f, gangExitSeconds=1.8f;
    [Header("M2 mounted emplacement")]
    public Transform m2Base, m2Yaw, m2Pitch, m2Muzzle, m2Operator;
    public GameObject m2Hud, m2Crosshair;
    public Text m2Label;
    public Image m2HeatFill;
    public float m2UnlockSeconds=35, m2HeatPerShot=.032f, m2CoolingPerSecond=.14f, m2FireInterval=.095f;
    [TextArea] public string m2Warning="민기: 너무 많아! 가운데 중기관총을 잡아! 계속 쏘면 과열되니까 끊어서 쏴!";
    public bool M2Mounted {get;private set;}
    public float M2Heat=>m2Heat;
    public bool M2Overheated=>m2Overheated;
    SoundHandle convoyEngine=SoundHandle.Invalid;
    float m2Heat, m2NextShot;
    bool m2Overheated,m2Announced,m2OldMove,m2OldController,nightApplied;
    Vector3 m2ReturnPosition;
    WeaponKind m2ReturnWeapon;
    public void ApplySiegeNight(){
        if(nightApplied)return;nightApplied=true;
        foreach(var cycle in FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)){cycle.currentTime=21;cycle.enabled=false;if(cycle.skydomeRenderer)cycle.skydomeRenderer.enabled=false;}
        foreach(var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))if(renderer.name.IndexOf("Skydome",System.StringComparison.OrdinalIgnoreCase)>=0)renderer.enabled=false;
        if(siegeNightSky)RenderSettings.skybox=siegeNightSky;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.10f,.14f,.23f);RenderSettings.ambientEquatorColor=new Color(.07f,.09f,.14f);RenderSettings.ambientGroundColor=new Color(.035f,.04f,.06f);
        RenderSettings.fogColor=new Color(.035f,.05f,.085f);RenderSettings.fogDensity=.007f;
        foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))if(light.type==LightType.Directional){light.color=new Color(.45f,.59f,.85f);light.intensity=.23f;light.transform.rotation=Quaternion.Euler(24,-35,0);}
        if(siegeNightLights)siegeNightLights.SetActive(true);
        DynamicGI.UpdateEnvironment();
    }
    IEnumerator GangArrivalIntro(){
        if(!gangArrivalRoot||gangCars==null||gangCars.Length==0)yield break;
        HideCivilians();gangArrivalRoot.SetActive(true);BeginDialogueCamera();Shot(gangArrivalShot);subtitle.text="";
        for(int i=0;i<gangCars.Length;i++)gangCars[i].position=gangCarStarts[i].position;
        convoyEngine=GameplayAudio.SiegeConvoyEngine(gangCarStops[0].position);
        foreach(var actor in gangPassengers)actor.gameObject.SetActive(false);
        foreach(var door in gangDoors)if(door)door.localRotation=Quaternion.identity;
        for(float t=0;t<gangDriveSeconds&&!SkipAction();t+=Time.deltaTime){
            for(int i=0;i<gangCars.Length;i++)gangCars[i].position=Vector3.Lerp(gangCarStarts[i].position,gangCarStops[i].position,Mathf.SmoothStep(0,1,t/gangDriveSeconds));yield return null;
        }
        for(int i=0;i<gangCars.Length;i++)gangCars[i].position=gangCarStops[i].position;
        convoyEngine.Stop();convoyEngine=SoundHandle.Invalid;
        for(int i=0;i<gangPassengers.Length;i++){
            var actor=gangPassengers[i];actor.gameObject.SetActive(true);actor.transform.SetPositionAndRotation(gangSeats[i].position,gangExitStands[i].rotation);actor.walkSpeed=0;actor.reach=0;actor.seated=1;actor.forwardLean=20;
        }
        for(float t=0;t<gangExitSeconds&&!SkipAction();t+=Time.deltaTime){
            float a=Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.55f)/(gangExitSeconds-.55f)));
            for(int d=0;d<gangDoors.Length;d++)if(gangDoors[d])gangDoors[d].localRotation=Quaternion.Euler(0,(d%2==0?-65:65)*Mathf.SmoothStep(0,1,t/.55f),0);
            for(int i=0;i<gangPassengers.Length;i++){
                var actor=gangPassengers[i];actor.transform.position=Vector3.Lerp(gangSeats[i].position,gangExitStands[i].position,a);actor.seated=1-a;actor.forwardLean=20*(1-a);actor.walkSpeed=a>.55f?1.2f:0;
            }yield return null;
        }
        for(int i=0;i<gangPassengers.Length;i++){gangPassengers[i].transform.position=gangExitStands[i].position;gangPassengers[i].walkSpeed=0;gangPassengers[i].seated=0;gangPassengers[i].forwardLean=0;}
        for(float t=0;t<.7f&&!SkipAction();t+=Time.deltaTime)yield return null;
    }
    IEnumerator MingiCloseShutters(){
        var actor=previous.chapter.mingiActor;State=Phase.Shutter;
        if(switchWalkPath!=null&&switchWalkPath.Length>0){
            int nearest=Enumerable.Range(0,switchWalkPath.Length).OrderBy(i=>Vector3.Distance(actor.transform.position,switchWalkPath[i].position)).First();
            foreach(var waypoint in switchWalkPath.Skip(nearest)){
                while(Vector3.Distance(actor.transform.position,waypoint.position)>.08f&&!SkipAction()){
                    var d=Vector3.ProjectOnPlane(waypoint.position-actor.transform.position,Vector3.up);if(d.sqrMagnitude>.01f)actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(d),300*Time.deltaTime);
                    actor.walkSpeed=2.8f;actor.transform.position=Vector3.MoveTowards(actor.transform.position,waypoint.position,2.8f*Time.deltaTime);FrameSpeaker("민기:");yield return null;
                }
            }
        }
        actor.transform.SetPositionAndRotation(switchStand.position,switchStand.rotation);actor.walkSpeed=0;Shot(switchShot);actor.rightContact=shutterSwitch;
        for(float t=0;t<.45f&&!SkipAction();t+=Time.deltaTime){actor.reach=Mathf.SmoothStep(0,1,t/.45f);yield return null;}
        actor.reach=0;actor.rightContact=null;
        yield return CloseShutters();
        if(gangArrivalRoot)gangArrivalRoot.SetActive(false);
    }
    void TickHeavyDefense(){
        m2Heat=Mathf.Max(0,m2Heat-Time.deltaTime*(M2Mounted&&Mouse.current!=null&&Mouse.current.leftButton.isPressed&&!m2Overheated?0:m2CoolingPerSecond));
        if(m2Overheated&&m2Heat<=.3f)m2Overheated=false;
        if(!m2Announced&&Elapsed>=m2UnlockSeconds){m2Announced=true;tacticalWarning=m2Warning;warningUntil=Time.time+8;GameplayAudio.ShopDefenseWarning();}
        if(!m2Base)return;
        if(M2Mounted){
            if(player.IsDown||!player.CanAct){DismountM2();return;}
            if(Keyboard.current!=null&&Keyboard.current.fKey.wasPressedThisFrame){DismountM2();return;}
            var view=player.View.transform;float yaw=view.eulerAngles.y;float pitch=Mathf.Clamp(Mathf.DeltaAngle(0,view.eulerAngles.x),-35,45);
            view.localRotation=Quaternion.Euler(pitch,0,0);player.GetComponentInChildren<CameraMove>()?.SyncViewFromTransform();
            m2Yaw.rotation=Quaternion.Euler(0,yaw,0);m2Pitch.localRotation=Quaternion.Euler(pitch,0,0);
            player.transform.position=new Vector3(m2Base.position.x,m2ReturnPosition.y,m2Base.position.z)-m2Yaw.forward*.65f;
            if(Mouse.current!=null&&Mouse.current.leftButton.isPressed)FireM2();
            prompt.text="F [M2에서 내리기]";
        }else if(Elapsed>=m2UnlockSeconds&&player.CanAct&&Vector3.Distance(player.transform.position,m2Base.position)<2.6f){
            prompt.text="F [M2 탑승] · 마우스로 조준";
            if(Keyboard.current!=null&&Keyboard.current.fKey.wasPressedThisFrame)MountM2();
        }else if(Elapsed<m2UnlockSeconds&&Vector3.Distance(player.transform.position,m2Base.position)<2.6f)prompt.text="민기가 급탄 준비 중 · 먼저 소총으로 정면을 막으세요";
        if(!M2Mounted&&player.CanAct&&Keyboard.current!=null){
            var weapon=player.GetComponent<PlayerWeapon>();
            if(Keyboard.current.digit1Key.wasPressedThisFrame){weapon.Equip(WeaponKind.M107);weapon.GrantMissionAmmo(90);}
            if(Keyboard.current.digit2Key.wasPressedThisFrame){weapon.Equip(WeaponKind.M249);weapon.GrantMissionAmmo(180);}
        }
    }
    public bool MountM2(){
        if(M2Mounted||State!=Phase.Defending||Elapsed<m2UnlockSeconds||!m2Base||!player.CanAct)return false;
        M2Mounted=true;m2ReturnPosition=player.transform.position;var weapon=player.GetComponent<PlayerWeapon>();m2ReturnWeapon=weapon.Equipped;weapon.Equip(WeaponKind.None);
        var movement=player.GetComponent<PlayerMove>();m2OldMove=movement.enabled;movement.enabled=false;
        var cc=player.GetComponent<CharacterController>();m2OldController=cc.enabled;cc.enabled=false;
        Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;return true;
    }
    public void DismountM2(){
        if(!M2Mounted)return;M2Mounted=false;
        if(player){player.transform.position=m2ReturnPosition;var cc=player.GetComponent<CharacterController>();if(cc)cc.enabled=m2OldController;var movement=player.GetComponent<PlayerMove>();if(movement)movement.enabled=m2OldMove;var weapon=player.GetComponent<PlayerWeapon>();if(weapon){weapon.Equip(m2ReturnWeapon);weapon.GrantMissionAmmo(90);}}
        if(m2Hud)m2Hud.SetActive(false);if(m2Crosshair)m2Crosshair.SetActive(false);
    }
    public bool FireM2(){
        if(!M2Mounted||State!=Phase.Defending||Time.timeScale<=0||m2Overheated||Time.time<m2NextShot)return false;
        m2NextShot=Time.time+Mathf.Max(.06f,m2FireInterval);m2Heat=Mathf.Min(1,m2Heat+m2HeatPerShot);if(m2Heat>=1)m2Overheated=true;
        var camera=player.View;var direction=camera.transform.forward;var end=camera.transform.position+direction*130;
        bool found=SiegeCoverActor.CastPlayerShot(camera.transform.position,direction,130,player.transform,out var hit);if(found)end=hit.point;
        var start=m2Muzzle.position;var delta=end-start;
        if(FirearmBallistics.Cast(start,delta.normalized,delta.magnitude,player.transform,out var obstruction)){hit=obstruction;end=hit.point;found=true;}
        if(found){var enemy=hit.collider.GetComponentInParent<CitizenCombat>();if(enemy)enemy.ReceiveBullet(player,direction,110);BulletImpactFeedback.Play(hit);}
        GameplayAudio.SiegeM2Shot(m2Pitch.gameObject);GunShotFeedback.Fire(m2Pitch,m2Pitch.InverseTransformPoint(start),camera);PrologueTracer.Spawn(start,end,new Color(1,.68f,.22f));return true;
    }
    void RefreshM2Hud(){
        if(m2Crosshair)m2Crosshair.SetActive(M2Mounted&&State==Phase.Defending);
        if(!m2Hud)return;m2Hud.SetActive(M2Mounted&&State==Phase.Defending);
        if(m2HeatFill){m2HeatFill.fillAmount=m2Heat;m2HeatFill.color=m2Overheated?new Color(1,.2f,.08f):Color.Lerp(new Color(.1f,.7f,.75f),new Color(1,.55f,.1f),m2Heat);}
        if(m2Label)m2Label.text=m2Overheated?"M2 · 과열! 냉각 중":"M2 · 무제한 탄띠 / 총열 온도";
    }
}}
