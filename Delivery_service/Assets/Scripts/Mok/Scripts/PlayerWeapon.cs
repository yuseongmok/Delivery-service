using System.Collections;using System.Collections.Generic;using System.Linq;using UnityEngine;
namespace DeliveryService.Mok {
// 피자 인벤토리와 독립적인 한 칸짜리 무기 슬롯이다.
public sealed class PlayerWeapon : MonoBehaviour {
 public WeaponKind Equipped {get;private set;}=WeaponKind.None;
 public int Ammo {get;private set;}
 public bool SiegeLoadout {get;private set;}
 public bool Reloading=>reloadUntil>0;
 public bool Switching=>switchUntil>Time.time;
 public int MagazineSize=>Equipped==WeaponKind.M107?10:100;
 public float ReloadProgress=>Reloading?Mathf.Clamp01(1-(reloadUntil-Time.time)/reloadDuration):0;
 readonly Dictionary<Transform,Vector3> reloadMagRest=new Dictionary<Transform,Vector3>();
 readonly Dictionary<WeaponKind,int> magazines=new Dictionary<WeaponKind,int>();
 float reloadUntil,reloadDuration,switchAt,switchUntil,switchStart;
 WeaponKind pendingWeapon=WeaponKind.None;
 static bool SiegeGun(WeaponKind kind)=>kind==WeaponKind.M107||kind==WeaponKind.M249;
 public void SetSiegeLoadout(bool active){if(SiegeLoadout==active)return;SiegeLoadout=active;reloadUntil=0;switchUntil=0;pendingWeapon=WeaponKind.None;magazines.Clear();if(active&&SiegeGun(Equipped))Ammo=MagazineSize;}
 public bool SelectSiegeWeapon(WeaponKind kind){
  if(!SiegeLoadout||!SiegeGun(kind)||kind==Equipped||Switching||!Combat.CanAct||Combat.AttacksLocked)return false;
  reloadUntil=0;pendingWeapon=kind;switchStart=Time.time;switchAt=Time.time+.2f;switchUntil=Time.time+.48f;return true;
 }
 public bool BeginReload(){
  if(!SiegeLoadout||!SiegeGun(Equipped)||Reloading||Switching||Ammo>=MagazineSize||!Combat.CanAct)return false;
  reloadDuration=Equipped==WeaponKind.M107?2.2f:3.1f;reloadUntil=Time.time+reloadDuration;return true;
 }
 void TickSiegeWeapon(){
  if(!SiegeLoadout||!Combat.CanAct||Combat.AttacksLocked)return;
  if(pendingWeapon!=WeaponKind.None&&Time.time>=switchAt){var next=pendingWeapon;pendingWeapon=WeaponKind.None;Equip(next);}
  if(Reloading&&Time.time>=reloadUntil){Ammo=MagazineSize;reloadUntil=0;}
  if(!Switching&&SiegeGun(Equipped)&&Ammo<=0)BeginReload();
  if(Input.GetKeyDown(KeyCode.R))BeginReload();
 }
 public ThrownBrick Thrown {get;private set;}
 public bool HasWeapon=>Equipped!=WeaponKind.None;
 public bool HasInHand=>HasWeapon&&Thrown==null;
 public PlayerCombat Combat {get;private set;}
 PlayerTacticalStance stance;
 int attackVersion;bool heavySwing=true,reverseSwing;
 Vector3 pistolSight,pistolMuzzle,gatlingMuzzle; float shotAt=-100;
 Transform held; float nextAttack,animationEnd,animationStart; Quaternion restRotation; Vector3 restPosition;
 void Awake(){Combat=GetComponent<PlayerCombat>();}
 void Start(){stance=GetComponent<PlayerTacticalStance>();}
 public bool Purchase(WeaponKind kind){int i=(int)kind;if(i<0||i>3||MoneyManager.Instance==null)return false;
  if(!MoneyManager.Instance.SpendMoney(WeaponCatalog.Prices[i]))return false;
  Equip(kind);return true;}
 // 미션 지급 탄약은 상점 결제와 분리한다.
 public void SetMissionAmmo(int amount){if(Equipped==WeaponKind.Pistol)Ammo=Mathf.Clamp(amount,0,999);}
 public void GrantMissionAmmo(int amount){if(SiegeLoadout&&SiegeGun(Equipped))return;if(WeaponCatalog.IsFirearm(Equipped))Ammo=Mathf.Clamp(Ammo+Mathf.Max(0,amount),0,999);}
 public bool BuyAmmo(){if(Equipped!=WeaponKind.Pistol||Ammo>989||MoneyManager.Instance==null||!MoneyManager.Instance.SpendMoney(3000))return false;Ammo+=10;return true;}
 public void Equip(WeaponKind kind){if(SiegeLoadout&&SiegeGun(Equipped))magazines[Equipped]=Ammo;reloadUntil=0;pendingWeapon=WeaponKind.None;if(kind==WeaponKind.None)switchUntil=0;reloadMagRest.Clear();attackVersion++;animationEnd=0;if(Thrown!=null)Destroy(Thrown.gameObject);Thrown=null;if(held!=null)Destroy(held.gameObject);Equipped=kind;Ammo=SiegeLoadout&&SiegeGun(kind)?(magazines.TryGetValue(kind,out var saved)?saved:(kind==WeaponKind.M107?10:100)):0;nextAttack=Time.time+.25f;
  shotAt=-100;if(kind==WeaponKind.None)return;var prefab=WeaponCatalog.Model(kind);if(prefab==null)return;
  held=Instantiate(prefab,Combat.View.transform).transform;held.gameObject.name="Held "+kind;restPosition=kind==WeaponKind.Pistol?new Vector3(.23f,-.33f,.45f):WeaponCatalog.IsFirearm(kind)?new Vector3(.30f,-.46f,.30f):new Vector3(.32f,-.35f,.65f);restRotation=kind==WeaponKind.Pistol?Quaternion.Euler(0,-4,0):WeaponCatalog.IsFirearm(kind)?Quaternion.Euler(-2,-6,0):Quaternion.Euler(15,0,-18);if(kind==WeaponKind.M107||kind==WeaponKind.M249){restPosition=new Vector3(.22f,-.24f,.25f);restRotation=Quaternion.identity;}held.localPosition=restPosition;held.localRotation=restRotation;
  if(kind==WeaponKind.Pistol){
   // 슬라이드의 실제 상단과 총구를 카메라 기준으로 맞춘다. 프리팹 원점은 손잡이 아래에 있다.
   var slide=held.GetComponentsInChildren<Renderer>().FirstOrDefault(r=>r.name=="Slide");
   if(slide){var b=slide.localBounds;var center=held.InverseTransformPoint(slide.transform.TransformPoint(b.center));var max=held.InverseTransformPoint(slide.transform.TransformPoint(b.max));var min=held.InverseTransformPoint(slide.transform.TransformPoint(b.min));pistolSight=new Vector3(center.x,Mathf.Max(max.y,min.y),Mathf.Min(max.z,min.z));pistolMuzzle=new Vector3(center.x,center.y,Mathf.Max(max.z,min.z));}
   else{pistolSight=new Vector3(0,.33f,0);pistolMuzzle=new Vector3(0,.30f,.25f);}
  }
  if(WeaponCatalog.IsFirearm(kind)&&kind!=WeaponKind.Pistol){
   // YunGatlingModel은 +Z 쪽이 총열 끝이다. 전체 외형의 앞쪽 끝을 총구로 쓴다.
   bool first=true;var b=new Bounds();foreach(var r in held.GetComponentsInChildren<Renderer>()){var lb=r.localBounds;for(int n=0;n<8;n++){var v=lb.center+Vector3.Scale(lb.extents,new Vector3((n&1)==0?-1:1,(n&2)==0?-1:1,(n&4)==0?-1:1));var p=held.InverseTransformPoint(r.transform.TransformPoint(v));if(first){b=new Bounds(p,Vector3.zero);first=false;}else b.Encapsulate(p);}}
   gatlingMuzzle=first?new Vector3(0,.21f,.52f):new Vector3(b.center.x,Mathf.Lerp(b.min.y,b.max.y,.42f),b.max.z);
  }
  foreach(var c in held.GetComponentsInChildren<Collider>())Destroy(c);foreach(var t in held.GetComponentsInChildren<Transform>())t.gameObject.layer=2;}
 void Update(){TickSiegeWeapon();UpdateHeldPose();
  if(!Combat.CanAct||Combat.AttacksLocked||Reloading||Switching||!HasInHand)return;if(WeaponCatalog.IsAutomatic(Equipped)){if(Input.GetMouseButton(0))Attack(false);return;}
  if(Input.GetMouseButtonDown(0))Attack(false);else if(!WeaponCatalog.IsFirearm(Equipped)&&Input.GetMouseButtonDown(1))Attack(true);}
 // 긴 무기의 끝이 카메라 뒤로 돌아가지 않도록 전방에서 준비·타격·회수를 나눈다.
 public void UpdateHeldPose(){if(!held)return;foreach(var pair in reloadMagRest)if(pair.Key)pair.Key.localPosition=pair.Value;held.gameObject.SetActive(HasInHand&&Combat.CanAct&&!(Equipped==WeaponKind.M107&&stance&&stance.AimAmount>.92f));float p=animationEnd>Time.time?Mathf.Clamp01((Time.time-animationStart)/(animationEnd-animationStart)):1;
 if(WeaponCatalog.IsFirearm(Equipped)&&Equipped!=WeaponKind.Pistol){float aim=stance?stance.AimAmount:0;float age=Time.time-shotAt;bool firing=age<.14f;
  // 허리 높이로 받쳐 들고, 조준하면 화면 가운데 쪽으로 조금 올린다. 연사 중에는 잘게 떨린다.
  var jitter=firing?new Vector3(Mathf.Sin(Time.time*93)*.006f,Mathf.Sin(Time.time*71)*.006f,-.018f):Vector3.zero;
  held.localPosition=Vector3.Lerp(restPosition,(Equipped==WeaponKind.M107||Equipped==WeaponKind.M249)?new Vector3(.03f,-.12f,.32f):new Vector3(.16f,-.40f,.30f),aim)+jitter;
  float recoil=Equipped==WeaponKind.M107?Mathf.Exp(-Mathf.Max(0,age)*15)*(age<.45f?1:0):0;
  held.localPosition+=new Vector3(0,.025f,-.10f)*recoil;
  held.localRotation=Quaternion.Slerp(restRotation,Quaternion.Euler(0,-2,0),aim)*Quaternion.Euler(Equipped==WeaponKind.M107?-8*recoil:firing?-1.2f:0,0,0);
  if(Reloading){float r=ReloadProgress;float dip=Mathf.Sin(Mathf.PI*r);held.localPosition+=new Vector3(.04f,-.15f,-.08f)*dip;held.localRotation*=Quaternion.Euler(18*dip,0,24*dip);var mag=held.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name.ToLowerInvariant().Contains("magazine"));if(mag){if(!reloadMagRest.ContainsKey(mag))reloadMagRest[mag]=mag.localPosition;mag.localPosition=reloadMagRest[mag]-Vector3.up*(Mathf.Sin(Mathf.PI*Mathf.Clamp01((r-.15f)/.65f))*.12f);}}
  if(Switching){float r=Mathf.Clamp01((Time.time-switchStart)/.48f);float dip=pendingWeapon!=WeaponKind.None?Mathf.Clamp01(r/.42f):1-Mathf.SmoothStep(0,1,(r-.42f)/.58f);held.localPosition+=new Vector3(.06f,-.5f,-.1f)*dip;held.localRotation*=Quaternion.Euler(22*dip,-12*dip,10*dip);}
  if(!firing&&!Reloading&&!Switching)ApplyWalkSway(1);return;}
 if(Equipped==WeaponKind.Pistol){float aim=stance?stance.AimAmount:0;float age=Time.time-shotAt;
  float kick=age<.22f?Mathf.Sin(Mathf.Clamp01(age/.22f)*Mathf.PI)*Mathf.Exp(-age*5):0;
  var aligned=new Vector3(0,-.008f,.38f)-pistolSight;
  held.localPosition=Vector3.Lerp(restPosition,aligned,aim)+new Vector3(0,.012f,-.035f)*kick;
  held.localRotation=Quaternion.Slerp(restRotation,Quaternion.identity,aim)*Quaternion.Euler(-5*kick,0,0);return;}
 MeleePose(Equipped,p,out var position,out var rotation);if(Equipped==WeaponKind.Bat){BatSwingVisual.Pose(p,heavySwing,reverseSwing,out position,out rotation);BatSwingVisual.Set(held,p);}held.localPosition=position;held.localRotation=rotation;ApplyWalkSway(p);
 }
 void ApplyWalkSway(float phase){if(phase<1||!stance||!stance.WalkFeedback)return;held.localPosition+=stance.WalkFeedback.HandOffset;held.localRotation*=stance.WalkFeedback.HandRotation;}
 public static void MeleePose(WeaponKind kind,float phase,out Vector3 position,out Quaternion rotation){
 bool brick=kind==WeaponKind.Brick;var rest=new Vector3(.32f,-.35f,.65f);var wind=brick?new Vector3(.28f,.08f,.62f):new Vector3(.42f,-.25f,.72f);var hit=brick?new Vector3(.02f,-.10f,.82f):new Vector3(.03f,-.16f,.70f);var follow=brick?new Vector3(.02f,-.40f,.75f):new Vector3(-.28f,-.28f,.65f);
 var r0=Quaternion.Euler(15,0,-18);var r1=Quaternion.Euler(brick?-15:-8,brick?0:-25,brick?-8:-30);var r2=Quaternion.Euler(brick?55:72,brick?0:-10,brick?8:35);var r3=Quaternion.Euler(brick?65:95,brick?0:15,brick?8:70);
 phase=Mathf.Clamp01(phase);if(phase<.25f){float t=Mathf.SmoothStep(0,1,phase/.25f);position=Vector3.Lerp(rest,wind,t);rotation=Quaternion.Slerp(r0,r1,t);}else if(phase<.52f){float t=Mathf.SmoothStep(0,1,(phase-.25f)/.27f);position=Vector3.Lerp(wind,hit,t);rotation=Quaternion.Slerp(r1,r2,t);}else if(phase<.68f){float t=Mathf.SmoothStep(0,1,(phase-.52f)/.16f);position=Vector3.Lerp(hit,follow,t);rotation=Quaternion.Slerp(r2,r3,t);}else{float t=Mathf.SmoothStep(0,1,(phase-.68f)/.32f);position=Vector3.Lerp(follow,rest,t);rotation=Quaternion.Slerp(r3,r0,t);}
 }
 public bool Attack(bool throwing){if(!Combat.CanAct||Combat.AttacksLocked||Reloading||Switching||!HasInHand||Combat.IsKicking||Time.time<nextAttack)return false;int i=(int)Equipped;
  if(WeaponCatalog.IsFirearm(Equipped)&&Equipped!=WeaponKind.Pistol){if(throwing)return false;if(Equipped==WeaponKind.M107||Equipped==WeaponKind.M249){if(Ammo<=0){BeginReload();return false;}Ammo--;}nextAttack=Time.time+WeaponCatalog.Cooldown[i];if(Equipped==WeaponKind.M107)DeliveryService.Yun.Audio.GameplayAudio.M107Shot();else GunshotSound.Play(gameObject,false);Shoot(gatlingMuzzle,WeaponCatalog.Damage[i],Equipped==WeaponKind.M107?0:.018f);shotAt=Time.time;return true;}
  if(Equipped==WeaponKind.Pistol){if(throwing||Ammo<=0){DeliveryRequestNotice.Show("탄약은 무기점에서 구매하세요.");return false;}Ammo--;nextAttack=Time.time+.6f;GunshotSound.Play(gameObject,false,.72f);Shoot(pistolMuzzle,55,0);shotAt=Time.time;return true;}
  heavySwing=WeaponCatalog.UsesHeavySecondary(Equipped)&&throwing;if(Equipped==WeaponKind.Bat&&!heavySwing)reverseSwing=!reverseSwing;
  float cooldown=Equipped==WeaponKind.Bat?(heavySwing?1.05f:.72f):WeaponCatalog.Cooldown[i];
  nextAttack=Time.time+cooldown;animationStart=Time.time;animationEnd=Time.time+(Equipped==WeaponKind.Bat?(heavySwing?.8f:.62f):cooldown*.65f);
  if(throwing&&!WeaponCatalog.UsesHeavySecondary(Equipped)){Throw();return true;}
  StartCoroutine(Swing(Equipped,++attackVersion));return true;}
 IEnumerator Swing(WeaponKind kind,int version){yield return new WaitForSeconds((animationEnd-animationStart)*.52f);if(version==attackVersion&&Combat.CanAct&&Equipped==kind&&HasInHand)Resolve();}
 bool Ignore(Transform t){var inv=GetComponent<ToppingInventory>();return t.IsChildOf(transform)||(inv!=null&&((inv.HoldPoint!=null&&t.IsChildOf(inv.HoldPoint))||(inv.HeldPizza!=null&&t.IsChildOf(inv.HeldPizza.transform))));}
 public int Resolve(){if(Equipped==WeaponKind.None)return 0;var cam=Combat.View;int i=(int)Equipped;var seen=new HashSet<int>();int count=0;
  // 참치는 부채꼴 여러 광선으로 쓸어 치고, 각 광선은 첫 장애물에서 멈춘다.
  int rays=Equipped==WeaponKind.Bat&&heavySwing?3:(Equipped==WeaponKind.Tuna||Equipped==WeaponKind.Bat)?9:1;for(int r=0;r<rays;r++){var dir=Quaternion.AngleAxis(rays==1?0:(r-(rays-1)*.5f)*9,cam.transform.up)*cam.transform.forward;
   var hits=Physics.SphereCastAll(cam.transform.position,.18f,dir,WeaponCatalog.Reach[i],~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance);
   foreach(var h in hits){if(Ignore(h.transform))continue;var citizen=h.collider.GetComponentInParent<CitizenCombat>();var robber=h.collider.GetComponentInParent<RobberAI>();var police=h.collider.GetComponentInParent<PoliceCombat>();var target=police!=null?(Component)police:citizen!=null?(Component)citizen:robber;
    if(target!=null&&seen.Add(target.GetInstanceID())&&Hit(h.collider,dir,(Equipped==WeaponKind.Bat&&heavySwing?65:WeaponCatalog.Damage[i])))count++;break;}}
  // 광역 무기가 여러 명을 맞혀도 한 번 휘두른 충격음과 흔들림은 한 번만 준다.
  if(count>0)KickImpactFeedback.Play(Combat,Equipped);
  return count;}
 public bool Hit(Collider collider,Vector3 direction,int damage){var police=collider.GetComponentInParent<PoliceCombat>();if(police!=null)return police.ReceiveHit(Combat,direction,damage);var citizen=collider.GetComponentInParent<CitizenCombat>();var robber=collider.GetComponentInParent<RobberAI>();
  if(citizen!=null){if(robber!=null)robber.DropLoot();return citizen.ReceiveKick(Combat,direction,damage);}return robber!=null&&robber.ReceiveKick(direction);}
 void Shoot(Vector3 muzzle,int damage,float spread){var cam=Combat.View;var direction=Equipped==WeaponKind.M107?cam.transform.forward:FirearmBallistics.Direction(cam,stance?stance.AimAmount:0);if(spread>0)direction=(direction+Random.insideUnitSphere*spread).normalized;var end=cam.transform.position+direction*WeaponCatalog.Reach[(int)Equipped];var start=held.TransformPoint(muzzle);
  bool found=DeliveryService.Yun.SiegeCoverActor.CastPlayerShot(cam.transform.position,direction,WeaponCatalog.Reach[(int)Equipped],transform,out var hit);if(found)end=hit.point;
  if(FirearmBallistics.Cast(start,(end-start).normalized,Vector3.Distance(start,end),transform,out var wall)){hit=wall;end=wall.point;found=true;}
  if(found){if(FirearmBallistics.Headshot(hit))damage*=2;var citizen=hit.collider.GetComponentInParent<CitizenCombat>();if(citizen){if(Equipped==WeaponKind.M107||(Equipped==WeaponKind.Pistol&&citizen.GetComponent<DeliveryService.Yun.SiegeCoverActor>()))damage=CitizenCombat.Lethal;/* 3챕터 가게 총격전: 데저트 이글은 한 발에 쓰러뜨린다 */var robber=citizen.GetComponent<RobberAI>();if(robber)robber.DropLoot();citizen.ReceiveBullet(Combat,direction,damage);}else Hit(hit.collider,direction,damage);BulletImpactFeedback.Play(hit);}
  PrologueTracer.Spawn(start,end,new Color(1,.8f,.3f));bool scoped=Equipped==WeaponKind.M107&&stance&&stance.AimAmount>.9f;GunShotFeedback.Fire(held,muzzle,scoped?null:cam);if(scoped)GunShotFeedback.ScopeKick(cam);if(Equipped==WeaponKind.M107)held.GetComponent<GunShotFeedback>().recoilScale=4;
 }

