using System.Collections;
using System.Collections.Generic;
using DeliveryService.Yun.Audio;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace DeliveryService.Yun
{
    // 기존 시네마틱 관리자의 연장. 4챕터 미션 상태나 팀원 코드는 변경하지 않는다.
    public sealed partial class ChapterThreeSiege
    {
        [Header("4챕터 연결 · 실장의 은신처 (씬에 저장된 세트)")]
        public GameObject safehouseRoot;
        public Transform safehouseSinkView, safehouseSeatView, safehouseManagerView;
        public Transform safehousePhoneRig, safehouseReplyHand, safehouseFolder;
        public Transform safehouseHandsAnchor;
        public Transform safehouseMirrorView, safehousePhoneTable;
        public Camera safehouseMirrorCamera;
        public Transform safehouseDrop;
        [TextArea] public string safehouseDeathReply = "플레이어: ……죽었어… 박진웅에게…";
        [TextArea] public string safehouseCondolence = "실장: …유감이야.";
        SoundHandle safehouseMusic=SoundHandle.Invalid,safehouseRoom=SoundHandle.Invalid,safehouseDripSound=SoundHandle.Invalid;
        readonly Dictionary<AudioSource,bool> safehouseMuted=new Dictionary<AudioSource,bool>();
        float safehouseNextAudioScan;int safehouseLastDrop=-1;bool safehouseAudioEnding;
        void IsolateSafehouseAudio(){
            foreach(var source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                if(source.GetComponentInParent<DeliveryService.Yun.Audio.AudioManager>())continue;
                if(!safehouseMuted.ContainsKey(source))safehouseMuted.Add(source,source.mute);source.mute=true;
            }
        }
        void EndSafehouseAudio(){if(!ChapterFourArrivalPending){departureCity.Stop();departureCity=SoundHandle.Invalid;}safehouseMusic.Stop();safehouseRoom.Stop();safehouseDripSound.Stop();foreach(var pair in safehouseMuted)if(pair.Key)pair.Key.mute=pair.Value;safehouseMuted.Clear();}
        bool safehousePhonePlaced;
        int safehouseCameraMask;
        bool safehouseMaskCaptured;
        public GameObject safehouseWashHands, safehouseWater;
        public AftermathActor safehouseManager;
        public Transform safehouseManagerContact;
        public Text safehouseMessageText, safehouseTitle;
        [TextArea(3, 6)] public string mingiLastMessage = "주문 하나 더 왔어. 이것만 배달하고 퇴근하자.\n\n아, 그리고 너가 먹을 피자 두 조각 따로 빼놨어.";
        [TextArea] public string safehouseTimeCard = "그날 밤\n실장의 은신처";
        [TextArea] public string safehouseComfort = "실장: 여긴 당분간 안전해. 일단 좀 쉬어.";
        [TextArea] public string safehouseQuestion = "실장: ……민기는?";
        [TextArea] public string[] safehousePlan = {
            "실장: 박진웅 쪽을 알아봤어. 야마자키파와 회담이 잡혀 있더군.",
            "실장: 장소는 여기야. 하지만 지금 움직이는 건 위험해.",
            "플레이어: 상관없어."
        };
        [TextArea] public string safehouseChapterCard = "CHAPTER 4\n복수";
        [Min(4)] public float safehouseMessageSeconds = 9;
        [Min(2)] public float safehouseDialogueSeconds = 4;
        public bool SafehouseRunning { get; private set; }
        public bool SafehouseFinished { get; private set; }
        public float SafehouseStartedAt { get; private set; }
        Vector3 safehousePhoneRest, safehouseReplyRest, safehouseFolderRest;
        bool safehouseRestCaptured;

        IEnumerator SafehouseBridge()
        {
            SafehouseFinished=false;
            if(!safehouseRoot || FarewellSkip()){SafehouseFinished=true;yield break;}
            SafehouseRunning=true;SafehouseStartedAt=Time.time;
            StopFarewellAudio();IsolateSafehouseAudio();safehouseLastDrop=-1;safehouseAudioEnding=false;
            safehouseMusic=GameplayAudio.SafehouseSound(SoundId.SafehouseMusic);safehouseMusic.SetVolume(0);
            safehouseRoom=GameplayAudio.SafehouseSound(SoundId.SafehouseRoom);safehouseRoom.SetVolume(0);
            // Disable the previous point-of-view rig before moving to the interior.
            farewellSupportView=false;farewellMingiView=false;farewellWoundedView=false;farewellTurningView=false;
            farewellEnemiesFiring=false;farewellMingiAiming=false;
            farewellExhaustionVolume.weight=0;
            if(farewellMingiHand)farewellMingiHand.SetActive(false);
            if(mingiPistol)mingiPistol.SetActive(false);
            if(farewellPlayerSkin)farewellPlayerSkin.enabled=false;
            if(farewellSupportHand)farewellSupportHand.SetActive(false);
            safehouseRoot.SetActive(true);
            RenderSettings.fog=false;
            dialogueSpeaker=null;
            safehouseMessageText.text=mingiLastMessage;
            if(!safehouseRestCaptured){safehousePhoneRest=safehousePhoneRig.localPosition;safehouseReplyRest=safehouseReplyHand.localPosition;safehouseFolderRest=safehouseFolder.localPosition;safehouseRestCaptured=true;}
            safehouseFolder.localPosition=safehouseFolderRest;safehouseManager.reach=0;
            safehousePhoneRig.gameObject.SetActive(false);
            safehouseWashHands.SetActive(false);safehouseWater.SetActive(false);
            safehousePhonePlaced=false;safehousePhoneRig.localRotation=Quaternion.identity;
            safehouseManager.lookTarget=farewellMovingShot;safehouseManager.lookWeight=.8f;
            SetSafehouseView(safehouseSinkView);
            conversationCamera.fieldOfView=52;
            safehouseTitle.gameObject.SetActive(false);
            safehouseCameraMask=conversationCamera.cullingMask;safehouseMaskCaptured=true;conversationCamera.cullingMask&=~(1<<29);safehouseMirrorCamera.enabled=true;
            yield return SafehouseFade(false,1.7f);
            yield return FarewellBeat(2.2f);
            yield return MoveFarewellView(farewellMovingShot.position,safehouseMirrorView.position,safehouseMirrorView.rotation,2.5f,false);
            yield return FarewellBeat(3.2f);
            yield return SafehouseFade(true,1.1f);
            safehouseMirrorCamera.enabled=false;
            SetSafehouseView(safehouseManagerView);
            yield return SafehouseFade(false,1.1f);
            yield return SafehouseLine(safehouseComfort,safehouseDialogueSeconds);
            yield return MoveFarewellView(farewellMovingShot.position,safehouseSeatView.position,safehouseSeatView.rotation,1.1f,false);
            safehousePhoneRig.gameObject.SetActive(true);
            for(float t=0;t<1.3f&&!FarewellSkip();t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/1.3f);safehousePhoneRig.localPosition=safehousePhoneRest+Vector3.down*.4f*(1-f);yield return null;}
            safehousePhoneRig.localPosition=safehousePhoneRest;
            yield return FarewellBeat(safehouseMessageSeconds);
            yield return SafehouseLine(safehouseQuestion,3);
            var phoneFrom=safehousePhoneRig.position;var phoneRotation=safehousePhoneRig.rotation;
            for(float t=0;t<1.8f&&!FarewellSkip();t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/1.8f);safehousePhoneRig.SetPositionAndRotation(Vector3.Lerp(phoneFrom,safehousePhoneTable.position,f)+Vector3.up*Mathf.Sin(f*Mathf.PI)*.04f,Quaternion.Slerp(phoneRotation,safehousePhoneTable.rotation,f));yield return null;}
            safehousePhonePlaced=true;safehousePhoneRig.SetPositionAndRotation(safehousePhoneTable.position,safehousePhoneTable.rotation);
            yield return MoveFarewellView(farewellMovingShot.position,safehouseManagerView.position,safehouseManagerView.rotation,1.5f,false);
            yield return SafehouseLine(safehouseDeathReply,4.5f);
            yield return FarewellBeat(1.2f);
            yield return SafehouseLine(safehouseCondolence,3);
            if(safehousePlan.Length>0)yield return SafehouseLine(safehousePlan[0],safehouseDialogueSeconds);
            subtitle.text=safehousePlan.Length>1?safehousePlan[1]:"";
            // A reachable tabletop slide, with hand contact maintained until it stops.
            var from=safehouseFolder.localPosition;var to=from+Vector3.back*.34f;
            safehouseManager.rightContact=safehouseManagerContact;safehouseManager.forwardLean=0;
            for(float t=0;t<.7f&&!FarewellSkip();t+=Time.deltaTime){safehouseManager.reach=Mathf.SmoothStep(0,1,t/.7f);safehouseManager.forwardLean=16*safehouseManager.reach;yield return null;}safehouseManager.reach=1;
            for(float t=0;t<1.5f&&!FarewellSkip();t+=Time.deltaTime){safehouseFolder.localPosition=Vector3.Lerp(from,to,Mathf.SmoothStep(0,1,t/1.5f));yield return null;}
            safehouseFolder.localPosition=to;
            yield return FarewellBeat(.35f);
            for(float t=0;t<.7f&&!FarewellSkip();t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/.7f);safehouseManager.reach=1-f;safehouseManager.forwardLean=16*(1-f);yield return null;}safehouseManager.reach=0;safehouseManager.forwardLean=0;
            subtitle.text="";
            for(int i=2;i<safehousePlan.Length;i++)yield return SafehouseLine(safehousePlan[i],safehouseDialogueSeconds);
            yield return SafehouseDeparture();
            safehouseAudioEnding=true;
            yield return SafehouseFade(true,1.5f);
            CloseDepartureDoor();
            safehouseMusic.Stop();safehouseRoom.Stop();safehouseDripSound.Stop();
            safehouseTitle.text=safehouseChapterCard;safehouseTitle.gameObject.SetActive(false);
            yield return FarewellBeat(.7f);
            safehouseTitle.gameObject.SetActive(false);
            subtitle.text="";safehouseRoot.SetActive(false);SafehouseRunning=false;EndSafehouseAudio();SafehouseFinished=true;
        }
