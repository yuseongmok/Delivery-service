using System.Linq;
using UnityEngine;
using DeliveryService.Mok;
namespace DeliveryService.Yun {
// Bind the actual PolygonCity finger axes rather than treating this rig as a one-bone Synty hand.
[DefaultExecutionOrder(2900)]
public sealed class DoorGunnerGrip : MonoBehaviour {
 public AftermathActor actor;
 public Transform gun;
 Transform[] hands;Quaternion[] basis;
 void Awake(){if(!actor||!actor.animator)return;hands=new[]{actor.animator.GetBoneTransform(HumanBodyBones.LeftHand),actor.animator.GetBoneTransform(HumanBodyBones.RightHand)};basis=new Quaternion[2];for(int i=0;i<2;i++){var hand=hands[i];var finger=hand.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name.StartsWith("Finger_01"))??hand.GetChild(0);Vector3 forward=hand.InverseTransformDirection(finger.position-hand.position).normalized;Vector3 up=hand.InverseTransformDirection(actor.transform.up);basis[i]=Quaternion.Inverse(Quaternion.LookRotation(forward,up));}}
 void LateUpdate(){if(hands==null||!gun)return;for(int i=0;i<2;i++){var hand=hands[i];hand.rotation=Quaternion.AngleAxis(i==0?-90:90,gun.forward)*Quaternion.LookRotation(gun.forward,gun.up)*basis[i];foreach(var finger in hand.GetComponentsInChildren<Transform>()){if(finger==hand)continue;if(finger.name.StartsWith("Thumb_"))finger.localRotation=Quaternion.Euler(0,0,-25);if(finger.name.Contains("Finger")&&!finger.name.Contains("04"))finger.localRotation=Quaternion.Euler(0,0,finger.name.Contains("01")?-35:-65);}}}
}
}
