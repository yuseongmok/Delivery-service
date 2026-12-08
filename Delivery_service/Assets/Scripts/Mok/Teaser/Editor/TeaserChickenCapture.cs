#if UNITY_EDITOR
using UnityEngine;
using System.Linq;
using System.Reflection;
namespace DeliveryService.Mok.Editor
{
    public static partial class TeaserFilmCapture
    {
        static void RenderChickenTension(PrisonChickenMission mission)
        {
            camera=mission.camera;Activate(camera.transform);camera.enabled=true;
            var food=mission.cooking.cookedChicken;Activate(food.transform); mission.cooking.rawChicken.SetActive(false); var plated=food.transform.Find("Plated chicken visual"); if(plated) foreach(var r in food.GetComponentsInChildren<Renderer>(true))r.enabled=r.transform.IsChildOf(plated); foreach(var r in UnityEngine.Object.FindObjectsByType<Renderer>(UnityEngine.FindObjectsInactive.Include,UnityEngine.FindObjectsSortMode.None))if(r.name=="Mok Navigation Map")r.enabled=false;
            var reaction=mission.chefReaction;Activate(reaction.actor);
            var chefAnimator=reaction.actor.GetComponentInChildren<Animator>(true); chefAnimator.enabled=true; chefAnimator.cullingMode=AnimatorCullingMode.AlwaysAnimate; chefAnimator.Rebind();chefAnimator.Update(0); 
            var rest=reaction.head.localRotation;
            // A filming-only rest corner: show the sleeping actor beside, not behind, kitchen tables.
            var cot=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(x=>x.name=="주방장 휴게 간이침대");
            if(cot)
            {
                var corner=new GameObject("Teaser chef rest corner").transform;corner.position=cot.position;
                cot.SetParent(corner,true);reaction.actor.SetParent(corner,true);
                corner.rotation=Quaternion.Euler(0,65,0);corner.position+=new Vector3(-2,0,.7f);
                foreach(var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if(!r.transform.IsChildOf(corner)&&r.bounds.size.x<4&&r.bounds.size.z<4&&r.bounds.size.y<2.2f&&Vector3.Distance(r.bounds.center,corner.position+Vector3.up*.7f)<2.1f)r.enabled=false;
            }
            var sleeping=reaction.actor.position;
            var chest=chefAnimator.GetBoneTransform(HumanBodyBones.Chest);if(!chest)chest=chefAnimator.GetBoneTransform(HumanBodyBones.Spine);
            var chestRest=chest?chest.localRotation:Quaternion.identity;
            var foodRest=food.transform.position;
            var hands=UnityEngine.Object.Instantiate(UnityEngine.Object.FindFirstObjectByType<PrisonDuelPresentation>(FindObjectsInactive.Include).playerHands);
            hands.transform.SetParent(null,true);hands.gameObject.name="Teaser chicken carrying hands";hands.gameObject.SetActive(true);
            foreach(var r in hands.GetComponentsInChildren<Renderer>(true))r.enabled=true;
            var bones=hands.GetComponentsInChildren<Transform>();var rests=bones.Select(x=>x.localRotation).ToArray();
            camera.transform.SetPositionAndRotation(mission.cookView.position,mission.cookView.rotation);
            camera.transform.LookAt(foodRest+Vector3.up*.02f);camera.fieldOfView=62;
            camera.transform.position+=camera.transform.forward*.7f; var eye=camera.transform.position;var viewRotation=camera.transform.rotation;
            var chefFill=new GameObject("Teaser chef soft fill").AddComponent<Light>();chefFill.type=LightType.Point;chefFill.range=4;chefFill.intensity=.5f;chefFill.color=new Color(1,.88f,.70f);chefFill.transform.position=reaction.head.position+(eye-reaction.head.position).normalized*1.1f+Vector3.up*.7f;
            // Remove only intervening freestanding clutter from this unsaved filming set.
            var sight=new Ray(eye,(reaction.head.position-eye).normalized);
            float sightLength=Vector3.Distance(eye,reaction.head.position);
            foreach(var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if(!renderer.transform.IsChildOf(reaction.actor)&&renderer.bounds.size.y<2.2f&&renderer.bounds.size.x<4&&renderer.bounds.size.z<4&&renderer.bounds.IntersectRay(sight,out float distance)&&distance>.5f&&distance<sightLength-.12f)renderer.enabled=false;
            var side=camera.transform.right;
            var pan=UnityEngine.Object.Instantiate(mission.cooking.bowl.gameObject).transform;
            pan.name="Teaser clattering bowl";pan.SetParent(null,true);pan.gameObject.SetActive(true);
            var panRest=foodRest+side*.51f;pan.position=panRest;
            var panRotation=pan.rotation;
            var solve=typeof(PrisonTheftHands).GetMethod("Solve",BindingFlags.Static|BindingFlags.NonPublic);
            Open("chicken-cinematic");
            for(int i=0;i<90;i++)
            {
                float t=i/30f;
                // Lift the plate into the bowl, then freeze at the clatter.
                float carry=Ease(.15f,1.2f,t);
                food.transform.position=foodRest+side*(carry*.14f)+Vector3.up*(carry*.06f);
                float knock=Mathf.Sin(Mathf.Clamp01((t-1.15f)/.5f)*Mathf.PI)*Mathf.Exp(-Mathf.Max(0,t-1.15f)*2);
                pan.position=panRest+side*Ease(1.15f,1.38f,t)*.08f;
                pan.rotation=Quaternion.AngleAxis(knock*27,camera.transform.forward)*panRotation;
                // Keep the body and plate at the counter while only the head turns.
                {
                    camera.transform.SetPositionAndRotation(eye,viewRotation);camera.fieldOfView=62;
                    hands.gameObject.SetActive(true);
                    for(int b=0;b<bones.Length;b++)bones[b].localRotation=rests[b];
                    hands.transform.rotation=camera.transform.rotation;
                    hands.transform.position+=camera.transform.TransformPoint(new Vector3(.25f,-.30f,.15f))-hands.rightUpper.position;
                    var rightGoal=food.transform.position+side*.24f-camera.transform.forward*.17f-Vector3.up*.03f;
                    var leftGoal=food.transform.position-side*.24f-camera.transform.forward*.17f-Vector3.up*.03f;
                    solve.Invoke(null,new object[]{hands.rightUpper,hands.rightLower,hands.rightHand,rightGoal,Quaternion.LookRotation(camera.transform.forward,Vector3.up)*Quaternion.Euler(0,-90,0),camera.transform.position+side*.6f-Vector3.up*.4f});
                    solve.Invoke(null,new object[]{hands.leftUpper,hands.leftLower,hands.leftHand,leftGoal,Quaternion.LookRotation(camera.transform.forward,Vector3.up)*Quaternion.Euler(0,90,0),camera.transform.position-side*.6f-Vector3.up*.4f}); hands.rightHand.position=rightGoal;hands.leftHand.position=leftGoal;
                }
                var chefLook=Quaternion.LookRotation(reaction.head.position+Vector3.up*.12f-eye,Vector3.up);
                camera.transform.rotation=Quaternion.Slerp(viewRotation,chefLook,Ease(1.35f,2.05f,t));
                camera.fieldOfView=Mathf.Lerp(62,32,Ease(1.8f,2.4f,t));
                float stir=Ease(1.85f,2.25f,t)*(1-.25f*Ease(2.65f,2.95f,t));
                if(chest)chest.localRotation=chestRest*Quaternion.Euler(stir*24,0,-stir*7);
                reaction.head.localRotation=rest*Quaternion.Euler(0,stir*26,stir*-12);
                reaction.head.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(reaction.actor.forward,(eye-reaction.head.position).normalized),.60f*stir)*reaction.head.rotation;
                // Both arms rest on the torso rather than clipping through the cot.
                foreach(bool rightArm in new[]{false,true})
                {
                    var upper=chefAnimator.GetBoneTransform(rightArm?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);
                    var lower=chefAnimator.GetBoneTransform(rightArm?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);
                    var hand=chefAnimator.GetBoneTransform(rightArm?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                    float sign=rightArm?1:-1;
                    var contact=chest.position-reaction.actor.up*.16f+Vector3.up*(.14f+stir*.04f)+reaction.actor.right*(sign*.13f);
                    solve.Invoke(null,new object[]{upper,lower,hand,contact,hand.rotation,chest.position+reaction.actor.right*(sign*.55f)+Vector3.up*.12f});
                }
                reaction.actor.position=sleeping;
                Frame("chicken");
            }
            Close();hands.gameObject.SetActive(false);pan.gameObject.SetActive(false);food.transform.position=foodRest;food.SetActive(false);reaction.head.localRotation=rest;reaction.actor.position=sleeping;if(chest)chest.localRotation=chestRest;
        }
    }
}
#endif






