using UnityEngine;using UnityEngine.UI;using UnityEngine.EventSystems;
namespace DeliveryService.Mok {
// 메뉴 선택에는 작은 이동과 설정된 효과음 볼륨만 적용한다.
// 마우스를 올린 버튼이 곧 선택된 버튼이 되게 해서, 전에 클릭했던 버튼이 강조된 채 남지 않게 한다.
public sealed class LobbyMenuFeedback:MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,ISelectHandler,IDeselectHandler {
 public LobbyController director; bool focused; AudioSource source;static AudioClip tone;Selectable selectable;
 void Awake(){selectable=GetComponent<Selectable>();source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=0;if(!tone){int count=2646;var data=new float[count];for(int i=0;i<count;i++){float t=i/44100f;data[i]=Mathf.Sin(t*900*6.28318f)*Mathf.Sin(Mathf.PI*i/count)*.09f;}tone=AudioClip.Create("메뉴 선택",count,1,44100,false);tone.SetData(data,0);}}
 void Update(){transform.localScale=Vector3.Lerp(transform.localScale,Vector3.one*(focused?1.025f:1),Time.unscaledDeltaTime*16);}
 void Focus(bool value){if(value&&!focused&&director&&!director.IsLoading)source.PlayOneShot(tone,director.audioSettings.SfxVolume);focused=value;}
 public void OnPointerEnter(PointerEventData e){
  // 다른 버튼에 남아 있던 선택(클릭·키보드·뒤로가기로 생긴 것)을 이 버튼으로 옮긴다.
  var events=EventSystem.current;
  if(events&&(!selectable||selectable.IsInteractable())&&events.currentSelectedGameObject!=gameObject)events.SetSelectedGameObject(gameObject);
  Focus(true);
 }
 public void OnPointerExit(PointerEventData e){
  // 마우스가 떠나면 선택도 풀어 마우스가 올라간 버튼만 강조되게 한다. 키보드로 고른 선택은 방향키를 누르면 다시 생긴다.
  var events=EventSystem.current;
  if(events&&events.currentSelectedGameObject==gameObject)events.SetSelectedGameObject(null);
  Focus(false);
 }
 public void OnSelect(BaseEventData e){Focus(true);}public void OnDeselect(BaseEventData e){Focus(false);}
 void OnDisable(){focused=false;transform.localScale=Vector3.one;}
}
}
