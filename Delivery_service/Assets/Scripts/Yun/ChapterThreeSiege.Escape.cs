using System.Collections;
using System.Linq;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DeliveryService.Yun
{
    public sealed partial class ChapterThreeSiege
    {
        [Header("Arrival and rear-door escape")]
        public GameObject arrivalCast;
        public AftermathActor arrivalPark, arrivalCha;
        public CitizenCombat[] parkFighters;
        public CitizenCombat[] yamajakiCrowd;
        public GameObject factionCrowdRoot;
        public AftermathActor[] pursuitGuards;
        public Transform[] pursuitRouteA, pursuitRouteB;
        public Transform pursuitOrderShot, pursuitPoint;
        public bool ShowingPursuitOrder {get;private set;}
        public int PursuersDispatched {get;private set;}
        Coroutine pursuitRoutine;
        readonly System.Collections.Generic.List<Audio.SoundHandle> arrivalEngines=new System.Collections.Generic.List<Audio.SoundHandle>();
        void StopArrivalEngines(){foreach(var sound in arrivalEngines)sound.Stop();arrivalEngines.Clear();}
        void HideArrivalYamazaki(){
            foreach(var passenger in gangPassengers??new AftermathActor[0])if(passenger)passenger.gameObject.SetActive(false);
            foreach(var enemy in coverActors.Keys.Concat(yamajakiCrowd??new CitizenCombat[0]).Distinct())if(enemy){
                var cover=enemy.GetComponent<SiegeCoverActor>();if(cover)cover.Stop();enemy.EndFight();enemy.gameObject.SetActive(false);
            }
        }
        void EndExteriorFight(){
            FactionFightActive=false;HideArrivalYamazaki();
            foreach(var enemy in parkFighters??new CitizenCombat[0])if(enemy){var cover=enemy.GetComponent<SiegeCoverActor>();if(cover)cover.Stop();enemy.EndFight();}
        }
        bool framingPursuitOrder;
        bool arrivalDialoguePaused;
        void SetArrivalDialoguePaused(bool paused){
            arrivalDialoguePaused=paused;
            foreach(var actor in GetComponentsInChildren<SiegeCoverActor>(true)){
                actor.DialoguePaused=paused;
                if(paused)actor.Stop();
            }
            if(paused)foreach(var guard in pursuitGuards)if(guard)guard.walkSpeed=0;
        }
        readonly System.Collections.Generic.HashSet<EnemyLocationMarker> hiddenFightMarkers=new System.Collections.Generic.HashSet<EnemyLocationMarker>();
        void RefreshFightMarkers(){
            if(dialogueRoot.activeSelf && (State==Phase.Arrival||alleyFilm)){foreach(var marker in FindObjectsByType<EnemyLocationMarker>(FindObjectsSortMode.None))if(marker.enabled){hiddenFightMarkers.Add(marker);marker.enabled=false;}}
            else RestoreFightMarkers();
        }
        void RestoreFightMarkers(){foreach(var marker in hiddenFightMarkers)if(marker)marker.enabled=true;hiddenFightMarkers.Clear();}
        public Transform[] parkCoverPoints, mingiEscapePath;
        public Transform escapeDoorHandle, escapeExit, factionShot;
        public Text escapeMarker;
        public UnityEvent onRearEscapeComplete;
        [TextArea] public string[] arrivalConfrontation={
            "야마자키파 간부 차문석: 뭐야.. 지원을 불렀어? 야 쟤들도 쏴버려!",
            "박진웅: 야마자키파 놈들이다! 결국 저쪽에 붙었나.",
            "박진웅: 길부터 열어. 안에 있는 두 놈 놓치지 마!"};
        [TextArea] public string[] escapeSignal={"박진웅: 야 너네는 두 놈 도망가는거 추격해","민기: 지금이야 뒷문으로!"};
        public bool FactionFightActive {get;private set;}
        public bool EscapeDoorOpen {get;private set;}
        public int FactionShots=>GetComponentsInChildren<SiegeCoverActor>().Where(a=>a.opposingActor).Sum(a=>a.Shots);
        int escapeWaypoint; bool escapeDoorBusy;
        Vector3 escapeViewForward;
        Audio.SoundHandle arrivalMusic=Audio.SoundHandle.Invalid;
        [Min(1)] public float factionShotSeconds=7;
        public bool ShowingFactionFight {get;private set;}
        void StartArrivalMusic(){arrivalMusic.Stop();arrivalMusic=Audio.GameplayAudio.StartShopArrivalMusic();}

        [TextArea] public string[] retreatShutterLines={"플레이어: 셔터 내릴게. 민기, 조금만 버텨! 뒷문으로 나가자."};
        public bool RetreatShuttersClosed {get;private set;}
        IEnumerator SealRetreatShutters(){
            yield return Dialogue(retreatShutterLines,false,false);subtitle.text="";Shot(closingShot?closingShot:shutterShot);
            var sound=Audio.GameplayAudio.EndingTrack(Audio.SoundId.EndingShutter);
            for(float t=0;t<1.8f&&!SkipAction();t+=Time.deltaTime){float a=Mathf.SmoothStep(0,1,t/1.8f);SetFrontClosed(a);foreach(var shutter in additionalShutters)shutter.SetClosed(a);yield return null;}
            SetFrontClosed(1);foreach(var shutter in additionalShutters)shutter.SetClosed(1);RetreatShuttersClosed=true;sound.Stop();
        }
        IEnumerator BeginRearEscape()
        {
            if(!arrivalCast || !arrivalPark || !arrivalCha || !escapeExit){Debug.LogError("Saved rear escape references missing",this);yield break;}
            arrivalPark.animator.applyRootMotion=false;arrivalCha.animator.applyRootMotion=false;
            arrivalCast.SetActive(true);
            SetFrontClosed(0);
            if(additionalShutters.Length>0)additionalShutters[0].SetClosed(0);
            foreach(var fighter in parkFighters)if(fighter){fighter.gameObject.SetActive(true);fighter.ExternalAttackControl=true;fighter.Npc.ExternalControl=true;}
            // A skipped car approach must still initialize the next required story state.
            HideArrivalYamazaki();
            yield return Dialogue(arrivalConfrontation,false,false);
            arrivalPark.gameObject.SetActive(false);arrivalCha.gameObject.SetActive(false);
            StartFactionFight();onParkArrived?.Invoke();onOpeningSecured?.Invoke();
            subtitle.text="";Shot(factionShot);conversationCamera.fieldOfView=75;ShowingFactionFight=true;
            for(float t=0;t<factionShotSeconds&&!SkipAction();t+=Time.deltaTime)yield return null;
            ShowingFactionFight=false;conversationCamera.fieldOfView=originalCameraFov;
            arrivalPark.gameObject.SetActive(true);arrivalCha.gameObject.SetActive(true);
            EndExteriorFight();
            yield return OrderPursuit();
            if(MingiWasShot)yield return SealRetreatShutters();
            EndDialogueCamera();subtitle.text="";dialogueRoot.SetActive(false);
            EscapeDoorOpen=false;escapeDoorBusy=false;
            previous.backDoorLeaf.localRotation=Quaternion.Euler(0,previous.backDoorClosedYaw,0);
            escapeWaypoint=Enumerable.Range(0,mingiEscapePath.Length).OrderBy(i=>Vector3.Distance(previous.chapter.mingiActor.transform.position,mingiEscapePath[i].position)).First();
            SetBattleCoverVisible(false);
            State=MingiWasShot?Phase.MingiWounded:Phase.RearEscape;
            if(shopInjuryStand&&!MingiWasShot){previous.chapter.mingiActor.transform.SetPositionAndRotation(shopInjuryStand.position,shopInjuryStand.rotation);previous.chapter.mingiActor.walkSpeed=0;}
            SetObjective(MingiWasShot?"뒷문 탈출 · 다친 민기에게 다가가 F로 부축하세요.":"뒷문 탈출 · 민기를 돌아보세요.");
            yield return Release();
            var look=player.GetComponentInChildren<CameraMove>(true);
            if(look){look.SyncViewFromTransform();look.enabled=true;look.SetControl(true);}
            var movement=player.GetComponent<PlayerMove>();movement.enabled=true;movement.isControllable=true;
            player.View.enabled=true;escapeViewForward=player.View.transform.forward;arrivalMusic.Stop();arrivalMusic=Audio.SoundHandle.Invalid;busy=false;
        }
        IEnumerator OrderPursuit()
        {
            bool ready=pursuitGuards!=null && pursuitGuards.Length==2 && pursuitGuards.All(g=>g)
                && pursuitRouteA!=null && pursuitRouteB!=null && pursuitRouteA.Length>1 && pursuitRouteB.Length>1 && pursuitOrderShot;
            if(!ready){Debug.LogError("Saved pursuit cast or routes missing",this);yield return Dialogue(escapeSignal,false,false);yield break;}
            var oldRotation=arrivalPark.transform.rotation;
            var oldLook=arrivalPark.lookTarget;float oldWeight=arrivalPark.lookWeight;
            var oldContact=arrivalPark.rightContact;float oldReach=arrivalPark.reach;
            PursuersDispatched=0;
            for(int i=0;i<2;i++){
                var guard=pursuitGuards[i];var route=i==0?pursuitRouteA:pursuitRouteB;
                guard.gameObject.SetActive(true);guard.transform.position=route[0].position;guard.walkSpeed=0;
                foreach(var behaviour in guard.GetComponentsInChildren<MonoBehaviour>(true))if(behaviour!=guard)behaviour.enabled=false;
                foreach(var agent in guard.GetComponentsInChildren<NavMeshAgent>(true))agent.enabled=false;
                guard.animator.applyRootMotion=false;
                guard.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(arrivalPark.transform.position-guard.transform.position,Vector3.up));
                guard.lookTarget=arrivalPark.transform;guard.lookWeight=1;
            }
            arrivalPark.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane((pursuitGuards[0].transform.position+pursuitGuards[1].transform.position)*.5f-arrivalPark.transform.position,Vector3.up));
            arrivalPark.lookTarget=pursuitGuards[0].transform;arrivalPark.lookWeight=1;
            arrivalPark.rightContact=pursuitPoint;arrivalPark.reach=.85f;
            ShowingPursuitOrder=true;framingPursuitOrder=true;
            yield return Dialogue(escapeSignal.Take(1).ToArray(),false,false);
            framingPursuitOrder=false;
            for(float t=0;t<.55f&&!skip.Skipping;t+=Time.deltaTime){
                foreach(var guard in pursuitGuards)guard.forwardLean=Mathf.Sin(t/.55f*Mathf.PI)*9;
                yield return null;
            }
            foreach(var guard in pursuitGuards){guard.forwardLean=0;guard.lookTarget=null;guard.lookWeight=0;}
            PursuersDispatched=2; // The alley cinematic owns the later pursuit; do not move this cast through shop walls.
            for(float t=0;t<1.8f&&!skip.Skipping;t+=Time.deltaTime)yield return null;
            ShowingPursuitOrder=false;
            arrivalPark.transform.rotation=oldRotation;arrivalPark.lookTarget=oldLook;arrivalPark.lookWeight=oldWeight;
            arrivalPark.rightContact=oldContact;arrivalPark.reach=oldReach;
            yield return Dialogue(escapeSignal.Skip(1).ToArray(),false,false);
            foreach(var guard in pursuitGuards)if(guard)guard.gameObject.SetActive(false);
        }
        IEnumerator RunPursuers()
        {
            PursuersDispatched=2;
            int[] next={1,1};
            while(next[0]<pursuitRouteA.Length || next[1]<pursuitRouteB.Length){
                if(arrivalDialoguePaused){foreach(var guard in pursuitGuards)guard.walkSpeed=0;yield return null;continue;}
                for(int i=0;i<2;i++){
                    var actor=pursuitGuards[i];var route=i==0?pursuitRouteA:pursuitRouteB;
                    if(next[i]>=route.Length){actor.walkSpeed=0;continue;}
                    var delta=Vector3.ProjectOnPlane(route[next[i]].position-actor.transform.position,Vector3.up);
                    if(delta.magnitude<.12f){next[i]++;actor.walkSpeed=0;continue;}
                    actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(delta),360*Time.deltaTime);
                    actor.transform.position=Vector3.MoveTowards(actor.transform.position,route[next[i]].position,3.6f*Time.deltaTime);
                    actor.walkSpeed=3.6f;
                }
                yield return null;
            }
            foreach(var actor in pursuitGuards)actor.walkSpeed=0;
            pursuitRoutine=null;
        }
        void StartFactionFight()
        {
            if(factionCrowdRoot)factionCrowdRoot.SetActive(true);
            foreach(var enemy in yamajakiCrowd??new CitizenCombat[0])if(enemy){enemy.gameObject.SetActive(true);enemy.missionEnemy=true;enemy.usesFirearm=true;enemy.Provoke(player);enemy.ExternalAttackControl=true;coverActors[enemy]=enemy.GetComponent<SiegeCoverActor>();}
            // If the final defender was killed just as the timer ended, seed opponents
            // outside the shop so the story never depends on leaving one enemy alive.
            {
                for(int i=0;i<3;i++){
                    if(coverActors.Any(p=>p.Key && p.Key.Health>0 && p.Value.cover==defenseCoverPoints[i]))continue;
                    var enemy=Instantiate(reinforcementPrefab,defenseCoverPoints[i].position,defenseCoverPoints[i].rotation,transform);enemy.gameObject.SetActive(true);
                    enemy.missionEnemy=true;enemy.usesFirearm=true;enemy.ExternalAttackControl=true;enemy.Provoke(player);
                    var actor=enemy.GetComponent<SiegeCoverActor>();if(!actor)actor=enemy.gameObject.AddComponent<SiegeCoverActor>();actor.cover=defenseCoverPoints[i];
                    coverActors[enemy]=actor;attackers.Add(enemy);replacements.Add(enemy);
                }
            }
            foreach(var pair in coverActors){if(!pair.Key || pair.Key.Health<=0)continue;pair.Key.gameObject.SetActive(true);pair.Key.Provoke(player);pair.Key.ExternalAttackControl=true;pair.Value.enabled=true;pair.Value.SideGuard=false;pair.Value.combatTarget=null;}
            for(int i=0;i<parkFighters.Length;i++){
                var fighter=parkFighters[i];fighter.missionEnemy=true;fighter.usesFirearm=true;fighter.ExternalAttackControl=true;fighter.Provoke(player);
                var actor=fighter.GetComponent<SiegeCoverActor>();actor.enabled=true;actor.cover=parkCoverPoints[i];actor.phase=i*.7f;
            }
            FactionFightActive=true;
        }
        void TickFactionFight()
        {
            if(arrivalDialoguePaused)return;
            if(!FactionFightActive || Time.timeScale<=0)return;
            if(Time.time>=nextPopulationCheck){HideCivilians();nextPopulationCheck=Time.time+.5f;}
            var yamajaki=coverActors.Keys.Where(e=>e && e.Health>0 && !e.Npc.IsDead).ToArray();
            var park=parkFighters.Where(e=>e && e.Health>0 && !e.Npc.IsDead).ToArray();
            void Group(CitizenCombat[] group,CitizenCombat[] enemies){
                for(int i=0;i<group.Length;i++){
                    var actor=group[i].GetComponent<SiegeCoverActor>();
                    if(enemies.Length==0){actor.Stop();continue;}
                    var enemy=enemies[i%enemies.Length];
                    actor.opposingActor=enemy;actor.combatTarget=enemy.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);actor.SideGuard=false;
                    actor.Tick(ShowingFactionFight ? (i+Mathf.FloorToInt(Time.time))%group.Length<6 : i==Mathf.FloorToInt(Time.time/3)%group.Length,player);
                }
            }
            Group(yamajaki,park);Group(park,yamajaki);
        }
        void TickRearEscape()
        {
            var actor=previous.chapter.mingiActor;
            if(escapeDoorBusy)return;
            if(shopInjuryStand&&!MingiWasShot){
                actor.walkSpeed=0;
                var toward=actor.transform.position+Vector3.up*1.1f-player.View.transform.position;
                if(Vector3.Angle(escapeViewForward,player.View.transform.forward)>15 && Vector3.Dot(player.View.transform.forward,toward.normalized)>.65f){busy=true;StartCoroutine(MingiInjury());}
                return;
            }
            if(alleyGate && EscapeDoorOpen && !MingiWasShot && actor.transform.position.z>=injuryPoint.position.z-.25f){
                busy=true;StartCoroutine(MingiInjury());return;
            }
            bool inside=escapeWaypoint<mingiEscapePath.Length;
            Vector3 goal=inside?mingiEscapePath[escapeWaypoint].position:escapeExit.position;
            if(Vector3.Distance(actor.transform.position,player.transform.position)>8){actor.walkSpeed=0;actor.lookTarget=player.transform;actor.lookWeight=.65f;return;}
            actor.lookTarget=null;actor.lookWeight=0;
            if(!inside && !EscapeDoorOpen){StartCoroutine(OpenEscapeDoor());return;}
            var heading=Vector3.ProjectOnPlane(goal-actor.transform.position,Vector3.up);
            if(heading.magnitude<.2f){
                actor.walkSpeed=0;
                if(inside){escapeWaypoint++;return;}
                if(Vector3.ProjectOnPlane(player.transform.position-escapeExit.position,Vector3.up).magnitude<2){
                    State=Phase.RearEscapeComplete;SetObjective("뒷문 탈출 · 민기와 함께 매장을 빠져나왔습니다.");
                    if(escapeMarker)escapeMarker.gameObject.SetActive(false);onRearEscapeComplete?.Invoke();
                }
                return;
            }
            // Do not walk through the player when they stop in the companion's path.
            if(Vector3.ProjectOnPlane(player.transform.position-actor.transform.position,Vector3.up).magnitude<.8f && Vector3.Dot(heading.normalized,(player.transform.position-actor.transform.position).normalized)>.2f){actor.walkSpeed=0;return;}
            actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(heading),Time.deltaTime*220);
            actor.transform.position=Vector3.MoveTowards(actor.transform.position,goal,Time.deltaTime*2.4f);actor.walkSpeed=2.4f;
        }
        IEnumerator OpenEscapeDoor()
        {
            escapeDoorBusy=true;var actor=previous.chapter.mingiActor;actor.walkSpeed=0;
            var facing=Vector3.ProjectOnPlane(escapeDoorHandle.position-actor.transform.position,Vector3.up);
            if(facing.sqrMagnitude>.01f)actor.transform.rotation=Quaternion.LookRotation(facing);
            actor.rightContact=escapeDoorHandle;actor.leftContact=null;
            for(float t=0;t<.35f;t+=Time.deltaTime){actor.reach=t/.35f;yield return null;}
            Audio.GameplayAudio.RearEscapeDoor(escapeDoorHandle.position);
            for(float t=0;t<.8f;t+=Time.deltaTime){previous.backDoorLeaf.localRotation=Quaternion.Euler(0,Mathf.Lerp(previous.backDoorClosedYaw,previous.backDoorOpenYaw,Mathf.SmoothStep(0,1,t/.8f)),0);yield return null;}
            previous.backDoorLeaf.localRotation=Quaternion.Euler(0,previous.backDoorOpenYaw,0);
            actor.reach=0;actor.rightContact=null;EscapeDoorOpen=true;escapeDoorBusy=false;
            SetObjective("뒷문 탈출 · 민기를 따라 골목으로 빠져나가세요.");
        }
        void UpdateEscapeMarker()
        {
            if(!escapeMarker)return;bool mountObjective=State==Phase.Defending&&Elapsed>=m2UnlockSeconds&&!M2Mounted&&!busy&&!(LastBeltActive&&M2Rounds<=0);bool show=(mountObjective||State==Phase.Weapon||State==Phase.RearEscape||State==Phase.MingiWounded) && !dialogueRoot.activeSelf;
            escapeMarker.gameObject.SetActive(show);if(!show)return;
            if(mountObjective){StoryTargetDiamond.Place(escapeMarker,player.View,m2Base.position+Vector3.up*1.4f,player.transform.position,"M2 중기관총 · 탑승 [F]");return;}
            if(State==Phase.Weapon){StoryTargetDiamond.Place(escapeMarker,player.View,weaponPoint.position+Vector3.up*.2f,player.transform.position,"M107 저격총 · 보관함 [F]");return;}
            bool lookAtMingi=State==Phase.RearEscape&&shopInjuryStand&&!MingiWasShot;
            var target=State==Phase.MingiWounded||lookAtMingi?previous.chapter.mingiActor.transform.position:EscapeDoorOpen?escapeExit.position:previous.mingiInside.position;
            StoryTargetDiamond.Place(escapeMarker,player.View,target+Vector3.up*1.4f,player.transform.position,State==Phase.MingiWounded?"민기 · 부축":lookAtMingi?"민기":EscapeDoorOpen?"탈출 골목":"매장 뒷문");
        }
        void StopRearEscape()
        {
            StopArrivalEngines();
            SetArrivalDialoguePaused(false);
            if(pursuitRoutine!=null){StopCoroutine(pursuitRoutine);pursuitRoutine=null;}
            ShowingPursuitOrder=false;framingPursuitOrder=false;
            foreach(var guard in pursuitGuards??new AftermathActor[0])if(guard){guard.walkSpeed=0;guard.gameObject.SetActive(false);}
            if(arrivalPark)arrivalPark.gameObject.SetActive(true);
            if(arrivalCha)arrivalCha.gameObject.SetActive(true);
            arrivalMusic.Stop();arrivalMusic=Audio.SoundHandle.Invalid;ShowingFactionFight=false;
            RestoreFightMarkers();if(factionCrowdRoot)factionCrowdRoot.SetActive(false);
            FactionFightActive=false;
            if(escapeMarker)escapeMarker.gameObject.SetActive(false);
            if(arrivalCast)arrivalCast.SetActive(false);
            foreach(var fighter in parkFighters??new CitizenCombat[0])if(fighter){var actor=fighter.GetComponent<SiegeCoverActor>();if(actor)actor.Stop();}
        }
    }
}
