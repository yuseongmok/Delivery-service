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
    float m2HitAt=-100;
    public void ReportMountedHit(){m2HitAt=Time.time;}
    [Range(0,1)] public float suppressedEnemyAccuracy=.1f;
    public bool M2Suppressing=>M2Mounted&&Time.time<m2NextShot+.6f;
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
    public Vector3 m2EyeOffset=new Vector3(0,.08f,-.95f);
    public Image m2HeatFill;
    public float m2UnlockSeconds=35, m2HeatPerShot=.032f, m2CoolingPerSecond=.14f, m2FireInterval=.095f;
    [TextArea] public string m2Warning="민기: 너무 많아! 가운데 중기관총을 잡아! 차량부터 쏴!";
    public bool M2Mounted {get;private set;}
    public float M2Heat=>m2Heat;
    public bool M2Overheated=>m2Overheated;
    SoundHandle convoyEngine=SoundHandle.Invalid;
    float m2Heat, m2NextShot;
    bool m2Overheated,m2Announced,m2OldMove,m2OldController,nightApplied,m2OldAttackLock;
    Vector3 m2ReturnPosition;
    WeaponKind m2ReturnWeapon;
    [Header("Captivity music transitions")]
    [Min(.1f)] public float captivityMusicFadeSeconds=1.6f;
    readonly SoundHandle[] captivityTracks={SoundHandle.Invalid,SoundHandle.Invalid,SoundHandle.Invalid};
    readonly float[] captivityGains=new float[3];
    Vector3 m2SavedViewPosition;
    int captivitySelected=-1;
    void TickCaptivityScore(){
        if(!previous)return;
        var phase=previous.State;
        if(phase==YamajakiCaptivityMission.Phase.Chase || phase==YamajakiCaptivityMission.Phase.BackDoor || phase==YamajakiCaptivityMission.Phase.Complete)ApplySiegeNight();
        bool preparing=State==Phase.Intro||State==Phase.Shutter||State==Phase.Weapon||State==Phase.Call;
        bool active=preparing||(State==Phase.Idle&&phase!=YamajakiCaptivityMission.Phase.Idle);
        var id=GameplayAudio.CaptivityScoreFor(phase,preparing);
        int selected=active?(int)id-(int)SoundId.CaptivityTension:-1;
        if(active&&phase==YamajakiCaptivityMission.Phase.Pressing&&captivitySelected>=0)selected=captivitySelected;
        captivitySelected=selected;
        for(int i=0;i<3;i++){
            float target=i==selected?1:0;
            if(target>0&&!captivityTracks[i].IsValid){captivityTracks[i]=GameplayAudio.CaptivityScore((SoundId)((int)SoundId.CaptivityTension+i));captivityTracks[i].SetVolume(0);}
            captivityGains[i]=Mathf.MoveTowards(captivityGains[i],target,Time.deltaTime/Mathf.Max(.1f,captivityMusicFadeSeconds));
            captivityTracks[i].SetVolume(Time.timeScale<=0?0:captivityGains[i]);
            if(target==0&&captivityGains[i]<=0){captivityTracks[i].Stop();captivityTracks[i]=SoundHandle.Invalid;}
        }
    }
    void StopCaptivityScore(){captivitySelected=-1;for(int i=0;i<3;i++){captivityTracks[i].Stop();captivityTracks[i]=SoundHandle.Invalid;captivityGains[i]=0;}}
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
    readonly System.Collections.Generic.Dictionary<Transform,Transform[]> siegeWheels=new System.Collections.Generic.Dictionary<Transform,Transform[]>();
    void DriveSiegeCar(Transform car,Vector3 position){
        var delta=position-car.position;float distance=delta.magnitude;
        if(distance>.00001f){car.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(delta,Vector3.up));
            if(!siegeWheels.TryGetValue(car,out var wheels)){wheels=car.GetComponentsInChildren<Transform>(true).Where(t=>t.name.Contains("Sedan_Wheel_")).ToArray();siegeWheels[car]=wheels;}
            foreach(var wheel in wheels)if(wheel)wheel.Rotate(car.right,distance/.33f*Mathf.Rad2Deg,Space.World);
        }car.position=position;
    }
    IEnumerator GangArrivalIntro(){
        if(!gangArrivalRoot||gangCars==null||gangCars.Length==0)yield break;
        HideCivilians();gangArrivalRoot.SetActive(true);BeginDialogueCamera();Shot(gangArrivalShot);subtitle.text="";
        for(int i=0;i<gangCars.Length;i++)gangCars[i].SetPositionAndRotation(gangCarStarts[i].position,Quaternion.LookRotation(gangCarStops[i].position-gangCarStarts[i].position));
        convoyEngine=GameplayAudio.SiegeConvoyEngine(gangCarStops[0].position);
        foreach(var actor in gangPassengers)actor.gameObject.SetActive(false);
        foreach(var door in gangDoors)if(door)door.localRotation=Quaternion.identity;
        for(float t=0;t<gangDriveSeconds&&!SkipAction();t+=Time.deltaTime){
            for(int i=0;i<gangCars.Length;i++)DriveSiegeCar(gangCars[i],Vector3.Lerp(gangCarStarts[i].position,gangCarStops[i].position,Mathf.SmoothStep(0,1,t/gangDriveSeconds)));yield return null;
        }
        for(int i=0;i<gangCars.Length;i++)DriveSiegeCar(gangCars[i],gangCarStops[i].position);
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
        actor.transform.SetPositionAndRotation(switchStand.position,switchStand.rotation);actor.walkSpeed=0;Shot(switchShot);actor.rightContact=shutterSwitch;
        for(float t=0;t<.45f&&!SkipAction();t+=Time.deltaTime){actor.reach=Mathf.SmoothStep(0,1,t/.45f);yield return null;}
        actor.reach=0;actor.rightContact=null;
        yield return CloseShutters();
        if(gangArrivalRoot)gangArrivalRoot.SetActive(false);
    }
    [Min(1)] public float enemyShopStandOff=3f;
    public Vector3 ExteriorFiringPoint(Vector3 point){
        if(State!=Phase.Defending||!entranceShutter||!weaponPoint)return point;
        var inward=Vector3.ProjectOnPlane(entranceShutter.forward,Vector3.up).normalized;
        if(Vector3.Dot(weaponPoint.position-entranceShutter.position,inward)<0)inward=-inward;
        float depth=Vector3.Dot(point-entranceShutter.position,inward);
        return depth>-enemyShopStandOff?point-inward*(depth+enemyShopStandOff):point;
    }
    void KeepAttackersOutside(){
        if(State!=Phase.Defending)return;
        foreach(var pair in coverActors){var enemy=pair.Key;if(!enemy||enemy.Health<=0||enemy.Npc.IsDead||enemy.Npc.IsKnockedDown)continue;
            enemy.Npc.ExternalControl=true;var p=ExteriorFiringPoint(enemy.transform.position);
            if((p-enemy.transform.position).sqrMagnitude<.0001f)continue;
            var agent=enemy.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if(agent&&agent.enabled&&agent.isOnNavMesh){agent.ResetPath();agent.Warp(p);}else enemy.transform.position=p;
        }
    }
    void TickHeavyDefense(){
        m2Heat=0;m2Overheated=false;
        if(!m2Announced&&Elapsed>=m2UnlockSeconds){m2Announced=true;ShowBattleSpeech(m2Warning,8);GameplayAudio.ShopDefenseWarning();}
        if(!m2Base)return;
        if(M2Mounted){
            if(player.IsDown||!player.CanAct){DismountM2();return;}
            if(Keyboard.current!=null&&Keyboard.current.fKey.wasPressedThisFrame){DismountM2();return;}
            var view=player.View.transform;float yaw=view.eulerAngles.y;float pitch=Mathf.Clamp(Mathf.DeltaAngle(0,view.eulerAngles.x),-35,65);
            view.localRotation=Quaternion.Euler(pitch,0,0);player.GetComponentInChildren<CameraMove>()?.SyncViewFromTransform();
            m2Yaw.rotation=Quaternion.Euler(0,yaw,0);m2Pitch.localRotation=Quaternion.Euler(pitch,0,0);
            player.transform.position=new Vector3(m2Base.position.x,m2ReturnPosition.y,m2Base.position.z)-m2Yaw.forward*.65f;
            // The gameplay camera rig has its own horizontal offset. Place the eye explicitly
            // behind the receiver so that offset cannot push it inside the mounted weapon.
            view.position=m2Pitch.TransformPoint(m2EyeOffset);
            float hitFade=Mathf.Clamp01(1-(Time.time-m2HitAt)/.22f);
            view.position+=view.right*(Mathf.Sin((Time.time-m2HitAt)*70)*.025f*hitFade)+Vector3.up*(.015f*hitFade);
            if(Mouse.current!=null&&Mouse.current.leftButton.isPressed)FireM2();
            prompt.text="F [M2에서 내리기]";
        }else if(Elapsed>=m2UnlockSeconds&&player.CanAct&&Vector3.Distance(player.transform.position,m2Base.position)<2.6f){
            prompt.text="F [M2 탑승] · 마우스로 조준";
            if(Keyboard.current!=null&&Keyboard.current.fKey.wasPressedThisFrame)MountM2();
        }else if(Elapsed<m2UnlockSeconds&&Vector3.Distance(player.transform.position,m2Base.position)<2.6f)prompt.text="민기가 급탄 준비 중 · 먼저 소총으로 정면을 막으세요";
        if(!M2Mounted&&player.CanAct&&Keyboard.current!=null){
            var weapon=player.GetComponent<PlayerWeapon>();
            if(Keyboard.current.digit1Key.wasPressedThisFrame)weapon.SelectSiegeWeapon(WeaponKind.M107);
            if(Keyboard.current.digit2Key.wasPressedThisFrame)weapon.SelectSiegeWeapon(WeaponKind.M249);
            if(Mouse.current!=null&&Mouse.current.scroll.ReadValue().y<0)weapon.SelectSiegeWeapon(weapon.Equipped==WeaponKind.M107?WeaponKind.M249:WeaponKind.M107);
        }
    }
    public bool MountM2(){
        if((HasVehicleAssault&&LastBeltActive&&M2Rounds<=0)||M2Mounted||State!=Phase.Defending||Elapsed<m2UnlockSeconds||!m2Base||!player.CanAct)return false;
        M2Mounted=true;m2OldAttackLock=player.AttacksLocked;player.AttacksLocked=true;m2SavedViewPosition=player.View.transform.localPosition;player.View.transform.position+=Vector3.up*(m2Yaw.position.y+.16f-player.View.transform.position.y);m2ReturnPosition=player.transform.position;var weapon=player.GetComponent<PlayerWeapon>();m2ReturnWeapon=weapon.Equipped;weapon.Equip(WeaponKind.None);
        var movement=player.GetComponent<PlayerMove>();m2OldMove=movement.enabled;movement.enabled=false;
        var cc=player.GetComponent<CharacterController>();m2OldController=cc.enabled;cc.enabled=false;
        Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;return true;
    }
    public void DismountM2(){
        if(!M2Mounted)return;M2Mounted=false;
        if(player){player.AttacksLocked=m2OldAttackLock;if(player.View)player.View.transform.localPosition=m2SavedViewPosition;player.transform.position=m2ReturnPosition;var cc=player.GetComponent<CharacterController>();if(cc)cc.enabled=m2OldController;var movement=player.GetComponent<PlayerMove>();if(movement)movement.enabled=m2OldMove;var weapon=player.GetComponent<PlayerWeapon>();if(weapon){weapon.Equip(m2ReturnWeapon);weapon.GrantMissionAmmo(90);}}
        if(m2Hud)m2Hud.SetActive(false);if(m2Crosshair)m2Crosshair.SetActive(false);
    }
    public bool FireM2(){
        if((HasVehicleAssault&&M2Rounds<=0)||!M2Mounted||State!=Phase.Defending||Time.timeScale<=0||Time.time<m2NextShot)return false;
        if(HasVehicleAssault){if(LastBeltActive)M2Rounds--;assaultShots++;}
        m2NextShot=Time.time+Mathf.Max(.06f,m2FireInterval);m2Heat=0;m2Overheated=false;
        var camera=player.View;var direction=camera.transform.forward;var end=camera.transform.position+direction*130;
        bool found=SiegeCoverActor.CastPlayerShot(camera.transform.position,direction,130,player.transform,out var hit);if(found)end=hit.point;
        var start=m2Muzzle.position;var delta=end-start;
        if(FirearmBallistics.Cast(start,delta.normalized,delta.magnitude,player.transform,out var obstruction)){hit=obstruction;end=hit.point;found=true;}
        if(found){DamageAssaultVehicle(hit.collider,110);var enemy=hit.collider.GetComponentInParent<CitizenCombat>();if(enemy)enemy.ReceiveBullet(player,direction,110);BulletImpactFeedback.Play(hit);}
        GameplayAudio.SiegeM2Shot(m2Pitch.gameObject);GunShotFeedback.Fire(m2Pitch,m2Pitch.InverseTransformPoint(start),camera);PrologueTracer.Spawn(start,end,new Color(1,.68f,.22f));return true;
    }
    void RefreshM2Hud(){
        if(m2Crosshair)m2Crosshair.SetActive(M2Mounted&&State==Phase.Defending&&!busy);
        if(!m2Hud)return;m2Hud.SetActive(M2Mounted&&State==Phase.Defending&&!busy);
        if(m2HeatFill)m2HeatFill.gameObject.SetActive(false);
        if(m2Label)m2Label.text=LastBeltActive?(M2Rounds<=0?"M2 · 탄약 소진":"M2 · 마지막 탄띠 "+M2Rounds+"발"):"M2 · 연속 급탄 / 장전 없음";
    }
}}