#if UNITY_EDITOR
        public void PreviewSafehouseOnly(){PreviewFarewell();StopAllCoroutines();FarewellRunning=false;FarewellFinished=false;stagingFadeOriginal=previous.chapter.blackout.color;stagingFade=true;StoryCutscene.Enter(this);previous.chapter.blackout.color=Color.black;StartCoroutine(ReviewSafehouse());}
        IEnumerator ReviewSafehouse(){yield return SafehouseBridge();FarewellFinished=true;}
#endif
        void SetSafehouseView(Transform view){farewellMovingShot.SetPositionAndRotation(view.position,view.rotation);alleyActiveShot=farewellMovingShot;Shot(farewellMovingShot);}
        IEnumerator SafehouseFade(bool black,float seconds)
        {
            var fade=previous.chapter.blackout;
            for(float t=0;t<seconds&&!FarewellSkip();t+=Time.deltaTime){float f=Mathf.SmoothStep(0,1,t/seconds);fade.color=new Color(0,0,0,black?f:1-f);if(safehouseAudioEnding){safehouseMusic.SetVolume(1-f);safehouseRoom.SetVolume(1-f);}yield return null;}
            fade.color=black?Color.black:Color.clear;
        }
        IEnumerator SafehouseLine(string line,float seconds)
        {
            subtitle.text=line;dialogueSpeaker=null;
            for(float t=0;t<seconds&&!FarewellSkip();t+=Time.deltaTime){if(t>.4f&&Keyboard.current!=null&&Keyboard.current.fKey.wasPressedThisFrame)break;yield return null;}
            subtitle.text="";
        }
        void PoseSafehouse()
        {
            if(!SafehouseRunning)return;
            if(Time.unscaledTime>=safehouseNextAudioScan){IsolateSafehouseAudio();safehouseNextAudioScan=Time.unscaledTime+.25f;}
            if(!safehouseAudioEnding){float gain=Mathf.SmoothStep(0,1,(Time.time-SafehouseStartedAt)/2);safehouseMusic.SetVolume(gain);safehouseRoom.SetVolume(gain);}
            safehouseHandsAnchor.SetPositionAndRotation(farewellMovingShot.position,farewellMovingShot.rotation);
            // Keep the palm flat on the folder while the forearm follows its slide.
            if(safehouseManager && safehouseManager.reach>0){
                var a=safehouseManager.animator;var h=a.GetBoneTransform(HumanBodyBones.RightHand);var index=a.GetBoneTransform(HumanBodyBones.RightIndexProximal);var little=a.GetBoneTransform(HumanBodyBones.RightLittleProximal);
                if(h&&index&&little){var forward=((index.position+little.position)*.5f-h.position).normalized;var normal=Vector3.Cross(index.position-h.position,little.position-h.position).normalized;if(Vector3.Dot(normal,Vector3.up)<0)normal=-normal;if(forward.sqrMagnitude>.5f&&normal.sqrMagnitude>.5f){var delta=Quaternion.LookRotation(safehouseManager.transform.forward,Vector3.up)*Quaternion.Inverse(Quaternion.LookRotation(forward,normal));h.rotation=Quaternion.Slerp(h.rotation,delta*h.rotation,safehouseManager.reach);}}
            }
            if(safehousePhonePlaced)safehousePhoneRig.SetPositionAndRotation(safehousePhoneTable.position,safehousePhoneTable.rotation);
            if(safehouseDrop){float elapsed=Time.time-SafehouseStartedAt;float phase=elapsed%2.4f;int cycle=Mathf.FloorToInt(elapsed/2.4f);if(safehouseMirrorCamera.enabled&&phase>=.38f&&cycle!=safehouseLastDrop){safehouseLastDrop=cycle;safehouseDripSound=GameplayAudio.SafehouseSound(SoundId.SafehouseDrip);}safehouseDrop.gameObject.SetActive(safehouseMirrorCamera.enabled&&phase<.38f);safehouseDrop.localPosition=new Vector3(-2,1.16f-2.3f*phase*phase,2.02f);}
        }
        void StopSafehouse()
        {
            EndSafehouseAudio();
            if(safehouseMirrorCamera)safehouseMirrorCamera.enabled=false;
            if(safehouseMaskCaptured&&conversationCamera){conversationCamera.cullingMask=safehouseCameraMask;safehouseMaskCaptured=false;}
            if(safehouseRoot)safehouseRoot.SetActive(false);
            if(safehouseTitle)safehouseTitle.gameObject.SetActive(false);
            SafehouseRunning=false;
        }
    }
}
