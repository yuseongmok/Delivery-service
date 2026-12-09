using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace DeliveryService.Mok {
// JJinCity·교도소 컷신 공통 조작: F는 다음 대사, Space는 컷신 건너뛰기.
// 컷신이 진행되는 동안에는 위아래 레터박스와 오른쪽 아래 조작 안내를 띄우고, 전투용 적 표시 같은 HUD는 숨긴다.
public static class StoryCutscene {
 public const string Hint="";
 public static float ReadingSeconds(string text)=>Mathf.Clamp(1.8f+(text??" ").Length*.065f,3f,10f);
 sealed class AutoLine {public string Text;public float Time;}
 static readonly Dictionary<Object,AutoLine> automaticLines=new Dictionary<Object,AutoLine>();
 public static bool AutoAdvance(Object owner,string text){
  if(!owner||Time.timeScale<=0)return false;
  if(!automaticLines.TryGetValue(owner,out var line)||line.Text!=text){automaticLines[owner]=new AutoLine{Text=text,Time=Time.time};return false;}
  if(Time.time-line.Time<ReadingSeconds(text))return false;line.Time=Time.time;return true;
 }
 public static void ResetAutoAdvance(Object owner){if(owner)automaticLines.Remove(owner);}
 static readonly HashSet<Object> owners=new HashSet<Object>();
 static int nextFrame=-1,skipFrame=-1;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
 static void ResetSession(){automaticLines.Clear();owners.Clear();nextFrame=skipFrame=-1;lineUntil=-1;}

 // 컷신을 진행하는 스크립트가 시작·끝에서 호출한다. 오브젝트가 사라지면 자동으로 빠진다.
 public static void Enter(Object owner){if(owner){owners.Add(owner);StoryCutsceneOverlay.Ensure();}}
 public static void Exit(Object owner){owners.Remove(owner);ResetAutoAdvance(owner);}
 public static void Set(Object owner,bool active){if(active)Enter(owner);else Exit(owner);}

 // 대사 한 줄을 기다리는 동안 Active로 본다(코루틴 대사는 시작·끝 호출 없이도 안내가 뜬다).
 static float lineUntil=-1;
 public sealed class LineSkip { public bool Skipping; }

 // 대사 한 줄 대기: 시간이 지나거나 F면 다음 줄, Space면 남은 대사를 모두 건너뛴다(state.Skipping).
 // 같은 키 입력이 두 줄을 넘기지 않도록 줄이 바뀐 직후 잠깐은 입력을 받지 않는다.
 public static System.Collections.IEnumerator WaitLine(float seconds,LineSkip state){
  if(state!=null&&state.Skipping)yield break;
  float shown=0;
  for(float t=0;t<seconds;t+=Time.deltaTime){
   lineUntil=Time.unscaledTime+.3f;shown+=Time.unscaledDeltaTime;
   if(shown>.15f){if(SkipPressed()){if(state!=null)state.Skipping=true;yield break;}if(NextPressed())yield break;}
   yield return null;
  }
 }
 // 시간으로 자막이 바뀌는 컷신에서 F를 눌렀을 때 이동할 '다음 자막이 시작되는 시각'.
 public static float NextLineTime(System.Func<float,string> textAt,float t,float end){
  var current=textAt(t);for(float x=t+.05f;x<end;x+=.05f)if(textAt(x)!=current)return x;return end;
 }

 public static bool Active{get{
  owners.RemoveWhere(o=>!o);
  if(owners.Count>0||Time.unscaledTime<lineUntil)return true;
  var finale=VenueFinale.Current;
  // 직접 운전은 컷신이 아니라 조작 구간이다.
  return finale&&finale.Running&&finale.Cinematic&&finale.State!=VenueFinale.Phase.Driving;
 }}

 // 같은 프레임에서 여러 스크립트가 읽어도 한 번만 처리되도록 한 프레임에 한 번만 참을 돌려준다.
 public static bool NextPressed(){if(Time.timeScale<=0||Time.frameCount==nextFrame||!PrologueKeyboard.Pressed(Key.F))return false;nextFrame=Time.frameCount;return true;}
 public static bool SkipPressed(){if(Time.timeScale<=0||Time.frameCount==skipFrame||!PrologueKeyboard.Pressed(Key.Space))return false;skipFrame=Time.frameCount;return true;}
}

// 레터박스와 조작 안내. 다른 화면 UI(자막 등)보다 뒤에 그려 자막을 가리지 않는다.
public sealed class StoryCutsceneOverlay : MonoBehaviour {
 static StoryCutsceneOverlay instance;
 CanvasGroup group;
 void Awake(){UnityEngine.SceneManagement.SceneManager.sceneLoaded+=NormalizeHints;}
 void Start(){NormalizeHints(default,default);}
 void OnDestroy(){UnityEngine.SceneManagement.SceneManager.sceneLoaded-=NormalizeHints;}
 void NormalizeHints(UnityEngine.SceneManagement.Scene scene,UnityEngine.SceneManagement.LoadSceneMode mode){foreach(var text in FindObjectsByType<Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(text.text.Contains("F [다음 대사] / Space [건너뛰기]"))text.text=text.text.Replace("F [다음 대사] / Space [건너뛰기]",StoryCutscene.Hint); }
 // 컷신이 아닐 때는 투명하므로 처음부터 만들어 둔다(마지막 배달처럼 단계로 판단하는 컷신도 표시된다).
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Create()=>Ensure();
 public static void Ensure(){
  if(instance)return;
  var go=new GameObject("Story Cutscene Overlay");DontDestroyOnLoad(go);
  var canvas=go.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=-50;
  var scaler=go.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=1;
  instance=go.AddComponent<StoryCutsceneOverlay>();instance.group=go.AddComponent<CanvasGroup>();instance.group.alpha=0;instance.group.blocksRaycasts=false;instance.group.interactable=false;
  Bar(go.transform,"Top letterbox",1);Bar(go.transform,"Bottom letterbox",0);
 }
 static RectTransform Bar(Transform parent,string name,float y){
  var image=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();image.transform.SetParent(parent,false);image.color=Color.black;image.raycastTarget=false;
  var r=image.rectTransform;r.anchorMin=new Vector2(0,y);r.anchorMax=new Vector2(1,y);r.pivot=new Vector2(.5f,y);r.sizeDelta=new Vector2(0,86);r.anchoredPosition=Vector2.zero;return r;
 }
 GameObject aimDot;bool hidAim;
 // 컷신 동안 화면 가운데 조준점(Player/AimdotCanvas)을 숨기고, 숨겼던 경우에만 되돌린다.
 void HideAimDot(bool cutscene){
  if(cutscene&&!hidAim){if(!aimDot){var player=GameObject.FindGameObjectWithTag("Player");var t=player?player.transform.Find("AimdotCanvas"):null;aimDot=t?t.gameObject:null;}
   if(aimDot&&aimDot.activeSelf){aimDot.SetActive(false);hidAim=true;}}
  else if(!cutscene&&hidAim){if(aimDot)aimDot.SetActive(true);hidAim=false;}
 }
 void LateUpdate(){
  StorySpeakerColors.RefreshSceneLabels();
  HideAimDot(StoryCutscene.Active);
  float target=StoryCutscene.Active?1:0;
  group.alpha=Mathf.MoveTowards(group.alpha,target,Time.unscaledDeltaTime*4);
 }
 // 안내 문구는 IMGUI로 맨 위에 그린다. 교도소 컷신처럼 IMGUI로 직접 레터박스·암전을 그리는 장면에서도 가려지지 않는다.
 GUIStyle style;
 void OnGUI(){
  GUI.depth=-1000;
  if(group.alpha<=.01f||Event.current.type!=EventType.Repaint)return;
  float scale=Screen.height/1080f;
  if(style==null)style=new GUIStyle(GUI.skin.label){font=MokUIFont.Font,alignment=TextAnchor.MiddleRight};
  style.fontSize=Mathf.Max(12,Mathf.RoundToInt(30*scale));style.normal.textColor=new Color(.92f,.92f,.88f,group.alpha);
  GUI.Label(new Rect(0,Screen.height-86*scale,Screen.width-48*scale,86*scale),StoryCutscene.Hint,style);
 }
}
}
