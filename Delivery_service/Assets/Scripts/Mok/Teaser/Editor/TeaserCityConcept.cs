#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DeliveryService.Mok.Editor
{
    public static partial class TeaserFilmCapture
    {
        static bool observationOnly;
        public static void RenderTensionPatch(){observationOnly=true;Directory.CreateDirectory(Output);RenderCityConcept();RenderParkStudy();}
        public static void RenderObservationPatch(){observationOnly=true;Directory.CreateDirectory(Output);RenderCityPatch();}
        public static void RenderCityPatch(){try{RenderCityConcept();Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(1);}}
        static void RenderCityConcept()
        {
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity");QuietSet();
            camera=new GameObject("Teaser city first person camera").AddComponent<Camera>();camera.nearClipPlane=.03f;camera.farClipPlane=1500;camera.fieldOfView=62;
            var venue=Object.FindFirstObjectByType<VenueFinale>(FindObjectsInactive.Include);
            Activate(venue.interior.transform);Activate(venue.actors.transform);Activate(venue.target);
            var targetAnimator=venue.target.GetComponentInChildren<Animator>();InitAnimator(targetAnimator);
            foreach(var person in venue.actors.GetComponentsInChildren<Animator>(true)){Activate(person.transform);InitAnimator(person);RelaxArms(person);}
            foreach(var r in venue.target.GetComponentsInChildren<SkinnedMeshRenderer>(true))r.enabled=true;
            var point=venue.stealth.listeningPoints.Last();var at=point.position+Vector3.up*1.6f;
            var toward=Vector3.ProjectOnPlane(venue.target.position-at,Vector3.up).normalized;var side=Vector3.Cross(Vector3.up,toward);
            var pillars=venue.interior.GetComponentsInChildren<Renderer>().Where(r=>r.name=="Screen column").OrderBy(r=>Vector3.Distance(r.bounds.center,at)).ToArray();
            var cover=pillars.FirstOrDefault();var coverCenter=cover?cover.bounds.center:at+toward;
            toward=Vector3.ProjectOnPlane(venue.target.position-coverCenter,Vector3.up).normalized;side=Vector3.Cross(Vector3.up,toward);
            coverCenter.y=at.y-.2f;float coverWidth=cover?Mathf.Abs(side.x)*cover.bounds.extents.x+Mathf.Abs(side.z)*cover.bounds.extents.z:.5f;
            foreach(var other in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))if(other!=targetAnimator)RelaxArms(other);
            foreach(var skin in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))if(Vector3.Distance(skin.transform.position,venue.target.position)<25&&!skin.transform.IsChildOf(venue.target))skin.enabled=false;
            var listener=FilmCharacter("Character_BusinessMan_Shirt",venue.target.position+side*1.25f-toward*.15f,-side);var listenerPose=new FilmPose(listener);
            venue.target.rotation=Quaternion.LookRotation(side);
            if(observationOnly){
                foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))light.intensity*=.2f;
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.065f,.075f,.1f);RenderSettings.reflectionIntensity=.2f;
                foreach(var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)){
                    var mats=renderer.sharedMaterials;bool changed=false;
                    for(int m=0;m<mats.Length;m++)if(mats[m]&&mats[m].HasProperty("_EmissionColor")){
                        mats[m]=new Material(mats[m]);mats[m].SetColor("_EmissionColor",mats[m].GetColor("_EmissionColor")*.18f);changed=true;
                    }
                    if(changed)renderer.sharedMaterials=mats;
                }
                var key=new GameObject("Reception warm character light").AddComponent<Light>();key.type=LightType.Point;key.color=new Color(1,.8f,.57f);key.intensity=4;key.range=8;key.transform.position=venue.target.position-toward*1.4f+side*.5f+Vector3.up*2.6f;
                if(cover){var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.color=new Color(.045f,.055f,.065f);cover.sharedMaterial=mat;}
            }
            File.WriteAllText(Output+"city-points.txt","Observe "+at+" target "+venue.target.position+"\n");
            EditorSceneManager.SaveScene(scene,"Assets/MokTeaser/TeaserObservationV58.unity");
            var warningGun=Pistol();warningGun.gameObject.SetActive(false);
            var targetPose=new FilmPose(targetAnimator);
            File.WriteAllLines(Output+"jinwoong-hand-rig.txt",targetAnimator.GetBoneTransform(HumanBodyBones.RightHand).GetComponentsInChildren<Transform>().Select(x=>x.name+" local "+x.localPosition.ToString("F4")+" rot "+x.localEulerAngles.ToString("F2")+" world "+x.position.ToString("F4")));
            var warningFlash=new GameObject("Jinwoong warning shot").AddComponent<Light>();warningFlash.type=LightType.Point;warningFlash.color=new Color(1,.55f,.15f);warningFlash.range=.65f;
            var warningTracer=FilmTracer("Jinwoong shot toward hiding player",new Color(1,.8f,.45f),.008f);
            var muzzleSpark=GameObject.CreatePrimitive(PrimitiveType.Sphere);muzzleSpark.GetComponent<Renderer>().sharedMaterial=warningTracer.sharedMaterial;muzzleSpark.transform.localScale=new Vector3(.07f,.07f,.10f);
            var targetStart=venue.target.position;
            var walk=AssetDatabase.LoadAllAssetsAtPath("Assets/CityPeople/Animation/Male_Walking.fbx").OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview"));
            Vector3 fallenEye=coverCenter-toward*1.87f+side*(coverWidth+.35f)-Vector3.up*1.22f;
            fallenEye.y=targetStart.y+.22f;
            var approachEnd=fallenEye+toward*.85f;approachEnd.y=targetStart.y;
            var closeFill=new GameObject("Fallen view soft character fill").AddComponent<Light>();closeFill.type=LightType.Point;closeFill.color=new Color(.65f,.73f,1f);closeFill.range=4;closeFill.intensity=.65f;closeFill.transform.position=fallenEye-toward*.3f+side*.8f+Vector3.up*.6f;
            var faceKey=new GameObject("Fallen view face and pistol key").AddComponent<Light>();
            faceKey.type=LightType.Spot;faceKey.color=new Color(1,.93f,.84f);faceKey.range=4;faceKey.spotAngle=48;faceKey.innerSpotAngle=25;
            faceKey.transform.position=fallenEye-toward*.15f-side*.65f+Vector3.up*.65f;
            Open("03-secret-observation");
            for(int i=0;i<360;i++)
            {
                float t=i/30f;targetPose.Reset();venue.target.position=targetStart;float peek=Ease(.05f,.65f,t);
                float approach=Ease(4.55f,7.3f,t);
                if(t>3.9f){
                    var edge=approachEnd+toward*1.15f;
                    venue.target.position=t<4.55f?Vector3.Lerp(targetStart,edge,Mathf.Clamp01((t-3.9f)/.65f)):Vector3.Lerp(edge,approachEnd,approach);
                }
                camera.transform.position=coverCenter-toward*.95f+side*(coverWidth-.58f+peek*.93f);camera.transform.LookAt(targetStart+side*.4f+Vector3.up*1.35f);camera.fieldOfView=32;camera.transform.rotation*=Quaternion.Euler(0,0,peek*-1.2f);
                // A small extra lean and misplaced step give the discovery a cause.
                // Return to the established position before the unchanged fall.
                float exposed=Ease(1.35f,1.7f,t)*(1-Ease(2.3f,2.8f,t));
                camera.transform.position+=side*(exposed*.14f)-Vector3.up*(Mathf.Sin(Ease(1.4f,1.7f,t)*Mathf.PI)*.035f);
                if(t>=2.93f){
                    float fall=Mathf.Clamp01((t-2.93f)/.92f);float drop=fall*fall;
                    camera.transform.position-=toward*(.12f*fall+.8f*drop);
                    camera.transform.position=new Vector3(camera.transform.position.x,Mathf.Lerp(coverCenter.y,fallenEye.y,drop),camera.transform.position.z);
                    float shock=Mathf.Exp(-(t-2.93f)*18)*Mathf.Sin((t-2.93f)*85);
                    camera.transform.rotation*=Quaternion.Euler(-64*Ease(2.96f,3.82f,t)+shock*3,0,11*fall+shock*1.5f);
                    camera.fieldOfView=Mathf.Lerp(32,52,fall);
                    // The fallen player keeps looking at the ceiling. The actor enters this fixed view.
                }
                float suspicious=Ease(1.85f,2.3f,t);venue.target.rotation=Quaternion.Slerp(Quaternion.LookRotation(side),Quaternion.LookRotation(Vector3.ProjectOnPlane(camera.transform.position-venue.target.position,Vector3.up)),suspicious);
                if(t>3.9f&&t<7.3f){
                    float settle=1-Ease(6.7f,7.3f,t);float phase=(t-3.9f)*Mathf.PI*2.8f;
                    foreach(bool left in new[]{true,false}){
                        var foot=targetAnimator.GetBoneTransform(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
                        float stride=Mathf.Sin(phase+(left?0:Mathf.PI));
                        var goal=foot.position+venue.target.forward*(stride*.38f*settle)+Vector3.up*(Mathf.Max(0,Mathf.Cos(phase+(left?0:Mathf.PI)))*.08f*settle);
                        FilmLeg(targetAnimator.GetBoneTransform(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg),targetAnimator.GetBoneTransform(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg),foot,goal,venue.target.forward);
                    }
                }
                if(t>3.9f){
                    Physics.SyncTransforms();
                    var hits=Physics.RaycastAll(venue.target.position+Vector3.up*2,Vector3.down,6,~0,QueryTriggerInteraction.Ignore).Where(h=>h.normal.y>.8f&&h.point.y<targetStart.y+.3f&&!h.transform.IsChildOf(venue.target)&&!h.transform.IsChildOf(listener.transform)).OrderByDescending(h=>h.point.y).ToArray();
                    if(hits.Length>0){float sole=Mathf.Min(targetAnimator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y,targetAnimator.GetBoneTransform(HumanBodyBones.RightFoot).position.y);venue.target.position+=Vector3.up*(hits[0].point.y+.06f-sole);}
                }
                var spine=targetAnimator.GetBoneTransform(HumanBodyBones.Spine);
                if(spine&&t>4.7f)spine.rotation=Quaternion.AngleAxis(14*Ease(4.7f,7.6f,t),venue.target.right)*spine.rotation;
                RelaxArms(targetAnimator);
                var lower=targetAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);var hand=targetAnimator.GetBoneTransform(HumanBodyBones.RightHand);float gesture=Ease(.45f,1,t)*(1-Ease(1.7f,2.2f,t));if(lower&&hand)lower.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(hand.position-lower.position,side+Vector3.up*.2f),gesture*.85f)*lower.rotation;
                var head=targetAnimator.GetBoneTransform(HumanBodyBones.Head);if(head)head.rotation=Quaternion.Slerp(head.rotation,Quaternion.LookRotation(coverCenter-head.position),suspicious*.65f);
                faceKey.intensity=1f*Ease(5.3f,6.8f,t);if(head)faceKey.transform.LookAt(head.position-Vector3.up*.15f);
                if(head&&t>3.9f)head.rotation=Quaternion.Slerp(head.rotation,Quaternion.LookRotation(camera.transform.position-head.position),Ease(3.9f,4.5f,t)*.8f);
                listenerPose.Reset();RelaxArms(listener);var lh=listener.GetBoneTransform(HumanBodyBones.Head);if(lh)lh.localRotation*=Quaternion.Euler(Mathf.Sin(Ease(1.1f,1.6f,t)*Mathf.PI)*8,0,0);
                if(t>2.12f){
                    warningGun.gameObject.SetActive(true);
                    float gunUp=t<3.3f?Ease(2.12f,2.65f,t):Mathf.Max(1-Ease(3.3f,3.8f,t),Ease(8.5f,10,t));
                    PoseJinwoongPistol(targetAnimator,warningGun,camera.transform.position,gunUp);
                }
                bool firing=t>=2.93f&&t<3.03f||t>=11.2f&&t<11.27f;warningFlash.intensity=firing?.65f:0;warningFlash.transform.position=warningGun.TransformPoint(HandgunGeometry.Get(warningGun).Muzzle);muzzleSpark.SetActive(firing);muzzleSpark.transform.position=warningFlash.transform.position;
                warningTracer.enabled=firing&&t<4;warningTracer.SetPosition(0,warningFlash.transform.position);warningTracer.SetPosition(1,Vector3.Lerp(warningFlash.transform.position,camera.transform.position+side*.3f,.7f));
                Frame("observation");
            }Close();listener.gameObject.SetActive(false);venue.interior.SetActive(false);venue.actors.SetActive(false);if(observationOnly)return;
            var bike=Object.FindObjectsByType<MotorcycleController>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(x=>x.bikeCamera);
            Activate(bike.transform);var bikeView=bike.bikeCamera.GetComponentInChildren<Camera>(true);
            Vector3 localEye=bike.transform.InverseTransformPoint(bikeView.transform.position);Quaternion localHeading=Quaternion.Inverse(bike.transform.rotation)*bikeView.transform.rotation;
            localEye+=new Vector3(0,-.10f,-.35f);localHeading*=Quaternion.Euler(10,0,0);
            var course=Object.FindFirstObjectByType<RaceManager>(FindObjectsInactive.Include).PlayerCourse;
            var segment=Enumerable.Range(0,course.Length-1).OrderByDescending(i=>Vector3.Distance(course[i].transform.position,course[i+1].transform.position)).First();
            var a=course[segment].transform.position;var b=course[segment+1].transform.position;
            var direction=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
            a=Vector3.Lerp(a,b,.12f);b=a+direction*Mathf.Min(35,Vector3.Distance(a,b)*.7f);
            foreach(var c in course)if(c)c.SetActive(false);
            File.AppendAllText(Output+"city-points.txt","Bike "+a+" -> "+b+" eye "+localEye+"\n");
            Open("05-motorcycle");
            for(int i=0;i<90;i++)
            {
                float p=i/89f;var pos=Vector3.Lerp(a,b,p);pos.y=bike.transform.position.y;
                bike.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(direction)*Quaternion.Euler(0,0,Mathf.Sin(p*Mathf.PI*2)*-3));
                camera.transform.SetPositionAndRotation(bike.transform.TransformPoint(localEye),bike.transform.rotation*localHeading);camera.fieldOfView=76;
                camera.transform.rotation*=Quaternion.Euler(.25f*Mathf.Sin(i*.8f),0,0);Frame("motorcycle");
            }Close();bike.gameObject.SetActive(false);
            RenderParkAction(venue);
            RenderRealCityVista();
        }
        static void RelaxArms(Animator a)
        {
            if(!a||!a.isHuman)return;
            foreach(var b in new[]{HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm})
            {var upper=a.GetBoneTransform(b);var lower=a.GetBoneTransform(b==HumanBodyBones.LeftUpperArm?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);if(upper&&lower)upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,Vector3.down+a.transform.forward*.08f)*upper.rotation;}
        }
        static void RenderRealCityVista()
        {
            foreach(Transform child in camera.transform)child.gameObject.SetActive(false);
            foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(light.type==LightType.Directional){light.color=new Color(1,.79f,.60f);light.intensity=1.05f;light.transform.rotation=Quaternion.Euler(25,-35,0);}
            camera.farClipPlane=1500;RenderSettings.fog=false;Open("07-city-finale");
            for(int i=0;i<135;i++){camera.transform.position=new Vector3(100+i/134f*3,19,-10);camera.transform.LookAt(new Vector3(40,4,65));camera.fieldOfView=58;Frame("city-finale");}Close();
        }
        static void RenderParkConcept(VenueFinale venue)
        {
            var park=venue.aftermath.parkSequence;var eye=park.park.position+Vector3.up*1.6f;
            var forward=Vector3.ProjectOnPlane(park.threat.position-park.park.position,Vector3.up).normalized;var right=Vector3.Cross(Vector3.up,forward);
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Characters/Character_BusinessMan_Suit.prefab");
            var actors=new Animator[3];var guns=new Transform[3];var places=new Vector3[3];
            var controller=venue.target.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            for(int j=0;j<3;j++)
            {
                var go=Object.Instantiate(source);go.name="Teaser park attacker "+j;actors[j]=go.GetComponentInChildren<Animator>();actors[j].runtimeAnimatorController=controller;InitAnimator(actors[j]);
                places[j]=park.park.position+forward*(9+j*2)+right*((j-1)*3.1f);go.transform.SetPositionAndRotation(places[j],Quaternion.LookRotation(-forward));
                guns[j]=Pistol();
            }
            var mingi=venue.aftermath.mingi;Activate(mingi);var ma=mingi.GetComponentInChildren<Animator>();InitAnimator(ma);mingi.position=park.park.position+right*-2+forward*1.6f;mingi.rotation=Quaternion.LookRotation(forward);var mg=Pistol();
            foreach(var r in mingi.GetComponentsInChildren<SkinnedMeshRenderer>(true)){r.enabled=r.name=="Character_Male_Jacket";if(r.enabled)Activate(r.transform);}
            eye+=forward*.8f+right*.6f;
            var rifle=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MokTeaser/TeaserRifleV9.prefab"),camera.transform);rifle.SetActive(true);
            foreach(var c in rifle.GetComponentsInChildren<Collider>(true))c.enabled=false;
            var rifleRest=rifle.transform.localPosition;var rifleRotation=rifle.transform.localRotation;
            var tracer=new GameObject("Teaser tracer").AddComponent<LineRenderer>();tracer.material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));tracer.material.color=new Color(1,.72f,.23f);tracer.positionCount=2;tracer.startWidth=.022f;tracer.endWidth=.009f;
            var flash=new GameObject("Teaser muzzle illumination").AddComponent<Light>();flash.type=LightType.Point;flash.range=4;flash.color=new Color(1,.52f,.14f);
            File.AppendAllText(Output+"city-points.txt","Park eye "+eye+" forward "+forward+" enemies "+string.Join(",",places.Select(x=>x.ToString())));
            Open("06-park-firefight");
            for(int i=0;i<150;i++)
            {
                float t=i/30f;int focus=Mathf.Clamp((int)(t/1.65f),0,2);float shot=t% .45f;float recoil=shot<.18f?Mathf.Sin(shot/.18f*Mathf.PI)*.035f:0;
                camera.transform.position=eye+right*(Mathf.Sin(t*.8f)*.12f);camera.transform.LookAt(places[focus]+Vector3.up*1.2f);camera.fieldOfView=65;camera.transform.rotation*=Quaternion.Euler(-recoil*25,0,0);
                rifle.transform.localPosition=rifleRest+Vector3.back*recoil;rifle.transform.localRotation=rifleRotation*Quaternion.Euler(-recoil*90,0,0);
                for(int j=0;j<3;j++)
                {
                    actors[j].Update(1f/30);float hit=j==focus&&shot<.18f?Mathf.Sin(shot/.18f*Mathf.PI):0;
                    actors[j].transform.position=places[j]+forward*(hit*.20f);actors[j].transform.rotation=Quaternion.LookRotation(-forward)*Quaternion.Euler(hit*-14,0,0);
                    ArmedHandPose.Apply(actors[j],guns[j],eye,true,false);FitTeaserGrip(actors[j].GetBoneTransform(HumanBodyBones.RightHand),guns[j]);
                }
                ma.Update(1f/30);ArmedHandPose.Apply(ma,mg,places[focus]+Vector3.up*1.3f,true,false);
                var muzzle=camera.transform.TransformPoint(new Vector3(.18f,-.14f,.85f));tracer.enabled=shot<.055f;tracer.SetPosition(0,muzzle);tracer.SetPosition(1,places[focus]+Vector3.up*1.2f);flash.transform.position=muzzle;flash.intensity=shot<.055f?2.2f:0;
                Frame("park-firefight");
            }Close();
        }
    }
}
#endif

