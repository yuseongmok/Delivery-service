#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DeliveryService.Mok.Editor {
public static partial class TeaserFilmCapture {
public static void SurveyDeliveryDoors(){
EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");QuietSet();Directory.CreateDirectory(Output);
var doors=Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.name.StartsWith("SM_Bld_Apartment_Door")&&Mathf.Abs(r.transform.position.y)<.1f).OrderBy(r=>Vector3.Distance(r.bounds.center,new Vector3(-1,0,88))).Take(35).ToArray();
File.WriteAllText(Output+"existing-doors.txt",string.Join("\n",doors.Select(r=>r.name+" pos "+r.transform.position.ToString("F2")+" rot "+r.transform.eulerAngles.ToString("F2")+" bounds "+r.bounds.center.ToString("F2")+" size "+r.bounds.size.ToString("F2"))));
camera=new GameObject("Door scout").AddComponent<Camera>();camera.fieldOfView=65;camera.nearClipPlane=.03f;
for(int i=0;i<Mathf.Min(8,doors.Length);i++){var r=doors[i];var center=r.bounds.center;center.y=1.6f;camera.transform.position=center+r.transform.forward*7;camera.transform.LookAt(center);Open("door-"+i);Frame("door-"+i);Close();}
Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(0);
}
}}
#endif
