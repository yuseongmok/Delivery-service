#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace DeliveryService.Mok.Editor
{
    public static partial class TeaserFilmCapture
    {
        public static void RenderDeliveryOpening()
        {
            try { DeliveryOpening(); Physics.simulationMode=SimulationMode.FixedUpdate; EditorApplication.Exit(0); }
            catch(Exception e) { Debug.LogException(e); Physics.simulationMode=SimulationMode.FixedUpdate; EditorApplication.Exit(1); }
        }
        static void DeliveryReachAboveRim(Animator rig,bool right,Vector3 goal)
        {
            var upper=rig.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);
            var lower=rig.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);
            var hand=rig.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
            float a=Vector3.Distance(upper.position,lower.position),b=Vector3.Distance(lower.position,hand.position);
            var delta=goal-upper.position;float d=Mathf.Clamp(delta.magnitude,.02f,a+b-.003f);var dir=delta.normalized;
            // Keep the elbow on the player's side of the rim, rather than
            // lifting it sideways into the exaggerated folded-arm pose.
            float along=(a*a-b*b+d*d)/(2*d);var bend=Vector3.ProjectOnPlane(Vector3.up*2f-rig.transform.forward*.15f+rig.transform.right*(right?.12f:-.12f),dir).normalized;
            var elbow=upper.position+dir*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-upper.position)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,goal-lower.position)*lower.rotation;
        }
        static void DeliveryOpening()
        {
            Directory.CreateDirectory(Output);
            var source=EditorSceneManager.OpenScene("Assets/Scenes/PrisonAftermath.unity");
            var film=Object.FindFirstObjectByType<AftermathFilm>(); film.ApplyShot(14,1);
            var fp=film.firstPerson;
            var actor=Object.Instantiate(fp.shopPlayer);actor.transform.SetParent(null,true);
            var box=Object.Instantiate(fp.box);box.SetParent(null,true);box.localScale=fp.box.lossyScale*.78f;
            var left=new GameObject("Box left support").transform;left.SetParent(box,false);left.localPosition=fp.leftPalm.localPosition;
            var right=new GameObject("Box right support").transform;right.SetParent(box,false);right.localPosition=fp.rightPalm.localPosition;
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity",OpenSceneMode.Additive);
            SceneManager.MoveGameObjectToScene(actor.gameObject,scene);SceneManager.MoveGameObjectToScene(box.gameObject,scene);
            EditorSceneManager.CloseScene(source,true);SceneManager.SetActiveScene(scene);QuietSet();
            InitAnimator(actor.animator);Activate(actor.transform);
            var actorPose=new FilmPose(actor.animator);
            foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)){skin.enabled=skin.name=="Character_Male_Hoodie";if(skin.enabled)Activate(skin.transform);}
            foreach(var t in box.GetComponentsInChildren<Transform>(true))if(t.name.Contains("페퍼로니")||t.name=="PizzaStages")t.gameObject.SetActive(false);
            var lid=box.GetComponentsInChildren<Transform>(true).First(t=>t.name=="LidHinge");
            var bike=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Woong/Prefab/RealBike.prefab")).transform;
            Activate(bike);foreach(var c in bike.GetComponentsInChildren<Canvas>(true))c.gameObject.SetActive(false);
            foreach(var p in bike.GetComponentsInChildren<ParticleSystem>(true))p.gameObject.SetActive(false);
            var cargo=bike.GetComponentsInChildren<Transform>(true).First(t=>t.name=="BikeCargo");
            var cargoLid=cargo.GetComponentsInChildren<Transform>(true).First(t=>t.name=="LidHinge");
            var cargoShell=cargo.GetComponentsInChildren<Renderer>(true).First(r=>r.name=="CargoShell");
            var boxRenderers=box.GetComponentsInChildren<Renderer>(true);
            var fitBounds=boxRenderers[0].bounds;foreach(var r in boxRenderers)fitBounds.Encapsulate(r.bounds);
            box.localScale*=Mathf.Min(1f,.50f/Mathf.Max(fitBounds.size.x,fitBounds.size.z));
            // Use the existing apartment entrance; do not add or move city geometry.
            var doorAt=new Vector3(42.5f,.05f,60f);
            var stop=new Vector3(40f,.05f,57.2f);var end=doorAt+Vector3.back*1.8f;
            var heading=Quaternion.Euler(0,90,0);
            foreach(var text in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))text.gameObject.SetActive(false);
            foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(light.type==LightType.Directional){light.intensity=.6f;light.color=new Color(.65f,.77f,1);light.transform.rotation=Quaternion.Euler(23,-40,0);}
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.14f,.17f,.23f);RenderSettings.reflectionIntensity=.25f;
            var porch=new GameObject("Delivery warm porch").AddComponent<Light>();porch.type=LightType.Point;porch.transform.position=doorAt+new Vector3(.5f,2.4f,-1);porch.color=new Color(1,.67f,.34f);porch.range=7;porch.intensity=3;
            camera=new GameObject("Delivery first person").AddComponent<Camera>();camera.nearClipPlane=.025f;camera.farClipPlane=1000;camera.fieldOfView=69;
            var gun=Pistol();gun.SetParent(box,true);gun.localScale=Vector3.one/box.lossyScale.x*.85f;
            var contact=new GameObject("Opening hand contact").transform;
            actor.leftContact=left;actor.rightContact=right;actor.reach=1;actor.seated=0;actor.forwardLean=0;
            var grip=new GameObject("Lid front edge grip").transform;grip.SetParent(lid,false);grip.localPosition=new Vector3(.35f,0,-1.15f);
            var rideLeft=new GameObject("Left handlebar contact").transform;var rideRight=new GameObject("Right handlebar contact").transform;
            File.WriteAllLines(Output+"delivery-rig.txt",bike.GetComponentsInChildren<Renderer>(true).Select(r=>r.name+" center="+bike.InverseTransformPoint(r.bounds.center)+" size="+r.bounds.size));
            EditorSceneManager.SaveScene(scene,"Assets/MokTeaser/TeaserDeliveryV58.unity");
            Open("00-delivery-arrival");
            for(int i=0;i<306;i++)
            {
                float t=i/30f;actorPose.Reset();
                float drive=1-Mathf.Pow(1-Mathf.Clamp01(t/2f),2);bike.SetPositionAndRotation(stop-heading*Vector3.forward*(1-drive)*5.5f,heading);
                foreach(var w in bike.GetComponentsInChildren<Transform>(true).Where(x=>x.name=="FrontWheel"||x.name=="BackWheel"))w.localRotation=Quaternion.Euler(drive*2000,0,0);
                var beside=stop+heading*new Vector3(-.55f,0,-1.15f);
                float dismount=Ease(2.05f,2.85f,t);float walk=Ease(5.1f,6.1f,t);
                var root=Vector3.Lerp(bike.position-Vector3.up*.22f,beside,dismount);root+=heading*Vector3.left*(1.15f*Ease(4.58f,4.93f,t));root=Vector3.Lerp(root,end,walk);
                Quaternion facing=Quaternion.Slerp(heading,Quaternion.LookRotation(Vector3.ProjectOnPlane(cargo.position-beside,Vector3.up)),dismount);
                facing=Quaternion.Slerp(facing,Quaternion.identity,Ease(4.58f,5.3f,t));actor.transform.SetPositionAndRotation(root,facing);
                float walking=Mathf.Sin(walk*Mathf.PI);float bob=Mathf.Sin(t*12)*.016f*walking;
                var pickupFrom=cargo.TransformPoint(new Vector3(0,.22f,0));
                // Keep the shallow pizza box near the opening, so the forearms can
                // reach over the lip instead of passing through the front wall.
                pickupFrom.y=cargoShell.bounds.max.y-.045f;
                var held=root+facing*new Vector3(0,1.02f+bob,.70f);
                box.rotation=t<2.85f?heading:facing;
                var carriedBounds=boxRenderers[0].bounds;foreach(var r in boxRenderers)carriedBounds.Encapsulate(r.bounds);
                float underside=carriedBounds.min.y-box.position.y;
                var clearRim=pickupFrom;clearRim.y=cargoShell.bounds.max.y+.12f-underside;
                float lift=Ease(4.2f,4.58f,t),withdraw=Ease(4.58f,4.93f,t),lowerBox=Ease(4.93f,5.2f,t);
                var outside=held;outside.y=clearRim.y;
                box.position=Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(pickupFrom,clearRim,lift),outside,withdraw),held,lowerBox);
                cargoLid.localRotation=Quaternion.Euler(105*Ease(2.95f,3.65f,t),0,0);
                float reveal=Ease(6.65f,8.1f,t);lid.localRotation=Quaternion.Euler(96*reveal,0,0);
                gun.rotation=box.rotation*Quaternion.Euler(0,35,90);var gb=gun.GetComponentsInChildren<Renderer>().First().bounds;foreach(var r in gun.GetComponentsInChildren<Renderer>())gb.Encapsulate(r.bounds);gun.position+=box.position+Vector3.up*.035f-gb.center;
                foreach(var r in gun.GetComponentsInChildren<Renderer>())r.enabled=reveal>.12f;
                actor.leftContact=left;actor.rightContact=right;actor.reach=Ease(3.6f,3.95f,t);
                if(t<2.5f){rideLeft.position=bike.TransformPoint(new Vector3(-.48f,.94f,.16f));rideRight.position=bike.TransformPoint(new Vector3(.48f,.94f,.16f));actor.leftContact=rideLeft;actor.rightContact=rideRight;actor.reach=1-dismount;}
                if(t>=2.85f&&t<3.95f){contact.position=Vector3.Lerp(cargoLid.TransformPoint(new Vector3(.18f,0,-.50f)),right.position,Ease(3.65f,3.95f,t));actor.rightContact=contact;actor.reach=Ease(2.85f,3.1f,t);}
                if(t>=6.1f){float touch=Ease(6.1f,6.6f,t)*(1-Ease(8.05f,8.6f,t));contact.position=Vector3.Lerp(right.position,grip.position-lid.forward*.075f,touch);actor.rightContact=contact;}
                InvokePose(actor);
                // Separate hand paths: the idle left hand must not inherit the
                // right hand's lid-opening reach. Both cross the lip from above.
                if(t>=2.85f&&t<5.5f)
                {
                    foreach(bool isRight in new[]{false,true})
                    {
                        var palm=actor.animator.GetBoneTransform(isRight?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                        var rest=root+facing*new Vector3(isRight?.18f:-.18f,1.32f,.25f);
                        var support=(isRight?right:left).position;
                        var above=support+Vector3.up*.15f;
                        above.y=Mathf.Max(above.y,cargoShell.bounds.max.y+.15f);
                        Vector3 goal;
                        if(isRight&&t<3.6f)
                        {
                            var lidEdge=cargoLid.TransformPoint(new Vector3(.18f,0,-.50f));
                            goal=Vector3.Lerp(rest,lidEdge,Ease(2.85f,3.1f,t));
                            goal=Vector3.Lerp(goal,above,Ease(3.32f,3.6f,t));
                        }
                        else
                        {
                            goal=isRight?above:Vector3.Lerp(rest,above,Ease(3.5f,3.8f,t));
                            goal=Vector3.Lerp(goal,support,Ease(3.8f,4.1f,t));
                        }
                        // Rejoin the carrying pose without snapping the elbows.
                        goal=Vector3.Lerp(goal,palm.position,Ease(5.15f,5.5f,t));
                        var upper=actor.animator.GetBoneTransform(isRight?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);
                        var forearm=actor.animator.GetBoneTransform(isRight?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);
                        var upperRest=upper.rotation;var lowerRest=forearm.rotation;
                        DeliveryReachAboveRim(actor.animator,isRight,goal);
                        float release=Ease(5.15f,5.5f,t);
                        upper.rotation=Quaternion.Slerp(upper.rotation,upperRest,release);
                        forearm.rotation=Quaternion.Slerp(forearm.rotation,lowerRest,release);
                    }
                }

                // Support the near edge with the palms directed toward the box interior.
                if(t>=3.7f)foreach(bool isRight in new[]{false,true}){
                    if(isRight&&(t<3.95f||(t>=6.1f&&t<8.6f)))continue;
                    var palm=actor.animator.GetBoneTransform(isRight?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                    var digit=palm.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name.StartsWith("Finger_")||x.name.StartsWith("IndexFinger_"));
                    if(digit){var towardBox=Vector3.ProjectOnPlane(box.position-palm.position,Vector3.up).normalized;
                        palm.rotation=Quaternion.FromToRotation(digit.position-palm.position,towardBox+Vector3.up*.02f)*palm.rotation;
                        // A shallow, open supporting hand, not a fist/hook. Retain
                        // the rig's joint lengths and blend into contact before lift.
                        float gripWeight=Ease(3.78f,4.12f,t);
                        foreach(string prefix in new[]{"IndexFinger_","Finger_","Thumb_"}){
                            var chain=palm.GetComponentsInChildren<Transform>().Where(b=>b.name.StartsWith(prefix)).OrderBy(b=>b.name).ToArray();
                            for(int k=0;k<chain.Length-1;k++){
                                var direction=towardBox+Vector3.up*(prefix=="Thumb_"?.45f:(k==0?.02f:.12f));
                                var turn=Quaternion.FromToRotation(chain[k+1].position-chain[k].position,direction);
                                chain[k].rotation=Quaternion.Slerp(Quaternion.identity,turn,gripWeight*.85f)*chain[k].rotation;
                            }
                        }
                    }
                }
                var eye=Vector3.Lerp(bike.TransformPoint(new Vector3(.02f,1.23f,-.65f)),root+Vector3.up*(1.65f+bob)+facing*Vector3.forward*.1f,dismount);
                eye+=Vector3.up*(.15f*Ease(3.7f,4.2f,t)*(1-Ease(4.95f,5.3f,t)));
                var look=Vector3.Lerp(bike.position+heading*new Vector3(0,1.1f,7),cargo.position+Vector3.up*.28f,dismount);
                look=Vector3.Lerp(look,box.position,Ease(4.05f,4.5f,t)*(1-Ease(4.95f,5.3f,t)));
                look=Vector3.Lerp(look,doorAt+Vector3.up*1.35f,Ease(4.8f,5.5f,t));look=Vector3.Lerp(look,box.position+Vector3.up*.035f,Ease(6.1f,6.65f,t));
                camera.transform.position=eye;camera.transform.LookAt(look);camera.fieldOfView=Mathf.Lerp(69,58,Ease(6.2f,8,t));camera.fieldOfView=Mathf.Lerp(camera.fieldOfView,33,Ease(8.1f,10.2f,t));Frame("delivery-arrival");
            }
            Close();
        }
    }
}
#endif


