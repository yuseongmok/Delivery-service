using System.Collections;
using UnityEngine;
using UnityEngine.AI;
namespace DeliveryService.Mok
{
    // 열쇠 획득 후 대화로 붙잡고, 문 개방 뒤 들어왔던 골목으로 이동한다.
    public sealed class PrisonWarehouseDiversion:MonoBehaviour
    {
        public bool ReadyToRejoin { get; private set; }
        public bool Talking { get; private set; }
        public bool TalkReady { get; private set; }
        PrisonKeysMission mission;
        PrisonCompanion mingi;
        NavMeshAgent guardAgent;
        Animator guardAnimator;
        float companionStop;
        bool keepFacingAwayFromStore;
        Vector3 AwayFromStoreDir()
        {
            if (mission && mission.keyLock)
            {
                Vector3 away = -mission.keyLock.transform.forward;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f) return away.normalized;
            }
            if (mission && mission.checkpoint && guardAgent)
            {
                Vector3 toEntry = Vector3.ProjectOnPlane(mission.checkpoint.position - guardAgent.transform.position, Vector3.up);
                if (toEntry.sqrMagnitude > 0.001f) return toEntry.normalized;
            }
            return Vector3.forward;
        }
        static bool IsAgentOnNavMesh(NavMeshAgent actor) => actor && actor.isActiveAndEnabled && actor.isOnNavMesh;

        static bool EnsureAgentOnNavMesh(NavMeshAgent actor, Vector3 fallbackPos)
        {
            if (!actor || !actor.isActiveAndEnabled) return false;
            if (actor.isOnNavMesh) return true;
            if (NavMesh.SamplePosition(actor.transform.position, out var hit, 4f, NavMesh.AllAreas)
                || NavMesh.SamplePosition(fallbackPos, out hit, 4f, NavMesh.AllAreas))
            {
                actor.Warp(hit.position);
                return actor.isOnNavMesh;
            }
            return false;
        }

