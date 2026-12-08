#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DeliveryService.Mok.Editor {
 public static partial class TeaserFilmCapture {
  static Transform exitCar;
  static Transform exitArms;
  static bool captureExit;
  static AnimationClip exitRunClip;
  public static void InspectNearbyVehicles(){
   EditorSceneManager.OpenScene("Assets/MokTeaser/TeaserParkExitV46.unity");
   var car=GameObject.Find("Teaser park getaway car").transform;
   File.WriteAllLines("../.codex-work/teaser-nearby-vehicles.txt",Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>Vector3.Distance(r.bounds.center,car.position)<7).Select(r=>AnimationUtility.CalculateTransformPath(r.transform,null)+" size="+r.bounds.size+" child="+r.transform.IsChildOf(car)));
   EditorApplication.Exit(0);
  }
  public static void RenderParkExit(){captureExit=true;RenderParkStudy();}
  static Vector3 ExitRoute(Vector3[] points,float distance){
   for(int i=1;i<points.Length;i++){float length=Vector3.Distance(points[i-1],points[i]);if(distance<=length)return Vector3.Lerp(points[i-1],points[i],distance/length);distance-=length;}return points.Last();
  }
  static void ExitPerformance(float t,Vector3 at,Vector3 forward,Vector3 right,Animator mingi,FilmPose pose,Transform gun,Transform rifle){
   float depart=Ease(6.65f,7.15f,t);if(depart<=0)return;
   var car=exitCar;var start=at-right*.75f+forward*1.2f;
   Vector3[] route={start,at-forward*3+right*5,at-forward*3+right*10,car.TransformPoint(new Vector3(-1.8f,0,3.4f)),car.TransformPoint(new Vector3(1.8f,0,3.4f)),car.TransformPoint(new Vector3(1.8f,0,0))};
   float travel=Mathf.Max(0,t-7.15f)*5.3f;
   var pos=ExitRoute(route,travel);var next=ExitRoute(route,travel+.15f);var direction=next-pos;
   pose.Reset();
   RelaxArms(mingi);
   var blendBones=mingi.GetComponentsInChildren<Transform>();
   var blendRotations=blendBones.Select(x=>x.localRotation).ToArray();
   if(t>7.15f){
    mingi.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
    if(!exitRunClip){
     exitRunClip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Scripts/Mok/Art/Police/PoliceRun.anim");
     AnimationMode.StartAnimationMode();
    }
    AnimationMode.BeginSampling();
    AnimationMode.SampleAnimationClip(mingi.gameObject,exitRunClip,Mathf.Repeat((t-7.15f)*1.2f,exitRunClip.length));
    AnimationMode.EndSampling();
    float runBlend=Ease(7.15f,7.4f,t);
    for(int k=1;k<blendBones.Length;k++)blendBones[k].localRotation=Quaternion.Slerp(blendRotations[k],blendBones[k].localRotation,runBlend);
   }
   mingi.transform.SetPositionAndRotation(pos,Quaternion.Slerp(Quaternion.LookRotation(forward),Quaternion.LookRotation(direction.sqrMagnitude>.001f?direction:-car.right),depart));
   if(t<7.15f){
    RelaxArms(mingi);
    float glance=Ease(6.65f,6.87f,t)*(1-Ease(6.98f,7.15f,t));
    var head=mingi.GetBoneTransform(HumanBodyBones.Head);
    var chest=mingi.GetBoneTransform(HumanBodyBones.Chest);
    chest.rotation=Quaternion.AngleAxis(-35*glance,Vector3.up)*chest.rotation;
    head.rotation=Quaternion.Slerp(head.rotation,Quaternion.LookRotation(camera.transform.position-head.position),glance*.9f);
   }
   else {
    // Preserve the clip's shoulder/elbow arcs instead of pinning hands to the waist.
    var spine=mingi.GetBoneTransform(HumanBodyBones.Spine);
    spine.rotation=Quaternion.AngleAxis(5,mingi.transform.right)*spine.rotation;
   }
   var pistolHand=mingi.GetBoneTransform(HumanBodyBones.RightHand);
   gun.SetParent(pistolHand,true);
   // Invert the grip basis so fitting the pistol does not twist the animated wrist.
   gun.rotation=pistolHand.rotation*Quaternion.Inverse(Quaternion.Euler(0,0,90)*Quaternion.Euler(0,-90,0));
   FitTeaserGrip(pistolHand,gun);
   var stand=car.TransformPoint(new Vector3(-1.8f,0,0));
   Vector3[] eyes={at+right*.3f+Vector3.up*1.62f,at-forward*3+right*5+Vector3.up*1.62f,at-forward*3+right*10+Vector3.up*1.62f,stand+Vector3.up*1.62f};
   var eye=ExitRoute(eyes,Mathf.Max(0,t-7.65f)*4.9f);
   var look=Vector3.Lerp(at+forward*5+Vector3.up*1.35f,car.position+Vector3.up*.95f,Ease(6.85f,7.6f,t));
   eye+=Vector3.up*Mathf.Sin(t*16)*.025f*Ease(7.35f,7.6f,t)*(1-Ease(10.2f,10.65f,t));
   var door=car.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name.StartsWith("Driver door hinge"));
   float open=Ease(10.1f,10.6f,t)*(1-Ease(11.7f,12.2f,t));if(door)door.localRotation=Quaternion.Euler(0,70*open,0);
   float enter=Ease(10.65f,11.75f,t);eye=Vector3.Lerp(eye,car.TransformPoint(new Vector3(-.38f,1.17f,.1f)),enter);
   if(exitArms)exitArms.gameObject.SetActive(enter>.85f);
   var passengerDoor=car.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="Passenger door hinge");if(passengerDoor)passengerDoor.localRotation=Quaternion.Euler(0,-68*Ease(10.6f,11.2f,t)*(1-Ease(12.1f,12.45f,t)),0);
   if(t>11.8f){float seat=Ease(11.8f,12.45f,t);mingi.transform.position=Vector3.Lerp(car.TransformPoint(new Vector3(1.8f,0,0)),car.TransformPoint(new Vector3(.48f,-.2f,-.1f)),seat);mingi.transform.rotation=Quaternion.Slerp(Quaternion.LookRotation(-car.right),car.rotation,seat);pose.Reset();RelaxArms(mingi);foreach(var bone in new[]{HumanBodyBones.LeftUpperLeg,HumanBodyBones.RightUpperLeg})mingi.GetBoneTransform(bone).localRotation*=Quaternion.Euler(-75*seat,0,0);foreach(var bone in new[]{HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg})mingi.GetBoneTransform(bone).localRotation*=Quaternion.Euler(85*seat,0,0);gun.gameObject.SetActive(false);}
   camera.transform.position=eye;camera.transform.rotation=Quaternion.Slerp(Quaternion.LookRotation(look-eye),car.rotation,enter);camera.fieldOfView=66;
   rifle.localPosition+=Vector3.down*(depart*.9f);if(t>9)rifle.gameObject.SetActive(false);
  }
  public static void InspectParkExit(){
   try{
    var scene=EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");QuietSet();
    var venue=Object.FindFirstObjectByType<VenueFinale>(FindObjectsInactive.Include);var p=venue.aftermath.parkSequence.park.position;
    Directory.CreateDirectory(Output);File.WriteAllText(Output+"exit-layout.txt",p.ToString());
    camera=new GameObject("Exit layout camera").AddComponent<Camera>();camera.farClipPlane=500;camera.transform.position=p+new Vector3(-10,35,-5);camera.transform.LookAt(p);camera.orthographic=true;camera.orthographicSize=25;
    Open("exit-layout");for(int i=0;i<16;i++)Frame("exit-layout");Close();Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(0);
   }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
  }
 }
}
#endif
