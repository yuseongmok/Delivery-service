using UnityEngine;
namespace DeliveryService.Mok {
 public sealed class ChickenNoiseHazard:MonoBehaviour {
  public PrisonChickenMission mission;public bool oil;
  float next;PrisonKeysMission keys;
  void OnTriggerEnter(Collider other){
   if(Time.time<next||!other.GetComponentInParent<PlayerCombat>())return;
   if(mission&&mission.CookingActive){next=Time.time+4;mission.MakeNoise(oil);return;}
   // 수면제 피자를 만드는 같은 주방에서도 같은 소음 규칙을 쓴다.
   if(!keys)keys=FindFirstObjectByType<PrisonKeysMission>();
   if(keys&&keys.CookingNoiseActive){next=Time.time+4;keys.MakeNoise(oil);}
  }
 }
}
