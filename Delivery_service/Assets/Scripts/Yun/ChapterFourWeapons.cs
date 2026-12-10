using System.Collections;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.InputSystem;
namespace DeliveryService.Woong.Ch4 {
// Chapter 3 weapons retain the Chapter 4 damage, mission-lock and hit-confirmation pipeline.
public sealed partial class Ch4PlayerWeaponController {
 bool UseRealtimeWeaponClock => AllowUnscaledSlowMoFire || (Ch4CombatCoordinator.Instance != null && Ch4CombatCoordinator.Instance.BulletTimeActive);
 Texture2D sniperMask;
 void OnDestroy(){if(sniperMask)Destroy(sniperMask);}
 void DrawSniperScope(){
  if(!SniperScopeVisible)return;
  var oldMatrix=GUI.matrix;float age=weaponClock-lastShotTime;float bounce=age>=0&&age<.38f?Mathf.Sin(Mathf.Min(1,age/.05f)*Mathf.PI*.5f)*Mathf.Pow(1-age/.38f,2):0;GUI.matrix=Matrix4x4.Translate(new Vector3(0,-Screen.height*.012f*bounce,0))*oldMatrix;
  var old=GUI.color;GUI.color=new Color(0,0,0,.96f);float size=Mathf.Min(Screen.width,Screen.height)*.85f;float left=(Screen.width-size)*.5f,top=(Screen.height-size)*.5f;
  GUI.DrawTexture(new Rect(0,0,Screen.width,top),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(0,top+size,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(0,top,left,size),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(left+size,top,Screen.width,size),Texture2D.whiteTexture);
  if(!sniperMask){sniperMask=new Texture2D(256,256,TextureFormat.RGBA32,false);var pixels=new Color[256*256];for(int y=0;y<256;y++)for(int x=0;x<256;x++){float r=Vector2.Distance(new Vector2(x,y),new Vector2(127.5f,127.5f))/127.5f;pixels[y*256+x]=new Color(0,0,0,Mathf.Clamp01((r-.965f)*70));}sniperMask.SetPixels(pixels);sniperMask.Apply();}GUI.color=Color.white;GUI.DrawTexture(new Rect(left,top,size,size),sniperMask);GUI.color=Color.black;
  float cx=Screen.width*.5f,cy=Screen.height*.5f;GUI.DrawTexture(new Rect(cx-size*.42f,cy-1,size*.84f,2),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(cx-1,cy-size*.42f,2,size*.84f),Texture2D.whiteTexture);
  for(int n=-4;n<=4;n++){if(n==0)continue;GUI.DrawTexture(new Rect(cx+n*size*.065f-1,cy-5,2,10),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(cx-5,cy+n*size*.065f-1,10,2),Texture2D.whiteTexture);}GUI.color=old;GUI.matrix=oldMatrix;
 }

 public bool SniperScopeVisible => SelectedWeapon==WeaponKind.M107 && IsWeaponDrawn && !IsReloading && !IsSwitching && !WeaponsLocked && motor!=null && !motor.ControlLocked && motor.AimBlend>.92f && Time.timeScale>0 && !Ch4SharedAssets.IsBlockingOverlayOpen();
 void OnGUI(){DrawSniperScope();}
 int rifleAmmo=10, machineAmmo=100;
 float switchingUntil;
 public bool IsChapterThreeGun => SelectedWeapon==WeaponKind.M107 || SelectedWeapon==WeaponKind.M249;
 public int MagazineCapacity => SelectedWeapon==WeaponKind.M107?10:100;
 public int MagazineAmmo => SelectedWeapon==WeaponKind.M107?rifleAmmo:machineAmmo;
 public bool IsSwitching => weaponClock<switchingUntil;
 public void SelectRifle(WeaponKind kind) {
  if(!IsChapterThreeGun || (kind!=WeaponKind.M107&&kind!=WeaponKind.M249) || kind==SelectedWeapon || WeaponsLocked || motor==null || motor.ControlLocked || AllowUnscaledSlowMoFire)return;
  StopAllCoroutines();IsReloading=false;ReloadProgress=0;SelectedWeapon=kind;IsWeaponDrawn=true;
  switchingUntil=weaponClock+.45f;nextFireTime=switchingUntil;BuildHeldWeaponModel();drawBlend=0;
 }
 void UpdateRifleInput(float now) {
  if(Cursor.lockState!=CursorLockMode.Locked)return;
  if(!AllowUnscaledSlowMoFire){
   if(Ch4Input.KeyPressed(Key.Digit1,KeyCode.Alpha1))SelectRifle(WeaponKind.M107);
   else if(Ch4Input.KeyPressed(Key.Digit2,KeyCode.Alpha2))SelectRifle(WeaponKind.M249);
   else if(Mouse.current!=null&&Mathf.Abs(Mouse.current.scroll.ReadValue().y)>.01f)SelectRifle(SelectedWeapon==WeaponKind.M107?WeaponKind.M249:WeaponKind.M107);
   if(Ch4Input.KeyPressed(Key.X,KeyCode.X)){ToggleWeaponHolster();return;}
  }
  if(!IsWeaponDrawn||IsSwitching)return;
  if(Ch4Input.KeyPressed(Key.R,KeyCode.R))BeginRifleReload();
  bool shoot=SelectedWeapon==WeaponKind.M107?Ch4Input.MousePressed(0):Ch4Input.MouseHeld(0);
  if(shoot)FireRifle(now);
 }
 public void BeginRifleReload(){if(!IsChapterThreeGun||IsReloading||IsSwitching||MagazineAmmo>=MagazineCapacity||WeaponsLocked||motor.ControlLocked)return;StartCoroutine(ReloadRifle());}
 IEnumerator ReloadRifle(){
  IsReloading=true;ReloadProgress=0;var kind=SelectedWeapon;float duration=kind==WeaponKind.M107?2.2f:3.1f;
  if(SuppliedAudio.Current!=null&&SuppliedAudio.Current.reload!=null)Ch4SharedAssets.PlayOneShotAt(SuppliedAudio.Current.reload,transform.position,.65f,1f,false);
  float t=0;while(t<duration){if(Time.timeScale>0&&!Ch4SharedAssets.IsBlockingOverlayOpen()&&!WeaponsLocked&&!motor.ControlLocked)t+=UseRealtimeWeaponClock?Time.unscaledDeltaTime:Time.deltaTime;ReloadProgress=Mathf.Clamp01(t/duration);yield return null;}
  if(kind==WeaponKind.M107)rifleAmmo=10;else machineAmmo=100;IsReloading=false;ReloadProgress=0;
 }
 void FireRifle(float now){
  if(IsReloading||IsSwitching||now<nextFireTime)return;if(MagazineAmmo<=0){BeginRifleReload();return;}
  bool sniper=SelectedWeapon==WeaponKind.M107;if(sniper)rifleAmmo--;else machineAmmo--;
  nextFireTime=now+(sniper?1.15f:.10f);lastShotTime=now;
  if(sniper)DeliveryService.Yun.Audio.GameplayAudio.M107Shot();else GunshotSound.Play(gameObject,false);
  motor.AddRecoil(sniper?2.8f:.24f,Random.Range(-.08f,.08f),sniper?.12f:.035f);
  motor.AddVibrationShake(sniper?.32f:.15f);
  FireHitscan(sniper?160:32,sniper?180:100,sniper?0:.012f);
  if(MagazineAmmo<=0)BeginRifleReload();
 }
 void UpdateRifleVisual(float dt,float now){
  if(!heldModel)return;
  bool show=IsWeaponDrawn&&!motor.ControlLocked;
  drawBlend=Mathf.MoveTowards(drawBlend,show&&!IsSwitching?1:0,dt*7);
  heldModel.gameObject.SetActive(show && !(SelectedWeapon==WeaponKind.M107&&!IsReloading&&motor.AimBlend>.92f));motor.adsFov=SelectedWeapon==WeaponKind.M107&&!IsReloading?18:44;
  float aim=IsReloading?0:motor.AimBlend;float age=now-lastShotTime;
  float kick=age<.3f?Mathf.Exp(-age*18):0;
  Vector3 p=Vector3.Lerp(restPosition,new Vector3(0,-.115f,.32f),aim);
  p+=new Vector3(0,-.38f*(1-drawBlend),-.055f*kick);
  Quaternion r=restRotation*Quaternion.Euler(-kick*(SelectedWeapon==WeaponKind.M107?7:2),0,0);
  if(IsReloading){float bend=Mathf.Sin(ReloadProgress*Mathf.PI);p+=new Vector3(-.04f,-.22f,-.06f)*bend;r*=Quaternion.Euler(20*bend,12*bend,-24*bend);}
  heldModel.localPosition=p;heldModel.localRotation=r;
 }
}
public sealed partial class Ch4HudUI {
 void UpdateRifleHud(){
  weaponHolsterHintText.text="";
  weaponBuffText.rectTransform.sizeDelta=new Vector2(320,22);
  weaponNameText.text=playerWeapon.SelectedWeapon==WeaponKind.M107?"M107 저격총":"M249";
  weaponIconImage.enabled=false;heatBarRoot.SetActive(false);pistolMagRoot.SetActive(true);
  int ammo=playerWeapon.MagazineAmmo;bool reload=playerWeapon.IsReloading;
  weaponAmmoMainText.text=reload?"재장전":$"{ammo}";
  weaponAmmoMainText.color=ammo==0?Danger:Orange;
  weaponGaugeLabelText.text=reload?"재장전 중":"탄창 · R 재장전";weaponGaugeLabelText.color=Cream;
  weaponGaugeValueText.text=reload?$"{Mathf.RoundToInt(playerWeapon.ReloadProgress*100)}%":$"{ammo} / {playerWeapon.MagazineCapacity}";
  weaponGaugeValueText.color=Cream;pistolReloadBarRoot.SetActive(reload);pistolReloadFill.fillAmount=playerWeapon.ReloadProgress;
  for(int i=0;i<pistolBulletPips.Count;i++)pistolBulletPips[i].gameObject.SetActive(false);
  weaponBuffText.text=playerWeapon.IsSwitching?"무기 교체 중":"[1] M107 · [2] M249 · 마우스 휠 교체";
 }
}
}
