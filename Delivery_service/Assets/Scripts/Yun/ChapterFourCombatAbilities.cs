using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using DeliveryService.Yun.Audio;
namespace DeliveryService.Woong.Ch4 {
public sealed partial class Ch4CombatCoordinator {
 public float bulletTimeDuration=4f,bulletTimeCooldown=18f;
 public float BulletTimeRemaining {get;private set;}
 public float BulletTimeCooldownRemaining {get;private set;}
 float oldFixedStep=.02f;
 Ch4MissionDirector presentationDirector;
 SoundHandle combatMusic=SoundHandle.Invalid;
 public bool BulletTimeActive=>BulletTimeRemaining>0;
 public bool CanUseBulletTime=>PlayerMotor&&!PlayerMotor.ControlLocked&&PlayerVitality&&!PlayerVitality.IsDead&&IsGroundCombat();
 bool IsGroundCombat(){if(!presentationDirector)presentationDirector=FindFirstObjectByType<Ch4MissionDirector>();if(!presentationDirector)return false;var phase=presentationDirector.CurrentPhase;return phase==Ch4MissionPhase.CombatPart1||phase==Ch4MissionPhase.CombatPart2||phase==Ch4MissionPhase.CombatPart3_LandingZone;}
 public bool TryBulletTime(){if(!CanUseBulletTime||BulletTimeActive||BulletTimeCooldownRemaining>0||Time.timeScale<.95f||Ch4SharedAssets.IsBlockingOverlayOpen())return false;oldFixedStep=Time.fixedDeltaTime;BulletTimeRemaining=bulletTimeDuration;Time.timeScale=.3f;Time.fixedDeltaTime=oldFixedStep*.3f;return true;}
 void Update(){
  bool combat=IsGroundCombat();if(combat&&!combatMusic.IsValid)combatMusic=GameplayAudio.StartChapterFourCombatMusic();else if(!combat&&combatMusic.IsValid)combatMusic.Stop();
  if(BulletTimeActive&&!CanUseBulletTime){EndBulletTime();return;}
  if(Time.timeScale<=0||Ch4SharedAssets.IsBlockingOverlayOpen())return;
  BulletTimeCooldownRemaining=Mathf.Max(0,BulletTimeCooldownRemaining-Time.unscaledDeltaTime);
  if(BulletTimeActive){BulletTimeRemaining-=Time.unscaledDeltaTime;if(BulletTimeRemaining<=0)EndBulletTime();}
  else if(Ch4Input.KeyPressed(Key.F,KeyCode.F))TryBulletTime();
 }
 void EndBulletTime(){BulletTimeRemaining=0;BulletTimeCooldownRemaining=bulletTimeCooldown;if(Time.timeScale>0)Time.timeScale=1;Time.fixedDeltaTime=oldFixedStep;}
 void StopCombatPresentation(){if(BulletTimeActive)EndBulletTime();combatMusic.Stop();}
}
public sealed partial class Ch4HudUI {
 Text bulletTimeStatus;Image bulletTimeFill;
 void BuildBulletTimeRow(RectTransform card,Font font){
  card.sizeDelta=new Vector2(card.sizeDelta.x,178);
  var label=MakeText(card,"BulletTime",new Vector2(16,-100),new Vector2(316,23),font,18,Cream,TextAnchor.MiddleLeft);label.text="[F] 불릿타임";bulletTimeStatus=label;
  var track=MakeRect(card,"BulletTimeTrack",new Vector2(0,1),new Vector2(0,1),new Vector2(0,1));track.anchoredPosition=new Vector2(16,-127);track.sizeDelta=new Vector2(314,8);track.gameObject.AddComponent<Image>().color=TrackBg;
  var fill=MakeRect(track,"Fill",Vector2.zero,Vector2.one,new Vector2(0,.5f));fill.offsetMin=fill.offsetMax=Vector2.zero;bulletTimeFill=fill.gameObject.AddComponent<Image>();bulletTimeFill.sprite=flatBarSprite;bulletTimeFill.type=Image.Type.Filled;bulletTimeFill.fillMethod=Image.FillMethod.Horizontal;bulletTimeFill.color=Orange;
 }
 void UpdateBulletTimeRow(){var c=Ch4CombatCoordinator.Instance;if(!c||!bulletTimeStatus)return;bulletTimeStatus.text=c.BulletTimeActive?$"[F] 불릿타임  {c.BulletTimeRemaining:0.0}초":c.BulletTimeCooldownRemaining>0?$"[F] 불릿타임  대기 {c.BulletTimeCooldownRemaining:0}초":"[F] 불릿타임  준비 완료";bulletTimeFill.fillAmount=c.BulletTimeActive?c.BulletTimeRemaining/c.bulletTimeDuration:1-c.BulletTimeCooldownRemaining/c.bulletTimeCooldown;}
}
}
