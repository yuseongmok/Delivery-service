using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Mok
{
    public sealed class PrisonGuard : MonoBehaviour
    {
        public Transform[] route;
        public Transform gun;
        public bool infirmaryWatch;
        public bool holdPost;
        [HideInInspector] public bool receivingMeal;
        public Vector3 postPosition;
        public float postYaw;
        public Bounds restrictedArea = new Bounds(new Vector3(-30, 2, 4), new Vector3(26, 5, 22));
        public float sightRange = 10, sightAngle = 65, noticeSeconds = 1.5f;
        [Min(1)] public float distractionSeconds = 20;
        public float Suspicion { get; private set; }
        NavMeshAgent agent;
        NPCControl npc;
        Animator animator;
        int waypoint;
        float waitUntil, distractedUntil;
        Vector3 distraction;
        bool shooting;float nextShot;
        public bool IsAggressive=>shooting;
        public int ShotsFired {get;private set;}
        float nextThink, lastThink, yieldUntil, nextYield, patrolStuckTimer;
        Vector3 lastPatrolCheckPos;
        NavMeshPath yieldPath;
        static readonly int MoveSpeed = Animator.StringToHash("MoveSpeed");
        void EnsureRefs()
        {
            if (yieldPath == null) yieldPath = new NavMeshPath();
            if (!agent) agent = GetComponent<NavMeshAgent>();
            if (!npc) npc = GetComponent<NPCControl>();
            if (!animator) animator = GetComponentInChildren<Animator>();
        }
        void OnEnable()
        {
            EnsureRefs();
            if (npc) npc.ExternalControl = true;
            patrolStuckTimer = 0f;
            lastPatrolCheckPos = transform.position;
            nextThink = Time.time;
            lastThink = Time.time;
        }
        void Start()
        {
            EnsureRefs();
            if (npc) npc.ExternalControl = true;
            if (agent)
            {
                agent.speed = Random.Range(1.65f, 1.95f);
                agent.stoppingDistance = .25f;
                agent.isStopped = false;
            }
            patrolStuckTimer = 0f;
            lastPatrolCheckPos = transform.position;
            nextThink = Time.time + Random.Range(0f, .15f); lastThink = Time.time;
        }
        public void ResetWatch()
        {
            EnsureRefs();
            shooting=false;Suspicion=0;distractedUntil=0;waitUntil=0;yieldUntil=0;patrolStuckTimer=0;
            lastPatrolCheckPos=transform.position;nextShot=Time.time+1;nextThink=Time.time;
            if(npc)npc.ExternalControl=true;
            if(agent&&agent.enabled&&agent.isOnNavMesh){agent.ResetPath();agent.isStopped=false;}
        }
        public void ResumePatrolAfterTheft()
        {
            EnsureRefs();
            waitUntil=0;yieldUntil=0;patrolStuckTimer=0;lastPatrolCheckPos=transform.position;nextThink=Time.time;
            if(npc)npc.ExternalControl=true;
            if(agent&&agent.enabled&&agent.isOnNavMesh){agent.ResetPath();agent.isStopped=false;}
        }
        public void Distract(Vector3 point) { distraction = point; distractedUntil = Time.time + distractionSeconds; Suspicion = 0; }
        Vector3 SamplePatrolPoint(Vector3 raw)
        {
            if (agent && NavMesh.SamplePosition(raw, out var hit, 2.5f, agent.areaMask)) return hit.position;
            return raw;
        }
        void Update()
        {
            EnsureRefs();
            var mission = PrisonMission.Current;
            if (!mission || !agent || !agent.isOnNavMesh || mission.Failing) return;
            if (npc && (npc.IsKnockedDown || npc.IsDead)) return;
            if(Time.timeScale<=0)return;
            // 다른 NPC 스크립트(ResetForNewDay 등)가 제어권을 가져가 제자리에 멈추는 현상을 방지한다.
            if (npc && !npc.ExternalControl) npc.ExternalControl = true;
            if(shooting){PursueAndShoot(mission.player);return;}
            if (animator) animator.SetFloat(MoveSpeed, agent.velocity.magnitude, .15f, Time.deltaTime);
            // 배식 대상은 카트를 피해서 상호작용 범위 밖으로 이동하지 않는다.
            if(receivingMeal){if(agent.hasPath)agent.ResetPath();agent.isStopped=true;Face(mission.player.transform.position);return;}
            if (holdPost && Time.time >= distractedUntil && (transform.position-postPosition).sqrMagnitude < .5f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0,postYaw+Mathf.Sin(Time.time*.35f+GetInstanceID()%20)*40,0),35*Time.deltaTime);
            // 순찰 대기 중에는 다음 순찰 지점 쪽으로 자연스럽게 시선을 돌린다.
            if (!holdPost && Time.time >= distractedUntil && route != null && route.Length > 0 && Time.time < waitUntil && route[waypoint])
                Face(route[waypoint].position);
            if (Time.time < nextThink) return;
            float elapsed = Mathf.Min(.4f, Time.time-lastThink); lastThink=Time.time; nextThink=Time.time+.2f;
            if(mission.InConversation){agent.isStopped=true;Suspicion=0;return;}
            agent.isStopped=false;
            if (Time.time>=nextYield && PrisonTraffic.YieldToCart(agent,yieldPath)) {nextYield=Time.time+1.5f;yieldUntil=Time.time+3;}
            if (Time.time<yieldUntil) return;
            if (Time.time < distractedUntil)
            {
                patrolStuckTimer = 0f;
                Vector3 dGoal = SamplePatrolPoint(distraction);
                if ((!agent.hasPath || (agent.destination-dGoal).sqrMagnitude>.25f) && (!agent.hasPath || PrisonTraffic.PathBudget())) agent.SetDestination(dGoal);
                if (agent.remainingDistance < 1) Face(distraction);
            }
            else if (holdPost)
            {
                patrolStuckTimer = 0f;
                if ((transform.position-postPosition).sqrMagnitude>.3f)
                { if ((!agent.hasPath || (agent.destination-postPosition).sqrMagnitude>.1f) && PrisonTraffic.PathBudget())agent.SetDestination(postPosition); }
                else { if(agent.hasPath)agent.ResetPath();agent.isStopped=true; }
            }
            else if (route != null && route.Length > 0 && Time.time >= waitUntil)
            {
                if (!route[waypoint]) waypoint = (waypoint + 1) % route.Length;
                if (route[waypoint])
                {
                    Vector3 goal = SamplePatrolPoint(route[waypoint].position);
                    float flatDist = Vector3.ProjectOnPlane(goal - transform.position, Vector3.up).magnitude;
                    bool arrived = flatDist < .72f || (agent.hasPath && !agent.pathPending && agent.remainingDistance <= Mathf.Max(.65f, agent.stoppingDistance + .35f));

                    if (arrived)
                    {
                        agent.ResetPath();
                        waypoint = (waypoint + 1) % route.Length;
                        waitUntil = Time.time + Random.Range(.9f, 2.2f);
                        patrolStuckTimer = 0f;
                        lastPatrolCheckPos = transform.position;
                    }
                    else
                    {
                        bool needsPath = !agent.hasPath
                            || agent.pathStatus == NavMeshPathStatus.PathInvalid
                            || (agent.destination - goal).sqrMagnitude > .45f;
                        // 경로가 아예 없는 정지 상태에서는 PathBudget 기아로 영구 정지하지 않도록 즉시 경로를 재설정한다.
                        if (!agent.pathPending && needsPath && (!agent.hasPath || PrisonTraffic.PathBudget()))
                        {
                            agent.isStopped = false;
                            agent.SetDestination(goal);
                        }

                        // 순찰 중 장애물/부분 경로 등으로 1.8초 이상 움직이지 못하면 즉시 다음 웨이포인트로 전환해 멈춤 버그를 해소한다.
                        float moved = Vector3.ProjectOnPlane(transform.position - lastPatrolCheckPos, Vector3.up).magnitude;
                        lastPatrolCheckPos = transform.position;
                        if (!agent.pathPending && moved < .06f && agent.velocity.sqrMagnitude < .04f)
                        {
                            patrolStuckTimer += elapsed;
                            if (patrolStuckTimer >= 1.8f)
                            {
                                patrolStuckTimer = 0f;
                                agent.ResetPath();
                                if (route.Length > 1) waypoint = (waypoint + 1) % route.Length;
                                if (route[waypoint])
                                {
                                    agent.isStopped = false;
                                    agent.SetDestination(SamplePatrolPoint(route[waypoint].position));
                                }
                            }
                        }
                        else
                        {
                            patrolStuckTimer = 0f;
                        }
                    }
                }
            }
            bool trespassing = infirmaryWatch && (mission.State == PrisonMission.Phase.Infirmary || mission.State == PrisonMission.Phase.Talk || mission.State == PrisonMission.Phase.Return)
                && restrictedArea.Contains(mission.player.transform.position);
            Suspicion = Mathf.Clamp01(Suspicion + elapsed * (trespassing && Time.time >= distractedUntil && CanSee(mission.player) ? 1 / noticeSeconds : -.8f));
            if (Suspicion >= 1) mission.Fail(false);
        }
        public bool CanSee(PlayerCombat player)
        {
            Vector3 eye = transform.position + Vector3.up * 1.55f;
            Vector3 delta = player.View.transform.position - eye;
            if (delta.magnitude > sightRange || Vector3.Angle(transform.forward, delta) > sightAngle * .5f) return false;
            if (Physics.Raycast(eye, delta.normalized, out var hit, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
                return hit.transform.IsChildOf(player.transform);
            return true;
        }
        void Face(Vector3 point)
        {
            var direction = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (direction.sqrMagnitude > .01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 220 * Time.deltaTime);
        }
        public void Attacked(PlayerCombat player)
        {
            if(shooting||!PrisonMission.Current||PrisonMission.Current.Failing||PrisonMission.Current.recovery&&PrisonMission.Current.recovery.Recovering)return;
            shooting=true;nextShot=Time.time+.35f;Suspicion=1;
            if(npc)npc.ExternalControl=true;
            Face(player.transform.position);
        }
        void PursueAndShoot(PlayerCombat player)
        {
            var recovery=PrisonMission.Current.recovery;
            if(player.Health<=0||recovery&&recovery.Recovering){if(agent.hasPath)agent.ResetPath();return;}
            Vector3 eye=transform.position+Vector3.up*1.5f,target=player.View.transform.position;
            bool visible=true;
            foreach(var hit in Physics.RaycastAll(eye,(target-eye).normalized,Vector3.Distance(eye,target),~0,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(transform)&&!hit.transform.IsChildOf(player.transform)){visible=false;break;}
            float distance=Vector3.Distance(transform.position,player.transform.position);
            if((!visible||distance>10)&&Time.time>=nextThink){nextThink=Time.time+.3f;agent.isStopped=false;if(NavMesh.SamplePosition(player.transform.position,out var p,1.5f,NavMesh.AllAreas))agent.SetDestination(p.position);}
            else if(visible&&distance<=10){if(agent.hasPath)agent.ResetPath();agent.isStopped=true;}
            Face(player.transform.position);if(animator)animator.SetFloat(MoveSpeed,agent.velocity.magnitude,.15f,Time.deltaTime);
            if(!visible||distance>25||Time.time<nextShot||!gun)return;
            nextShot=Time.time+.7f;ShotsFired++;
            ArmedHandPose.Apply(animator,gun,target,true,false);var muzzle=HandgunGeometry.Get(gun).Muzzle;
            GunshotSound.Play(gameObject,true);GunShotFeedback.Fire(gun,muzzle);
            PrologueTracer.Spawn(gun.TransformPoint(muzzle),target,new Color(1,.65f,.2f));
            player.ReceiveBullet((player.transform.position-transform.position).normalized);
        }
        void LateUpdate()
        {
            if (gun && gun.gameObject.activeInHierarchy && animator && PrisonMission.Current && npc && !npc.IsDead && !npc.IsKnockedDown)
                ArmedHandPose.Apply(animator, gun, PrisonMission.Current.player.View.transform.position, shooting, false);
        }
    }
}
