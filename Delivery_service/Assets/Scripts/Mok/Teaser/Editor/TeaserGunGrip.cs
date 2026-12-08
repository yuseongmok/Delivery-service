#if UNITY_EDITOR
using System.Linq;
using UnityEngine;
namespace DeliveryService.Mok.Editor
{
    public static partial class TeaserFilmCapture
    {
        static void FitTeaserGrip(Transform hand,Transform gun)
        {
            var aim=gun.rotation;
            hand.rotation=aim*Quaternion.Euler(0,0,90)*Quaternion.Euler(0,-90,0);
            var geometry=HandgunGeometry.Get(gun);
            gun.position=hand.position+aim*new Vector3(.025f,-.06f,.085f)-gun.TransformVector(geometry.Grip);
            var all=hand.GetComponentsInChildren<Transform>();
            foreach(var prefix in new[]{"Finger_","IndexFinger_","Thumb_"})
            {
                var chain=all.Where(x=>x.name.StartsWith(prefix)).OrderBy(x=>x.name).ToArray();
                bool thumb=prefix=="Thumb_";
                for(int j=0;j<chain.Length;j++)
                {
                    // Bend each phalanx around the grip, never converge every joint on one point.
                    float curl=thumb?(j==0?10:45):prefix=="IndexFinger_"?(j==0?18:j==1?70:40):(j==0?45:j==1?85:55);
                    chain[j].localRotation=Quaternion.Euler(thumb&&j==0?45:0,thumb&&j==0?-35:0,j==chain.Length-1?0:-curl);
                }
            }
        }

        static Quaternion BarHandRotation(Transform hand,Transform view)
        {
            var first=hand.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name.StartsWith("Finger_")&&x.name.Contains("01"));
            bool reverse=first&&first.localPosition.x<0;
            return Quaternion.LookRotation(view.right,view.forward)*Quaternion.Euler(0,0,reverse?180:0);
        }

        static void CurlBarFingers(PrisonTheftHands rig,Transform hand,float loosen)
        {
            for(int i=0;i<rig.fingers.Length;i++)
            {
                var bone=rig.fingers[i];if(!bone||!bone.IsChildOf(hand))continue;
                float curl=bone.name.Contains("Thumb")?35:bone.name.Contains("01")?55:bone.name.Contains("02")?70:35;
                bone.localRotation=rig.fingerRest[i]*Quaternion.Euler(0,0,-curl*(1-loosen));
            }
        }
    }
}
#endif
