using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
namespace DeliveryService.Woong.Ch4 {
public sealed partial class Ch4CutscenePlayer {
 bool dialoguePushActive;float dialoguePushStarted;
 string ChapterOneLine(Ch4DialogueLine line){
  string who=(line.speaker??"").Replace(" [무전]","").Trim();
  string raw=GameDialogue.Resolve(line.text??"");
  return StorySpeakerColors.Format(who=="상황"?"["+raw+"]":string.IsNullOrEmpty(who)?raw:who+": "+raw);
 }
 void ApplyChapterOneSubtitleLayout(){
  speakerText.gameObject.SetActive(false);controlsHintRoot.SetActive(false);
  var rt=(RectTransform)subtitleRoot.transform;rt.anchorMin=new Vector2(.1f,.09f);rt.anchorMax=new Vector2(.9f,.19f);rt.offsetMin=rt.offsetMax=Vector2.zero;
  bodyText.rectTransform.anchorMin=Vector2.zero;bodyText.rectTransform.anchorMax=Vector2.one;bodyText.rectTransform.offsetMin=bodyText.rectTransform.offsetMax=Vector2.zero;
  bodyText.font=Ch4SharedAssets.SubtitleFont;StorySpeakerColors.ApplySize(bodyText);bodyText.supportRichText=true;bodyText.color=Color.white;bodyText.alignment=TextAnchor.MiddleCenter;bodyText.lineSpacing=1.15f;
  topLetterboxRatio=.09f;bottomLetterboxRatio=.09f;ApplyLetterboxHeights();
 }
 void BeginChapterOneShot(Ch4DialogueLine line,bool locked){bool next=locked&&cameraActive&&string.IsNullOrEmpty(line.beatTag);if(!dialoguePushActive||!next)dialoguePushStarted=0;dialoguePushActive=next;}
 Vector3 ChapterOneCameraOffset(){if(dialoguePushActive&&!Ch4SharedAssets.IsBlockingOverlayOpen())dialoguePushStarted+=Time.deltaTime;return dialoguePushActive?cameraAnchorRot*Vector3.forward*(Mathf.SmoothStep(0,1,Mathf.Clamp01(dialoguePushStarted/5f))*.08f):Vector3.zero;}
}
public sealed partial class Ch4CombatCoordinator {
 sealed class HitTint {public Renderer renderer;public MaterialPropertyBlock[] original;public MaterialPropertyBlock[] working;public Color[] colors;public float remaining;}
 readonly Dictionary<Renderer,HitTint> hitTints=new Dictionary<Renderer,HitTint>();readonly List<Renderer> expiredTints=new List<Renderer>();
 static readonly int BaseColorId=Shader.PropertyToID("_BaseColor"),ColorId=Shader.PropertyToID("_Color");
 public void FlashBulletHit(Transform actor){
  var renderers=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
  foreach(var r in renderers){if(!r||!r.enabled)continue;if(hitTints.TryGetValue(r,out var existing)){existing.remaining=.18f;continue;}
   var mats=r.sharedMaterials;var state=new HitTint{renderer=r,remaining=.18f,original=new MaterialPropertyBlock[mats.Length],working=new MaterialPropertyBlock[mats.Length],colors=new Color[mats.Length]};
   for(int i=0;i<mats.Length;i++){state.original[i]=new MaterialPropertyBlock();state.working[i]=new MaterialPropertyBlock();r.GetPropertyBlock(state.original[i],i);r.GetPropertyBlock(state.working[i],i);var mat=mats[i];var original=state.original[i];int prop=mat&&mat.HasProperty(BaseColorId)?BaseColorId:ColorId;state.colors[i]=original.HasColor(prop)?original.GetColor(prop):mat&&mat.HasProperty(prop)?mat.GetColor(prop):Color.white;}
   hitTints.Add(r,state);
  }
 }
 void LateUpdate(){
  expiredTints.Clear();foreach(var pair in hitTints){var s=pair.Value;if(!s.renderer){expiredTints.Add(pair.Key);continue;}s.remaining-=Time.deltaTime;
   if(s.remaining<=0){RestoreTint(s);expiredTints.Add(pair.Key);continue;}
   float strength=Mathf.Clamp01(s.remaining/.12f)*.82f;
   for(int i=0;i<s.working.Length;i++){var color=Color.Lerp(s.colors[i],new Color(1,.055f,.025f,s.colors[i].a),strength);s.working[i].SetColor(BaseColorId,color);s.working[i].SetColor(ColorId,color);s.renderer.SetPropertyBlock(s.working[i],i);}
  }foreach(var r in expiredTints)hitTints.Remove(r);
 }
 static void RestoreTint(HitTint s){if(s.renderer)for(int i=0;i<s.original.Length;i++)s.renderer.SetPropertyBlock(s.original[i].isEmpty?null:s.original[i],i);}
 void OnDisable(){StopCombatPresentation();foreach(var s in hitTints.Values)RestoreTint(s);hitTints.Clear();}
}
}
