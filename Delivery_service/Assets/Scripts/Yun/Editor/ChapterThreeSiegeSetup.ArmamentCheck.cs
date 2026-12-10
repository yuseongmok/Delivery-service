#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
public static partial class ChapterThreeSiegeSetup {
 [InitializeOnLoadMethod] static void RegisterArmamentCheck(){EditorApplication.update+=PollArmamentCheck;}
 static bool armamentStarted;static bool oldInvincible;
 static void PollArmamentCheck(){
  if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
  if(!EditorApplication.isPlaying){armamentStarted=false;if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists("Logs/siege-armament-check.txt"))return;File.Delete("Logs/siege-armament-check.txt");SessionState.SetBool("Siege.Armament.Check",true);EditorApplication.EnterPlaymode();return;}
  if(!SessionState.GetBool("Siege.Armament.Check",false)||armamentStarted)return;
  var m=UnityEngine.Object.FindFirstObjectByType<ChapterThreeSiege>();if(!m)return;armamentStarted=true;oldInvincible=DeveloperCheats.Invincible;DeveloperCheats.SetInvincible(true);SetHeavyReviewSize();m.StartCoroutine(RunArmamentCheck(m));
 }
 static void ArmamentAssert(bool ok,string message){File.AppendAllText("Logs/siege-armament-result.txt",(ok?"PASS ":"FAIL ")+message+"\n");if(!ok){DeveloperCheats.SetInvincible(oldInvincible);SessionState.SetBool("Siege.Armament.Check",false);EditorApplication.ExitPlaymode();throw new Exception(message);}}
 static IEnumerator RunArmamentCheck(ChapterThreeSiege m){
  File.WriteAllText("Logs/siege-armament-result.txt","");yield return null;yield return m.DeveloperPrepareDefense();
  void Set(string n,object v)=>typeof(ChapterThreeSiege).GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(m,v);
  void Call(string n,params object[] args)=>typeof(ChapterThreeSiege).GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,args);
  ArmamentAssert(m.callLines.Any(x=>x.Contains("여보세요, 박진웅")),"phone greeting saved");
  Set("<State>k__BackingField",ChapterThreeSiege.Phase.Intro);
  m.StartCoroutine((IEnumerator)typeof(ChapterThreeSiege).GetMethod("GangArrivalIntro",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(m,null));
  yield return new WaitForSeconds(1.5f);ScreenCapture.CaptureScreenshot("Logs/siege-convoy-moving.png");yield return new WaitForSeconds(5.5f);Call("EndDialogueCamera");m.dialogueRoot.SetActive(false);
  var car=m.gangCars[0];var wheel=car.GetComponentsInChildren<Transform>(true).First(t=>t.name.Contains("Sedan_Wheel_"));var q=wheel.localRotation;var start=car.position;var delta=(m.gangCarStops[0].position-m.gangCarStarts[0].position).normalized;
  Call("DriveSiegeCar",car,start+delta*.5f);ArmamentAssert(Vector3.Dot(car.forward,delta)>.99f&&Quaternion.Angle(q,wheel.localRotation)>30,"car travels nose-first and wheel rotates by travel distance");
  Set("<State>k__BackingField",ChapterThreeSiege.Phase.Defending);Set("<DefenseRemaining>k__BackingField",m.defenseSeconds);Call("InitializeBattle");Call("SetFrontClosed",0f);Call("SetBattleCoverVisible",true);
  var w=m.player.GetComponent<PlayerWeapon>();w.Equip(WeaponKind.M107);m.player.transform.rotation=Quaternion.Euler(0,180,0);m.player.View.transform.localRotation=Quaternion.Euler(-15,0,0);m.player.GetComponentInChildren<CameraMove>().SyncViewFromTransform();Cursor.lockState=CursorLockMode.Locked;
  yield return new WaitForSeconds(.5f);ArmamentAssert(w.SiegeLoadout&&w.Ammo==10,"M107 starts with ten-round magazine");
  var originalPosition=m.player.transform.position;var originalView=m.player.View.transform.localRotation;var controller=m.player.GetComponent<CharacterController>();controller.enabled=false;Set("busy",true);m.player.transform.position=new Vector3(0,80,0);m.player.View.transform.localRotation=Quaternion.identity;
  var target=UnityEngine.Object.Instantiate(m.reinforcementPrefab,m.player.View.transform.position+m.player.View.transform.forward*5,Quaternion.identity);
  target.gameObject.SetActive(true);target.ExternalAttackControl=true;target.Npc.ExternalControl=true;var agent=target.GetComponent<UnityEngine.AI.NavMeshAgent>();if(agent)agent.enabled=false;
  yield return new WaitForSeconds(.3f);target.transform.position=m.player.View.transform.position+m.player.View.transform.forward*5;Physics.SyncTransforms();
  SiegeCoverActor.CastPlayerShot(m.player.View.transform.position,m.player.View.transform.forward,100,m.player.transform,out var probe);File.AppendAllText("Logs/siege-armament-result.txt","DIAG ray="+(probe.collider?probe.collider.name:"none")+" target="+target.transform.position+" health="+target.Health+" colliders="+string.Join(";",target.GetComponentsInChildren<Collider>().Select(c=>c.name+" "+c.enabled+" "+c.bounds.center))+"\n");
  ArmamentAssert(w.Attack(false),"M107 live shot fires");yield return null;
  ArmamentAssert(target.Health<=0,"M107 single body shot kills a live hostile");UnityEngine.Object.Destroy(target.gameObject);m.player.transform.position=originalPosition;m.player.View.transform.localRotation=originalView;controller.enabled=true;Set("busy",false);
  var audio=UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);ArmamentAssert(audio.Any(a=>a.isPlaying&&a.clip&&a.clip.name.Contains("FarewellFinalShot")),"M107 uses cinematic gunshot clip");
  InputSystem.QueueStateEvent(Mouse.current,new MouseState().WithButton(MouseButton.Right));yield return new WaitForSeconds(1.2f);
  ArmamentAssert(m.player.GetComponent<PlayerTacticalStance>().AimAmount>.9f,"M107 scope active");ArmamentAssert(w.Attack(false),"scoped M107 fires");yield return new WaitForSeconds(.05f);
  var kick=m.player.View.GetComponent<GunShotFeedback>();ArmamentAssert(kick&&kick.isActiveAndEnabled,"scope recoil remains active while gun mesh hidden");
  var rotation=m.player.View.transform.localRotation;var before=typeof(GunShotFeedback).GetMethod("Before",BindingFlags.NonPublic|BindingFlags.Instance);var after=typeof(GunShotFeedback).GetMethod("After",BindingFlags.NonPublic|BindingFlags.Instance);
  before.Invoke(kick,new object[]{default(UnityEngine.Rendering.ScriptableRenderContext),m.player.View});ArmamentAssert(Quaternion.Angle(rotation,m.player.View.transform.localRotation)>.2f,"scope kicks upward during shot");after.Invoke(kick,new object[]{default(UnityEngine.Rendering.ScriptableRenderContext),m.player.View});ArmamentAssert(Quaternion.Angle(rotation,m.player.View.transform.localRotation)<.01f,"scope restores aim without drift");
  yield return new WaitForSeconds(.45f);before.Invoke(kick,new object[]{default(UnityEngine.Rendering.ScriptableRenderContext),m.player.View});ArmamentAssert(Quaternion.Angle(rotation,m.player.View.transform.localRotation)<.01f,"scope recoil finishes");InputSystem.QueueStateEvent(Mouse.current,new MouseState());yield return null;
  typeof(PlayerWeapon).GetField("<Ammo>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(w,0);yield return null;yield return null;
  ArmamentAssert(w.Reloading&&!w.Attack(false),"empty M107 automatically reloads and blocks firing");yield return new WaitForSeconds(.9f);ScreenCapture.CaptureScreenshot("Logs/siege-m107-reloading.png");yield return new WaitForSeconds(1.5f);ArmamentAssert(w.Ammo==10&&!w.Reloading,"M107 refills from unlimited reserve");
  InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.Digit2));yield return null;yield return null;InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());ArmamentAssert(w.Switching&&!w.Attack(false),"number 2 starts switch and blocks firing");yield return new WaitForSeconds(.65f);ArmamentAssert(w.Equipped==WeaponKind.M249&&w.Ammo==100,"number 2 equips M249 with full magazine");
  yield return new WaitForSeconds(.3f);ArmamentAssert(w.Attack(false),"M249 fires");int saved=w.Ammo;
  InputSystem.QueueStateEvent(Mouse.current,new MouseState{scroll=new Vector2(0,-120)});yield return null;yield return null;InputSystem.QueueStateEvent(Mouse.current,new MouseState());yield return new WaitForSeconds(.65f);ArmamentAssert(w.Equipped==WeaponKind.M107,"wheel-down cycles to M107");
  w.SelectSiegeWeapon(WeaponKind.M249);yield return new WaitForSeconds(.65f);ArmamentAssert(w.Ammo==saved,"weapon switching preserves remaining ammunition");
  typeof(PlayerWeapon).GetField("<Ammo>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(w,0);yield return null;yield return null;ArmamentAssert(w.Reloading,"M249 automatically reloads");yield return new WaitForSeconds(1.2f);ScreenCapture.CaptureScreenshot("Logs/siege-m249-reloading.png");yield return new WaitForSeconds(2.1f);ArmamentAssert(w.Ammo==100,"M249 refills from unlimited reserve");
  Set("<DefenseRemaining>k__BackingField",m.defenseSeconds-m.m2UnlockSeconds-1);yield return null;ArmamentAssert(m.MountM2(),"M2 mount works");yield return new WaitForSeconds(.4f);ArmamentAssert(!m.player.TryKick()&&m.player.AttacksLocked,"M2 blocks barehand attack");int shots=0;for(float t=0;t<22;t+=Time.deltaTime){if(m.FireM2())shots++;yield return null;}
  ArmamentAssert(shots>180&&!m.M2Overheated&&m.M2Heat==0&&m.M2Rounds==m.m2BeltCapacity,"M2 fires beyond one belt without reload or overheating");ScreenCapture.CaptureScreenshot("Logs/siege-m2-no-heat.png");m.DismountM2();ArmamentAssert(!m.player.AttacksLocked&&w.Equipped==WeaponKind.M249&&w.Ammo==100,"dismount restores controls and rifle magazine");
  ArmamentAssert(m.defenseWeaponHud&&m.defenseWeaponAmmo&&m.defenseReloadFill,"saved weapon HUD linked");m.FailDefense("review");m.RetryDefense();yield return new WaitForSeconds(3);ArmamentAssert(w.SiegeLoadout&&!m.M2Mounted&&!m.player.AttacksLocked,"retry restores loadout and input");
  DeveloperCheats.SetInvincible(oldInvincible);SessionState.SetBool("Siege.Armament.Check",false);EditorApplication.ExitPlaymode();
 }
}}
#endif
