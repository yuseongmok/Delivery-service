using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeliveryService.Mok;
using DeliveryService.Yun.Audio;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace DeliveryService.Yun
{
    // Same mission component; saved HUD, battle pacing and checkpoint state live here.
    public sealed partial class ChapterThreeSiege
    {
        [Header("Shop defense encounter")]
        public GameObject battleHud, failurePanel;
        public Text battleSubtitle;
        public GameObject defenseWeaponHud;
        public Text defenseWeaponSlots,defenseWeaponAmmo;
        public Image defenseReloadFill;
        float battleSpeechUntil;string battleSpeechLine;
        void ShowBattleSpeech(string line,float seconds){
            if(!battleSubtitle)return;
            // Do not restart the same warning for each arriving vehicle.
            if(Time.time<battleSpeechUntil&&battleSpeechLine==line)return;
            battleSpeechLine=line;battleSubtitle.text=line;battleSpeechUntil=Time.time+seconds;
        }
        public Text battleTitle, battleClock, battleStatus, battleWarning, failureText;
        public Image defenseFill, dangerTint;
        public Button retryButton;
        public Transform mingiBattleStand, retryStand;
        public Transform[] mingiBattlePath;
        public float maximumDefense=100, breachDamage=25, breachPreparation=9, breachGrace=8;
        [Min(.1f)] public float vehicleBreachInterval=5, vehicleBreachDamage=8;
        float nextBreachAllowed;
        public float distantArrival=20, sideArrival=50, finalPressure=75;
        public float DefenseIntegrity {get; private set;}
        public int PlayerKnockdowns {get; private set;}
        public const int PlayerHitLimit=7;
        public int MingiShots {get; private set;}
        public int Breaches {get; private set;}
        public string FailureReason {get;private set;}
        public bool MingiReloading {get;private set;}
        readonly Dictionary<SiegeCoverActor,float> pressure=new Dictionary<SiegeCoverActor,float>();
        SoundHandle battleMusic=SoundHandle.Invalid;
        float nextMingiShot, sideOpening, warningUntil, lastBattleStage=-1;
        int mingiCorner;
        string tacticalWarning="";
        float Elapsed=>Mathf.Max(0,defenseSeconds-DefenseRemaining);
        bool SlotUnlocked(int slot)=>slot<3 || slot<5 && Elapsed>=distantArrival || slot==5 && Elapsed>=sideArrival || slot>=6 && Elapsed>=m2UnlockSeconds;

        void InitializeBattle()
        {
            RetreatShuttersClosed=false;player.GetComponent<PlayerWeapon>().SetSiegeLoadout(true);
            battleSpeechUntil=0;if(battleSubtitle)battleSubtitle.text="";
            ResetVehicleAssault();nextBreachAllowed=0;
            DismountM2();m2Heat=0;m2Overheated=false;m2Announced=false;
            DefenseIntegrity=maximumDefense;PlayerKnockdowns=0;Breaches=0;MingiShots=0;
            player.ResetAfterWaterRescue();mingiCorner=mingiBattlePath!=null && mingiBattlePath.Length>0?Enumerable.Range(0,mingiBattlePath.Length).OrderBy(i=>Vector3.Distance(previous.chapter.mingiActor.transform.position,mingiBattlePath[i].position)).First():0;
            pressure.Clear();FailureReason="";tacticalWarning=$"정면을 막으세요 · {PlayerHitLimit}회 피격 시 방어 실패";
            warningUntil=Time.time+6;lastBattleStage=-1;sideOpening=0;nextMingiShot=Time.time+2;
            if(failurePanel)failurePanel.SetActive(false);
            if(retryButton){retryButton.onClick.RemoveListener(RetryDefense);retryButton.onClick.AddListener(RetryDefense);}
            if(battleHud)battleHud.SetActive(true);
            battleMusic.Stop();battleMusic=GameplayAudio.StartShopDefenseMusic();
        }
        public bool RegisterPlayerHit(PlayerCombat target)
        {
            if(State!=Phase.Defending || player!=target)return false;
            PlayerKnockdowns++;
            if(PlayerKnockdowns<PlayerHitLimit)return false;
            FailDefense($"{PlayerHitLimit}회 피격되어 더 이상 버틸 수 없습니다.");return true;
        }
        public void ApplyBreach()
        {
            if(State!=Phase.Defending)return;
            if(HasVehicleAssault && Time.time<nextBreachAllowed)return;
            nextBreachAllowed=Time.time+vehicleBreachInterval;
            Breaches++;DefenseIntegrity=Mathf.Max(0,DefenseIntegrity-(HasVehicleAssault?vehicleBreachDamage:breachDamage));
            tacticalWarning="집중 사격! · 매장 방어력 감소";warningUntil=Time.time+3;
            GameplayAudio.ShopDefenseWarning();
            if(DefenseIntegrity<=0)FailDefense("매장 방어선이 무너졌습니다.");
        }
        void TickBattle()
        {
            int stage=Elapsed>=finalPressure?3:Elapsed>=sideArrival?2:Elapsed>=distantArrival?1:0;
            if(stage!=lastBattleStage){
                lastBattleStage=stage;
                tacticalWarning=stage==3?"차량 접근 중 · 마지막 공격을 막으세요":stage==2?"측면 셔터 개방 · 민기가 측면을 맡습니다":stage==1?"원거리 사수 합류 · 엄폐를 바꾸며 대응하세요":tacticalWarning;
                warningUntil=Time.time+5;if(stage>0)GameplayAudio.ShopDefenseWarning();
            }
            if(stage>=2 && additionalShutters.Length>0){sideOpening=Mathf.MoveTowards(sideOpening,1,Time.deltaTime/shutterCloseSeconds);additionalShutters[0].SetClosed(1-sideOpening);}
            foreach(var pair in coverActors.ToArray()){
                var actor=pair.Value;var enemy=pair.Key;
                if(!enemy || !actor || enemy.Health<=0 || enemy.Npc.IsDead){if(actor)pressure.Remove(actor);continue;}
                int slot=System.Array.IndexOf(defenseCoverPoints,actor.cover);
                if(slot==3 || slot==4 || !actor.AtCover || enemy.Npc.IsKnockedDown)continue;
                pressure.TryGetValue(actor,out float time);time+=Time.deltaTime;pressure[actor]=time;
                float deadline=breachGrace+(stage==3?breachPreparation*.75f:breachPreparation);
                if(time>=deadline){pressure[actor]=0;ApplyBreach();if(State!=Phase.Defending)return;}
            }
            TickMingi();
            if(Time.timeScale<=0){battleMusic.SetVolume(0);return;}
            battleMusic.SetVolume(Mathf.Lerp(.35f,.75f,Elapsed/Mathf.Max(1,defenseSeconds)));
        }
        void TickMingi()
        {
            var actor=previous.chapter.mingiActor;if(MingiWasShot||!actor || !mingiBattleStand)return;
            var agent=actor.GetComponent<NavMeshAgent>();
            if(Vector3.Distance(actor.transform.position,mingiBattleStand.position)>.65f){
                // Interior furniture is not represented by the outdoor navmesh.
                // Follow the saved capsule-checked shop route, as in the switch cinematic.
                if(agent && agent.enabled)agent.enabled=false;
                if(mingiBattlePath!=null && mingiBattlePath.Length>0){
                    while(mingiCorner<mingiBattlePath.Length-1 && Vector3.Distance(actor.transform.position,mingiBattlePath[mingiCorner].position)<.15f)mingiCorner++;
                    var goal=mingiBattlePath[Mathf.Min(mingiCorner,mingiBattlePath.Length-1)].position;var heading=Vector3.ProjectOnPlane(goal-actor.transform.position,Vector3.up);
                    if(heading.sqrMagnitude>.01f)actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(heading),200*Time.deltaTime);
                    actor.transform.position=Vector3.MoveTowards(actor.transform.position,goal,2.4f*Time.deltaTime);actor.walkSpeed=2.4f;
                }else actor.walkSpeed=0;
                return;
            }
            if(agent && agent.enabled && agent.isOnNavMesh){agent.isStopped=true;agent.ResetPath();}actor.walkSpeed=0;
            MingiReloading=Elapsed>=sideArrival && Mathf.Repeat(Elapsed-sideArrival,12)>6;
            var target=coverActors.Where(p=>p.Key && p.Key.Health>0 && p.Value).OrderByDescending(p=>p.Value.SideGuard).FirstOrDefault();
            if(!target.Key || !target.Value || !mingiPistol)return;
            var head=target.Key.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
            var delta=Vector3.ProjectOnPlane(head.position-actor.transform.position,Vector3.up);
            if(delta.sqrMagnitude>.01f)actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(delta),Time.deltaTime*200);
            if(MingiReloading || !target.Value.CanFire || Time.time<nextMingiShot)return;
            ArmedHandPose.Apply(actor.animator,mingiPistol.transform,head.position,true,false);
            var local=HandgunGeometry.Get(mingiPistol.transform).Muzzle;var origin=mingiPistol.transform.TransformPoint(local);
            var ray=head.position-origin;
            if(FirearmBallistics.Cast(origin,ray.normalized,ray.magnitude,actor.transform,out var block) && !block.transform.IsChildOf(target.Key.transform))return;
            nextMingiShot=Time.time+1.4f;MingiShots++;
            GunshotSound.Play(actor.gameObject,true);GunShotFeedback.Fire(mingiPistol.transform,local);
            PrologueTracer.Spawn(origin,head.position,new Color(1,.7f,.3f));
            target.Key.ReceiveBullet(player,ray.normalized,50);
        }
        void RefreshBattlePresentation()
        {
            bool active=State==Phase.Defending&&!busy;
            var weapon=player?player.GetComponent<PlayerWeapon>():null;
            if(defenseWeaponHud)defenseWeaponHud.SetActive(active&&!M2Mounted&&weapon&&weapon.HasInHand);
            if(weapon&&active&&!M2Mounted){
                if(defenseWeaponSlots)defenseWeaponSlots.text=(weapon.Equipped==WeaponKind.M107?"<color=#FFAA55>1  M107</color>    2  M249":"1  M107    <color=#FFAA55>2  M249</color>")+"\n휠 아래: 교체 · R: 장전";
                if(defenseWeaponAmmo)defenseWeaponAmmo.text=weapon.Switching?"무기 교체 중":weapon.Reloading?"장전 중…":$"{weapon.Ammo} / {weapon.MagazineSize}   ·   예비 무제한";
                if(defenseReloadFill){defenseReloadFill.gameObject.SetActive(weapon.Reloading);defenseReloadFill.fillAmount=weapon.ReloadProgress;}
            }
            if(battleSubtitle){battleSubtitle.gameObject.SetActive(active&&Time.time<battleSpeechUntil);if(!active)battleSpeechUntil=0;}
            if(battleHud)battleHud.SetActive(active || State==Phase.Failed);
            if(!active && State!=Phase.Failed)return;
            if(Time.timeScale<=0)battleMusic.SetVolume(0);
            if(battleTitle)battleTitle.text=State==Phase.Failed?"매장 방어 실패":"매장 방어";
            if(battleClock)battleClock.text=HasVehicleAssault?(LastBeltActive?"마지막 탄띠":Elapsed<m2UnlockSeconds?"정면 방어":!M2Mounted?"M2 중기관총 탑승 [F]":$"차량 격파 {AssaultWrecks} / {assaultVehicles.Length}"):$"{Mathf.CeilToInt(DefenseRemaining)/60:00}:{Mathf.CeilToInt(DefenseRemaining)%60:00}";
            if(battleStatus)battleStatus.text=$"방어력 {Mathf.CeilToInt(DefenseIntegrity)} / {Mathf.CeilToInt(maximumDefense)}    피격 {PlayerKnockdowns} / {PlayerHitLimit}";
            if(defenseFill){defenseFill.fillAmount=DefenseIntegrity/Mathf.Max(1,maximumDefense);defenseFill.color=DefenseIntegrity<=35?new Color(1,.23f,.15f):new Color(1,.55f,.2f);}
            float worst=pressure.Count>0?pressure.Values.Max():0;
            string imminent=worst>=breachGrace?$"정면 사격 압박! · {Mathf.Max(1,Mathf.CeilToInt(breachGrace+(Elapsed>=finalPressure?breachPreparation*.75f:breachPreparation)-worst))}초 안에 가까운 적을 처치하세요":"";
            if(battleWarning)battleWarning.text=State==Phase.Failed?"":Time.time<warningUntil?tacticalWarning:imminent.Length>0?imminent:MingiReloading?"민기 재장전 중 · 측면을 지원하세요":"1 M107 · 2 M249 / 적의 진입 저지";
            if(dangerTint)dangerTint.color=new Color(.8f,.06f,.02f,Mathf.Max(active && (DefenseIntegrity<=35 || worst>=breachGrace)?(.035f+.025f*Mathf.Sin(Time.time*7)):0,active?Mathf.Max(0,.18f-(Time.time-m2HitAt)*.6f):0));
            if(retryButton)retryButton.interactable=!player.IsDown;
            if(State==Phase.Failed && move)move.isControllable=false;
            if(active && !MingiWasShot && previous.chapter.mingiActor && mingiPistol && mingiBattleStand && Vector3.Distance(previous.chapter.mingiActor.transform.position,mingiBattleStand.position)<.7f){
                var enemy=coverActors.Where(p=>p.Key && p.Key.Health>0 && p.Value).OrderByDescending(p=>p.Value.SideGuard).FirstOrDefault().Key;
                if(enemy)ArmedHandPose.Apply(previous.chapter.mingiActor.animator,mingiPistol.transform,enemy.transform.position+Vector3.up*1.4f,!MingiReloading,false);
            }
        }
        public void FailDefense(string reason)
        {
            if(State!=Phase.Defending)return;
            PauseVehicleAssault();DismountM2();State=Phase.Failed;FailureReason=reason;busy=true;
            foreach(var actor in coverActors.Values)if(actor){actor.Stop();actor.enabled=false;}
            StopBattlePresentation();Lock();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            if(failureText)failureText.text=reason+"\n총격전 시작부터 다시 도전할 수 있습니다.";
            if(failurePanel)failurePanel.SetActive(true);
        }
        public void RetryDefense(){if(State==Phase.Failed && !player.IsDown)StartCoroutine(RetryBattle());}
        IEnumerator RetryBattle()
        {
            if(failurePanel)failurePanel.SetActive(false);
            var fade=previous.chapter.blackout;var original=fade?fade.color:Color.clear;if(fade)fade.color=Color.black;
            yield return null;
            foreach(var enemy in replacements)if(enemy)Destroy(enemy.gameObject);
            replacements.Clear();attackers.Clear();coverActors.Clear();occupiedSlots.Clear();vacantSince.Clear();
            var cc=player.GetComponent<CharacterController>();cc.enabled=false;player.transform.SetPositionAndRotation(retryStand.position+Vector3.up*1.04f,retryStand.rotation);cc.enabled=true;
            player.View.transform.localRotation=Quaternion.identity;player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
            player.ResetAfterWaterRescue();player.GetComponent<PlayerWeapon>().Equip(selected);
            SetFrontClosed(0);additionalShutters[0].SetClosed(1);SetBattleCoverVisible(true);HideCivilians();
            DefenseRemaining=defenseSeconds;State=Phase.Defending;busy=false;Unlock();move.enabled=true;move.isControllable=true;var look=player.GetComponentInChildren<CameraMove>(true);if(look)look.enabled=true;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
            InitializeBattle();FillAttackers();
            for(float t=0;t<.3f;t+=Time.deltaTime){if(fade)fade.color=Color.Lerp(Color.black,original,t/.3f);yield return null;}if(fade)fade.color=original;
        }
        void StopBattlePresentation()
        {
            if(player)player.GetComponent<PlayerWeapon>()?.SetSiegeLoadout(false);
            if(defenseWeaponHud)defenseWeaponHud.SetActive(false);
            if(battleSubtitle)battleSubtitle.gameObject.SetActive(false);
            battleMusic.Stop();battleMusic=SoundHandle.Invalid;
            if(battleHud)battleHud.SetActive(false);if(dangerTint)dangerTint.color=Color.clear;
            if(previous && previous.chapter && previous.chapter.mingiActor){var actor=previous.chapter.mingiActor;actor.walkSpeed=0;var agent=actor.GetComponent<NavMeshAgent>();if(agent && agent.enabled && agent.isOnNavMesh)agent.isStopped=true;}
        }
    }
}
