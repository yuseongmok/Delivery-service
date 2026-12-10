using UnityEngine; using DeliveryService.Mok;
using UnityEngine.AI;
namespace DeliveryService.Yun {
// Chapter 1 cover movement adapted for the shop: shoot only after the current pose is ready.
[DefaultExecutionOrder(2050)]
public sealed class SiegeCoverActor : MonoBehaviour {
 public const float PlayerHitAssistRadius=.18f;
 // A shot-only tolerance: never alter walking, physics or enemy bullet colliders.
 public static bool CastPlayerShot(Vector3 origin,Vector3 direction,float distance,Transform owner,out RaycastHit hit){
  bool found=FirearmBallistics.Cast(origin,direction,distance,owner,out hit);
  if(found && hit.collider.GetComponentInParent<SiegeCoverActor>())return true;
  var candidates=Physics.SphereCastAll(origin,PlayerHitAssistRadius,direction,found?Mathf.Min(distance,hit.distance):distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide);
  System.Array.Sort(candidates,(a,b)=>a.distance.CompareTo(b.distance));
  foreach(var candidate in candidates){
   var actor=candidate.collider.GetComponentInParent<SiegeCoverActor>();
   if(!actor || !actor.isActiveAndEnabled || !actor.combat || actor.combat.Health<=0 || actor.combat.Npc.IsDead || actor.combat.Npc.IsKnockedDown || actor.AtCover && !actor.CanFire)continue;
   var line=candidate.point-origin;
   if(line.sqrMagnitude<.0001f)continue;
   // The enlarged sweep must still have a clear ray to the actual target surface.
   if(FirearmBallistics.Cast(origin,line.normalized,line.magnitude+.03f,owner,out var direct) && direct.collider.GetComponentInParent<SiegeCoverActor>()==actor){hit=direct;return true;}
  }
  return found;
 }
 public Transform cover;public float phase;
 public bool SideGuard; public Transform combatTarget;
 public CitizenCombat opposingActor;
 [Min(1)] public float firingRange=40;
 public int Shots {get;private set;}
 public int BulletHits {get;private set;}
 public int RegisterBulletHit(int health){BulletHits++;return BulletHits>=2?health:Mathf.Max(1,health/2);}
 float nextShot;
 void Shoot(){
  if(!gun || !gun.gun || !playerTarget || !playerTarget.View || !playerTarget.CanReceiveHit)return;
  var target=combatTarget?combatTarget.position:playerTarget.View.transform.position;
  var flat=Vector3.ProjectOnPlane(target-transform.position,Vector3.up);
  if(Vector3.Angle(transform.forward,flat)>15)return;
  // Use the same rig, muzzle, obstruction test and damage receiver as Chapter 1.
  // Apply the current standing pose before reading the muzzle, never last frame's pose.
  ArmedHandPose.Apply(animator,gun.gun,target,true,false);
  var muzzle=HandgunGeometry.Get(gun.gun).Muzzle;
  var start=gun.gun.TransformPoint(muzzle);var delta=target-start;
  if(delta.magnitude>firingRange || Time.time<nextShot)return;
  if(FirearmBallistics.Cast(start,delta.normalized,delta.magnitude,transform,out var obstruction) && !IsPlayer(obstruction.transform))return;
  nextShot=Time.time+(opposingActor ? .32f+Random.value*.25f : 2.6f+Random.value);Shots++;
  GunshotSound.Play(gameObject,true);GunShotFeedback.Fire(gun.gun,muzzle);
  var siege=GetComponentInParent<ChapterThreeSiege>();
  float accuracy=opposingActor?.12f:siege&&siege.M2Suppressing?siege.suppressedEnemyAccuracy:.35f;
  bool hit=Random.value<accuracy;var end=target+(hit?Vector3.zero:transform.right*.9f);
  if(FirearmBallistics.Cast(start,(end-start).normalized,Vector3.Distance(start,end),transform,out var wall)){
   BulletImpactFeedback.Play(wall);if(!IsPlayer(wall.transform)){end=wall.point;hit=false;}
  }
  PrologueTracer.Spawn(start,end,new Color(1,.65f,.2f));
  if(hit && opposingActor)opposingActor.ReceiveEscapeImpact(10,delta.normalized);
  else if(hit && !SideGuard)playerTarget.ReceiveBullet(delta.normalized);
 }
 bool IsPlayer(Transform hit){
  if(opposingActor)return hit.IsChildOf(opposingActor.transform);
  if(combatTarget){var actor=combatTarget.GetComponentInParent<AftermathActor>();return actor && hit.IsChildOf(actor.transform);}
  return playerTarget && (hit.IsChildOf(playerTarget.transform)||(playerTarget.RiddenBike&&hit.IsChildOf(playerTarget.RiddenBike.transform)));
 }
 Vector3 CoverPosition{get{var siege=GetComponentInParent<ChapterThreeSiege>();return siege?siege.ExteriorFiringPoint(cover.position):cover.position;}}
 public bool AtCover=>cover&&Vector3.ProjectOnPlane(transform.position-CoverPosition,Vector3.up).magnitude<.65f;
 public bool CanFire{get;private set;}
 public bool DialoguePaused {get;set;}
 CitizenCombat combat;NavMeshAgent agent;Animator animator;GangFirearm gun;
 Transform hips,leftThigh,leftShin,leftFoot,rightThigh,rightShin,rightFoot;
 Vector3 hipRest;Quaternion[] rotations;Transform[] legs;bool posed;float crouch;bool activePose;
 NavMeshPath path;int corner;float nextPath;bool requested,allow;PlayerCombat playerTarget;
 void Awake(){combat=GetComponent<CitizenCombat>();agent=GetComponent<NavMeshAgent>();animator=GetComponentInChildren<Animator>();path=new NavMeshPath();
  if(animator&&animator.isHuman){hips=animator.GetBoneTransform(HumanBodyBones.Hips);leftThigh=animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);leftShin=animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);leftFoot=animator.GetBoneTransform(HumanBodyBones.LeftFoot);rightThigh=animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);rightShin=animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);rightFoot=animator.GetBoneTransform(HumanBodyBones.RightFoot);legs=new[]{leftThigh,leftShin,leftFoot,rightThigh,rightShin,rightFoot};rotations=new Quaternion[6];}}
 void Update(){RestorePose();if(DialoguePaused){Stop();return;}if(requested&&Time.timeScale>0)Step(allow,playerTarget);}
 public void Tick(bool allowFire,PlayerCombat player){requested=true;allow=allowFire;playerTarget=player;}
 void Step(bool allowFire,PlayerCombat player){
  activePose=true;CanFire=false;if(combat){combat.ExternalAttackControl=true;combat.Npc.ExternalControl=true;gun=GetComponent<GangFirearm>();if(gun)gun.LowerWeapon();if(combat.Health<=0||combat.Npc.IsDead||combat.Npc.IsKnockedDown){crouch=0;return;}}
  if(!cover)return;
  if(!AtCover){crouch=Mathf.MoveTowards(crouch,0,Time.deltaTime*4);Move();return;}
  if(agent&&agent.enabled&&agent.isOnNavMesh){agent.isStopped=true;agent.ResetPath();}Speed(0);
  var aim=combatTarget?combatTarget.position:player?player.View.transform.position:cover.position+cover.forward*10;
  if(!combat)aim=cover.position+cover.forward*10;
  var d=Vector3.ProjectOnPlane(aim-transform.position,Vector3.up);if(d.sqrMagnitude>.01f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(d),Time.deltaTime*180);
  bool expose=allowFire&&Mathf.Repeat(Time.time+phase,opposingActor?3.2f:5.4f)>(opposingActor ? .65f : 3.1f);
  crouch=Mathf.MoveTowards(crouch,expose?0:1,Time.deltaTime*3.5f);CanFire=expose&&crouch<.08f;
  // Shooting is deferred until LateUpdate, after the standing/crouching pose.
 }
 void Move(){if(agent&&agent.enabled&&agent.isOnNavMesh){agent.isStopped=false;agent.speed=3.8f;agent.stoppingDistance=.15f;if(!agent.hasPath||Time.time>nextPath){agent.SetDestination(CoverPosition);nextPath=Time.time+.6f;}Speed(agent.velocity.magnitude);return;}
  if(Time.time>nextPath){NavMesh.CalculatePath(transform.position,CoverPosition,NavMesh.AllAreas,path);corner=1;nextPath=Time.time+1;}
  if(path.status!=NavMeshPathStatus.PathComplete||path.corners.Length<2){Speed(0);return;}
  while(corner<path.corners.Length-1&&Vector3.Distance(transform.position,path.corners[corner])<.2f)corner++;
  var goal=path.corners[Mathf.Min(corner,path.corners.Length-1)];var delta=Vector3.ProjectOnPlane(goal-transform.position,Vector3.up);if(delta.sqrMagnitude>.01f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),Time.deltaTime*220);transform.position=Vector3.MoveTowards(transform.position,goal,Time.deltaTime*3);Speed(3);
 }
 void Speed(float v){if(!animator)return;foreach(var p in animator.parameters){if(p.name=="MoveSpeed")animator.SetFloat(p.name,v);else if(p.name=="IsWalking")animator.SetBool(p.name,v>.1f);else if(p.name=="RunRate")animator.SetFloat(p.name,Mathf.Clamp(v/4.2f,.8f,1.3f));}}
 float lastHit=-10;
 public void ReactToHit(){lastHit=Time.time;}
 void LateUpdate(){if(animator&&animator.isHuman&&animator.enabled&&Time.time-lastHit<.25f){var chest=animator.GetBoneTransform(HumanBodyBones.Chest);if(chest)chest.localRotation*=Quaternion.Euler(-8*Mathf.Sin((Time.time-lastHit)/.25f*Mathf.PI),0,0);}
if(activePose && CanFire && Time.timeScale>0 && combat && !combat.Npc.IsKnockedDown && !combat.Npc.IsDead) Shoot();
if(!activePose||!hips||!animator.enabled||crouch<=0||combat&&(combat.Npc.IsKnockedDown||combat.Npc.IsDead))return;
  hipRest=hips.localPosition;for(int i=0;i<legs.Length;i++)rotations[i]=legs[i].localRotation;var lf=leftFoot.position;var rf=rightFoot.position;var lr=leftFoot.rotation;var rr=rightFoot.rotation;
  hips.position-=Vector3.up*(.57f*crouch);Bend(leftThigh,leftShin,leftFoot,lf);Bend(rightThigh,rightShin,rightFoot,rf);leftFoot.rotation=lr;rightFoot.rotation=rr;posed=true;
  // 총의 월드 위치도 낮아진 손을 따라가게 해 엄폐 중 공중에 남지 않도록 한다.
  if(gun&&gun.gun)ArmedHandPose.Apply(animator,gun.gun,playerTarget?playerTarget.View.transform.position:transform.position+transform.forward*10,CanFire,false);
 }
 void Bend(Transform a,Transform b,Transform c,Vector3 target){float l1=Vector3.Distance(a.position,b.position),l2=Vector3.Distance(b.position,c.position);var delta=target-a.position;float length=Mathf.Clamp(delta.magnitude,.01f,l1+l2-.001f);var axis=delta.normalized;float x=(l1*l1-l2*l2+length*length)/(2*length);float h=Mathf.Sqrt(Mathf.Max(0,l1*l1-x*x));var knee=a.position+axis*x+Vector3.ProjectOnPlane(transform.forward,axis).normalized*h;a.rotation=Quaternion.FromToRotation(b.position-a.position,knee-a.position)*a.rotation;b.rotation=Quaternion.FromToRotation(c.position-b.position,target-b.position)*b.rotation;}
 void RestorePose(){if(!posed||!hips)return;hips.localPosition=hipRest;for(int i=0;i<legs.Length;i++)if(legs[i])legs[i].localRotation=rotations[i];posed=false;}
 public void Stop(){requested=false;RestorePose();activePose=false;crouch=0;CanFire=false;if(gun)gun.LowerWeapon();if(agent&&agent.enabled&&agent.isOnNavMesh){agent.isStopped=true;agent.ResetPath();}Speed(0);}
 void OnDisable(){Stop();}
}
}
