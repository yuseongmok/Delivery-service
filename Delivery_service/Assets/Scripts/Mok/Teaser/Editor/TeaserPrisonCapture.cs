#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
namespace DeliveryService.Mok.Editor
{
    public static partial class TeaserFilmCapture
    {
        static void InvokePose(object value) => value.GetType().GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(value, null);
        static void Activate(Transform t) { for (; t; t=t.parent) t.gameObject.SetActive(true); }
        public static void RenderPrison()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/PrisonChapter.unity");
                foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None)) canvas.gameObject.SetActive(false);
                var intro=Object.FindFirstObjectByType<PrisonIntroduction>(FindObjectsInactive.Include);
                var night=Object.FindFirstObjectByType<PrisonNightMission>(FindObjectsInactive.Include);
                var chicken=Object.FindFirstObjectByType<PrisonChickenMission>(FindObjectsInactive.Include); if(chicken&&chicken.carrying)chicken.carrying.SetActive(false);
                foreach(var r in intro.mission.player.GetComponentsInChildren<Renderer>(true))r.enabled=false;
                RenderChickenTension(chicken);
                var transport=Object.FindFirstObjectByType<PrisonTransportEscape>(FindObjectsInactive.Include);
                var mingi=intro.mingi; Activate(mingi.transform);
                foreach(var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include,FindObjectsSortMode.None))cam.cullingMask &= ~((1<<17)|(1<<18)|(1<<5));
                foreach(var skin in mingi.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
                mingi.animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                foreach(var skin in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)) if(!skin.transform.IsChildOf(mingi.transform)) skin.enabled=false;
                if(mingi.agent)mingi.agent.enabled=false;
                mingi.transform.SetPositionAndRotation(intro.cellMingi.position,intro.cellMingi.rotation);
                camera=intro.filmCamera;Activate(camera.transform);camera.enabled=true;camera.nearClipPlane=.04f;camera.fieldOfView=62;
                var eye=intro.cellSpawn.position+Vector3.up*1.55f;
                var head=mingi.animator.GetBoneTransform(HumanBodyBones.Head);
                mingi.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(eye-mingi.transform.position,Vector3.up));
                var actor=mingi.gameObject.AddComponent<AftermathActor>();actor.animator=mingi.animator;
                var contact=new GameObject("Teaser key hand contact").transform;
                var keyMission=Object.FindFirstObjectByType<PrisonKeysMission>(FindObjectsInactive.Include);
                var keys=Object.Instantiate(keyMission.keyRing);keys.name="Teaser Mingi keys";keys.SetActive(false);
                foreach(var c in keys.GetComponentsInChildren<Collider>())c.enabled=false;
                keys.transform.SetParent(null,true);keys.transform.localScale*=.4f;
                actor.animator.Rebind();actor.animator.Update(0);
                EditorSceneManager.SaveScene(scene,"Assets/MokTeaser/TeaserPrisonV8.unity");
                                foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)) if(r.name=="Mok Navigation Map" || (r is MeshRenderer && r.transform.IsChildOf(mingi.transform)))r.enabled=false;
                var report=new System.Text.StringBuilder();
                foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)) {
                    if((r.bounds.size.x>12&&r.bounds.size.z>12)||r.transform.IsChildOf(mingi.transform))report.AppendLine(r.name+" | "+r.GetType().Name+" | "+r.bounds+" | "+string.Join(",",System.Array.ConvertAll(r.sharedMaterials,m=>m?m.name:"null"))+" | active="+r.gameObject.activeInHierarchy);
                }
                report.AppendLine("Animator="+actor.animator.name+" human="+actor.animator.isHuman+" enabled="+actor.animator.enabled);
                File.WriteAllText(Output+"scene-diagnostics.txt",report.ToString());
                Open("prison-cinematic");
                for(int i=0;i<90;i++)
                {
                    float p=i/89f;actor.animator.Update(1f/30);
                    float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.42f,p));
                    contact.position=mingi.transform.position+Vector3.up*Mathf.Lerp(.85f,1.43f,lift)+mingi.transform.forward*.3f+mingi.transform.right*.18f;
                    contact.position=head.position+mingi.transform.forward*.30f+mingi.transform.right*.17f-Vector3.up*.12f;
                    actor.rightContact=null;actor.reach=0;InvokePose(actor);
                    var hand=actor.animator.GetBoneTransform(HumanBodyBones.RightHand);
                    foreach(var finger in hand.GetComponentsInChildren<Transform>()) if(finger.name.Contains("Finger")||finger.name.Contains("Thumb")) finger.localRotation*=Quaternion.Euler(0,0,-25);
                    keys.transform.position=hand.position+mingi.transform.forward*.015f-Vector3.up*.045f;
                    keys.transform.rotation=Quaternion.Euler(0,mingi.transform.eulerAngles.y,0);
                    float alarm=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.65f,p));
                    head.rotation=Quaternion.AngleAxis(-42*alarm,Vector3.up)*head.rotation;
                    camera.transform.position=eye+Vector3.up*(Mathf.Sin(p*5)*.008f);
                    camera.transform.LookAt(Vector3.Lerp(head.position,head.position-Vector3.up*.15f,Mathf.Sin(p*Mathf.PI)*.33f)+mingi.transform.right*.18f*alarm);
                    Frame("prison");
                }
                Close();keys.SetActive(false);mingi.gameObject.SetActive(false);
                night.evening.SetEvening();night.coverProps.SetActive(true);
                camera=night.film;Activate(camera.transform);camera.enabled=true;camera.fieldOfView=63;
                RenderSearchlightDanger(night);
                RenderTransportDanger(transport);
                File.WriteAllText(Output+"prison-capture-status.txt","PASS: 450 frames. Staged first-person cinematic footage rendered with original scene assets; not a gameplay test. Original scene unsaved.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception e){File.WriteAllText(Output+"prison-capture-error.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
#endif



