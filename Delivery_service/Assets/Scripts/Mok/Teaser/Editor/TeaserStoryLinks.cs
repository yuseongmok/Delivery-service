#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DeliveryService.Mok.Editor {
 public static partial class TeaserFilmCapture {
  public static void RenderStoryLinks(){
   try{
    var bankScene=EditorSceneManager.OpenScene("Assets/Scenes/BankPrologue.unity");QuietSet();
    var bank=Object.FindFirstObjectByType<BankPrologue>();var car=bank.getawayCar;Activate(car);
    car.SetPositionAndRotation(new Vector3(32,0,-65),Quaternion.Euler(0,90,0));
    camera=new GameObject("Teaser boarding eye").AddComponent<Camera>();camera.nearClipPlane=.025f;camera.farClipPlane=500;camera.fieldOfView=70;
    foreach(var g in bank.roadPolice)if(g)g.gameObject.SetActive(false);
    var companion=FilmCharacter("Character_Male_Jacket",car.TransformPoint(new Vector3(-1.4f,0,.75f)),-car.right);var pose=new FilmPose(companion);
    EditorSceneManager.SaveScene(bankScene,"Assets/MokTeaser/TeaserBoardingV19.unity");
    Open("boarding");
    for(int i=0;i<45;i++){
     float t=i/30f;pose.Reset();RelaxArms(companion);
     camera.transform.position=car.TransformPoint(Vector3.Lerp(new Vector3(-4.4f,1.65f,1.5f),new Vector3(-1.1f,1.4f,.1f),Ease(.2f,1.5f,t)))+Vector3.up*Mathf.Sin(t*13)*.018f;
     camera.transform.LookAt(Vector3.Lerp(companion.transform.position+Vector3.up*1.4f,car.TransformPoint(bank.drive.driverEye),Ease(.65f,1.4f,t)));
     var arm=companion.GetBoneTransform(HumanBodyBones.RightUpperArm);arm.localRotation*=Quaternion.Euler(0,0,-25*Ease(0,.3f,t));Frame("boarding");
    }Close();companion.gameObject.SetActive(false);
    var roadCar=Object.Instantiate(car.gameObject);var eye=bank.drive.driverEye;
    var city=EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity",OpenSceneMode.Additive);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(roadCar,city);EditorSceneManager.CloseScene(bankScene,true);UnityEngine.SceneManagement.SceneManager.SetActiveScene(city);QuietSet();
    camera=new GameObject("Teaser roadblock and park entry eye").AddComponent<Camera>();camera.nearClipPlane=.025f;camera.farClipPlane=500;camera.fieldOfView=70;
    var venue=Object.FindFirstObjectByType<VenueFinale>(FindObjectsInactive.Include);var at=venue.aftermath.parkSequence.park.position;var fwd=Vector3.ProjectOnPlane(venue.aftermath.parkSequence.threat.position-at,Vector3.up).normalized;var right=Vector3.Cross(Vector3.up,fwd);
    roadCar.transform.SetPositionAndRotation(at-fwd*6,Quaternion.LookRotation(fwd));
    var block=Object.Instantiate(roadCar);block.name="Teaser road closed vehicle";block.transform.SetPositionAndRotation(at-fwd*.5f+right*2.6f,Quaternion.LookRotation(right));
    var hostile=FilmCharacter("Character_BusinessMan_Suit",at-fwd*1.5f+right*.4f,-fwd);var gun=Pistol();ArmedHandPose.Apply(hostile,gun,roadCar.transform.position+Vector3.up,true,false);FitTeaserGrip(hostile.GetBoneTransform(HumanBodyBones.RightHand),gun);
    var mingi=FilmCharacter("Character_Male_Jacket",at-right*2.4f+fwd*.5f, fwd);RelaxArms(mingi);var walk=AssetDatabase.LoadAllAssetsAtPath("Assets/CityPeople/Animation/Male_Walking.fbx").OfType<AnimationClip>().First(x=>!x.name.StartsWith("__preview"));
    EditorSceneManager.SaveScene(city,"Assets/MokTeaser/TeaserParkEntryV19.unity");Open("roadblock");
    for(int i=0;i<45;i++){float t=i/30f;roadCar.transform.position=at-fwd*(6+1.5f*(1-Ease(0,.8f,t)));camera.transform.SetPositionAndRotation(roadCar.transform.TransformPoint(eye),roadCar.transform.rotation);camera.transform.rotation*=Quaternion.Euler(Ease(.55f,.85f,t)*(1-Ease(.85f,1.2f,t))*4,0,0);Frame("roadblock");}Close();
    Open("park-entry");
    for(int i=0;i<45;i++){float t=i/30f;walk.SampleAnimation(mingi.gameObject,t);mingi.transform.SetPositionAndRotation(at-right*2.4f+fwd*(.5f+t),Quaternion.LookRotation(fwd));camera.transform.position=Vector3.Lerp(at-fwd*3-right*2.3f,at,Ease(0,1.5f,t))+Vector3.up*(1.62f+Mathf.Sin(t*13)*.025f);camera.transform.LookAt(at+fwd*6+Vector3.up*1.3f);Frame("park-entry");}Close();
    Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(0);
   }catch(Exception e){Debug.LogException(e);Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(1);}
  }
 }
}
#endif

