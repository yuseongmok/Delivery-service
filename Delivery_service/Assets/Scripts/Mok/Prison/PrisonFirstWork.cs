using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
namespace DeliveryService.Mok
{
    // 판자 다섯 번의 타이밍 결과로 정해지며, 이후 교도소 미션의 분기에 쓰인다.
    public enum PrisonerGrade { Normal, Bad, Model }
    public enum PrisonStrike { Miss, Normal, Perfect }

    public sealed class PrisonFirstWork : MonoBehaviour
    {
        public Transform station, approach, axe;
        public Vector3 bladeContact;
        public GameObject[] boards;
        [Header("타이밍 맞추기")]
        [Tooltip("판정 막대를 한쪽 끝에서 반대쪽 끝까지 가는 속도(초당 막대 길이 배수)")]
        [Min(.1f)] public float cursorSpeed = 1.2f;
        [Tooltip("초록(Perfect) : 주황(Normal) : 회색(Miss) 칸 비율")]
        [Min(.01f)] public float perfectWeight = .5f, normalWeight = 3, missWeight = 10;
        public int Completed { get; private set; }
        public int Required => boards.Length;
        public int Misses { get; private set; }
        public int Perfects { get; private set; }
        public PrisonerGrade Grade { get; set; }
        public bool Returning { get; private set; }
        public bool Sleeping { get; private set; }
        public bool Working { get; private set; }
        public bool Swinging => swinging;
        public bool ReadyToSleep { get; set; }
        public Vector3 BladeWorld => axe.TransformPoint(bladeContact);
        PrisonIntroduction intro;
        PrisonWoodFeedback feedback;
        float cursor, phase, resultUntil;
        string result = "";
        Color resultColor;
        bool swinging;
        Vector3 axePosition; Quaternion axeRotation;
        public Transform Target => Returning ? intro.cellSpawn : approach;
        public string Objective => Returning ? "첫날의 일과 · 방으로 돌아가 쉬기" : $"첫날의 일과 · 작업실에서 판자 쪼개기 ({Completed}/{Required})";
        public string Prompt => Returning ? "[F] 잠자리에 들기" : Working ? "초록 칸에 맞춰 좌클릭 · [F] 중단" : "[F] 판자 작업하기";
        static readonly Color MissColor = new Color(.45f, .47f, .5f), NormalColor = new Color(1, .6f, .15f), PerfectColor = new Color(.3f, .85f, .4f);
        public void Begin(PrisonIntroduction owner){intro=owner;feedback=GetComponent<PrisonWoodFeedback>();Completed=Misses=Perfects=0;Grade=PrisonerGrade.Normal;Returning=Sleeping=ReadyToSleep=false;axePosition=axe.localPosition;axeRotation=axe.localRotation;for(int i=0;i<boards.Length;i++)boards[i].SetActive(true);ReadyBoard();}
        bool Near(Transform target)=>Vector3.Distance(intro.mission.player.transform.position,target.position)<1.8f;
        void ReadyBoard(){if(Completed<Required)boards[Completed].transform.position=station.position-Vector3.up*.04f;phase=Random.value*2;}
        // 가운데 초록, 양옆 주황, 바깥 회색. 0~1 막대 위치를 판정한다.
        public PrisonStrike Judge(float x){
            float total=perfectWeight+normalWeight+missWeight,d=Mathf.Abs(x-.5f);
            return d<=perfectWeight/total/2?PrisonStrike.Perfect:d<=(perfectWeight+normalWeight)/total/2?PrisonStrike.Normal:PrisonStrike.Miss;
        }
        public static PrisonerGrade GradeFor(int misses,int perfects,int strikes)=>misses==strikes?PrisonerGrade.Bad:perfects==strikes?PrisonerGrade.Model:PrisonerGrade.Normal;
        void Update(){
            if(!intro||Sleeping||Time.timeScale<=0||intro.State!=PrisonIntroduction.Stage.Work)return;
            if(Returning){if(ReadyToSleep&&Near(intro.cellSpawn)&&Keyboard.current.fKey.wasPressedThisFrame)Sleeping=true;return;}
            if(swinging)return;
            if(!Working){if(Near(approach)&&Keyboard.current.fKey.wasPressedThisFrame){Working=true;intro.WorkView(true,station.position);Pose(0);if(feedback)feedback.Open(intro.filmCamera);}return;}
            if(Keyboard.current.fKey.wasPressedThisFrame){EndView();return;}
            phase+=Time.deltaTime*cursorSpeed;cursor=Mathf.PingPong(phase,1);
            if(Mouse.current.leftButton.wasPressedThisFrame)StartCoroutine(Strike(Judge(cursor)));
        }
        void Pose(float power){axe.localPosition=axePosition;axe.localRotation=Quaternion.AngleAxis(-75*power,Vector3.right)*axeRotation;}
        IEnumerator Strike(PrisonStrike hit){
            swinging=true;
            for(float t=0;t<.12f;t+=Time.deltaTime){Pose(t/.12f);yield return null;}
            for(float t=0;t<.15f;t+=Time.deltaTime){Pose(1-Mathf.Pow(t/.15f,2));yield return null;}
            Pose(0);bool split=hit!=PrisonStrike.Miss;if(feedback)feedback.Hit(split);else PrisonCookingAudio.Cue("cut");
            result=hit.ToString();resultColor=hit==PrisonStrike.Perfect?PerfectColor:hit==PrisonStrike.Normal?NormalColor:MissColor;resultUntil=Time.time+.8f;
            if(hit==PrisonStrike.Miss)Misses++;else if(hit==PrisonStrike.Perfect)Perfects++;
            var board=boards[Completed].transform;
            if(split){
                var halves=board.GetComponentsInChildren<MeshRenderer>();
                for(float t=0;t<.28f;t+=Time.deltaTime){for(int i=0;i<halves.Length;i++){halves[i].transform.localPosition+=Vector3.right*(i==0?-1:1)*Time.deltaTime*.48f;halves[i].transform.Rotate(Vector3.forward,(i==0?1:-1)*Time.deltaTime*28,Space.Self);}yield return null;}
            }else{ // 빗맞으면 판자가 쪼개지지 않고 작업대 밖으로 튕겨 나간다.
                for(float t=0;t<.3f;t+=Time.deltaTime){board.position+=(Vector3.down*.6f+board.right*.9f)*Time.deltaTime;board.Rotate(Vector3.forward,Time.deltaTime*160,Space.Self);yield return null;}
            }
            yield return new WaitForSeconds(.25f);board.gameObject.SetActive(false);Completed++;
            if(Completed>=Required){
                Grade=GradeFor(Misses,Perfects,Required);
                result=Grade==PrisonerGrade.Bad?"판정: 불량수":Grade==PrisonerGrade.Model?"판정: 모범수":"판정: 일반 죄수";resultColor=Grade==PrisonerGrade.Bad?MissColor:Grade==PrisonerGrade.Model?PerfectColor:NormalColor;resultUntil=Time.time+2;
                yield return new WaitForSeconds(1.8f);
                swinging=false;EndView();Returning=true;intro.WorkEvening();
            }else{swinging=false;ReadyBoard();}
        }
        public void EndView(){if(feedback)feedback.Close();Working=false;if(axe){axe.localPosition=axePosition;axe.localRotation=axeRotation;}if(intro)intro.WorkView(false,Vector3.zero);}
        public void Cancel(){StopAllCoroutines();swinging=false;if(Working)EndView();Sleeping=true;}
        void OnGUI(){
            if(!Working||Time.timeScale<=0)return;
            var old=GUI.color;float s=Screen.height/900f,w=420*s,h=22*s,total=perfectWeight+normalWeight+missWeight;
            var bar=new Rect((Screen.width-w)/2,Screen.height*.8f,w,h);
            GUI.color=MissColor;GUI.DrawTexture(bar,Texture2D.whiteTexture);
            float nw=w*(perfectWeight+normalWeight)/total,pw=w*perfectWeight/total;
            GUI.color=NormalColor;GUI.DrawTexture(new Rect(bar.center.x-nw/2,bar.y,nw,h),Texture2D.whiteTexture);
            GUI.color=PerfectColor;GUI.DrawTexture(new Rect(bar.center.x-pw/2,bar.y,pw,h),Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.DrawTexture(new Rect(bar.x+w*cursor-2*s,bar.y-6*s,4*s,h+12*s),Texture2D.whiteTexture);
            var style=new GUIStyle(GUI.skin.label){font=MokUIFont.Font,fontSize=Mathf.RoundToInt(22*s),alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(0,bar.yMax+6*s,Screen.width,40*s),"초록 칸에 맞춰 좌클릭 · "+Completed+"/"+Required,style);
            if(Time.time<resultUntil){style.fontSize=Mathf.RoundToInt(40*s);GUI.color=resultColor;GUI.Label(new Rect(0,bar.y-70*s,Screen.width,56*s),result,style);}
            GUI.color=old;
        }
    }
}
