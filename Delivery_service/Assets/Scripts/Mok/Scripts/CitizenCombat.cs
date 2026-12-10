using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Mok {
// 시민 프리팹에만 적용하며 경찰과 강도의 기존 동작은 유지한다.
[RequireComponent(typeof(NPCControl))]
public sealed class CitizenCombat : MonoBehaviour {
    public int maximumHealth = 100;
    public bool missionEnemy;
    [Tooltip("총격전용으로 지정한 적만 권총을 사용합니다.")] public bool usesFirearm;
    public float chaseSpeed = 4.5f, punchRange = 2.8f, punchCooldown = 1.4f;
    public float attackStartRange=2.6f, combatSpacing=2.2f;
    public int punchDamage = 10;
    public float knockdownSeconds = 3f;
    public int Health { get; private set; }
    public float RobberyReadyAt { get; private set; } = float.NegativeInfinity;
    DayNightCycle clock;
    public float GameMinute => clock!=null?Time.time*Mathf.Max(1,clock.timeMultiplier)/60f:0;
    public bool WasRobbed => clock!=null&&GameMinute<RobberyReadyAt;
    public bool CanBePickpocketed => GameModeSession.IsChallenge&&GetComponent<RacerNPCInteraction>()==null&&!missionEnemy&&GetComponent<SlumRobberCombat>()==null&&clock!=null&&!StoryTutorial.Active&&!WasRobbed&&Health>0&&!npc.IsDead&&!npc.IsKnockedDown;
    public bool IsAggressive => target != null && Health > 0 && !npc.IsDead;
    public bool IsPunching => punching;
    public NPCControl Npc => npc;
    public bool ExternalAttackControl {get;set;}
    bool VenueFrozen=>ExternalAttackControl&&missionEnemy&&VenueFinale.Active&&transform.IsChildOf(VenueFinale.Current.transform);
    NPCControl npc; NavMeshAgent agent; Animator animator; PlayerCombat target;
    float nextPunch, repath, punchStarted, oldSpeed, oldStopping; int oldMask;
    NavMeshPath pursuitPath;
    bool hasMoveSpeed,hasWalking,hasRunRate;
    bool punching; Transform upper, lower, hand, leftUpper, leftLower, leftHand;
    void Awake() {
        HeadHitbox.Attach(gameObject);
        pursuitPath=new NavMeshPath();
        if(!GetComponent<EnemyLocationMarker>())gameObject.AddComponent<EnemyLocationMarker>();
        npc=GetComponent<NPCControl>();agent=GetComponent<NavMeshAgent>();animator=GetComponentInChildren<Animator>(true);
        clock=FindFirstObjectByType<DayNightCycle>();Health=maximumHealth; oldSpeed=agent.speed;oldStopping=agent.stoppingDistance;oldMask=agent.areaMask;
        var bones=GetComponentsInChildren<Transform>();
        upper=bones.FirstOrDefault(t=>t.name=="Upper Arm.R");lower=bones.FirstOrDefault(t=>t.name=="Lower Arm.R");hand=bones.FirstOrDefault(t=>t.name=="Hand.R");
        leftUpper=bones.FirstOrDefault(t=>t.name=="Upper Arm.L");leftLower=bones.FirstOrDefault(t=>t.name=="Lower Arm.L");leftHand=bones.FirstOrDefault(t=>t.name=="Hand.L");
        if(animator!=null){animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var parameters=animator.parameters;hasMoveSpeed=parameters.Any(p=>p.name=="MoveSpeed"&&p.type==AnimatorControllerParameterType.Float);hasWalking=parameters.Any(p=>p.name=="IsWalking"&&p.type==AnimatorControllerParameterType.Bool);hasRunRate=parameters.Any(p=>p.name=="RunRate"&&p.type==AnimatorControllerParameterType.Float);
            if(animator.isHuman){upper=animator.GetBoneTransform(HumanBodyBones.RightUpperArm);lower=animator.GetBoneTransform(HumanBodyBones.RightLowerArm);hand=animator.GetBoneTransform(HumanBodyBones.RightHand);leftUpper=animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);leftLower=animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);leftHand=animator.GetBoneTransform(HumanBodyBones.LeftHand);}
        }
    }
    public bool Pickpocket(PlayerCombat player) {
        if(!CanBePickpocketed || player==null || !player.CanAct || MoneyManager.Instance==null)return false;
        if(Vector3.Distance(player.transform.position,transform.position)>2.6f)return false;
        RobberyReadyAt=GameMinute+30f;int reward=Random.Range(100,5001);IncomeFeedback.AddPickpocketIncome(reward);ShopReputation.Instance.Penalize(false);
        Provoke(player);return true;
    }
    public void Provoke(PlayerCombat player) {
        if(Health<=0||npc.IsDead)return;
        if(usesFirearm&&!GetComponent<GangFirearm>())gameObject.AddComponent<GangFirearm>();
        target=player;npc.ExternalControl=true;agent.areaMask=NavMesh.AllAreas;agent.speed=chaseSpeed;agent.stoppingDistance=combatSpacing;nextPunch=Time.time+.5f;
    }
    // 레이서를 때리면 레이스·대화 진행이 끊기므로 레이서는 맞지 않는다.
    bool IsRacer=>GetComponent<RacerNPCInteraction>()!=null;
    public bool ReceiveKick(PlayerCombat player,Vector3 direction,int damage) {
        if(IsRacer)return false;
        var prisonGuard=GetComponent<PrisonGuard>();if(prisonGuard){prisonGuard.Attacked(player);return true;}
        if(ParkEscapeSequence.Protects(this)){return ReceiveProtectedHit(direction);}
        if(!GetComponent<StunStars>())gameObject.AddComponent<StunStars>();
        if(player==null||damage<=0||Health<=0||npc.IsDead)return false;
        bool alreadyDown=npc.IsKnockedDown;
        var patrol=GetComponent<VenuePatrolGuard>();if(!alreadyDown&&patrol&&patrol.HandleStealthStrike(player,direction))return true;
        Health=Mathf.Max(0,Health-damage);CombatHitMarker.Confirm(player,Health==0);punching=false;Provoke(player);
        CitizenDominoContact.Arm(this,player,Time.time+1.2f);
        if(Health==0){target=null;npc.Die(direction,22f);if(!missionEnemy&&GetComponent<SlumRobberCombat>()==null)CitizenCrime.ReportPlayerKill(npc);return true;}
        if(alreadyDown){DownedHitFeedback.Apply(npc,direction);return true;}
        npc.KnockDown(direction,7f);StartCoroutine(GetUp());return true;
    }
    // 이 이상의 피해는 3챕터 가게 총격전의 '두 발에 쓰러짐' 규칙을 건너뛴다.
    public const int Lethal = 999;
    public bool ReceiveBullet(PlayerCombat player,Vector3 direction,int damage){
        if(IsRacer)return false;
        var prisonGuard=GetComponent<PrisonGuard>();if(prisonGuard){prisonGuard.Attacked(player);return true;}
        if(ParkEscapeSequence.Protects(this)){return ReceiveProtectedHit(direction);}
        if(player==null||damage<=0||Health<=0||npc.IsDead)return false;
        var siege=GetComponent<DeliveryService.Yun.SiegeCoverActor>();
        if(siege){int scaled=siege.RegisterBulletHit(Health);if(damage<Lethal)damage=scaled;}
        if(!GetComponent<StunStars>())gameObject.AddComponent<StunStars>();
        Health=Mathf.Max(0,Health-damage);CombatHitMarker.Confirm(player,Health==0);punching=false;Provoke(player);
        if(Health==0){target=null;npc.Die(direction,7f);if(!missionEnemy&&GetComponent<SlumRobberCombat>()==null)CitizenCrime.ReportPlayerKill(npc);return true;}
        if(siege){siege.ReactToHit();return true;}
        if(npc.IsKnockedDown){DownedHitFeedback.Apply(npc,direction);return true;}
        npc.KnockDown(direction,4);StartCoroutine(GetUp());return true;
    }
    float protectedRecoveryUntil;
    bool ReceiveProtectedHit(Vector3 direction){if(npc.IsDead||npc.IsKnockedDown||Time.time<protectedRecoveryUntil)return false;punching=false;GetComponent<ParkCoverActor>().Stop();if(!GetComponent<StunStars>())gameObject.AddComponent<StunStars>();npc.KnockDown(direction,4);StartCoroutine(ProtectedGetUp());return true;}
    // 공원 총격전에서 맞은 조직원은 쓰러진 뒤 사라진다(숨어만 있으면 포위되도록 수를 줄일 수단).
    IEnumerator ProtectedGetUp(){yield return new WaitForSeconds(2f);if(missionEnemy&&ParkEscapeSequence.Protects(this)){Destroy(gameObject);yield break;}while(!npc.IsDead&&!npc.RecoverFromKnockDown())yield return new WaitForSeconds(.3f);protectedRecoveryUntil=Time.time+1.5f;nextPunch=Time.time+1;repath=0;}
    // 탈출 차량에 부딪힌 임무 조직원만 체력을 차감한다. 시민 사고에는 적용하지 않는다.
    public void ReceiveEscapeImpact(int damage,Vector3 direction){
        if(!missionEnemy||Health<=0||npc.IsDead)return;
        Health=Mathf.Max(0,Health-Mathf.Max(0,damage));punching=false;
        if(Health==0){target=null;npc.Die(direction,0);Destroy(gameObject,4.5f);}
    }
    IEnumerator GetUp() {
        yield return new WaitForSeconds(knockdownSeconds);
        // 착지점이 일시적으로 NavMesh 밖이면 다시 시도한다.
        var prisonBrawler=GetComponentInParent<PrisonBrawler>();
        while(!npc.IsDead && !(prisonBrawler?prisonBrawler.RecoverOnSameFloor():npc.RecoverFromKnockDown()))yield return new WaitForSeconds(.5f);
        if(!npc.IsDead){nextPunch=Time.time+1f;repath=0;}
    }
    // 경찰 체포 뒤 시비가 붙은 시민을 평소 상태로 되돌린다.
    public void ResetAfterArrest() { if(missionEnemy||npc.IsDead)return; EndFight(); Health=maximumHealth; }
    public void EndFight() {
        target=null;punching=false;npc.ExternalControl=false;
        if(agent!=null){agent.speed=oldSpeed;agent.stoppingDistance=oldStopping;agent.areaMask=oldMask;if(agent.enabled&&agent.isOnNavMesh){agent.isStopped=false;agent.ResetPath();}}
    }
    void Update() {
        if(ExternalAttackControl){if(VenueFrozen&&agent.enabled&&agent.isOnNavMesh)agent.isStopped=true;return;}
        if(npc.IsDead){punching=false;return;}
        if(!IsAggressive||npc.IsKnockedDown)return;
        if(target.IsDown){if(agent.enabled&&agent.isOnNavMesh)agent.isStopped=true;return;}
        if(!agent.enabled||!agent.isOnNavMesh)return;
        if(usesFirearm){var firearm=GetComponent<GangFirearm>();if(firearm&&firearm.enabled&&firearm.Tick(target,agent)){UpdateCombatAnimation();return;}}
        float distance=Vector3.Distance(transform.position,target.transform.position);
        if(!punching && Time.time>=repath){repath=Time.time+.2f;agent.speed=chaseSpeed;agent.isStopped=false;
            if(target.RiddenBike){repath=Time.time+.5f;MountedTargetPath.Set(agent,target.transform.position);}
            else {
                var controller=target.GetComponent<CharacterController>();
                Vector3 feet=target.transform.position;
                if(controller)feet=target.transform.TransformPoint(controller.center)-Vector3.up*(controller.height*Mathf.Abs(target.transform.lossyScale.y)*.5f-.1f);
                if(NavMesh.SamplePosition(feet,out var dest,3f,agent.areaMask)||NavMesh.SamplePosition(target.transform.position,out dest,3f,agent.areaMask)){
                    // 도시 전체의 비동기 경로 요청에 임무 추격이 밀리지 않도록 소수의 임무 적만 즉시 경로를 구한다.
                    if(missionEnemy){repath=Time.time+.45f;if(!agent.hasPath||Vector3.Distance(agent.destination,dest.position)>.75f){if(agent.CalculatePath(dest.position,pursuitPath)&&pursuitPath.status==NavMeshPathStatus.PathComplete){agent.ResetPath();agent.SetPath(pursuitPath);}}}
                    else if(!agent.pathPending)agent.SetDestination(dest.position);
                }
            }
        }
        if(distance<punchRange+.4f){Vector3 dir=target.transform.position-transform.position;dir.y=0;if(dir.sqrMagnitude>.01f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(dir),540f*Time.deltaTime);}
        if(!punching&&distance<=attackStartRange&&Time.time>=nextPunch&&target.CanReceiveHit)StartCoroutine(Punch());
        UpdateCombatAnimation();
    }
    // 이동 컨트롤러에 실제로 있는 매개변수만 갱신한다. RunRate가 0이면 달리기 자세가 멈춘다.
    void UpdateCombatAnimation(){
        // 순찰·원거리 강도처럼 별도 AI가 제어하는 동작은 덮어쓰지 않는다.
        if(ExternalAttackControl&&!VenueFrozen)return;
        if(!animator||!animator.enabled||npc.IsKnockedDown||npc.IsDead)return;
        if(!IsAggressive&&!missionEnemy)return;
        float speed=!punching&&!ExternalAttackControl&&agent.enabled&&agent.isOnNavMesh?agent.velocity.magnitude:0;
        animator.speed=1;
        if(hasMoveSpeed)animator.SetFloat("MoveSpeed",speed);
        if(hasWalking)animator.SetBool("IsWalking",speed>.15f);
        if(hasRunRate)animator.SetFloat("RunRate",Mathf.Clamp(speed/4.2f,.8f,1.3f));
    }
    IEnumerator Punch() {
        punching=true;punchStarted=Time.time;nextPunch=Time.time+punchCooldown;agent.isStopped=true;
        yield return new WaitForSeconds(.38f);
        if(punching&&!npc.IsKnockedDown&&!npc.IsDead&&target!=null&&target.CanReceiveHit){
            Vector3 start=transform.position+Vector3.up*1.2f,end=target.transform.position+Vector3.up*1.1f;
            Vector3 delta=end-start;
            if(delta.magnitude<=punchRange&&Vector3.Dot(transform.forward,delta.normalized)>.3f&&ClearLine(start,end))target.ReceivePunch(punchDamage,transform.forward,GetComponent<SlumRobberCombat>()!=null);
        }
        yield return new WaitForSeconds(.4f);punching=false;
        if(agent.enabled&&agent.isOnNavMesh)agent.isStopped=false;
    }
    bool ClearLine(Vector3 from,Vector3 to) {
        return !Physics.RaycastAll(from,(to-from).normalized,(to-from).magnitude,~0,QueryTriggerInteraction.Ignore).Any(h=>!h.transform.IsChildOf(transform)&&!h.transform.IsChildOf(target.transform)&&!(target.RiddenBike&&h.transform.IsChildOf(target.RiddenBike.transform)));
    }
    // 기존 뼈대를 조정하며 팀원의 걷기 Animator와 컨트롤러는 교체하지 않는다.
    void LateUpdate(){
        UpdateCombatAnimation();
        if(ExternalAttackControl)return;
        if(!IsAggressive||npc.IsKnockedDown||npc.IsDead||animator==null||!animator.enabled)return;
        float t=punching?Time.time-punchStarted:0;
        float thrust=punching?(t<.28f?0:t<.40f?Mathf.InverseLerp(.28f,.40f,t):1-Mathf.InverseLerp(.40f,.72f,t)):0;
        AimArm(leftUpper,leftLower,leftHand,transform.position+transform.rotation*new Vector3(-.18f,1.35f,.27f),-1);
        AimArm(upper,lower,hand,transform.position+transform.rotation*new Vector3(.18f,1.3f,Mathf.Lerp(.18f,.85f,thrust)),1);
    }
    void AimArm(Transform a,Transform b,Transform c,Vector3 goal,float side){
        if(a==null||b==null||c==null)return;
        float l1=Vector3.Distance(a.position,b.position),l2=Vector3.Distance(b.position,c.position);
        Vector3 d=goal-a.position;float distance=Mathf.Clamp(d.magnitude,.03f,l1+l2-.005f);Vector3 axis=d.normalized;
        float x=(l1*l1-l2*l2+distance*distance)/(2*distance),h=Mathf.Sqrt(Mathf.Max(0,l1*l1-x*x));
        Vector3 bend=Vector3.ProjectOnPlane(transform.right*side-Vector3.up*.7f,axis).normalized;
        Vector3 elbow=a.position+axis*x+bend*h;
        a.rotation=Quaternion.FromToRotation(b.position-a.position,elbow-a.position)*a.rotation;
        b.rotation=Quaternion.FromToRotation(c.position-b.position,goal-b.position)*b.rotation;
    }
}
}

