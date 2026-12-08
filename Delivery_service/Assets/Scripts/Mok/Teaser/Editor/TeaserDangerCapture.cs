#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DeliveryService.Mok.Editor
{
    public static partial class TeaserFilmCapture
    {
        static float Ease(float start,float end,float time)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,time));
        static void RenderThreat(AftermathFilm film)
        {
            film.ApplyShot(14,.76f);camera=film.film;
            foreach(var sun in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(sun.type==LightType.Directional){sun.intensity*=.45f;sun.color=new Color(.65f,.73f,1);}
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.22f,.25f,.32f);
            var origin=camera.transform.position;var forward=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized;
            var enemy=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Characters/Character_BusinessMan_Suit.prefab"));
            enemy.name="Teaser doorway threat";
            var animator=enemy.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController=film.firstPerson.mingi.animator.runtimeAnimatorController;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.Rebind();animator.Update(0);
            var bounds=enemy.GetComponentInChildren<SkinnedMeshRenderer>().bounds;
            enemy.transform.localScale*=1.8f/bounds.size.y;
            enemy.transform.position=origin+forward*2.15f-Vector3.up*1.55f;
            enemy.transform.rotation=Quaternion.LookRotation(-forward);
            foreach(var collider in enemy.GetComponentsInChildren<Collider>())collider.enabled=false;
            Physics.SyncTransforms();
            float floor=origin.y-1.55f;
            if(Physics.Raycast(enemy.transform.position+Vector3.up*.6f,Vector3.down,out var ground,3f,~0,QueryTriggerInteraction.Ignore)&&ground.normal.y>.7f)floor=ground.point.y;
            var skin=enemy.GetComponentInChildren<SkinnedMeshRenderer>();var mesh=new Mesh();skin.BakeMesh(mesh);
            float bottom=mesh.vertices.Min(v=>skin.transform.TransformPoint(v).y);
            enemy.transform.position+=Vector3.up*(floor-bottom);Object.DestroyImmediate(mesh);
            var keyLight=new GameObject("Teaser threat warm key").AddComponent<Light>();
            keyLight.type=LightType.Point;keyLight.transform.position=origin+Vector3.up*.6f-camera.transform.right*.8f;keyLight.color=new Color(1,.77f,.53f);keyLight.intensity=1.25f;keyLight.range=5;
            var gun=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/MokWeapons/Pistol.prefab")).transform;
            gun.name="Teaser threat pistol";
            typeof(HandgunGeometry).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(HandgunGeometry.Get(gun),null);
            var start=enemy.transform.position;
            EditorSceneManager.SaveScene(enemy.scene,"Assets/MokTeaser/TeaserThreatV8.unity");
            Open("threat-cinematic");
            for(int i=0;i<90;i++)
            {
                float t=i/30f;animator.Update(1f/30);
                camera.transform.position=origin-forward*Ease(1.45f,1.8f,t)*.14f;
                camera.transform.LookAt(enemy.transform.position+Vector3.up*1.38f);camera.fieldOfView=42;
                var hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
                var aim=Vector3.Lerp(enemy.transform.position+forward*-2-Vector3.up*2,camera.transform.position,Ease(.7f,1.8f,t));
                var leftUpper=animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); var leftLower=animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); var leftHand=animator.GetBoneTransform(HumanBodyBones.LeftHand); var a=leftUpper.localRotation; var b=leftLower.localRotation; var c=leftHand.localRotation; float oldCurl=ArmedHandPose.FingerCurl; ArmedHandPose.FingerCurl=90; ArmedHandPose.Apply(animator,gun,aim,true,false); ArmedHandPose.FingerCurl=oldCurl; leftUpper.localRotation=a;leftLower.localRotation=b;leftHand.localRotation=c; FitTeaserGrip(hand,gun);
                if(i==75)System.IO.File.WriteAllText(Output+"grip-bones.txt",string.Join("\n",hand.GetComponentsInChildren<Transform>().Select(x=>x.name+" "+x.localPosition+" "+x.localEulerAngles))); Frame("threat-v3");
            }
            Close();
            var reviewHand=animator.GetBoneTransform(HumanBodyBones.RightHand);
            System.IO.File.WriteAllText(Output+"grip-contact.txt","Grip "+HandgunGeometry.Get(gun).Grip+"\n"+string.Join("\n",reviewHand.GetComponentsInChildren<Transform>().Select(x=>x.name+" "+gun.InverseTransformPoint(x.position).ToString("F3"))));
            camera.transform.position=reviewHand.position+gun.right*.50f+gun.forward*.35f+gun.up*.18f;camera.transform.LookAt(reviewHand.position+gun.forward*.09f);camera.fieldOfView=40;
            Open("grip-review-only");for(int n=0;n<30;n++)Frame("grip-side");Close();
        }

        static void RenderSearchlightDanger(PrisonNightMission night)
        {
            camera=night.film;Activate(camera.transform);camera.enabled=true;camera.fieldOfView=64;
            var basePoint=night.checkpoint.position;
            var forward=Vector3.ProjectOnPlane(night.route[1].position-basePoint,Vector3.up).normalized;
            var right=Vector3.Cross(Vector3.up,forward);
            // Reuse a scene crate: the player actually lowers behind it, not a screen overlay.
            var crate=night.coverProps.GetComponentsInChildren<MeshRenderer>().Where(r=>r.bounds.size.y>.7f&&r.bounds.size.y<3).OrderBy(r=>Vector3.Distance(basePoint,r.bounds.center)).FirstOrDefault();
            if(crate){basePoint=crate.bounds.center-forward*(crate.bounds.extents.magnitude+.65f);basePoint.y=night.checkpoint.position.y;}
            foreach(var light in night.searchlights)light.SetRunning(false);
            var beam=night.searchlights.OrderBy(l=>Vector3.Distance(l.transform.position,basePoint)).First();beam.SetRunning(true);
            var originalAngle=beam.lamp.spotAngle;beam.lamp.spotAngle=18;beam.lamp.intensity*=1.6f;
            Open("searchlight-cinematic");
            for(int i=0;i<150;i++)
            {
                float t=i/30f;
                float duck=Ease(1.4f,1.85f,t);float peek=Ease(4.35f,4.95f,t);
                camera.transform.position=basePoint+Vector3.up*Mathf.Lerp(1.62f,.86f,duck)+right*Mathf.Lerp(1.8f,.95f,duck)+right*peek*.15f-forward*duck*.18f;
                // First show the tower, then follow the approaching light down to cover.
                var target=Vector3.Lerp(beam.transform.position,basePoint+forward*8+right*2+Vector3.up*.6f,Ease(.6f,1.7f,t));
                camera.transform.LookAt(target);
                // The pool of light crosses just beyond cover while the player stays hidden.
                var lightTarget=basePoint+forward*2.3f+right*Mathf.Lerp(-7,6,Ease(.8f,4.65f,t));
                beam.transform.LookAt(lightTarget);
                if(beam.beam){beam.beam.SetPosition(0,beam.transform.position);beam.beam.SetPosition(1,lightTarget);beam.beam.endWidth=2*Mathf.Tan(9*Mathf.Deg2Rad)*Vector3.Distance(beam.transform.position,lightTarget);}
                Frame("searchlight-v3");
            }
            Close();beam.lamp.spotAngle=originalAngle;
        }

        static void RenderTransportDanger(PrisonTransportEscape transport)
        {
            camera=transport.film;Activate(camera.transform);camera.enabled=true;camera.fieldOfView=68;camera.nearClipPlane=.01f;
            Activate(transport.vehicle);Activate(transport.hands.transform);
            transport.hands.view=camera;transport.hands.mission=null;
            var rig=transport.hands.rig;
            foreach(var r in rig.GetComponentsInChildren<Renderer>(true))r.enabled=true;
            var left=transport.hands.leftGrip;var original=left.localPosition;
            var fill=new GameObject("Teaser underbody hand fill").AddComponent<Light>();fill.type=LightType.Point;fill.range=2.2f;fill.intensity=.025f;fill.color=new Color(.66f,.78f,1);
            var bones=rig.GetComponentsInChildren<Transform>(true);var rotations=bones.Select(b=>b.localRotation).ToArray();var positions=bones.Select(b=>b.localPosition).ToArray();
            Open("transport-cinematic");
            for(int i=0;i<150;i++)
            {
                float t=i/30f;float p=i/149f;
                for(int b=0;b<bones.Length;b++){bones[b].localRotation=rotations[b];bones[b].localPosition=positions[b];}
                transport.vehicle.SetPositionAndRotation(transport.road.Position(.10f+p*.15f),transport.road.Rotation(.10f+p*.15f));
                camera.transform.SetPositionAndRotation(transport.eye.position,transport.eye.rotation);
                camera.transform.position+=camera.transform.forward*.16f+camera.transform.up*.02f;
                float release=Ease(3.92f,4.42f,t);float reach=0;
                float slip=release*(1-reach*.25f);
                left.localPosition=original;
                left.position-=camera.transform.up*slip*.30f+camera.transform.right*slip*.05f;
                camera.transform.position+=camera.transform.right*release*.10f-camera.transform.up*release*.09f;
                camera.transform.position+=camera.transform.right*Mathf.Sin(i*1.7f)*Mathf.Lerp(.002f,.015f,p);
                camera.transform.rotation*=Quaternion.Euler(Mathf.Sin(i*.8f)*p*.6f+release*3,release*3,Mathf.Sin(i*.7f)*p*.5f-release*11f);
                float impact=Mathf.Exp(-Mathf.Pow((t-3.86f)*12,2)); camera.transform.position-=camera.transform.up*impact*.045f; camera.transform.rotation*=Quaternion.Euler(impact*1.8f,0,-impact*1.2f); InvokePose(transport.hands);
                // Shoulders stay behind the eye; elbows bend sideways above the road.
                var rightRotation=BarHandRotation(rig.rightHand,transport.eye);var leftRotation=BarHandRotation(rig.leftHand,transport.eye);
                var shoulder=(rig.rightUpper.position+rig.leftUpper.position)*.5f;
                rig.transform.position+=camera.transform.position-camera.transform.forward*.08f+camera.transform.up*.02f-shoulder;
                var solve=typeof(PrisonTheftHands).GetMethod("Solve",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                var wristOffset=-transport.eye.up*.08f+transport.eye.forward*.055f;
                solve.Invoke(null,new object[]{rig.rightUpper,rig.rightLower,rig.rightHand,transport.hands.rightGrip.position+wristOffset,rightRotation,camera.transform.position+camera.transform.right*.40f+camera.transform.up*.04f});
                solve.Invoke(null,new object[]{rig.leftUpper,rig.leftLower,rig.leftHand,left.position+wristOffset,leftRotation,camera.transform.position-camera.transform.right*.40f+camera.transform.up*.04f});
                CurlBarFingers(rig,rig.rightHand,0);CurlBarFingers(rig,rig.leftHand,Ease(3.8f,4.18f,t));
                fill.transform.position=camera.transform.position+camera.transform.forward*.3f-camera.transform.up*.1f;
                Frame("transport-v3");
            }
            left.localPosition=original;Close();
        }
    }
}
#endif






