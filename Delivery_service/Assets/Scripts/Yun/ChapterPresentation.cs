using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DeliveryService.Yun {
// Saved profiles/UI are shared by chapters; dynamic cinematic cameras use the same presentation.
[DefaultExecutionOrder(30000)]
public sealed class ChapterPresentation : MonoBehaviour {
 public static string CharacterLabel(string value){
  if(string.IsNullOrEmpty(value))return value;
  return System.Text.RegularExpressions.Regex.Replace(value,@"^(실장|플레이어|야마자키파 두목|야마자키파 보스|야마자키 보스)(?=$|\s*\[|:|;)",m=>m.Value=="실장"?"실장 박희연":m.Value=="플레이어"?"나":"야마자키파 보스 윤소연");
 }
 public static string DialogueNames(string value){
  if(string.IsNullOrEmpty(value))return value;
  var lines=value.Split('\n');for(int i=0;i<lines.Length;i++)lines[i]=CharacterLabel(lines[i]);return string.Join("\n",lines);
 }
 public Volume grade;
 public VolumeProfile dayProfile, nightProfile;
 public Image[] gameplayCrosshairs;
 readonly HashSet<Camera> configured=new HashSet<Camera>();
 PlayerWeapon weapon;PlayerTacticalStance stance;ChapterThreeSiege siege;float nextLookup;
 void OnEnable(){RenderPipelineManager.beginCameraRendering+=BeforeCamera;}
 void OnDisable(){RenderPipelineManager.beginCameraRendering-=BeforeCamera;}
 void BeforeCamera(ScriptableRenderContext context,Camera camera){
  if(!camera||camera.cameraType!=CameraType.Game||camera.targetTexture||camera.orthographic||camera.cullingMask==(1<<5))return;
  if(configured.Contains(camera))return;
  var data=camera.GetUniversalAdditionalCameraData();if(data.renderType==CameraRenderType.Overlay||camera.name.ToLowerInvariant().Contains("caption"))return;
  data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.Medium;camera.allowHDR=true;configured.Add(camera);
 }
 void LateUpdate(){
  if(grade&&dayProfile&&nightProfile){bool night=RenderSettings.sun&&RenderSettings.sun.intensity<.35f;var wanted=night?nightProfile:dayProfile;if(grade.sharedProfile!=wanted)grade.sharedProfile=wanted;}
  if(Time.unscaledTime>=nextLookup){nextLookup=Time.unscaledTime+1;weapon=FindFirstObjectByType<PlayerWeapon>();stance=weapon?weapon.GetComponent<PlayerTacticalStance>():null;siege=FindFirstObjectByType<ChapterThreeSiege>();}
  bool scoped=weapon&&weapon.Equipped==WeaponKind.M107&&weapon.Combat&&weapon.Combat.CanAct&&stance&&stance.AimAmount>=.92f;
  bool hide=Time.timeScale<=0||StoryCutscene.Active||scoped||(siege&&siege.M2Mounted);
  if(gameplayCrosshairs!=null)foreach(var image in gameplayCrosshairs)if(image)image.enabled=!hide;
 }
}
}