        public void BeginTalk(PrisonKeysMission owner){
            mission=owner;mingi=owner.previous.prison.introduction.mingi;
            guardAgent=owner.keyGuard.GetComponent<NavMeshAgent>();guardAnimator=owner.keyGuard.GetComponentInChildren<Animator>();
            companionStop=mingi&&mingi.agent?mingi.agent.stoppingDistance:1.8f;ReadyToRejoin=TalkReady=false;Talking=true;keepFacingAwayFromStore=true;
            owner.keyGuard.enabled=false;
            var npc=owner.keyGuard.GetComponent<NPCControl>();if(npc)npc.ExternalControl=true;
            if(IsAgentOnNavMesh(guardAgent)){guardAgent.ResetPath();guardAgent.isStopped=true;}
            // 열쇠를 훔친 직후부터 간수가 식재료 창고쪽이 아닌 반대 방향을 바라보게 즉시 방향을 잡는다.
            if(guardAgent)FaceDirection(guardAgent.transform,AwayFromStoreDir());
            if(mingi){
                mingi.Following=false;mingi.ScriptedTravel=true;
                if(mingi.agent){
                    mingi.agent.stoppingDistance=.6f;mingi.agent.speed=2.8f;
                    if(EnsureAgentOnNavMesh(mingi.agent,owner.checkpoint?owner.checkpoint.position:guardAgent.transform.position))
                        mingi.agent.isStopped=false;
                    PrisonAlleyCollision.Attach(mingi.agent);
                }
            }
            if(guardAgent)PrisonAlleyCollision.Attach(guardAgent);
            StartCoroutine(Conversation());
        }
        IEnumerator Conversation(){
            mission.ShowDiversionLine(mission.dialogue.keyDistraction);
            Vector3 away=AwayFromStoreDir();
            // 민기가 항상 창고 반대쪽(골목 입구 방향)에서 간수에게 말을 걸어 간수가 자연스럽게 창고를 등지게 한다.
            yield return Walk(mingi.agent,guardAgent.transform.position+away*1.65f,5.5f);
            Face(mingi.transform,guardAgent.transform.position);
            FaceDirection(guardAgent.transform,away);
            mission.ShowDiversionLine(mission.dialogue.keyConversation);yield return new WaitForSeconds(2.8f);
            FaceDirection(guardAgent.transform,away);
            mission.ShowDiversionLine(mission.dialogue.keyGuardReply);TalkReady=true;
        }
        public IEnumerator LeadAway(PrisonKeysMission owner){
            if(!Talking)BeginTalk(owner);
            float waitTalk=0f;
            while(!TalkReady&&waitTalk<8f){waitTalk+=Time.deltaTime;yield return null;}
            owner.ShowDiversionLine(owner.dialogue.alleyLead);
            guardAgent.stoppingDistance=.7f;guardAgent.speed=2.4f;
            // 창고 정면에서 북쪽 골목 입구까지. 카트 쪽 건물을 가로지르는 경로는 사용하지 않는다.
            Vector3 start=owner.keyLock.transform.position;start.y=guardAgent.transform.position.y;
            Vector3 forward=AwayFromStoreDir();
            for(int i=0;i<3;i++){
                Vector3 point=start+forward*(12+i*9);
                yield return WalkPair(point);
            }
            if(IsAgentOnNavMesh(guardAgent)){guardAgent.ResetPath();guardAgent.isStopped=true;}
            if(guardAgent)FaceDirection(guardAgent.transform,forward);
            if(mingi&&IsAgentOnNavMesh(mingi.agent)){mingi.agent.ResetPath();mingi.agent.isStopped=true;}
            owner.ShowDiversionLine(owner.dialogue.alleyGather);
            StartCoroutine(WaitForPlayer());
        }
        IEnumerator WaitForPlayer(){
            var player=mission.previous.prison.player;
            while(mission.State!=PrisonKeysMission.Stage.Rejoin||Vector3.Dot(player.transform.position-mission.keyLock.transform.position,mission.keyLock.transform.forward)>-1.2f)yield return null;
            yield return Walk(mingi.agent,mission.checkpoint.position,6.5f);
            ReadyToRejoin=true;
        }
        IEnumerator WalkPair(Vector3 point){
            var lead=Walk(mingi.agent,point+mission.keyLock.transform.right*.6f,6.5f);
            var follow=Walk(guardAgent,point-mission.keyLock.transform.right*.6f,6.5f);
            bool a=true,b=true;while(a||b){if(a)a=lead.MoveNext();if(b)b=follow.MoveNext();yield return null;}
        }
        IEnumerator Walk(NavMeshAgent actor,Vector3 target,float maxSeconds=6.5f){
            if(!EnsureAgentOnNavMesh(actor,target))yield break;
            target.y=actor.transform.position.y;
            if(!NavMesh.SamplePosition(target,out var hit,3.0f,actor.areaMask))yield break;
            actor.isStopped=false;actor.SetDestination(hit.position);
            float elapsed=0f,stuck=0f;Vector3 prev=actor.transform.position;
            while(elapsed<maxSeconds&&IsAgentOnNavMesh(actor)&&(actor.pathPending||actor.remainingDistance>actor.stoppingDistance+.2f)){
                if(!actor.pathPending&&actor.pathStatus==NavMeshPathStatus.PathInvalid)break;
                elapsed+=Time.deltaTime;
                if(!actor.pathPending){
                    if(Vector3.ProjectOnPlane(actor.transform.position-prev,Vector3.up).magnitude<.02f)stuck+=Time.deltaTime;
                    else{stuck=0f;prev=actor.transform.position;}
                    if(stuck>1.8f)break;
                }
                yield return null;
            }
            if(IsAgentOnNavMesh(actor))actor.ResetPath();
        }
        void Update(){
            if(guardAnimator&&IsAgentOnNavMesh(guardAgent))
                guardAnimator.SetFloat("MoveSpeed",guardAgent.velocity.magnitude,.15f,Time.deltaTime);
            // 열쇠를 훔친 뒤 정지해 있는 동안에는 간수가 절대로 창고 쪽을 돌아보지 않고 항상 반대 방향을 주시하게 유지한다.
            if(keepFacingAwayFromStore&&guardAgent&&(!IsAgentOnNavMesh(guardAgent)||!guardAgent.hasPath||guardAgent.isStopped||guardAgent.velocity.sqrMagnitude<.04f)){
                Vector3 away=AwayFromStoreDir();
                guardAgent.transform.rotation=Quaternion.RotateTowards(guardAgent.transform.rotation,Quaternion.LookRotation(away),240f*Time.deltaTime);
            }
        }
        public void Rejoin(){if(!mingi)return;StopAllCoroutines();if(mingi.agent){mingi.agent.stoppingDistance=companionStop;if(IsAgentOnNavMesh(mingi.agent))mingi.agent.isStopped=false;}mingi.ScriptedTravel=false;mingi.Following=true;Talking=false;}
        public void ResetDiversion(){keepFacingAwayFromStore=false;Rejoin();if(mission&&mission.keyGuard){mission.keyGuard.enabled=true;var collision=mission.keyGuard.GetComponent<PrisonAlleyCollision>();if(collision)collision.enabled=false;}TalkReady=ReadyToRejoin=false;}
        static void Face(Transform actor,Vector3 target){Vector3 direction=target-actor.position;direction.y=0;if(direction.sqrMagnitude>.01f)actor.rotation=Quaternion.LookRotation(direction);}
        static void FaceDirection(Transform actor,Vector3 direction){direction.y=0;if(direction.sqrMagnitude>.001f)actor.rotation=Quaternion.LookRotation(direction.normalized);}
        void OnDisable(){Rejoin();}
    }
}
