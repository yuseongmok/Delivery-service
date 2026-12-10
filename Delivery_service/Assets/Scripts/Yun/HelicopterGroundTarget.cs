using System.Collections;
using UnityEngine;
using DeliveryService.Mok;
namespace DeliveryService.Yun {
public sealed class HelicopterGroundTarget : MonoBehaviour {
 public float health=130;public bool fuel,person,structure;public bool required=true;
 public bool Destroyed{get;private set;}
 public ParticleSystem smoke,fire;public Transform muzzle;float nextShot;

 void Update(){if(!person||Destroyed)return;var p=PlayerHelicopterController.Current;if(!p||!p.GroundSweepActive||p.ControlsLocked)return;var aim=p.transform.position-transform.position;transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(new Vector3(aim.x,0,aim.z)),Time.deltaTime*3);if(muzzle)muzzle.parent.rotation=Quaternion.LookRotation(p.transform.position-muzzle.parent.position);if(Time.time<nextShot)return;nextShot=Time.time+Random.Range(2.2f,4.2f);StartCoroutine(FireBurst(p));}
 IEnumerator FireBurst(PlayerHelicopterController p){for(int i=0;i<3;i++){if(Destroyed||!p||!p.GroundSweepActive)yield break;Vector3 pos=muzzle?muzzle.position:transform.position+Vector3.up*1.4f;Vector3 dir=(p.transform.position+Random.insideUnitSphere*8-pos).normalized;var bullet=HelicopterCombatProjectile.SpawnFallback(pos,dir,false,false,1,100);bullet.transform.localScale=new Vector3(.12f,.12f,5);if(muzzle)HelicopterBattleEffects.Muzzle(muzzle);HelicopterCombatProjectile.SpawnMuzzleFlash(pos,Quaternion.LookRotation(dir),new Color(1,.65f,.2f),.7f);var light=new GameObject("Ground rifle flash",typeof(Light));light.transform.position=pos;var l=light.GetComponent<Light>();l.color=new Color(1,.6f,.18f);l.range=5;l.intensity=4;Destroy(light,.07f);yield return new WaitForSeconds(.14f);}}
 public void Hit(float damage,Vector3 point){if(Destroyed)return;health-=damage;HelicopterCombatProjectile.SpawnHitSpark(point,person?.35f:1.3f);PlayerHelicopterController.Current?.NotifyHitConfirmed(false);if(health<=0)StartCoroutine(Explode());}
 IEnumerator Explode(){Destroyed=true;
 if(person){var actor=GetComponent<AftermathActor>();if(actor)actor.enabled=false;var rag=GetComponent<PrologueRagdoll>();if(rag)rag.Knock(-transform.forward*3+Vector3.up,true);else{var a=GetComponentInChildren<Animator>();if(a)a.enabled=false;float age=0;var start=transform.rotation;while(age<.6f){age+=Time.deltaTime;transform.rotation=Quaternion.Slerp(start,start*Quaternion.Euler(-85,0,12),age/.6f);yield return null;}}yield break;}
 Audio.GameplayAudio.HelicopterBlast(transform.position,true);
 HelicopterCombatProjectile.SpawnExplosionVfx(transform.position+Vector3.up, fuel?3:4,playAudio:false);
 foreach(var r in GetComponentsInChildren<MeshRenderer>()){var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);block.SetColor("_BaseColor",new Color(.08f,.07f,.06f));block.SetColor("_Color",new Color(.08f,.07f,.06f));r.SetPropertyBlock(block);}
 if(fire)fire.Play();if(smoke)smoke.Play();
 for(int i=0;i<(structure?14:7);i++){var part=GameObject.CreatePrimitive(PrimitiveType.Cube);part.name="M2 impact debris";part.transform.position=transform.position+Vector3.up*1.2f;part.transform.localScale=new Vector3(.2f,.15f,.4f)*(structure?3:1);var original=GetComponentInChildren<MeshRenderer>();if(original)part.GetComponent<Renderer>().sharedMaterial=original.sharedMaterial;var body=part.AddComponent<Rigidbody>();body.mass=.5f;body.AddForce((Random.insideUnitSphere+Vector3.up*1.7f)*5,ForceMode.VelocityChange);body.AddTorque(Random.insideUnitSphere*8,ForceMode.VelocityChange);Destroy(part,4);}
 yield return new WaitForSeconds(.28f);
 foreach(var other in FindObjectsByType<HelicopterGroundTarget>(FindObjectsSortMode.None))if(other!=this&&!other.Destroyed&&Vector3.Distance(other.transform.position,transform.position)<(structure?15:9))other.Hit(fuel?420:195,other.transform.position+Vector3.up);
 if(structure){var start=transform.position;var rotation=transform.rotation;float t=0;while(t<2){t+=Time.deltaTime;transform.position=start+Vector3.down*(t*.8f);transform.rotation=rotation*Quaternion.Euler(t*7,0,t*3);yield return null;}}
 }
}
}
