#if UNITY_EDITOR
using System;using System.IO;using System.Linq;using System.Collections.Generic;using UnityEngine;using UnityEditor;
using DeliveryService.Mok;
namespace DeliveryService.Yun.Editor {
// 원래 애니메이터와 게임플레이 참조는 유지하고 연출용 손가락 본을 보존한다.
public static class ChapterThreeFarewellRig {
const string Art="Assets/Scripts/Yun/Art/Farewell";
static string report;
 public static void Skin(Transform root,string path,string key,bool keepBag=false,bool poseMatch=false,bool articulatedHands=false){
  var target=root.GetComponentInChildren<Animator>(true);if(!target||!target.isHuman)throw new Exception("Missing humanoid "+root.name);
  var allSkins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);var dest=allSkins.FirstOrDefault(r=>r.name==Path.GetFileNameWithoutExtension(path))??allSkins.First(r=>r.enabled&&r.gameObject.activeInHierarchy&&r.sharedMesh&&r.sharedMesh.boneWeights.Length>0);foreach(var old in allSkins)if(old!=dest)old.enabled=false;
  var source=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));try{
   var a=source.GetComponentInChildren<Animator>();var renderer=source.GetComponentInChildren<SkinnedMeshRenderer>();if(!a||!a.isHuman||!renderer)throw new Exception("Missing source rig "+path);
   if(poseMatch){a.runtimeAnimatorController=target.runtimeAnimatorController;a.enabled=true;target.enabled=true;target.Rebind();target.Update(0);a.Rebind();a.Play("Idle",0,0);a.Update(.1f);var idle=target.runtimeAnimatorController.animationClips.First(c=>c.name.ToLowerInvariant().Contains("idle"));AnimationMode.StartAnimationMode();AnimationMode.BeginSampling();AnimationMode.SampleAnimationClip(source,idle,0);AnimationMode.EndSampling();}

   source.transform.SetPositionAndRotation(root.position,root.rotation);var fit=dest.bounds;if(root.GetComponent<PlayerAvatar>())foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())fit.Encapsulate(r.bounds);float scale=fit.size.y/renderer.bounds.size.y;if(poseMatch){float th=target.GetBoneTransform(HumanBodyBones.Head).position.y-target.GetBoneTransform(HumanBodyBones.LeftFoot).position.y;float sh=a.GetBoneTransform(HumanBodyBones.Head).position.y-a.GetBoneTransform(HumanBodyBones.LeftFoot).position.y;scale=th/sh;}source.transform.localScale*=scale;source.transform.position+=Vector3.up*(poseMatch?target.GetBoneTransform(HumanBodyBones.LeftFoot).position.y-a.GetBoneTransform(HumanBodyBones.LeftFoot).position.y:fit.min.y-renderer.bounds.min.y);
   var map=new Dictionary<Transform,Transform>();for(int i=0;i<(int)HumanBodyBones.LastBone;i++){var from=a.GetBoneTransform((HumanBodyBones)i);var to=target.GetBoneTransform((HumanBodyBones)i);if(from&&to)map[from]=to;}map[a.transform]=target.transform;
   if(articulatedHands){
    var grip=target.GetComponent<SyntyGripFingers>()??target.gameObject.AddComponent<SyntyGripFingers>();
    var joints=new List<Transform>();var rests=new List<Quaternion>();var kinds=new List<int>();
    // 기존 리그에 없는 손가락 본을 보존해서 손 전체가 판처럼 움직이지 않게 한다.
    for(int i=(int)HumanBodyBones.RightThumbProximal;i<=(int)HumanBodyBones.RightLittleDistal;i++){
     var bone=a.GetBoneTransform((HumanBodyBones)i);if(!bone)continue;
     var parent=map.TryGetValue(bone.parent,out var found)?found:target.GetBoneTransform(HumanBodyBones.RightHand);
     var proxy=parent.Find("Grip "+bone.name);if(!proxy){proxy=new GameObject("Grip "+bone.name).transform;proxy.SetParent(parent,false);}
     proxy.SetPositionAndRotation(bone.position,bone.rotation);
     map[bone]=proxy;joints.Add(proxy);rests.Add(proxy.localRotation);kinds.Add((i-(int)HumanBodyBones.RightThumbProximal)/3);
    }
    grip.joints=joints.ToArray();grip.rests=rests.ToArray();grip.kinds=kinds.ToArray();EditorUtility.SetDirty(grip);
   }
   Transform Match(Transform bone){for(var t=bone;t;t=t.parent)if(map.TryGetValue(t,out var match))return match;return target.transform;}
   var mesh=UnityEngine.Object.Instantiate(renderer.sharedMesh);mesh.name="Synty "+key;if(poseMatch){var original=renderer.sharedMesh;var vertices=original.vertices;var normals=original.normals;var weights=original.boneWeights;var matrices=renderer.bones.Select((b,i)=>dest.transform.worldToLocalMatrix*b.localToWorldMatrix*original.bindposes[i]).ToArray();for(int i=0;i<vertices.Length;i++){var w=weights[i];var v=vertices[i];var n=normals[i];vertices[i]=matrices[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0+matrices[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1+matrices[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2+matrices[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;normals[i]=(matrices[w.boneIndex0].MultiplyVector(n)*w.weight0+matrices[w.boneIndex1].MultiplyVector(n)*w.weight1+matrices[w.boneIndex2].MultiplyVector(n)*w.weight2+matrices[w.boneIndex3].MultiplyVector(n)*w.weight3).normalized;}mesh.vertices=vertices;mesh.normals=normals;}

   var conversion=poseMatch?Matrix4x4.identity:dest.transform.worldToLocalMatrix*renderer.transform.localToWorldMatrix;mesh.vertices=mesh.vertices.Select(v=>conversion.MultiplyPoint3x4(v)).ToArray();var normalMatrix=conversion.inverse.transpose;mesh.normals=mesh.normals.Select(n=>normalMatrix.MultiplyVector(n).normalized).ToArray();mesh.tangents=mesh.tangents.Select(t=>{var v=conversion.MultiplyVector(new Vector3(t.x,t.y,t.z)).normalized;return new Vector4(v.x,v.y,v.z,t.w);}).ToArray();
   var bones=renderer.bones.Select(Match).ToArray();mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*dest.transform.localToWorldMatrix).ToArray();mesh.RecalculateBounds();if(poseMatch)File.AppendAllText("Logs/Skin-final-debug.txt",key+" bounds "+mesh.bounds+" animatorUpper "+a.GetBoneTransform(HumanBodyBones.LeftUpperArm).position+" rendererUpper "+string.Join(";",renderer.bones.Where(b=>b.name.Contains("Shoulder")||b.name.Contains("Elbow")).Select(b=>b.name+":"+b.position))+"\n");var asset=Art+"/"+key+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(asset);if(saved){EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);mesh=saved;EditorUtility.SetDirty(mesh);}else AssetDatabase.CreateAsset(mesh,asset);
   dest.sharedMesh=mesh;dest.bones=bones;dest.rootBone=target.GetBoneTransform(HumanBodyBones.Hips);dest.sharedMaterials=renderer.sharedMaterials;dest.localBounds=mesh.bounds;dest.enabled=true;dest.updateWhenOffscreen=true;EditorUtility.SetDirty(dest);
   foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){string n=r.name;if(n.StartsWith("Mingi ")||n.StartsWith("Broker ")||n.StartsWith("Gang ")||n.StartsWith("Mechanic ")||n=="Catering staff badge"||(!keepBag&&(n.StartsWith("Bag ")||n.StartsWith("Stored cash")||n=="Front strap"||n=="Shoulder strap"||n=="Carry handle"||n=="Zipper seam"||n=="Cash in hand")))r.enabled=false;}
   report+="CHARACTER "+root.name+" <- "+path+"; bones="+bones.Length+"\n";
  }finally{if(poseMatch&&AnimationMode.InAnimationMode())AnimationMode.StopAnimationMode();UnityEngine.Object.DestroyImmediate(source);}
 }

 public static (SkinnedMeshRenderer skin,Mesh masked,GameObject hand) FittedHand(AftermathActor actor,GameObject gun,string key){
  var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.enabled&&r.gameObject.activeInHierarchy&&r.sharedMesh&&r.sharedMesh.boneWeights.Length>0);
  var handBone=actor.animator.GetBoneTransform(HumanBodyBones.RightHand);
  var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh);var weights=mesh.boneWeights;
  bool Hand(int v){var w=weights[v];float total=0;var ids=new[]{w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};var values=new[]{w.weight0,w.weight1,w.weight2,w.weight3};for(int i=0;i<4;i++)if(skin.bones[ids[i]].IsChildOf(handBone))total+=values[i];return total>.45f;}
  for(int s=0;s<mesh.subMeshCount;s++){var tris=mesh.GetTriangles(s);var kept=new List<int>();for(int i=0;i<tris.Length;i+=3)if(!Hand(tris[i])&&!Hand(tris[i+1])&&!Hand(tris[i+2]))kept.AddRange(new[]{tris[i],tris[i+1],tris[i+2]});mesh.SetTriangles(kept,s);}
  Mesh Save(Mesh value,string suffix){var path=Art+"/"+key+suffix+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(saved){EditorUtility.CopySerialized(value,saved);UnityEngine.Object.DestroyImmediate(value);return saved;}AssetDatabase.CreateAsset(value,path);return value;}
  mesh=Save(mesh,"_NoHand");
  var root=new GameObject(key+" · 권총 손잡이를 감싼 손");root.transform.SetParent(gun.transform,false);root.transform.localPosition=HandgunGeometry.Get(gun.transform).Grip;
  var vertices=new List<Vector3>();var triangles=new List<int>();
  void Form(Vector3[] path,float[] radii,float depth=1){int offset=vertices.Count;const int sides=8;for(int n=0;n<path.Length;n++){var axis=(path[Math.Min(n+1,path.Length-1)]-path[Math.Max(n-1,0)]).normalized;var across=Vector3.Cross(axis,Vector3.forward).normalized;if(across.sqrMagnitude<.1f)across=Vector3.right;var other=Vector3.Cross(axis,across);for(int j=0;j<sides;j++){float a=j*Mathf.PI*2/sides;vertices.Add(path[n]+radii[n]*(across*Mathf.Cos(a)+other*Mathf.Sin(a)*depth));}if(n>0)for(int j=0;j<sides;j++){int a=offset+(n-1)*sides+j,b=offset+(n-1)*sides+(j+1)%sides,c=offset+n*sides+j,d=offset+n*sides+(j+1)%sides;triangles.AddRange(new[]{a,b,c,b,d,c});}}}
  Form(new[]{new Vector3(.005f,-.05f,-.052f),new Vector3(.008f,-.024f,-.036f),new Vector3(.01f,.006f,-.029f),new Vector3(.009f,.025f,-.023f)},new[]{.025f,.038f,.039f,.028f},.64f);
  for(int n=0;n<3;n++){float y=.006f-n*.021f;float taper=1-n*.12f;Form(new[]{new Vector3(.047f,y,0),new Vector3(.045f,y,.032f),new Vector3(.023f,y-.003f,.041f-n*.003f),new Vector3(-.006f+n*.003f,y-.011f,.035f),new Vector3(-.020f+n*.004f,y-.015f,.013f)},new[]{.011f*taper,.0115f*taper,.01f*taper,.008f*taper,.003f});}
  Form(new[]{new Vector3(.035f,.028f,-.006f),new Vector3(.033f,.026f,.039f),new Vector3(.012f,.020f,.052f),new Vector3(-.003f,.018f,.035f)},new[]{.011f,.01f,.009f,.004f});
  Form(new[]{new Vector3(-.025f,-.012f,-.032f),new Vector3(-.032f,.014f,-.013f),new Vector3(-.024f,.026f,.013f),new Vector3(-.009f,.023f,.023f)},new[]{.015f,.014f,.012f,.006f});
  var gripMesh=new Mesh();gripMesh.SetVertices(vertices);gripMesh.SetTriangles(triangles,0);gripMesh.RecalculateNormals();gripMesh.RecalculateBounds();root.AddComponent<MeshFilter>().sharedMesh=Save(gripMesh,"_Grip");
  string materialPath=Art+"/GripSkin.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(materialPath);if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.color=new Color(.68f,.52f,.4f);mat.SetFloat("_Smoothness",0);AssetDatabase.CreateAsset(mat,materialPath);}root.AddComponent<MeshRenderer>().sharedMaterial=mat;root.SetActive(false);
    mat.color=new Color(.80f,.68f,.54f);EditorUtility.SetDirty(mat);
  var wrist=new GameObject("Wrist join");wrist.transform.SetParent(root.transform,false);var wv=new List<Vector3>();var wt=new List<int>();for(int i=0;i<8;i++){float a=i*Mathf.PI/4;wv.Add(new Vector3(Mathf.Cos(a)*.032f,0,Mathf.Sin(a)*.032f));wv.Add(new Vector3(Mathf.Cos(a)*.028f,1,Mathf.Sin(a)*.028f));}for(int i=0;i<8;i++){int n=(i+1)%8;wt.AddRange(new[]{i*2,n*2,i*2+1,n*2,n*2+1,i*2+1});}var wm=new Mesh();wm.SetVertices(wv);wm.SetTriangles(wt,0);wm.RecalculateNormals();wrist.AddComponent<MeshFilter>().sharedMesh=Save(wm,"_Wrist");wrist.AddComponent<MeshRenderer>().sharedMaterial=mat;
  return(skin,mesh,root);
 }}}
#endif
