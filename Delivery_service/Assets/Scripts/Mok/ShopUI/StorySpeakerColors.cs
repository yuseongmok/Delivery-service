using UnityEngine;
using UnityEngine.UI;
namespace DeliveryService.Mok {
// 대사 원문은 그대로 편집하고, 화면에 표시할 때 화자별 색을 입힌다.
[DefaultExecutionOrder(10000)]
[RequireComponent(typeof(Text))]
public sealed class StorySpeakerColors : MonoBehaviour {
 Text label;string displayed,original;int revision=-1;
 void Awake(){label=GetComponent<Text>();label.supportRichText=true;label.color=Color.white;}
 public static string Format(string source){
  if(string.IsNullOrWhiteSpace(source))return "";
  source=DeliveryService.Yun.ChapterPresentation.DialogueNames(source); string color="FFF0D4";var lines=source.Split('\n');
  for(int i=0;i<lines.Length;i++){
   string s=lines[i];if(s.StartsWith("나:")||s.StartsWith("플레이어:"))color="9DDAFF";
   else if(s.StartsWith("민기:")||s.StartsWith("공범:"))color="FFD18B";
   else if(s.StartsWith("담당자:"))color="A6E5DF";
   else if(s.StartsWith("박진웅:"))color="F3A6A3";
   else if(s.StartsWith("연락책:"))color="C7B8E5";
   else if(s.StartsWith("정비사:"))color="C0DCA3";
   else if(s.StartsWith("실장 박희연")||s.StartsWith("실장:"))color="BFE5B5";
   else if(s.StartsWith("경비:"))color="FFCA83";
   else if(s.StartsWith("조직원:")||s.StartsWith("경찰:"))color="FFACA0";
   else if(s.StartsWith("최형욱:"))color="A6E5DF";
   else if(s.StartsWith("김정민:"))color="FFB287";
   else if(s.StartsWith("염윤태:")||s.StartsWith("간수장:"))color="D5B5E8";
   else if(s.StartsWith("간수:"))color="B9CBDD";
   else if(s.StartsWith("레이서:"))color="D6B4F2";
   else if(s.StartsWith("손님:"))color="FFF0D4";
   lines[i]="<color=#"+(s.StartsWith("[")?"BCC6CD":color)+">"+s+"</color>";
  }return string.Join("\n",lines);
 }
 void LateUpdate(){if(!label)return;ApplySize(label);if(label.text!=displayed)original=label.text;else if(revision==GameDialogue.Revision)return;revision=GameDialogue.Revision;displayed=Format(GameDialogue.Resolve(original??""));label.text=displayed;}

 static float nextScan;static int scannedScene=-1;static bool wasCutscene;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetLabels(){nextScan=0;scannedScene=-1;wasCutscene=false;subtitles.Clear();tmpSubtitles.Clear();}
 static readonly System.Collections.Generic.HashSet<Text> subtitles=new System.Collections.Generic.HashSet<Text>();
 static readonly System.Collections.Generic.HashSet<TMPro.TMP_Text> tmpSubtitles=new System.Collections.Generic.HashSet<TMPro.TMP_Text>();
 static readonly string[] hints={"F [다음 대사] / Space [건너뛰기]","자동 진행 / Space [건너뛰기]","Space  컷신 건너뛰기"};
 public static void ApplySize(Text t){var scaler=t.GetComponentInParent<CanvasScaler>();float y=scaler&&scaler.uiScaleMode==CanvasScaler.ScaleMode.ScaleWithScreenSize?scaler.referenceResolution.y:1080;t.resizeTextForBestFit=false;t.fontSize=Mathf.RoundToInt(30*y/1080);}
 static void Register(object value){if(value is Text t)subtitles.Add(t);else if(value is TMPro.TMP_Text tmp)tmpSubtitles.Add(tmp);}
 public static void RefreshSceneLabels(){
  int scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;bool active=StoryCutscene.Active;
  if(scene!=scannedScene||active&&!wasCutscene){scannedScene=scene;nextScan=Time.unscaledTime+.15f;}wasCutscene=active;
  if(Time.unscaledTime>=nextScan){nextScan=float.PositiveInfinity;
   foreach(var m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
    if(!m)continue;var type=m.GetType();if(type.Namespace!=null&&(type.Namespace.StartsWith("Unity")||type.Namespace.StartsWith("TMPro")))continue;
    foreach(var f in type.GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic)){
     var name=f.Name.ToLowerInvariant();if(name=="subtitle"||name=="subtitletext"||name=="dialoguetext"||name=="subtitlebodytext")Register(f.GetValue(m));
    }
    if(m is MissionManager manager){Register(manager.deliveryCutscene?.dialogueText);Register(manager.mingiCutscene?.dialogueText);}
   }
   foreach(var t in Object.FindObjectsByType<Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))foreach(var hint in hints)if(t.text.Contains(hint))t.text=t.text.Replace(hint,"").TrimEnd();
   foreach(var t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))foreach(var hint in hints)if(t.text.Contains(hint))t.text=t.text.Replace(hint,"").TrimEnd();
  }
  subtitles.RemoveWhere(t=>!t);tmpSubtitles.RemoveWhere(t=>!t);
  foreach(var t in subtitles){ApplySize(t);if(!t.GetComponent<StorySpeakerColors>())t.gameObject.AddComponent<StorySpeakerColors>();}
  foreach(var t in tmpSubtitles){var scaler=t.GetComponentInParent<CanvasScaler>();float y=scaler&&scaler.uiScaleMode==CanvasScaler.ScaleMode.ScaleWithScreenSize?scaler.referenceResolution.y:1080;t.enableAutoSizing=false;t.fontSize=30*y/1080;t.text=DeliveryService.Yun.ChapterPresentation.DialogueNames(t.text);var formatted=Format(t.text);if(formatted.StartsWith("<color=#")&&ColorUtility.TryParseHtmlString(formatted.Substring(7,7),out var color))t.color=color;}
 }
}
}
