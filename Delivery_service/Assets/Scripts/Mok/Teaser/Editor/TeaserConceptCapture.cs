#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace DeliveryService.Mok.Editor
{
    public static partial class TeaserFilmCapture
    {
        static void QuietSet()
        {
            foreach(var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))c.gameObject.SetActive(false);
            foreach(var b in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include,FindObjectsSortMode.None))b.isKinematic=true;
            foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))if(r.name=="Mok Navigation Map")r.enabled=false;
            Physics.simulationMode=SimulationMode.Script;
        }
        static void InitAnimator(Animator a){if(!a)return;a.enabled=true;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;a.Rebind();a.Update(0);}
        static Transform Pistol()
        {
            var t=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/MokWeapons/Pistol.prefab")).transform;
            typeof(HandgunGeometry).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(HandgunGeometry.Get(t),null);return t;
        }
        public static void RenderConcept()
        {
            try{Directory.CreateDirectory(Output);RenderBoxReveal();RenderRoadConcept();RenderCityConcept();File.WriteAllText(Output+"concept-status.txt","PASS: cinematic staging with real game assets, not a gameplay test. Original scenes not saved.");Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(0);}
            catch(Exception e){Directory.CreateDirectory(Output);File.WriteAllText(Output+"concept-error.txt",e.ToString());Debug.LogException(e);Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(1);}
        }
        static void RenderBoxReveal()
        {
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/PrisonAftermath.unity");QuietSet();
            var f=Object.FindFirstObjectByType<AftermathFilm>();f.ApplyShot(14,1);camera=f.film;camera.enabled=true;camera.nearClipPlane=.025f;
            var fp=f.firstPerson;var actor=fp.shopPlayer;InitAnimator(actor.animator);fp.mingi.gameObject.SetActive(false);
            Activate(actor.transform);foreach(var r in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)){r.enabled=r.name=="Character_Male_Hoodie";if(r.enabled)Activate(r.transform);}
            var box=fp.box;Activate(box);box.localScale*=.78f;fp.mingi.gameObject.SetActive(false);
            foreach(var t in box.GetComponentsInChildren<Transform>(true))if(t.name.Contains("페퍼로니")||t.name=="PizzaStages")t.gameObject.SetActive(false);
            var lid=box.GetComponentsInChildren<Transform>(true).First(x=>x.name=="LidHinge");
            lid.localPosition+=Vector3.up*.08f;
            var deliveryDoor=GameObject.CreatePrimitive(PrimitiveType.Cube);deliveryDoor.name="Teaser delivery address door";deliveryDoor.transform.position=new Vector3(0,1.35f,-.12f);deliveryDoor.transform.localScale=new Vector3(2.2f,2.7f,.08f);
            var doorMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));doorMaterial.color=new Color(.12f,.20f,.22f);deliveryDoor.GetComponent<Renderer>().sharedMaterial=doorMaterial;
            foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))light.enabled=false;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.045f,.065f,.095f);RenderSettings.ambientIntensity=.25f;RenderSettings.reflectionIntensity=.12f;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.015f,.02f,.035f);
            var wallMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));wallMaterial.color=new Color(.10f,.12f,.15f);
            for(int side=-1;side<=1;side+=2){var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Delivery alcove masonry";wall.transform.position=new Vector3(side*2.15f,1.7f,-.02f);wall.transform.localScale=new Vector3(2.05f,3.4f,.35f);wall.GetComponent<Renderer>().sharedMaterial=wallMaterial;}
            var warmMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));warmMaterial.color=new Color(1,.62f,.26f);
            var slit=GameObject.CreatePrimitive(PrimitiveType.Cube);slit.name="Warm light under delivery door";slit.transform.position=new Vector3(0,.025f,-.18f);slit.transform.localScale=new Vector3(2.1f,.035f,.025f);slit.GetComponent<Renderer>().sharedMaterial=warmMaterial;
            var porch=new GameObject("Warm entrance lamp").AddComponent<Light>();porch.type=LightType.Point;porch.transform.position=new Vector3(.8f,2.4f,-1);porch.color=new Color(1,.64f,.32f);porch.range=5;porch.intensity=2.2f;
            var handle=GameObject.CreatePrimitive(PrimitiveType.Cube);handle.transform.position=new Vector3(.72f,1.15f,-.22f);handle.transform.localScale=new Vector3(.04f,.22f,.08f);
            var grip=new GameObject("Teaser lid hand contact").transform;grip.SetParent(lid,false);grip.localPosition=new Vector3(.38f,0,-1.15f);
            var reachPoint=new GameObject("Teaser continuous lid reach").transform;
            Quaternion closedWrist=Quaternion.identity;bool wristReady=false;
            var gun=Pistol();gun.name="피자 상자 안 권총";gun.SetParent(box,true);gun.localScale=Vector3.one/box.lossyScale.x*.85f;
            gun.rotation=Quaternion.Euler(0,35,90);
            var bounds=gun.GetComponentsInChildren<Renderer>().First().bounds;foreach(var r in gun.GetComponentsInChildren<Renderer>())bounds.Encapsulate(r.bounds);
            var gunCenterOffset=gun.position-bounds.center;
            var key=new GameObject("Teaser doorstep fill").AddComponent<Light>();key.type=LightType.Point;key.range=4;key.intensity=.8f;key.color=new Color(1,.82f,.58f);
            actor.leftContact=fp.leftPalm;actor.rightContact=fp.rightPalm;actor.reach=1;actor.seated=0;
            EditorSceneManager.SaveScene(scene,"Assets/MokTeaser/TeaserRevealV16.unity");Open("01-box-reveal");
            for(int i=0;i<150;i++)
            {
                float t=i/30f;float arrival=Ease(0,1.2f,t);float open=Ease(2.3f,3.65f,t);
                actor.transform.SetPositionAndRotation(new Vector3(0,0,Mathf.Lerp(-4,-2.65f,arrival)),Quaternion.identity);actor.animator.Update(1f/30);
                float bob=Mathf.Sin(t*11)*.012f*(1-Ease(1.1f,1.55f,t));
                box.SetPositionAndRotation(actor.transform.position+new Vector3(0,1.01f+bob,.62f),Quaternion.identity);
                lid.localRotation=Quaternion.Euler(open*96,0,0);
                gun.rotation=Quaternion.Euler(0,35,90);
                var gb=gun.GetComponentsInChildren<Renderer>().First().bounds;foreach(var r in gun.GetComponentsInChildren<Renderer>())gb.Encapsulate(r.bounds);
                gun.position+=box.position+Vector3.up*.035f-gb.center;
                foreach(var renderer in gun.GetComponentsInChildren<Renderer>())renderer.enabled=open>.12f;
                float handOn=Ease(1.45f,2.12f,t)*(1-Ease(3.8f,4.35f,t));
                reachPoint.position=Vector3.Lerp(fp.rightPalm.position,grip.position-lid.forward*.075f,handOn);
                actor.rightContact=reachPoint;InvokePose(actor);
                var rightHand=actor.animator.GetBoneTransform(HumanBodyBones.RightHand);
                var finger=actor.animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);if(!finger)finger=rightHand.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name.StartsWith("IndexFinger_01"));if(!finger)finger=rightHand.Find("Finger.R");
                if(t>=2.1f&&!wristReady){closedWrist=finger?Quaternion.FromToRotation(finger.position-rightHand.position,box.forward)*rightHand.rotation:rightHand.rotation;wristReady=true;}
                if(wristReady)rightHand.rotation=Quaternion.Slerp(rightHand.rotation,Quaternion.AngleAxis(open*96,box.right)*closedWrist,handOn);
                foreach(var prefix in new[]{"Finger_","IndexFinger_","Thumb_"}){var chain=rightHand.GetComponentsInChildren<Transform>().Where(x=>x.name.StartsWith(prefix)).OrderBy(x=>x.name).ToArray();for(int n=0;n<chain.Length;n++)chain[n].localRotation*=Quaternion.Euler(prefix=="Thumb_"?25*handOn:0,prefix=="Thumb_"?-20*handOn:0,-handOn*(n==0?25:n==1?50:20));}
                camera.transform.position=actor.transform.position+Vector3.up*(1.65f+bob)+Vector3.forward*.10f;
                var look=Vector3.Lerp(new Vector3(.15f,1.45f,-.12f),box.position+Vector3.up*.03f,Ease(1.65f,2.3f,t));
                camera.transform.LookAt(look);camera.fieldOfView=Mathf.Lerp(66,56,Ease(2,3.8f,t));key.transform.position=camera.transform.position+Vector3.up*.4f;
                if(i==135)File.WriteAllText(Output+"box-debug.txt",string.Join("\n",box.GetComponentsInChildren<Renderer>(true).Select(r=>r.name+" "+r.bounds.center+" "+r.bounds.size))+"\nSKINS\n"+string.Join("\n",Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Select(r=>r.name+" "+r.bounds.center)));
                Frame("box-reveal");
            }Close();
        }
        static void InitRagdoll(PrologueRagdoll rag,string model="Character_BusinessMan_Suit")
        {
            Activate(rag.transform);InitAnimator(rag.animator);
            foreach(var r in rag.GetComponentsInChildren<SkinnedMeshRenderer>(true))r.enabled=true;
            typeof(PrologueRagdoll).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(rag,null);
        }
        public static void RenderRoadPatch(){try{RenderRoadConcept();Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void RenderBoxPatch(){try{RenderBoxReveal();Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        static void RenderRoadConcept()
        {
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/BankPrologue.unity");QuietSet();var bank=Object.FindFirstObjectByType<BankPrologue>();
            camera=bank.filmCamera;Activate(camera.transform);camera.enabled=true;camera.nearClipPlane=.03f;camera.fieldOfView=80;
            bank.player.weapon.SetActive(false);foreach(var r in bank.player.avatarRenderers)r.enabled=false;
            PrefabUtility.SaveAsPrefabAsset(bank.player.weapon,"Assets/MokTeaser/TeaserRifleV9.prefab");
            var car=bank.getawayCar;Activate(car);var drive=bank.drive;var hands=drive.GetComponent<PrologueDrivingHands>();if(hands)Activate(hands.arms);
            var guards=bank.roadPolice.Where(x=>x).OrderBy(x=>x.transform.position.x).ToArray();
            var guard=guards.First();foreach(var g in guards)g.gameObject.SetActive(false);Activate(guard.transform);
            guard.transform.SetPositionAndRotation(new Vector3(50,0,-65),Quaternion.Euler(0,-90,0));InitRagdoll(guard.ragdoll);
            var blockers=Object.FindObjectsByType<PrologueRoadblockCar>(FindObjectsInactive.Include,FindObjectsSortMode.None).OrderBy(x=>x.transform.position.x).ToArray();
            var obstacle=blockers.First().transform;foreach(var b in blockers)b.gameObject.SetActive(false);Activate(obstacle);obstacle.SetPositionAndRotation(new Vector3(76,0,-64.6f),Quaternion.Euler(0,15,0));
            EditorSceneManager.SaveScene(scene,"Assets/MokTeaser/TeaserRoadV9.unity");Open("02-road-escape");
            for(int i=0;i<141;i++)
            {
                float t=i/30f;float x=34+t*19;
                float swerve=Ease(1.95f,2.55f,t)*1.5f;
                car.SetPositionAndRotation(new Vector3(x,0,-65-swerve),Quaternion.Euler(0,90-7*Mathf.Sin(Ease(1.9f,2.7f,t)*Mathf.PI),0));
                if(i==22)guard.ragdoll.Knock(new Vector3(9,4,3),true);
                if(t>1.95f){float p=Ease(1.95f,2.7f,t);obstacle.position=new Vector3(76+p*3,0,-64.6f+p*4);obstacle.rotation=Quaternion.Euler(0,15+p*65,0);}
                foreach(var w in drive.wheels)w.Rotate(Vector3.right,19/30f*130,Space.Self);
                if(hands){hands.wheel.localRotation=hands.wheelRest*Quaternion.Euler(0,Mathf.Sin(t*2)*8,0);hands.Pose();}
                camera.transform.SetPositionAndRotation(car.TransformPoint(drive.driverEye),car.rotation);
                float shock=Mathf.Exp(-Mathf.Pow((t-.73f)*13,2))*.8f+Mathf.Exp(-Mathf.Pow((t-1.95f)*13,2));
                camera.transform.rotation*=Quaternion.Euler(shock*3,0,shock*2);Physics.SyncTransforms();Physics.Simulate(1f/30);Frame("road-escape");
            }Close();
            if(hands)hands.arms.gameObject.SetActive(false);guard.gameObject.SetActive(false);obstacle.gameObject.SetActive(false);
            // A separate traffic-impact beat, using the game's jointed player ragdoll.
            var rag=bank.player.ragdoll;InitRagdoll(rag,"Character_Male_Hoodie");rag.transform.SetPositionAndRotation(new Vector3(140,0,-65),Quaternion.Euler(0,0,0));
            var cc=bank.player.GetComponent<CharacterController>();if(cc)cc.enabled=false;
            Open("04-traffic-ragdoll");
            for(int i=0;i<75;i++)
            {
                float t=i/30f;car.SetPositionAndRotation(new Vector3(116+t*24,0,-65),Quaternion.Euler(0,90,0));
                if(i<29){rag.transform.position=new Vector3(140,0,-68+t*3);foreach(var r in rag.GetComponentsInChildren<SkinnedMeshRenderer>(true))r.enabled=false;}
                if(i==29){foreach(var r in rag.GetComponentsInChildren<SkinnedMeshRenderer>(true))r.enabled=true;rag.Knock(new Vector3(7,4,2),true);}
                if(i<29){camera.transform.position=rag.transform.position+new Vector3(0,1.62f+Mathf.Sin(t*12)*.014f,.14f);camera.transform.LookAt(Vector3.Lerp(new Vector3(141,1.5f,-57),car.position+Vector3.up*.85f,Ease(.42f,.88f,t)));camera.fieldOfView=75;}
                else{camera.transform.position=new Vector3(145,2.3f,-73);camera.transform.LookAt(rag.hips.position+Vector3.up*.15f);camera.fieldOfView=62;}
                Physics.SyncTransforms();Physics.Simulate(1f/30);Frame("traffic-ragdoll");
            }Close();
        }
    }
}
#endif