 void Throw(){var cam=Combat.View;var pos=cam.transform.position;
  var go=Instantiate(WeaponCatalog.Model(Equipped),pos,cam.transform.rotation);go.name="Thrown "+Equipped;
  // 각 무기의 실제 외형을 감싸는 충돌체를 만들고 원본 장식 충돌체는 제거한다.
  var bounds=new Bounds(Vector3.zero,Vector3.zero);bool first=true;
  foreach(var renderer in go.GetComponentsInChildren<Renderer>()){
   var local=renderer.localBounds;
   for(int n=0;n<8;n++){var v=local.center+Vector3.Scale(local.extents,new Vector3((n&1)==0?-1:1,(n&2)==0?-1:1,(n&4)==0?-1:1));var point=go.transform.InverseTransformPoint(renderer.transform.TransformPoint(v));if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);}
  }
  foreach(var old in go.GetComponentsInChildren<Collider>()){old.enabled=false;Destroy(old);}
  var col=go.AddComponent<BoxCollider>();col.center=bounds.center;col.size=Vector3.Max(bounds.size,Vector3.one*.08f);
  var rb=go.AddComponent<Rigidbody>();rb.mass=Equipped==WeaponKind.Tuna?3:1.2f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;rb.interpolation=RigidbodyInterpolation.Interpolate;
  rb.linearVelocity=cam.transform.forward*(Equipped==WeaponKind.Tuna?12:16)+Vector3.up*2;rb.angularVelocity=cam.transform.right*10;
  Thrown=go.AddComponent<ThrownBrick>();Thrown.owner=this;Thrown.kind=Equipped;
  foreach(var t in go.GetComponentsInChildren<Transform>())t.gameObject.layer=13;
  foreach(var own in GetComponentsInChildren<Collider>())Physics.IgnoreCollision(col,own);
  var inv=GetComponent<ToppingInventory>();if(inv!=null&&inv.HeldPizza!=null)foreach(var own in inv.HeldPizza.GetComponentsInChildren<Collider>())Physics.IgnoreCollision(col,own);
  if(held!=null)held.gameObject.SetActive(false);
 }
 public bool Recover(ThrownBrick brick){if(brick==null||brick!=Thrown||brick.kind!=Equipped)return false;Thrown=null;Destroy(brick.gameObject);return true;}
 Texture2D sniperMask;
 void OnDestroy(){if(sniperMask)Destroy(sniperMask);}
 void DrawSniperScope(){
  if(Equipped!=WeaponKind.M107||!Combat.CanAct||!stance||stance.AimAmount<.92f)return;
  var oldMatrix=GUI.matrix;float age=Time.time-shotAt;float bounce=age>=0&&age<.38f?Mathf.Sin(Mathf.Min(1,age/.05f)*Mathf.PI*.5f)*Mathf.Pow(1-age/.38f,2):0;GUI.matrix=Matrix4x4.Translate(new Vector3(0,-Screen.height*.012f*bounce,0))*oldMatrix;
  var old=GUI.color;GUI.color=new Color(0,0,0,.96f);float size=Mathf.Min(Screen.width,Screen.height)*.85f;float left=(Screen.width-size)*.5f,top=(Screen.height-size)*.5f;
  GUI.DrawTexture(new Rect(0,0,Screen.width,top),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(0,top+size,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(0,top,left,size),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(left+size,top,Screen.width,size),Texture2D.whiteTexture);
  if(!sniperMask){sniperMask=new Texture2D(256,256,TextureFormat.RGBA32,false);var pixels=new Color[256*256];for(int y=0;y<256;y++)for(int x=0;x<256;x++){float r=Vector2.Distance(new Vector2(x,y),new Vector2(127.5f,127.5f))/127.5f;pixels[y*256+x]=new Color(0,0,0,Mathf.Clamp01((r-.965f)*70));}sniperMask.SetPixels(pixels);sniperMask.Apply();}GUI.color=Color.white;GUI.DrawTexture(new Rect(left,top,size,size),sniperMask);GUI.color=Color.black;
  float cx=Screen.width*.5f,cy=Screen.height*.5f;GUI.DrawTexture(new Rect(cx-size*.42f,cy-1,size*.84f,2),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(cx-1,cy-size*.42f,2,size*.84f),Texture2D.whiteTexture);
  for(int n=-4;n<=4;n++){if(n==0)continue;GUI.DrawTexture(new Rect(cx+n*size*.065f-1,cy-5,2,10),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(cx-5,cy+n*size*.065f-1,10,2),Texture2D.whiteTexture);}GUI.color=old;GUI.matrix=oldMatrix;
 }
 void OnGUI(){DrawSniperScope();if(SiegeLoadout)return;if(!HasWeapon||!Combat.CanAct)return;var s=new GUIStyle(GUI.skin.label){font=MokUIFont.Font,fontSize=18,alignment=TextAnchor.MiddleRight};GUI.Label(new Rect(Screen.width-320,Screen.height-85,290,35),WeaponCatalog.Names[(int)Equipped]+(Thrown!=null?" · 회수 필요":(Equipped==WeaponKind.Pistol||Equipped==WeaponKind.M107||Equipped==WeaponKind.M249)?$"  {Ammo}발":Equipped==WeaponKind.Gatling?"  좌클릭 유지 연사":""),s);}
}
}
