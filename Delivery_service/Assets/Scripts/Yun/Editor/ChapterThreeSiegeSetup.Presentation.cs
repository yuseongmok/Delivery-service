#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
 [InitializeOnLoadMethod] static void RegisterDefensePresentation(){EditorApplication.update+=PollDefensePresentation;}
 static void LayoutDefense(RectTransform r,Vector2 min,Vector2 max){r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;}
 static void PollDefensePresentation(){
  if(EditorApplication.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Logs/defense-presentation.txt"))return;
  var m=Object.FindFirstObjectByType<ChapterThreeSiege>();if(!m)return;
  File.Delete("Logs/defense-presentation.txt");
  var scene=m.gameObject.scene;EditorSceneManager.SaveScene(scene,"Logs/Yamajaki-before-defense-ui-"+System.DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",true);
  var card=m.battleTitle.transform.parent.GetComponent<RectTransform>();
  LayoutDefense(card,new Vector2(.016f,.735f),new Vector2(.34f,.97f));card.name="Defense objective card";
  card.GetComponent<Image>().color=new Color(.055f,.06f,.065f,.86f);
  void TextLayout(Text t,Vector2 min,Vector2 max,int size){LayoutDefense(t.rectTransform,min,max);var colors=t.GetComponent<StorySpeakerColors>();if(colors)Object.DestroyImmediate(colors);t.color=new Color(1,.94f,.83f);t.font=MokUIFont.Font;t.fontSize=size;t.alignment=TextAnchor.MiddleLeft;t.resizeTextForBestFit=false;}
  TextLayout(m.battleTitle,new Vector2(.05f,.77f),new Vector2(.95f,.98f),30);m.battleTitle.color=new Color(1,.55f,.2f);
  TextLayout(m.battleClock,new Vector2(.05f,.55f),new Vector2(.95f,.77f),28);
  TextLayout(m.battleStatus,new Vector2(.05f,.34f),new Vector2(.95f,.55f),23);
  LayoutDefense(m.defenseFill.transform.parent.GetComponent<RectTransform>(),new Vector2(.05f,.27f),new Vector2(.95f,.30f));
  m.battleWarning.transform.SetParent(card,false);TextLayout(m.battleWarning,new Vector2(.05f,.025f),new Vector2(.95f,.25f),18);m.battleWarning.verticalOverflow=VerticalWrapMode.Overflow;
  var bg=m.battleHud.transform.Find("Warning background");if(bg)bg.gameObject.SetActive(false);
  var accent=card.Find("Accent");if(accent)LayoutDefense(accent.GetComponent<RectTransform>(),new Vector2(0,0),new Vector2(.008f,1));
  if(!m.battleSubtitle){m.battleSubtitle=Object.Instantiate(m.subtitle,m.battleHud.transform.parent);m.battleSubtitle.name="Defense speech subtitle";}
  m.battleSubtitle.text="";m.battleSubtitle.raycastTarget=false;
  LayoutDefense(m.battleSubtitle.rectTransform,new Vector2(.12f,.09f),new Vector2(.88f,.18f));
  StorySpeakerColors.ApplySize(m.battleSubtitle);if(!m.battleSubtitle.GetComponent<StorySpeakerColors>())m.battleSubtitle.gameObject.AddComponent<StorySpeakerColors>();
  m.battleSubtitle.gameObject.SetActive(false);
  var hud=m.m2Hud.GetComponent<RectTransform>();hud.anchorMin=hud.anchorMax=new Vector2(1,0);hud.pivot=new Vector2(1,0);hud.anchoredPosition=new Vector2(-30,32);hud.sizeDelta=new Vector2(350,80);
  m.m2Hud.GetComponent<Image>().color=new Color(.055f,.06f,.065f,.86f);m.m2Label.font=MokUIFont.Font;m.m2Label.fontSize=24;
  m.m2EyeOffset=new Vector3(0,.08f,-.95f);
  if(!m.callLines.Any(x=>x.Contains("여보세요"))){var lines=m.callLines.ToList();int at=lines.FindIndex(x=>x.Contains("우린 아직"));if(at<0)at=0;lines.Insert(at,"민기: 여보세요, 박진웅.");m.callLines=lines.ToArray();if(m.phoneDownLine>=at)m.phoneDownLine++;}
  m.m2Warning=m.m2Warning.Replace("계속 쏘면 과열되니까 끊어서 쏴!","차량부터 쏴!");
  m.m2HeatFill.gameObject.SetActive(false);
  if(!m.defenseWeaponHud){
    m.defenseWeaponHud=Object.Instantiate(m.m2Hud,m.m2Hud.transform.parent);m.defenseWeaponHud.name="Defense weapon selection and magazine";
    m.defenseWeaponAmmo=m.defenseWeaponHud.GetComponentInChildren<Text>(true);
    m.defenseWeaponSlots=Object.Instantiate(m.defenseWeaponAmmo,m.defenseWeaponHud.transform);m.defenseWeaponSlots.name="Weapon slots";
    m.defenseReloadFill=m.defenseWeaponHud.GetComponentsInChildren<Image>(true).First(x=>x.gameObject!=m.defenseWeaponHud);
  }
  var wh=m.defenseWeaponHud.GetComponent<RectTransform>();wh.sizeDelta=new Vector2(390,140);
  TextLayout(m.defenseWeaponSlots,new Vector2(.06f,.44f),new Vector2(.96f,.96f),22);m.defenseWeaponSlots.supportRichText=true;
  TextLayout(m.defenseWeaponAmmo,new Vector2(.06f,.12f),new Vector2(.96f,.42f),26);m.defenseWeaponAmmo.color=new Color(1,.75f,.4f);
  LayoutDefense(m.defenseReloadFill.rectTransform,new Vector2(.06f,.055f),new Vector2(.94f,.09f));m.defenseReloadFill.color=new Color(1,.55f,.2f);m.defenseWeaponHud.SetActive(false);
  for(int i=0;i<m.gangCars.Length;i++){var q=Quaternion.LookRotation(m.gangCarStops[i].position-m.gangCarStarts[i].position);m.gangCars[i].rotation=q;m.gangCarStops[i].rotation=q;m.gangCarStarts[i].rotation=q;}
  foreach(var v in m.assaultVehicles){var q=Quaternion.LookRotation(v.stop.position-v.approach.position);v.car.rotation=q;v.approach.rotation=q;v.stop.rotation=q;}
  EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  File.WriteAllText("Logs/defense-presentation-result.txt","Saved HUD, speech subtitle and eye offset.\n");
 }
}}
#endif

