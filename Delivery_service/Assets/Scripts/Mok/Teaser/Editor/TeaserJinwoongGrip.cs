#if UNITY_EDITOR
using UnityEngine;
using System.Linq;
using System.Collections.Generic;
namespace DeliveryService.Mok.Editor
{
    public static partial class TeaserFilmCapture
    {
        static Animator jinwoongHandActor;
        static Transform jinwoongDetailedHand;
        static Transform closeGrip;
        static Mesh closeSleeveMesh;
        
        static void BuildCloseGrip(Transform gun)
        {
            if(closeGrip)return;
            closeGrip=new GameObject("Teaser fitted low-poly grip").transform;closeGrip.SetParent(gun,false);
            closeGrip.localPosition=HandgunGeometry.Get(gun).Grip;
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.color=new Color(.63f,.47f,.36f);material.SetFloat("_Smoothness",0f);
            void Form(string name,Vector3[] path,float[] radii,float depth=1){
                var vertices=new List<Vector3>();var triangles=new List<int>();const int sides=8;
                for(int n=0;n<path.Length;n++){
                    var axis=(path[Mathf.Min(n+1,path.Length-1)]-path[Mathf.Max(n-1,0)]).normalized;
                    var across=Vector3.Cross(axis,Vector3.forward).normalized;if(across.sqrMagnitude<.1f)across=Vector3.right;
                    var other=Vector3.Cross(axis,across);
                    for(int j=0;j<sides;j++){float a=j*Mathf.PI*2/sides;vertices.Add(path[n]+radii[n]*(across*Mathf.Cos(a)+other*Mathf.Sin(a)*depth));}
                    if(n>0)for(int j=0;j<sides;j++){int a=(n-1)*sides+j,b=(n-1)*sides+(j+1)%sides,c=n*sides+j,d=n*sides+(j+1)%sides;triangles.AddRange(new[]{a,b,c,b,d,c});}
                }
                var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
                var part=new GameObject(name);part.transform.SetParent(closeGrip,false);part.AddComponent<MeshFilter>().sharedMesh=mesh;part.AddComponent<MeshRenderer>().sharedMaterial=material;
            }
            Form("Palm and wrist",new[]{new Vector3(.035f,.0f,-.065f),new Vector3(.038f,.0f,-.032f),new Vector3(.035f,.008f,.002f),new Vector3(.032f,-.035f,.005f),new Vector3(.03f,-.05f,.005f)},new[]{.025f,.034f,.034f,.026f,.008f},.70f);
            for(int n=0;n<3;n++){float y=.006f-n*.021f;float taper=1-n*.12f;Form("Wrapped finger "+n,new[]{new Vector3(.047f,y,.0f),new Vector3(.045f,y,.032f),new Vector3(.023f,y-.003f,.041f-n*.003f),new Vector3(-.006f+n*.003f,y-.011f,.035f),new Vector3(-.020f+n*.004f,y-.015f,.013f)},new[]{.011f*taper,.0115f*taper,.01f*taper,.008f*taper,.003f});}
            Form("Trigger index",new[]{new Vector3(.043f,.034f,.006f),new Vector3(.038f,.034f,.052f),new Vector3(.012f,.029f,.071f),new Vector3(-.003f,.025f,.054f)},new[]{.012f,.011f,.01f,.005f});
            Form("Thumb",new[]{new Vector3(.046f,.017f,-.025f),new Vector3(.038f,.040f,-.010f),new Vector3(.014f,.044f,.018f),new Vector3(-.009f,.033f,.026f)},new[]{.015f,.014f,.012f,.006f});
        }
        static void PrepareJinwoongHand(Animator actor)
        {
            if(jinwoongHandActor)return;
            var original=actor.GetBoneTransform(HumanBodyBones.RightUpperArm);
            jinwoongHandActor=FilmCharacter("Character_Male_Hoodie",Vector3.zero,Vector3.forward);
            jinwoongHandActor.gameObject.name="Teaser articulated right hand only";
            jinwoongDetailedHand=jinwoongHandActor.GetBoneTransform(HumanBodyBones.RightHand);
            foreach(var owner in new[]{actor,jinwoongHandActor})foreach(var skin in owner.GetComponentsInChildren<SkinnedMeshRenderer>()){
                var mesh=Object.Instantiate(skin.sharedMesh);var weights=mesh.boneWeights;
                var root=owner==actor?original:jinwoongDetailedHand;
                bool IsHand(int vertex){var bone=skin.bones[weights[vertex].boneIndex0];return bone&&(bone==root||bone.IsChildOf(root));}
                for(int sub=0;sub<mesh.subMeshCount;sub++){
                    var triangles=mesh.GetTriangles(sub);var kept=new List<int>();
                    for(int k=0;k<triangles.Length;k+=3){bool part=IsHand(triangles[k])||IsHand(triangles[k+1])||IsHand(triangles[k+2]);if(part==(owner==jinwoongHandActor))kept.AddRange(new[]{triangles[k],triangles[k+1],triangles[k+2]});}
                    mesh.SetTriangles(kept,sub);
                }
                mesh.RecalculateBounds();skin.sharedMesh=mesh;skin.updateWhenOffscreen=true;
            }
        }
        // PolygonCity uses Hand.R -> Finger.R, not individually articulated digits.
        // Keep this close-up pose isolated from other characters and gameplay.
        static void PoseJinwoongPistol(Animator actor,Transform gun,Vector3 eye,float raised)
        {
            PrepareJinwoongHand(actor);
            BuildCloseGrip(gun);
            foreach(var skin in jinwoongHandActor.GetComponentsInChildren<SkinnedMeshRenderer>())skin.enabled=false;
            var upper=actor.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var elbow=actor.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand=actor.GetBoneTransform(HumanBodyBones.RightHand);
            var right=actor.transform.right;var forward=actor.transform.forward;
            float reach=Vector3.Distance(upper.position,elbow.position)+Vector3.Distance(elbow.position,hand.position);
            var resting=upper.position+Vector3.down*(reach*.92f)+forward*.06f;
            var aimRotation=Quaternion.LookRotation(-camera.transform.forward,camera.transform.up)*Quaternion.Euler(0,0,-12);
            var geometry=HandgunGeometry.Get(gun);
            // Extend toward the fallen viewer only for the final close-up.
            float muzzleDistance=Vector3.Distance(upper.position,eye)<2f?.43f:.80f;
            var centeredGun=eye+camera.transform.forward*muzzleDistance-aimRotation*Vector3.Scale(geometry.Muzzle,gun.lossyScale);
            var wristOffset=new Vector3(.035f,.0f,-.065f);
            var aiming=centeredGun+aimRotation*Vector3.Scale(geometry.Grip+wristOffset,gun.lossyScale);
            var wrist=Vector3.Lerp(resting,aiming,raised)+right*(Mathf.Sin(raised*Mathf.PI)*.045f);
            FilmLeg(upper,elbow,hand,wrist,Vector3.down+right*.08f);
            if(!closeSleeveMesh){
                var sleeve=new GameObject("Fitted faceted suit sleeve");
                closeSleeveMesh=new Mesh();sleeve.AddComponent<MeshFilter>().sharedMesh=closeSleeveMesh;
                var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.color=new Color(.105f,.075f,.085f);mat.SetFloat("_Smoothness",0);
                sleeve.AddComponent<MeshRenderer>().sharedMaterial=mat;
            }
            // A continuous sleeve avoids exposed, partially weighted triangles at the elbow.
            var centers=new[]{upper.position,Vector3.Lerp(upper.position,elbow.position,.16f),elbow.position,Vector3.Lerp(elbow.position,hand.position,.82f),hand.position};
            var widths=new[]{.087f,.084f,.057f,.034f,.028f};
            var points=new List<Vector3>();var indices=new List<int>();
            Vector3 Ring(int ring,int side){
                var axis=(centers[Mathf.Min(ring+1,4)]-centers[Mathf.Max(ring-1,0)]).normalized;
                var cross=Vector3.Cross(axis,actor.transform.forward).normalized;var across=Vector3.Cross(axis,cross);
                float angle=side*Mathf.PI/4;
                return centers[ring]+(cross*Mathf.Cos(angle)+across*Mathf.Sin(angle))*widths[ring];
            }
            for(int r=0;r<4;r++)for(int n=0;n<8;n++){
                int k=points.Count;points.AddRange(new[]{Ring(r,n),Ring(r,n+1),Ring(r+1,n),Ring(r+1,n+1)});
                indices.AddRange(new[]{k,k+1,k+2,k+1,k+3,k+2});
            }
            closeSleeveMesh.Clear();closeSleeveMesh.SetVertices(points);closeSleeveMesh.SetTriangles(indices,0);closeSleeveMesh.RecalculateNormals();closeSleeveMesh.RecalculateBounds();
            var down=Quaternion.LookRotation(Vector3.down+forward*.15f,forward);
            var aim=aimRotation;
            gun.rotation=Quaternion.Slerp(down,aim,raised);
            gun.position=hand.position-gun.TransformVector(geometry.Grip+wristOffset);
        }
    }
}
#endif

