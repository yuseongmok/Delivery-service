using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeliveryService.Mok;
using DeliveryService.Yun.Audio;
using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Yun {
public sealed partial class ChapterThreeSiege {
    [Serializable] public sealed class AssaultVehicle {
        public Transform car, approach, stop;
        public Transform[] doors;
        public GameObject smoke, fire, blast;
        public Light explosionLight;
        public float launchAt, driveSeconds=6, hitPoints=770;
        [NonSerialized] public float health, clock;
        [NonSerialized] public bool launched, arrived, unloaded, destroyed;
        [NonSerialized] public SoundHandle engine=SoundHandle.Invalid;
        [NonSerialized] public readonly List<CitizenCombat> passengers=new List<CitizenCombat>();
        [NonSerialized] public readonly List<AftermathActor> poses=new List<AftermathActor>();
    }
    [Header("Vehicle assault / saved staging")]
    public AssaultVehicle[] assaultVehicles=Array.Empty<AssaultVehicle>();
    public GameObject vehicleAssaultRoot;
    public Transform[] supportedShopRoute;
    [Min(1)] public int m2BeltCapacity=180, finalBeltRounds=24;
    [Min(1)] public float m2ReloadSeconds=5, finalStandEarliest=100, finalStandFallback=145;
    [Min(1)] public int wrecksBeforeFinalStand=2;
    [TextArea] public string[] defenseInjuryLines={"민기: 윽…! 난 괜찮아, 앞에 봐!","플레이어: 조금만 버텨! 남은 탄으로 길을 막을게!"};
    [TextArea] public string[] emptyBeltLines={"플레이어: 젠장, 탄이 없어!","민기: 엔진 소리… 왔네. 놈들끼리 싸우는 동안 뒤로 빠져."};
    [TextArea] public string assaultWarning="민기: 차가 계속 들어와! 기관총 잡아! 놈들이 내리기 전에 차부터 쏴!";
    [TextArea] public string lastBeltWarning="마지막 탄띠 · 민기를 엄호하세요";
    [TextArea] public string reloadBeltWarning="민기: 새 탄띠 연결할게! 잠깐만 버텨!";
    public int M2Rounds {get;private set;}
    public int AssaultWrecks=>assaultVehicles.Count(v=>v.destroyed);
    public bool LastBeltActive {get;private set;}
    public bool VehicleClimaxRunning {get;private set;}
    float beltReloadUntil;
    int assaultShots;
    Vector3 woundedBattlePosition;
    readonly List<GameObject> assaultDebris=new List<GameObject>();
    bool HasVehicleAssault=>assaultVehicles!=null&&assaultVehicles.Length>0;

    void ResetVehicleAssault(){
        StopVehicleAssault();M2Rounds=m2BeltCapacity;LastBeltActive=false;VehicleClimaxRunning=false;assaultShots=0;beltReloadUntil=0;MingiWasShot=false;
        var mingi=previous.chapter.mingiActor;mingi.seated=0;mingi.forwardLean=0;mingi.leftContact=null;mingi.reach=0;
        if(vehicleAssaultRoot)vehicleAssaultRoot.SetActive(true);
        foreach(var v in assaultVehicles){
            var lamps=v.car.Find("Siege headlights");if(lamps)lamps.gameObject.SetActive(true);
            v.health=v.hitPoints;v.clock=0;v.launched=v.arrived=v.unloaded=v.destroyed=false;
            v.car.SetPositionAndRotation(v.approach.position,Quaternion.LookRotation(v.stop.position-v.approach.position));v.car.gameObject.SetActive(false);
            foreach(var d in v.doors){d.gameObject.SetActive(true);d.localRotation=Quaternion.identity;}
            if(v.smoke)v.smoke.SetActive(false);if(v.fire)v.fire.SetActive(false);if(v.blast)v.blast.SetActive(false);if(v.explosionLight)v.explosionLight.intensity=0;
        }
    }
    void StopVehicleAssault(){
        if(assaultVehicles==null)return;
        foreach(var v in assaultVehicles){v.engine.Stop();v.engine=SoundHandle.Invalid;foreach(var p in v.passengers)if(p){coverActors.Remove(p);attackers.Remove(p);replacements.Remove(p);Destroy(p.gameObject);}v.passengers.Clear();v.poses.Clear();}
        foreach(var debris in assaultDebris)if(debris)Destroy(debris);assaultDebris.Clear();
        if(vehicleAssaultRoot)vehicleAssaultRoot.SetActive(false);
    }
    void PauseVehicleAssault(){foreach(var v in assaultVehicles)v.engine.SetVolume(0);}
    void FadeVehicleExplosionLights(){
        foreach(var v in assaultVehicles)if(v.explosionLight)
            v.explosionLight.intensity=Mathf.MoveTowards(v.explosionLight.intensity,0,Time.deltaTime*16);
    }
    void TickVehicleAssault(){
        if(!HasVehicleAssault)return;
        foreach(var v in assaultVehicles){
            if(v.destroyed)continue;
            if(!v.launched&&Elapsed>=v.launchAt){
                v.launched=true;v.clock=0;v.car.gameObject.SetActive(true);v.engine=GameplayAudio.SiegeAssaultEngine(v.car);
                ShowBattleSpeech(assaultWarning,7);CreateVehiclePassengers(v);
            }
            if(!v.launched)continue;v.clock+=Time.deltaTime;
            if(!v.arrived){
                float t=Mathf.Clamp01(v.clock/v.driveSeconds);float progress=1-Mathf.Pow(1-t,1.55f);
                DriveSiegeCar(v.car,Vector3.Lerp(v.approach.position,v.stop.position,progress));
                v.engine.SetVolume(.5f); // position is updated by the pooled source following the car
                if(t>=1){v.arrived=true;v.engine.Stop();v.engine=SoundHandle.Invalid;}
            }
            if(!v.unloaded)TickVehiclePassengers(v);
        }
        // Continuous feed during the defense. Only the story's final belt is finite.
        if(!LastBeltActive){M2Rounds=m2BeltCapacity;beltReloadUntil=0;}
        bool allArrived=assaultVehicles.All(v=>v.arrived||v.destroyed);
        if(!MingiWasShot&&!VehicleClimaxRunning&&M2Mounted&&assaultShots>0&&allArrived&&Elapsed>=finalStandEarliest&&(AssaultWrecks>=wrecksBeforeFinalStand||Elapsed>=finalStandFallback))StartCoroutine(WoundMingiAtClimax());
        if(LastBeltActive&&M2Rounds<=0&&!VehicleClimaxRunning){VehicleClimaxRunning=true;busy=true;StartCoroutine(EmptyBeltArrival());}
    }
    void CreateVehiclePassengers(AssaultVehicle v){
        for(int i=0;i<2;i++){
            // Initialize NPCControl on a valid ground point before seating it in a moving car.
            var spawn=v.stop.position;
            if(NavMesh.SamplePosition(spawn,out var ground,4,NavMesh.AllAreas))spawn=ground.position;
            var enemy=Instantiate(reinforcementPrefab,spawn,Quaternion.identity,transform);
            var agent=enemy.GetComponent<NavMeshAgent>();if(agent)agent.enabled=false;
            enemy.gameObject.SetActive(true);enemy.missionEnemy=true;enemy.ExternalAttackControl=true;enemy.usesFirearm=true;enemy.Npc.ExternalControl=true;
            if(agent)agent.enabled=false;enemy.transform.SetParent(v.car,true);
            enemy.transform.localPosition=new Vector3(i==0?-.48f:.48f,-.12f,-.1f);enemy.transform.localRotation=Quaternion.identity;
            var pose=enemy.gameObject.AddComponent<AftermathActor>();pose.animator=enemy.GetComponentInChildren<Animator>();pose.animator.runtimeAnimatorController=previous.chapter.mingiActor.animator.runtimeAnimatorController;pose.seated=1;
            // The car hull owns damage during approach. Occupants become bullet targets after the doors open.
            foreach(var c in enemy.GetComponentsInChildren<Collider>(true))c.enabled=false;
            v.passengers.Add(enemy);v.poses.Add(pose);replacements.Add(enemy);
        }
    }
    void TickVehiclePassengers(AssaultVehicle v){
        float t=v.arrived?Mathf.Clamp01((v.clock-v.driveSeconds-.15f)/1.7f):0;
        for(int i=0;i<v.doors.Length;i++)v.doors[i].localRotation=Quaternion.Euler(0,(i==0?-1:1)*70*Mathf.Clamp01(t*3),0);
        for(int i=0;i<v.passengers.Count;i++){
            var enemy=v.passengers[i];if(!enemy)continue;float side=i==0?-1:1;
            enemy.transform.localPosition=Vector3.Lerp(new Vector3(side*.48f,-.12f,-.1f),new Vector3(side*1.7f,.02f,-.1f),Mathf.SmoothStep(0,1,t));
            v.poses[i].seated=1-t;v.poses[i].walkSpeed=t>.55f?1:0;
        }
        if(t<1)return;v.unloaded=true;
        for(int i=0;i<v.passengers.Count;i++){
            var enemy=v.passengers[i];if(!enemy)continue;v.poses[i].seated=0;v.poses[i].walkSpeed=0;v.poses[i].enabled=false;
            enemy.transform.SetParent(transform,true);
            // Restore the standing capsule only; NPCControl enables bone colliders when ragdoll starts.
            var capsule=enemy.GetComponent<Collider>();if(capsule)capsule.enabled=true;
            var agent=enemy.GetComponent<NavMeshAgent>();
            if(NavMesh.SamplePosition(enemy.transform.position,out var hit,3,NavMesh.AllAreas)){enemy.transform.position=hit.position;if(agent){agent.enabled=true;agent.Warp(hit.position);}}
            enemy.Provoke(player);enemy.Npc.ExternalControl=true;
            var cover=enemy.GetComponent<SiegeCoverActor>();if(!cover)cover=enemy.gameObject.AddComponent<SiegeCoverActor>();
            cover.cover=defenseCoverPoints[(i+Array.IndexOf(assaultVehicles,v)*2)%defenseCoverPoints.Length];cover.phase=i+.3f;cover.Tick(false,player);
            coverActors[enemy]=cover;attackers.Add(enemy);
        }
    }
    public bool DamageAssaultVehicle(Collider hit,int damage){
        if(State!=Phase.Defending||!HasVehicleAssault||!hit)return false;
        var v=assaultVehicles.FirstOrDefault(c=>c.launched&&!c.destroyed&&(hit.transform==c.car||hit.transform.IsChildOf(c.car)));
        if(v==null)return false;v.health=Mathf.Max(0,v.health-damage);
        if(v.health<v.hitPoints*.6f&&v.smoke)v.smoke.SetActive(true);
        if(v.health<v.hitPoints*.28f&&v.fire)v.fire.SetActive(true);
        if(v.health<=0)ExplodeAssaultVehicle(v);
        return true;
    }
    void ExplodeAssaultVehicle(AssaultVehicle v){
        if(v.destroyed)return;var lamps=v.car.Find("Siege headlights");if(lamps)lamps.gameObject.SetActive(false);v.destroyed=true;v.engine.Stop();v.engine=SoundHandle.Invalid;
        if(v.fire)v.fire.SetActive(true);if(v.smoke)v.smoke.SetActive(true);if(v.blast){v.blast.SetActive(true);foreach(var ps in v.blast.GetComponentsInChildren<ParticleSystem>(true))ps.Play();}
        if(v.explosionLight)v.explosionLight.intensity=18;
        GameplayAudio.SiegeVehicleExplosion(v.car.position);
        foreach(var enemy in attackers.Concat(v.passengers).Distinct().ToArray())if(enemy&&enemy.Health>0&&Vector3.Distance(enemy.transform.position,v.car.position)<6){
            var pose=enemy.GetComponent<AftermathActor>();if(pose)pose.enabled=false;
            enemy.ReceiveBullet(player,(enemy.transform.position-v.car.position+Vector3.up*.8f).normalized,CitizenCombat.Lethal);
        }
        foreach(var d in v.doors){
            var fragment=Instantiate(d.gameObject,d.position,d.rotation,transform);fragment.name="Vehicle blast door debris";
            var rb=fragment.AddComponent<Rigidbody>();rb.mass=12;var c=fragment.AddComponent<BoxCollider>();c.size=new Vector3(.12f,.65f,1.15f);rb.AddForce((d.position-v.car.position+Vector3.up*1.4f).normalized*7,ForceMode.VelocityChange);rb.AddTorque(UnityEngine.Random.insideUnitSphere*5,ForceMode.VelocityChange);assaultDebris.Add(fragment);Destroy(fragment,8);d.gameObject.SetActive(false);
        }
        v.car.rotation*=Quaternion.Euler(0,0,3);tacticalWarning="차량 격파! · 다음 증원을 저지하세요";warningUntil=Time.time+2;
    }
    IEnumerator WoundMingiAtClimax(){
        VehicleClimaxRunning=true;busy=true;Lock();skip.Skipping=false;MingiWasShot=true;
        var actor=previous.chapter.mingiActor;var agent=actor.GetComponent<NavMeshAgent>();if(agent)agent.enabled=false;
        actor.walkSpeed=0;actor.rightContact=null;actor.leftContact=null;actor.reach=0;woundedBattlePosition=actor.transform.position;
        foreach(var cover in coverActors.Values)if(cover)cover.Stop();
        BeginDialogueCamera();dialogueRoot.SetActive(true);subtitle.text="";conversationCamera.transform.SetPositionAndRotation(player.View.transform.position,Quaternion.LookRotation(actor.transform.position+Vector3.up*1.1f-player.View.transform.position));
        var origin=assaultVehicles.Last().stop.position+Vector3.up*1.3f;GameplayAudio.AlleyShot(origin);PrologueTracer.Spawn(origin,actor.transform.position+Vector3.up*1.25f,new Color(1,.7f,.25f));
        if(mingiPistol)mingiPistol.SetActive(false);
        for(float t=0;t<.7f;t+=Time.deltaTime){float a=Mathf.SmoothStep(0,1,t/.7f);actor.seated=a;actor.forwardLean=30*a;actor.transform.position=woundedBattlePosition-Vector3.up*.32f*a;yield return null;}
        actor.seated=1;actor.forwardLean=30;actor.leftContact=actor.animator.GetBoneTransform(HumanBodyBones.Spine);actor.reach=.8f;
        conversationCamera.fieldOfView=42;
        yield return Dialogue(defenseInjuryLines,false,false);conversationCamera.fieldOfView=originalCameraFov;EndDialogueCamera();dialogueRoot.SetActive(false);subtitle.text="";
        LastBeltActive=true;M2Rounds=Mathf.Max(1,Mathf.Min(M2Rounds,finalBeltRounds));beltReloadUntil=0;
        tacticalWarning=lastBeltWarning;warningUntil=Time.time+12;
        yield return Release();busy=false;VehicleClimaxRunning=false;
    }
    IEnumerator EmptyBeltArrival(){
        foreach(var cover in coverActors.Values)if(cover)cover.Stop();Lock();skip.Skipping=false;
        GameplayAudio.SiegeEmptyBelt();yield return new WaitForSeconds(.65f);
        BeginDialogueCamera();dialogueRoot.SetActive(true);conversationCamera.transform.SetPositionAndRotation(player.View.transform.position,player.View.transform.rotation);
        yield return Dialogue(emptyBeltLines,false,false);EndDialogueCamera();dialogueRoot.SetActive(false);
        DismountM2();State=Phase.Arrival;VehicleClimaxRunning=false;yield return Arrival();
    }
}
}
