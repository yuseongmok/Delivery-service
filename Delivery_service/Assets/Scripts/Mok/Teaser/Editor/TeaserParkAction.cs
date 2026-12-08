#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DeliveryService.Mok.Editor
{
    public static partial class TeaserFilmCapture
    {
        static PrologueRagdoll parkPhysicalActor;
        public static void RenderParkStudy()
        {
            try {
                var bankScene=EditorSceneManager.OpenScene("Assets/Scenes/BankPrologue.unity");
                if(captureExit){var bank=Object.FindFirstObjectByType<BankPrologue>();exitCar=Object.Instantiate(bank.getawayCar.gameObject).transform;exitCar.name="Teaser park getaway car";exitCar.gameObject.SetActive(true);var hands=bank.drive.GetComponent<PrologueDrivingHands>();if(hands)exitArms=exitCar.Find(AnimationUtility.CalculateTransformPath(hands.arms,bank.getawayCar));}
                var source=Object.FindObjectsByType<PrologueOfficer>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(x=>x.ragdoll);
                var copy=Object.Instantiate(source.gameObject);parkPhysicalActor=copy.GetComponent<PrologueRagdoll>();
                var city=EditorSceneManager.OpenScene("Assets/Scenes/JJinCity.unity",OpenSceneMode.Additive);
                if(exitCar)UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(exitCar.gameObject,city);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(copy,city);EditorSceneManager.CloseScene(bankScene,true);UnityEngine.SceneManagement.SceneManager.SetActiveScene(city);QuietSet();
                InitRagdoll(parkPhysicalActor);copy.SetActive(false);
                camera=new GameObject("Park study first person").AddComponent<Camera>();camera.nearClipPlane=.03f;camera.farClipPlane=500;
                RenderParkAction(Object.FindFirstObjectByType<VenueFinale>(FindObjectsInactive.Include));
                Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(0);
            } catch(Exception e){Debug.LogException(e);Physics.simulationMode=SimulationMode.FixedUpdate;EditorApplication.Exit(1);}
        }
        sealed class FilmPose
        {
            public Animator animator;Transform[] bones;Vector3[] points;Quaternion[] rotations;
            public FilmPose(Animator a){animator=a;bones=a.GetComponentsInChildren<Transform>(true);points=bones.Select(x=>x.localPosition).ToArray();rotations=bones.Select(x=>x.localRotation).ToArray();}
            public void Reset(){for(int i=1;i<bones.Length;i++){bones[i].localPosition=points[i];bones[i].localRotation=rotations[i];}}
        }
        static Animator FilmCharacter(string model,Vector3 position,Vector3 direction)
        {
            var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Characters/"+model+".prefab"));
            var a=go.GetComponentInChildren<Animator>();a.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Scripts/Mok/Art/Weapons/MerchantIdle.controller");InitAnimator(a);go.transform.SetPositionAndRotation(position,Quaternion.LookRotation(direction));return a;
        }
        static void FilmCover(string name,Vector3 position,Vector3 forward,float width,float height)
        {
            var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonCity/Prefabs/Props/SM_Prop_Planter_01.prefab"));go.name=name;go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var bounds=go.GetComponentsInChildren<Renderer>().First().bounds;foreach(var r in go.GetComponentsInChildren<Renderer>())bounds.Encapsulate(r.bounds);
            var scale=new Vector3(width/bounds.size.x,height/bounds.size.y,.9f/bounds.size.z);var heading=Quaternion.LookRotation(forward);
            go.transform.localScale=Vector3.Scale(go.transform.localScale,scale);go.transform.SetPositionAndRotation(position+Vector3.up*(height*.5f)-heading*Vector3.Scale(bounds.center,scale),heading);
        }
        static void FilmCrouch(Animator a,float amount)
        {
            var hips=a.GetBoneTransform(HumanBodyBones.Hips);if(!hips)return;
            var lf=a.GetBoneTransform(HumanBodyBones.LeftFoot);var rf=a.GetBoneTransform(HumanBodyBones.RightFoot);var l=lf.position;var r=rf.position;
            hips.position-=Vector3.up*(amount*.55f);
            FilmLeg(a.GetBoneTransform(HumanBodyBones.LeftUpperLeg),a.GetBoneTransform(HumanBodyBones.LeftLowerLeg),lf,l,a.transform.forward);
            FilmLeg(a.GetBoneTransform(HumanBodyBones.RightUpperLeg),a.GetBoneTransform(HumanBodyBones.RightLowerLeg),rf,r,a.transform.forward);
            var spine=a.GetBoneTransform(HumanBodyBones.Spine);spine.rotation=Quaternion.AngleAxis(amount*12,a.transform.right)*spine.rotation;
        }
        static void FilmLeg(Transform a,Transform b,Transform c,Vector3 end,Vector3 bend)
        {
            float l1=Vector3.Distance(a.position,b.position),l2=Vector3.Distance(b.position,c.position);var delta=end-a.position;float d=Mathf.Clamp(delta.magnitude,.01f,l1+l2-.001f);var axis=delta.normalized;float along=(l1*l1-l2*l2+d*d)/(2*d);var knee=a.position+axis*along+Vector3.ProjectOnPlane(bend,axis).normalized*Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));a.rotation=Quaternion.FromToRotation(b.position-a.position,knee-a.position)*a.rotation;b.rotation=Quaternion.FromToRotation(c.position-b.position,end-b.position)*b.rotation;
        }
        static LineRenderer FilmTracer(string name,Color color,float width)
        {
            var line=new GameObject(name).AddComponent<LineRenderer>();line.material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));line.material.color=color;line.positionCount=2;line.startWidth=width;line.endWidth=width*.45f;return line;
        }
        static GameObject ParkMuzzleBurst(Material material)
        {
            var root=new GameObject("Layered muzzle flash");
            var mesh=new Mesh();var vertices=new System.Collections.Generic.List<Vector3>();var tris=new System.Collections.Generic.List<int>();
            for(int j=0;j<5;j++){
                float a=j*Mathf.PI*2/5;var side=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                int n=vertices.Count;vertices.Add(Vector3.zero);vertices.Add(side*.31f+Vector3.forward*.12f);vertices.Add(side*.14f+Vector3.forward*(j%2==0?1f:.65f));
                tris.AddRange(new[]{n,n+1,n+2,n+2,n+1,n});
            }
            mesh.SetVertices(vertices);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
            root.AddComponent<MeshFilter>().sharedMesh=mesh;root.AddComponent<MeshRenderer>().sharedMaterial=material;
            return root;
        }
        static float ParkKick(float phase){return phase<.025f?phase/.025f:Mathf.Exp(-(phase-.025f)*24f);}
        static void RenderParkAction(VenueFinale venue)
        {
            venue.aftermath.mingi.gameObject.SetActive(false);
            var basePoint=venue.aftermath.parkSequence.park.position;
            var forward=Vector3.ProjectOnPlane(venue.aftermath.parkSequence.threat.position-basePoint,Vector3.up).normalized;var right=Vector3.Cross(Vector3.up,forward);
            if(exitCar){exitCar.SetPositionAndRotation(basePoint-forward*3+right*16,Quaternion.LookRotation(forward));foreach(var child in exitCar.GetComponentsInChildren<Transform>(true))if(child.name=="Mingi support firearm"||child.name=="Driver arms - Synty hoodie"||child.name=="Held M4 rifle")child.gameObject.SetActive(false);if(exitArms)exitArms.gameObject.SetActive(false);foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))if(!r.transform.IsChildOf(exitCar)&&r.name.StartsWith("SM_Veh_Car")&&Vector3.Distance(r.bounds.center,exitCar.position)<10)r.gameObject.SetActive(false);}
            if(captureExit){
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.045f,.085f);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight=new Color(.075f,.095f,.15f);RenderSettings.reflectionIntensity=.12f;
                foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(light.type==LightType.Directional){light.intensity=.19f;light.color=new Color(.63f,.74f,1);light.transform.rotation=Quaternion.Euler(18,-40,0);}
                foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)){
                    if(r.transform.IsChildOf(exitCar)||Vector3.Distance(r.bounds.center,exitCar.position)>7||r.bounds.size.magnitude>12)continue;
                    bool vehicle=false;for(var parent=r.transform;parent;parent=parent.parent){var name=parent.name.ToLowerInvariant();vehicle|=name.Contains("veh_")||name.Contains("vehicle")||name.Contains("car_")||name.Contains("car (")||name=="road_cars"||name.StartsWith("traffic ");}
                    if(vehicle)r.enabled=false;
                }
                foreach(var position in new[]{basePoint+Vector3.up*3.5f,exitCar.position+Vector3.up*3.5f}){
                    var lamp=new GameObject("Teaser night street practical").AddComponent<Light>();lamp.type=LightType.Point;lamp.color=new Color(1,.75f,.46f);lamp.intensity=1.5f;lamp.range=10;lamp.transform.position=position;
                }
            }
            // Clear only movable street clutter; proximity alone also removed pavement tiles.
            if(exitCar)foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)){
                string prop=r.name.ToLowerInvariant();
                bool movable=prop.StartsWith("sm_prop_")&&(prop.Contains("bin")||prop.Contains("trash")||prop.Contains("bench")||prop.Contains("cone")||prop.Contains("barrier"));
                if(movable&&!r.transform.IsChildOf(exitCar)&&r.bounds.size.magnitude<10&&Vector3.Distance(r.bounds.center,exitCar.position)<7)r.gameObject.SetActive(false);
            }
            if(exitCar){foreach(var feedback in exitCar.GetComponentsInChildren<PrologueGunFeedback>(true))feedback.gameObject.SetActive(false);foreach(var r in exitCar.GetComponentsInChildren<Renderer>(true)){var p=exitCar.InverseTransformPoint(r.bounds.center);bool door=false;for(var a=r.transform;a&&a!=exitCar;a=a.parent)door|=a.name.ToLower().Contains("door");if(!door&&p.x>.7f&&p.y>1&&p.z> -1&&p.z<.5f&&r.bounds.size.magnitude<2&&!r.name.ToLower().Contains("glass"))r.gameObject.SetActive(false);}}
            FilmCover("Teaser player and Mingi planter",basePoint+forward*1.6f,forward,3.6f,.84f);
            var places=new[]{basePoint+forward*5.2f+right*.1f,basePoint+forward*8+right*1.9f,basePoint+forward*9+right*-3.2f};
            // Local pools of light separate characters from the dark buildings.
            foreach(var subject in places.Concat(new[]{basePoint-right*.9f+forward*.9f})){
                var fill=new GameObject("Teaser character readable side light").AddComponent<Light>();
                fill.type=LightType.Point;fill.color=new Color(.74f,.83f,1f);fill.range=4.8f;fill.intensity=2.1f;
                fill.transform.position=subject-forward*1.2f+right*1.1f+Vector3.up*2.3f;
            }
            var enemies=new Animator[3];var poses=new FilmPose[3];var guns=new Transform[3];
            for(int j=0;j<3;j++){FilmCover("Teaser hostile cover "+j,places[j]-forward*.65f+(j==0?-right*1.5f:Vector3.zero),forward,1.6f,.83f);enemies[j]=FilmCharacter("Character_BusinessMan_Suit",places[j],-forward);poses[j]=new FilmPose(enemies[j]);guns[j]=Pistol();}
            if(parkPhysicalActor)parkPhysicalActor.gameObject.SetActive(false);
            var mingi=FilmCharacter("Character_Male_Jacket",basePoint-right*.9f+forward*.9f,forward);var mp=new FilmPose(mingi);var mg=Pistol();
            var rifle=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MokTeaser/TeaserRifleV9.prefab"),camera.transform);rifle.SetActive(true);foreach(var collider in rifle.GetComponentsInChildren<Collider>())collider.enabled=false;
            var rifleRest=rifle.transform.localPosition;var rifleRotation=rifle.transform.localRotation;
            var outgoing=FilmTracer("Player controlled burst",new Color(1,.78f,.35f),.018f);var passing=FilmTracer("Incoming near miss",new Color(1,.83f,.52f),.012f);var supporting=FilmTracer("Mingi covering fire",new Color(1,.68f,.3f),.015f);
            var flash=ParkMuzzleBurst(outgoing.material);
            var enemyFlash=GameObject.CreatePrimitive(PrimitiveType.Sphere);Object.DestroyImmediate(enemyFlash.GetComponent<Collider>());enemyFlash.GetComponent<Renderer>().sharedMaterial=outgoing.material;
            var supportFlash=ParkMuzzleBurst(outgoing.material);
            var shotLights=new Light[3];for(int n=0;n<3;n++){shotLights[n]=new GameObject("Teaser muzzle lighting "+n).AddComponent<Light>();shotLights[n].type=LightType.Point;shotLights[n].color=new Color(1,.56f,.18f);shotLights[n].range=n==0?6:4;shotLights[n].intensity=n==0?18:13;}
            var dust=new GameObject[9];for(int n=0;n<dust.Length;n++){dust[n]=GameObject.CreatePrimitive(PrimitiveType.Cube);Object.DestroyImmediate(dust[n].GetComponent<Collider>());dust[n].transform.localScale=Vector3.one*.025f;var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.color=new Color(.65f,.62f,.53f);dust[n].GetComponent<Renderer>().sharedMaterial=mat;}
            EditorSceneManager.SaveScene(camera.gameObject.scene,captureExit?"Assets/MokTeaser/TeaserParkExitV61.unity":"Assets/MokTeaser/TeaserParkV15.unity");Open("06-park-firefight");
            var audioEvents=new System.Collections.Generic.List<string>();bool wasPlayer=false,wasSupport=false,wasEnemy=false;
            for(int i=0;i<(captureExit?375:255);i++)
            {
                float t=i/30f;float duck=Ease(1.05f,1.55f,t)*(1-Ease(3.0f,3.6f,t));float secondDuck=Ease(5.0f,5.3f,t)*(1-Ease(5.7f,6.1f,t));float crouch=Mathf.Max(duck,secondDuck);
                var eye=basePoint+Vector3.up*(1.62f-crouch*.88f)-forward*(duck*.3f)+right*(Ease(3,3.6f,t)*.3f);
                var threat=Vector3.Lerp(places[1],places[2],Ease(5.7f,6.1f,t));
                var companion=basePoint-right*.75f+forward*1.2f+Vector3.up*(1.48f-crouch*.55f);
                var look=Vector3.Lerp(threat+Vector3.up*1.35f,companion,Mathf.Sin(Ease(.55f,1.35f,t)*Mathf.PI)*.35f);
                camera.transform.position=eye;camera.transform.LookAt(look);camera.fieldOfView=66;
                camera.transform.rotation*=Quaternion.Euler(0,Ease(7.65f,8.45f,t)*-65,0);
                float nearShock=Mathf.Exp(-Mathf.Pow((t-1.60f)*18,2))+Mathf.Exp(-Mathf.Pow((t-4.96f)*18,2));
                camera.transform.rotation*=Quaternion.Euler(nearShock*-3.2f,Mathf.Sin(t*70)*nearShock*.8f,nearShock*2.8f);
                bool shooting=(t>3.75f&&t<4.55f||t>6.2f&&t<6.45f);float pulse=Mathf.Repeat(t-3.8f,.32f);float recoil=shooting&&pulse<.14f?ParkKick(pulse):0;
                if(shooting){camera.transform.rotation*=Quaternion.Euler(-recoil*2.1f,Mathf.Sin(t*95)*recoil*.45f,Mathf.Sin(t*73)*recoil*.65f);camera.transform.position+=camera.transform.up*(Mathf.Sin(t*110)*recoil*.012f);}
                rifle.transform.localPosition=rifleRest+Vector3.back*(recoil*.085f)+Vector3.down*(crouch*.23f+(1-Ease(2.65f,3.5f,t))*.65f);rifle.transform.localRotation=rifleRotation*Quaternion.Euler(-recoil*7.5f+crouch*18,0,0);
                for(int j=0;j<3;j++){
                    poses[j].Reset();float outStep=j==0?Ease(.65f,1.3f,t):j==1?Ease(3.1f,3.65f,t):Ease(4.35f,4.7f,t);
                    // Shoot from cover, duck after the existing shot, then reappear.
                    float coverBeat=j==0?Ease(1.65f,1.95f,t)*(1-Ease(3.35f,3.7f,t)):j==2?Ease(5.02f,5.3f,t)*(1-Ease(5.65f,6f,t)):0;
                    float sidestep=j==1?.40f*Ease(3.1f,3.65f,t):j==2?-.55f*Ease(5.3f,5.95f,t):0;
                    var actorAt=places[j]+right*sidestep;
                    float hitTime=j==0?4.3f:j==1?3.83f:6.39f;
                    float struck=Ease(hitTime,hitTime+.08f,t);
                    float flinch=struck*(1-Ease(hitTime+.18f,hitTime+.55f,t));
                    float folded=Ease(hitTime+.22f,hitTime+.8f,t);
                    float hide=Mathf.Max(Mathf.Max(1-outStep,coverBeat),folded*(j==0?.65f:1.45f));
                    enemies[j].transform.SetPositionAndRotation(actorAt,Quaternion.LookRotation(-forward));FilmCrouch(enemies[j],hide);
                    if(j>0){
                        float step= j==1?Ease(3.1f,3.65f,t):Ease(5.3f,5.95f,t);
                        float distance=j==1?.40f:-.55f;
                        foreach(bool left in new[]{true,false}){
                            var foot=enemies[j].GetBoneTransform(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
                            float progress=left?Ease(0,.55f,step):Ease(.45f,1,step);
                            var goal=foot.position+right*(distance*progress-sidestep)+Vector3.up*(Mathf.Sin(progress*Mathf.PI)*.09f);
                            var rotation=foot.rotation;
                            FilmLeg(enemies[j].GetBoneTransform(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg),enemies[j].GetBoneTransform(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg),foot,goal,enemies[j].transform.forward);
                            foot.rotation=rotation;
                        }
                    }
                    var chest=enemies[j].GetBoneTransform(HumanBodyBones.Chest);
                    if(chest)chest.rotation=Quaternion.AngleAxis(-flinch*38+folded*(j==0?0:35),enemies[j].transform.right)*Quaternion.AngleAxis(flinch*18,enemies[j].transform.forward)*chest.rotation;
                    var neck=enemies[j].GetBoneTransform(HumanBodyBones.Head);if(neck)neck.localRotation*=Quaternion.Euler(-flinch*18+folded*20,flinch*12,0);
                    RelaxArms(enemies[j]);ArmedHandPose.Apply(enemies[j],guns[j],eye,t<hitTime,false);FitTeaserGrip(enemies[j].GetBoneTransform(HumanBodyBones.RightHand),guns[j]);
                    if(j==0&&t>=hitTime){
                        float fall=Ease(hitTime+.32f,hitTime+1.02f,t);
                        var body=enemies[j].transform;var hips=enemies[j].GetBoneTransform(HumanBodyBones.Hips);
                        var pivot=hips.position;var tumble=Quaternion.AngleAxis(-85*fall,body.right)*Quaternion.AngleAxis(12*fall,body.forward);
                        body.rotation=tumble*body.rotation;
                        body.position=pivot+tumble*(actorAt-pivot)+forward*(fall*.45f)-Vector3.up*(fall*.53f);
                        guns[j].gameObject.SetActive(fall<.18f);
                    }

                }
                float mingiHide=Ease(.95f,1.5f,t)*(1-Ease(2.7f,3.35f,t));
                mp.Reset();mingi.transform.SetPositionAndRotation(basePoint-right*.75f+forward*1.2f,Quaternion.LookRotation(forward));FilmCrouch(mingi,mingiHide);RelaxArms(mingi);var armBones=new[]{HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm};var restArms=armBones.Select(b=>mingi.GetBoneTransform(b).localRotation).ToArray();ArmedHandPose.Apply(mingi,mg,places[t<4.31f?0:2]+Vector3.up*1.2f,true,false);for(int k=0;k<armBones.Length;k++){var bone=mingi.GetBoneTransform(armBones[k]);bone.localRotation=Quaternion.Slerp(restArms[k],bone.localRotation,(1-mingiHide));}float supportPhase=Mathf.Repeat(t+.12f,.55f);
                if((t<.9f||(t>3.25f&&t<6.4f))&&mingiHide<.3f&&crouch<.4f){
                    float kick=ParkKick(supportPhase);var shoulder=mingi.GetBoneTransform(HumanBodyBones.Chest);
                    shoulder.rotation=Quaternion.AngleAxis(-kick*3.5f,mingi.transform.right)*shoulder.rotation;
                    var forearm=mingi.GetBoneTransform(HumanBodyBones.RightLowerArm);forearm.rotation=Quaternion.AngleAxis(-kick*4,mingi.transform.right)*forearm.rotation;
                }
                FitTeaserGrip(mingi.GetBoneTransform(HumanBodyBones.RightHand),mg);
                var head=mingi.GetBoneTransform(HumanBodyBones.Head);float glance=Ease(.55f,.75f,t)*(1-Ease(1.05f,1.3f,t));head.rotation=Quaternion.Slerp(head.rotation,Quaternion.LookRotation(eye-head.position),glance*.6f);
                head.rotation=Quaternion.Slerp(head.rotation,Quaternion.LookRotation(-right-forward*.25f),Ease(7.15f,7.6f,t)*.8f);
                if(captureExit)ExitPerformance(t,basePoint,forward,right,mingi,mp,mg,rifle.transform);
                var muzzle=camera.transform.TransformPoint(new Vector3(.18f,-.14f,.85f));outgoing.enabled=shooting&&pulse<.065f;outgoing.SetPosition(0,muzzle);outgoing.SetPosition(1,threat+Vector3.up*1.25f);
                flash.SetActive(outgoing.enabled);flash.transform.position=muzzle;flash.transform.localScale=new Vector3(.42f,.36f,.48f);flash.transform.rotation=camera.transform.rotation;
                bool near=t>=1.45f&&t<1.60f||t>=4.81f&&t<4.96f;float bullet=near?(t<2?(t-1.45f):t-4.81f)/.15f:0;var end=basePoint+forward*1.6f+Vector3.up*.82f-right*.15f;var attackGun=guns[t<2?0:2];var start=attackGun.TransformPoint(HandgunGeometry.Get(attackGun).Muzzle);
                enemyFlash.SetActive(near&&bullet<.35f);enemyFlash.transform.position=start;enemyFlash.transform.localScale=Vector3.one*.13f;
                passing.enabled=near;passing.SetPosition(0,Vector3.Lerp(start,end,Mathf.Clamp01(bullet-.15f)));passing.SetPosition(1,Vector3.Lerp(start,end,bullet));
                supporting.enabled=(t<.9f||(t>3.25f&&t<6.4f))&&mingiHide<.3f&&crouch<.4f&&Mathf.Repeat(t+.12f,.55f)<.045f;supporting.SetPosition(0,mg.TransformPoint(HandgunGeometry.Get(mg).Muzzle));supporting.SetPosition(1,enemies[t<4.31f?0:2].transform.position+Vector3.up*1.3f);
                supportFlash.SetActive(supporting.enabled);supportFlash.transform.position=supporting.GetPosition(0);supportFlash.transform.rotation=Quaternion.LookRotation(supporting.GetPosition(1)-supporting.GetPosition(0));supportFlash.transform.localScale=new Vector3(.45f,.4f,.48f);
                shotLights[0].enabled=outgoing.enabled;shotLights[0].transform.position=muzzle;
                shotLights[1].enabled=supporting.enabled;shotLights[1].transform.position=supporting.GetPosition(0);
                shotLights[2].enabled=enemyFlash.activeSelf;shotLights[2].transform.position=start;
                float debris=t<3?t-1.60f:t-4.96f;for(int n=0;n<dust.Length;n++){dust[n].SetActive(debris>=0&&debris<.6f);dust[n].transform.localScale=Vector3.one*(.035f+n*.003f);dust[n].transform.position=end+new Vector3(Mathf.Sin(n*4)*debris,Mathf.Abs(Mathf.Cos(n))*debris*2-debris*debris*3,Mathf.Cos(n*3)*debris);}
                if(outgoing.enabled&&!wasPlayer)audioEvents.Add("player,"+t.ToString(System.Globalization.CultureInfo.InvariantCulture));if(supporting.enabled&&!wasSupport)audioEvents.Add("support,"+t.ToString(System.Globalization.CultureInfo.InvariantCulture));if(enemyFlash.activeSelf&&!wasEnemy)audioEvents.Add("enemy,"+t.ToString(System.Globalization.CultureInfo.InvariantCulture));wasPlayer=outgoing.enabled;wasSupport=supporting.enabled;wasEnemy=enemyFlash.activeSelf;Physics.SyncTransforms();Frame("park-action");
            }System.IO.File.WriteAllLines(Output+"park-audio-events.csv",audioEvents);Close();outgoing.gameObject.SetActive(false);passing.gameObject.SetActive(false);supporting.gameObject.SetActive(false);flash.SetActive(false);enemyFlash.SetActive(false);foreach(var d in dust)d.SetActive(false);
        }
    }
}
#endif





