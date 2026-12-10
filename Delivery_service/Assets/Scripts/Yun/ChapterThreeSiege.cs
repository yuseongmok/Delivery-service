using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeliveryService.Yun
{
    // First finale beat only: captivity handoff, shutters, stored weapon, call, opening defense.
    [DefaultExecutionOrder(20000)]
    public sealed partial class ChapterThreeSiege : MonoBehaviour
    {
        public enum Phase { Idle, Intro, Shutter, Weapon, Call, Defending, OpeningSecured, Reopening, Arrival, Failed, RearEscape, RearEscapeComplete, MingiWounded, SupportingMingi, GateSeparation }
        public Phase State { get; private set; }
        public YamajakiCaptivityMission previous;
        public PlayerCombat player;
        public Transform shutterSwitch, weaponPoint;
        public Transform[] shutterPanels;
        [Header("Saved front entrance rolling shutter")]
        public Transform entranceShutter, entranceBottom;
        public Transform[] entranceSlats;
        public BoxCollider entranceBlocker;
        public UnityEngine.AI.NavMeshObstacle entranceObstacle;
        public float entranceHeight = 3f, entranceWidth = 2.8f, shutterCloseSeconds = 2.5f;
        float[] slatClosedY;
        [System.Serializable]
        public sealed class AdditionalShutter
        {
            public Transform root, bottom;
            public Transform[] slats;
            public BoxCollider blocker;
            public UnityEngine.AI.NavMeshObstacle obstacle;
            public float height, width;
            float[] closedY;
            public void Initialize() { closedY = slats.Select(t => t.localPosition.y).ToArray(); SetClosed(0); }
            public void SetClosed(float amount)
            {
                if(closedY==null) return;
                float h=height*Mathf.Clamp01(amount);
                for(int i=0;i<slats.Length;i++) {var p=slats[i].localPosition;p.y=Mathf.Min(0,closedY[i]+height-h);slats[i].localPosition=p;}
                bottom.localPosition=new Vector3(0,-h,0);
                blocker.center=new Vector3(0,-h*.5f,0);blocker.size=new Vector3(width,Mathf.Max(.01f,h),.2f);blocker.enabled=h>.05f;
                obstacle.center=blocker.center;obstacle.size=blocker.size;obstacle.enabled=amount>=.99f;
            }
        }
        public AdditionalShutter[] additionalShutters = new AdditionalShutter[0];
        public Transform closingShot, introPlayerStand, introMingiStand;
        bool stagingFade;
        Color stagingFadeOriginal;
        public float shutterRise = 2.8f, interactionReach = 2.5f, lineSeconds = 4f;
        public GameObject pistolDisplay, gatlingDisplay;
        public GameObject mingiPhone, mingiPistol;
        public Transform phoneContact;
        public Camera conversationCamera;
        public CitizenCombat[] openingEnemies;
        public CitizenCombat reinforcementPrefab;
        public Transform[] reinforcementPoints;
        public Transform[] defenseCoverPoints;
        public Transform playerCoverStand;
        Transform outsideBattleCover, insideBattleCover;
        public bool BattleCoverVisible => outsideBattleCover && insideBattleCover && outsideBattleCover.gameObject.activeSelf && insideBattleCover.gameObject.activeSelf;
        readonly Dictionary<CitizenCombat,SiegeCoverActor> coverActors=new Dictionary<CitizenCombat,SiegeCoverActor>();
        readonly List<GameObject> hiddenCivilians=new List<GameObject>();
        readonly List<NPCManager> suspendedPopulation=new List<NPCManager>();
        bool populationHidden;
        float nextPopulationCheck;
        public int HiddenCivilianCount=>hiddenCivilians.Count;
        public Transform switchStand, switchShot, shutterShot, arrivalShot;
        public Transform[] switchWalkPath;
        public Transform[] arrivalVehicles, arrivalStarts;
        public float defenseSeconds = 90, reinforcementDelay = 3;
        public int maximumAttackers = 6;
        public UnityEvent onParkArrived;
        public float DefenseRemaining { get; private set; }
        public int ActiveAttackers => attackers.Count(e => e && e.gameObject.activeSelf && e.Health > 0 && !e.Npc.IsDead);
        readonly List<CitizenCombat> attackers = new List<CitizenCombat>();
        readonly List<CitizenCombat> replacements = new List<CitizenCombat>();
        readonly Dictionary<Transform,float> vacantSince=new Dictionary<Transform,float>();
        readonly HashSet<Transform> occupiedSlots=new HashSet<Transform>();
        int spawnIndex;
        UnityEngine.AI.NavMeshAgent cinematicAgent;
        bool cinematicAgentWasEnabled;
        [TextArea] public string[] reopenLines = new string[0];
        public GameObject dialogueRoot;
        public Text subtitle, objective, prompt;
        public GameObject objectiveCard;
        public Text objectiveTitle, objectiveBody, dialogueHint;
        CanvasGroup fallbackCard;
        float fallbackAlpha;
        bool hintCaptured, originalHintEnabled;
        public UnityEvent onDefenseStarted, onOpeningSecured;
        [TextArea] public string[] openingLines = {
            "플레이어: 앞도 뒤도 막혔어.. 지금 나가면 바로 보여.",
            "민기: 셔터 내려. 준비한 것부터 꺼내자." };
        [Tooltip("callLines 중 이 번호(0부터) 대사부터 민기가 휴대폰을 내린다. 기본은 \"서로 쏘게 만들고...\"")]
        public int phoneDownLine = 6;
        [TextArea] public string[] callLines = {
            "민기: 좋은생각이 있어! 적은 적으로 막아야지..",
            "민기: 우린 아직 살아있다.",
            "민기: 네가 시킨 금고 일이 어떤 목적이였는지도 알고있지",
            "민기: 돈도 여기있다. 직접 가져가.",
            "민기: 늦으면 야마자키파한테 네 얘기부터 하게 될거야.",
            "플레이어: 뭐야! 둘 다 오면 우리는!!",
            "민기: 서로 쏘게 만들고 우리는 그틈에 도망치는거지",
            "플레이어: 좋아 그때까지만 버티자는거지?",
            "민기: 그래 준비해!" };
        readonly Dictionary<Behaviour, bool> suspended = new Dictionary<Behaviour, bool>();
        PlayerMove move; bool control, locked, busy; CursorLockMode cursor; bool cursorVisible;
        Vector3[] closedPositions;
        WeaponKind selected;
        readonly StoryCutscene.LineSkip skip = new StoryCutscene.LineSkip();
        readonly Dictionary<Camera, bool> dialogueCameras = new Dictionary<Camera, bool>();
        Transform dialogueSpeaker;
        Vector3 dialogueAim;
        string framedDialogue="민기:";
        StoryCutsceneOverlay sharedDialogueOverlay;
        bool sharedOverlayWasEnabled;
        float originalCameraFov;
        public float dialogueDistance = 2.1f;
        public bool DialogueCameraClear { get; private set; }

        Phase framedPhase;
        void FrameSpeaker(string line)
        {
            if (!conversationCamera) return;
            // Mounted injury / empty-belt dialogue keeps the authored first-person shot.
            // A reverse shot would place the camera inside the player's crate emplacement.
            if(VehicleClimaxRunning && State==Phase.Defending)return;
            if(alleyFilm && alleyActiveShot){Shot(alleyActiveShot);return;}
            if(framingPursuitOrder && pursuitOrderShot){Shot(pursuitOrderShot);return;}

            bool isPlayer = line.TrimStart().StartsWith("플레이어:");
            var mingi = line.Contains("이현우:") && arrivalCha ? arrivalCha : line.StartsWith("박진웅:") && arrivalPark ? arrivalPark : previous.chapter.mingiActor;
            var speaker = isPlayer ? player.transform : mingi.transform;
            if(State==Phase.Call && dialogueSpeaker==speaker && framedPhase==State)return;
            if(isPlayer && State==Phase.Call){var toward=Vector3.ProjectOnPlane(mingi.transform.position-player.transform.position,Vector3.up);if(toward.sqrMagnitude>.01f)player.transform.rotation=Quaternion.LookRotation(toward);}
            framedDialogue=line;framedPhase=State;
            var avatar = player.GetComponentInChildren<PlayerAvatar>(true);
            Animator animator = isPlayer ? (avatar ? avatar.animator : null) : (mingi ? mingi.animator : null);
            dialogueSpeaker = isPlayer ? player.transform : mingi.transform;
            var head = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            dialogueAim = head ? head.position - Vector3.up * .17f : dialogueSpeaker.position + Vector3.up * 1.45f;
            Vector3 forward = Vector3.ProjectOnPlane(dialogueSpeaker.forward, Vector3.up).normalized;
            float best = float.NegativeInfinity; Vector3 position = dialogueAim + forward;
            DialogueCameraClear = false;
            foreach (float angle in new[] { 20f, -20f, 45f, -45f, 70f, -70f, 0f, 100f, -100f, 135f, -135f, 180f })
            {
                var direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                direction = (direction + Vector3.up * .08f).normalized;
                float requestedDistance=State==Phase.Intro ? 1.65f : dialogueDistance;
                float distance = requestedDistance;
                foreach (var hit in Physics.SphereCastAll(dialogueAim, .16f, direction, requestedDistance, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.IsChildOf(dialogueSpeaker)) continue;
                    distance = Mathf.Min(distance, Mathf.Max(0, hit.distance - .12f));
                }
                var candidate = dialogueAim + direction * distance;
                bool occupied = Physics.OverlapSphere(candidate, .14f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => !c.transform.IsChildOf(dialogueSpeaker));
                if (occupied || distance < .65f) continue;
                float score = distance - Mathf.Abs(angle) * .008f;
                if (score <= best) continue;
                best = score; position = candidate; DialogueCameraClear = true;
            }
            conversationCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(dialogueAim-position));
        }
        void BeginDialogueCamera()
        {
            if (!conversationCamera) return;
            if (dialogueCameras.Count > 0) return;
            originalCameraFov=conversationCamera.fieldOfView;
            dialogueCameras.Clear();
            sharedDialogueOverlay = FindFirstObjectByType<StoryCutsceneOverlay>();
            if(sharedDialogueOverlay) { sharedOverlayWasEnabled=sharedDialogueOverlay.enabled; sharedDialogueOverlay.enabled=false; }
            foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (camera == conversationCamera || camera.targetTexture || camera.orthographic) continue;
                dialogueCameras[camera] = camera.enabled;
                camera.enabled = false;
            }
            conversationCamera.enabled = true;
        }
        void EndDialogueCamera()
        {
            if (conversationCamera) { if(dialogueCameras.Count>0) conversationCamera.fieldOfView=originalCameraFov; conversationCamera.enabled = false; }
            foreach (var pair in dialogueCameras) if (pair.Key) pair.Key.enabled = pair.Value;
            dialogueCameras.Clear(); dialogueSpeaker = null;
            if(sharedDialogueOverlay) sharedDialogueOverlay.enabled=sharedOverlayWasEnabled;
            sharedDialogueOverlay=null;
        }
        void Awake()
        {
            SetBattleCoverVisible(false);
            foreach(var shutter in additionalShutters) shutter.Initialize();
            if (entranceSlats != null) slatClosedY = entranceSlats.Select(t => t.localPosition.y).ToArray();
            SetEntranceClosed(0);
        }
        void SetBattleCoverVisible(bool visible)
        {
            if(!outsideBattleCover)outsideBattleCover=transform.Find("Yun 매장 외부 총격전 엄폐물");
            if(!insideBattleCover)insideBattleCover=transform.Find("Yun 플레이어 매장 엄폐물");
            if(outsideBattleCover)outsideBattleCover.gameObject.SetActive(visible);
            if(insideBattleCover)insideBattleCover.gameObject.SetActive(visible);
            if(m2Base)m2Base.gameObject.SetActive(visible);
        }
        void SetEntranceClosed(float amount)
        {
            if (!entranceShutter || slatClosedY == null) return;
            float height = entranceHeight * Mathf.Clamp01(amount);
            for (int i = 0; i < entranceSlats.Length; i++)
            {
                var p = entranceSlats[i].localPosition;
                p.y = Mathf.Min(0, slatClosedY[i] + entranceHeight - height);
                entranceSlats[i].localPosition = p;
            }
            if (entranceBottom) entranceBottom.localPosition = new Vector3(0, -height, 0);
            var center = new Vector3(0, -height * .5f, 0);
            var size = new Vector3(entranceWidth, Mathf.Max(.01f, height), .16f);
            if (entranceBlocker) { entranceBlocker.center = center; entranceBlocker.size = size; entranceBlocker.enabled = height > .05f; }
            if (entranceObstacle) { entranceObstacle.center = center; entranceObstacle.size = size; entranceObstacle.enabled = amount >= .99f; }
        }
        public void BeginSiege()
        {
            if (State != Phase.Idle || busy) return;
            ApplySiegeNight();
            StartCoroutine(Begin());
        }
        bool BindGameplayPlayer()
        {
            // A scene may still reference the wrapper of the newer nested Player prefab.
            // Only select the rig that actually owns movement, weapons and a gameplay camera.
            bool Ready(PlayerCombat p)=>p && p.GetComponent<PlayerMove>() && p.GetComponent<PlayerWeapon>() && p.GetComponentInChildren<Camera>(true);
            if(Ready(player))return true;
            var root=previous && previous.chapter ? previous.chapter.player : player ? player.gameObject : null;
            var candidate=root ? root.GetComponentsInChildren<PlayerCombat>(true).FirstOrDefault(Ready) : null;
            if(!candidate && player)candidate=player.GetComponentsInChildren<PlayerCombat>(true).FirstOrDefault(Ready);
            if(!candidate){
                // Replaced prefab root IDs can leave the old scene override detached.
                // Fall back only when this scene has exactly one fully usable player rig.
                var rigs=FindObjectsByType<PlayerCombat>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                    .Where(p=>p.gameObject.scene==gameObject.scene && Ready(p)).ToArray();
                if(rigs.Length==1)candidate=rigs[0];
            }
            if(!candidate){Debug.LogError("[Shop Siege] No gameplay PlayerCombat with PlayerMove, PlayerWeapon and camera under the chapter player.",this);return false;}
            player=candidate;player.enabled=true;return true;
        }
        // Called only after the cheat reloads this scene, so retries never reuse a
        // half-finished fight, ragdoll, camera lock or destroyed reinforcement.
        public IEnumerator DeveloperPrepareDefense()
        {
            ApplySiegeNight();
            previous.StopAllCoroutines();previous.enabled=false;
            var chapter=previous.chapter;chapter.StopAllCoroutines();chapter.enabled=false;
            StoryCutscene.Exit(previous);StoryCutscene.Exit(chapter);
            if(previous.roomRoot)previous.roomRoot.SetActive(false);
            chapter.dialogueText.gameObject.SetActive(false);chapter.skipHint.gameObject.SetActive(false);
            foreach(var bar in chapter.letterbox)if(bar)bar.gameObject.SetActive(false);
            chapter.blackout.color=Color.clear;chapter.cinemaCamera.SetActive(false);
            if(chapter.cinematicOnlyObjects!=null)foreach(var item in chapter.cinematicOnlyObjects)if(item)item.SetActive(false);
            if(chapter.gameplayCanvas)chapter.gameplayCanvas.SetActive(true);
            if(!BindGameplayPlayer()){busy=false;yield break;}
            for(var t=player.transform;t;t=t.parent)if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);
            if(chapter.player)chapter.player.SetActive(true);
            yield return null;
            if(!player.View){Debug.LogError("[Shop Siege] Gameplay player camera did not initialize.",player);busy=false;yield break;}
            player.gameObject.SetActive(true);player.View.gameObject.SetActive(true);player.View.enabled=true;
            // Camera/stance rigs initialize when the previously inactive player starts.
            // Aim after that initialization, rather than from the temporary root height.
            yield return null;
            yield return new WaitForEndOfFrame();
            var actor=chapter.mingiActor;actor.gameObject.SetActive(true);
            var agent=actor.GetComponent<UnityEngine.AI.NavMeshAgent>();cinematicAgent=agent;cinematicAgentWasEnabled=agent&&agent.enabled;if(agent)agent.enabled=false;
            actor.transform.SetPositionAndRotation(introMingiStand.position,introMingiStand.rotation);
            actor.walkSpeed=0;actor.reach=0;actor.leftContact=null;actor.rightContact=null;actor.lookTarget=null;
            var cc=player.GetComponent<CharacterController>();if(cc)cc.enabled=false;
            player.transform.position=weaponPoint.position-weaponPoint.forward*1.2f;
            float foot=cc?cc.height*.5f-cc.center.y+cc.skinWidth+.02f:0;
            player.transform.position=new Vector3(player.transform.position.x,introPlayerStand.position.y+foot,player.transform.position.z);
            player.transform.LookAt(new Vector3(weaponPoint.position.x,player.transform.position.y,weaponPoint.position.z));
            player.View.transform.LookAt(weaponPoint);player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();if(cc)cc.enabled=true;
            var movement=player.GetComponent<PlayerMove>();movement.enabled=true;movement.isControllable=true;
            selected=ChapterThreeArmsMission.PurchasedWeapon??WeaponKind.M107;if(selected!=WeaponKind.M107&&selected!=WeaponKind.M249)selected=WeaponKind.M107;
            closedPositions=shutterPanels.Select(t=>t.localPosition).ToArray();
            SetEntranceClosed(1);foreach(var shutter in additionalShutters)shutter.SetClosed(1);
            previous.backDoorLeaf.localRotation=Quaternion.Euler(0,previous.backDoorClosedYaw,0);
            pistolDisplay.SetActive(selected!=WeaponKind.M249&&selected!=WeaponKind.Gatling);gatlingDisplay.SetActive((selected==WeaponKind.Gatling||selected==WeaponKind.M249));
            player.GetComponent<PlayerWeapon>().Equip(WeaponKind.None);
            SetBattleCoverVisible(false);dialogueRoot.SetActive(false);State=Phase.Weapon;busy=false;
            SetObjective("매장 방어 · 보관함에서 "+WeaponCatalog.Names[(int)selected]+" 꺼내기");Physics.SyncTransforms();
        }
        IEnumerator Begin()
        {
            busy = true;
            foreach(var enemy in replacements) if(enemy) Destroy(enemy.gameObject);
            replacements.Clear(); attackers.Clear();
            coverActors.Clear();RestoreCivilians();
            SetBattleCoverVisible(false);
            foreach(var vehicle in arrivalVehicles ?? new Transform[0]) if(vehicle) vehicle.gameObject.SetActive(false);
            // The previous sequence invokes its event before its final fade/unlock.
            // Wait for that handoff so it cannot overwrite this sequence's input lock.
            while (previous.State != YamajakiCaptivityMission.Phase.Complete ||
                previous.chapter.blackout && previous.chapter.blackout.color.a > .01f) yield return null;
            yield return null;
            if(!BindGameplayPlayer()){busy=false;yield break;}
            selected = ChapterThreeArmsMission.PurchasedWeapon ?? previous.chapter.fallbackWeapon;
            if (selected!=WeaponKind.M107 && selected!=WeaponKind.M249) selected = WeaponKind.M107;
            if (closedPositions == null) closedPositions = shutterPanels.Select(t => t.localPosition).ToArray();
            for (int i = 0; i < shutterPanels.Length; i++) shutterPanels[i].localPosition = closedPositions[i] + Vector3.up * shutterRise;
            SetEntranceClosed(0);
            pistolDisplay.SetActive(selected != WeaponKind.M249 && selected != WeaponKind.Gatling); gatlingDisplay.SetActive((selected == WeaponKind.Gatling || selected == WeaponKind.M249));
            foreach (Transform t in previous.chapter.transform)
                if (t.name.StartsWith("컷신 무기 · ")) t.gameObject.SetActive(false);
            player.GetComponent<PlayerWeapon>().Equip(WeaponKind.None);
            foreach(var shutter in additionalShutters) shutter.SetClosed(0);
            State = Phase.Intro;
            // Stage the pair under a blackout; no visible walk through the player.
            Lock(); dialogueRoot.SetActive(true); subtitle.text=""; skip.Skipping=false;
            var blackout=previous.chapter.blackout;
            if(blackout) { stagingFadeOriginal=blackout.color;stagingFade=true;blackout.color=Color.black; }
            yield return null;
            var actor=previous.chapter.mingiActor;
            var agent=actor.GetComponent<UnityEngine.AI.NavMeshAgent>();
            cinematicAgent=agent; cinematicAgentWasEnabled=agent && agent.enabled;
            if(agent) agent.enabled=false;
            actor.transform.SetPositionAndRotation(introMingiStand.position,introMingiStand.rotation);
            actor.walkSpeed=0;actor.reach=0;actor.leftContact=null;actor.rightContact=null;actor.lookTarget=null;actor.lookWeight=0;
            var cc=player.GetComponent<CharacterController>();bool ccEnabled=cc && cc.enabled;
            if(cc)cc.enabled=false;
            float foot=cc ? cc.height*.5f-cc.center.y+cc.skinWidth+.02f : 0;
            player.transform.SetPositionAndRotation(introPlayerStand.position+Vector3.up*foot,introPlayerStand.rotation);
            player.View.transform.localRotation=Quaternion.identity;
            player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
            Physics.SyncTransforms();if(cc)cc.enabled=ccEnabled;
            BeginDialogueCamera();FrameSpeaker("플레이어:");yield return null;
            for(float t=0;t<.25f;t+=Time.deltaTime)
            { if(blackout)blackout.color=Color.Lerp(Color.black,stagingFadeOriginal,t/.25f);yield return null; }
            if(blackout)blackout.color=stagingFadeOriginal;stagingFade=false;
            yield return GangArrivalIntro();
            yield return Dialogue(openingLines,false,false);
            yield return MingiCloseShutters();
        }
        void Update()
        {
            TickCaptivityScore();
            // 부축 중에는 Inspector의 손 위치 값을 매 프레임 다시 적용해 플레이 중 조절할 수 있게 한다.
            var supported = previous && previous.chapter ? previous.chapter.mingiActor : null;
            if (supportShoulderGrip && supported && supported.rightContact == supportShoulderGrip) PlaceSupportGrips(supported);
            if(Time.timeScale<=0){PauseVehicleAssault();return;}
            if (State == Phase.Idle) return;
            prompt.text = "";
            if (busy) return;
            if(State==Phase.MingiWounded){
                if(Vector3.Distance(player.transform.position,previous.chapter.mingiActor.transform.position)<3){
                    prompt.text="F [민기 부축하기]";
                    if(Keyboard.current!=null&&Keyboard.current.fKey.wasPressedThisFrame)HelpWoundedMingi();
                }
                return;
            }
            if(State==Phase.RearEscape){TickRearEscape();return;}
            var target = State == Phase.Shutter ? shutterSwitch : State == Phase.Weapon ? weaponPoint : null;
            if (target && Near(target))
            {
                prompt.text = State == Phase.Shutter ? "F [셔터 내리기]" : "F [보관한 무기 꺼내기]";
                if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) InteractCurrent();
            }
            if (State == Phase.Defending)
            {
                TickHeavyDefense();
                TickVehicleAssault();
                if(busy||State!=Phase.Defending)return;
                KeepPlayerInside();
                TickBattle();
                if(State!=Phase.Defending)return;
                if(Time.time>=nextPopulationCheck) {HideCivilians();nextPopulationCheck=Time.time+.5f;}
                int slot=0;
                foreach(var entry in coverActors)
                {
                    if(!entry.Key || !entry.Value || !entry.Key.IsAggressive)continue;
                    // Alternating groups of three retain the chapter-one peek/crouch cycle.
                    bool allow=entry.Value.SideGuard || (slot++%5)==(Mathf.FloorToInt(Time.time/2.7f)%5) || (slot-1)%5==(Mathf.FloorToInt(Time.time/2.7f)+1)%5;
                    entry.Value.Tick(allow && !player.IsDown,player);
                }
                DefenseRemaining = Mathf.Max(0, DefenseRemaining-Time.deltaTime);
                SetObjective(HasVehicleAssault ? (LastBeltActive ? "매장 방어 · 마지막 탄띠로 민기를 엄호하세요" : Elapsed>=m2UnlockSeconds ? (!M2Mounted ? "매장 방어 · M2 중기관총 탑승 [F]" : "매장 방어 · M2로 차량과 증원을 저지하세요 · 차량 격파 "+AssaultWrecks) : "매장 방어 · M107·M249로 첫 공격을 막으세요") : "매장 방어 · 박진웅 일행이 도착할 때까지 버티세요.");
                if(DefenseRemaining<=0&&!HasVehicleAssault) { DismountM2(); State=Phase.Arrival; StartCoroutine(Arrival()); }
                else FillAttackers();
            }
        }
        // 방어전 중에는 열린 정문 선을 넘어 밖으로 나가지 못하게 안쪽으로 되밀어 낸다.
        // 충돌체를 쓰지 않으므로 총알(레이캐스트)은 그대로 정문을 통과한다.
        [Tooltip("방어전 중 정문 선에서 안쪽으로 유지할 최소 거리(m)")]
        public float defenseExitMargin = .4f;
        void KeepPlayerInside()
        {
            if (!entranceShutter || !weaponPoint || !player || player.IsDown) return;
            var inward = Vector3.ProjectOnPlane(entranceShutter.forward, Vector3.up).normalized;
            if (Vector3.Dot(weaponPoint.position - entranceShutter.position, inward) < 0) inward = -inward;
            float depth = Vector3.Dot(player.transform.position - entranceShutter.position, inward);
            if (depth >= defenseExitMargin) return;
            var push = inward * (defenseExitMargin - depth);
            var controller = player.GetComponent<CharacterController>();
            if (controller && controller.enabled) controller.Move(push); else player.transform.position += push;
        }
        bool Near(Transform target)
        {
            if (!player.CanAct || Vector3.Distance(player.transform.position, target.position) > interactionReach) return false;
            var direction = target.position - player.View.transform.position;
            if (Vector3.Dot(player.View.transform.forward, direction.normalized) < .5f) return false;
            return !Physics.Raycast(player.View.transform.position, direction.normalized, out var hit,
                Mathf.Max(0, direction.magnitude - .15f), ~0, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(target);
        }
        // 발표용 치트(Ctrl+Shift+F12 미션 완료): 지금 단계만 끝내고 다음 단계로 넘긴다. 연출 중(busy)에는 쓰지 않는다.
        public bool DeveloperComplete()
        {
            if (busy || Time.timeScale <= 0) return false;
            switch (State)
            {
                case Phase.Shutter: StartCoroutine(CloseShutters()); return true;
                case Phase.Weapon: StartCoroutine(PrepareDefense()); return true;
                case Phase.Defending: DefenseRemaining = 0; return true; // 다음 Update에서 도착 컷신으로 넘어간다.
                case Phase.RearEscape: if (MingiWasShot) return false; busy = true; StartCoroutine(MingiInjury()); return true;
                case Phase.MingiWounded: busy = true; StartCoroutine(SupportAndSeparate()); return true;
                default: return false;
            }
        }
        public void InteractCurrent()
        {
            if (busy || Time.timeScale <= 0) return;
            if (State == Phase.Shutter && Near(shutterSwitch)) StartCoroutine(CloseShutters());
            else if (State == Phase.Weapon && Near(weaponPoint)) StartCoroutine(PrepareDefense());
        }
        IEnumerator CloseShutters()
        {
            busy = true; Lock(); skip.Skipping=false;
            BeginDialogueCamera();dialogueRoot.SetActive(true);subtitle.text="";Shot(closingShot ? closingShot : shutterShot);
            conversationCamera.fieldOfView=70;
            for (float t = 0; t < Mathf.Max(.1f, shutterCloseSeconds) && !SkipAction(); t += Time.deltaTime)
            {
                float amount = Mathf.SmoothStep(0, 1, t / Mathf.Max(.1f, shutterCloseSeconds));
                for (int i = 0; i < shutterPanels.Length; i++) shutterPanels[i].localPosition = closedPositions[i] + Vector3.up * shutterRise * (1 - amount);
                SetEntranceClosed(amount);foreach(var shutter in additionalShutters) shutter.SetClosed(amount); yield return null;
            }
            for (int i = 0; i < shutterPanels.Length; i++) shutterPanels[i].localPosition = closedPositions[i];
            SetEntranceClosed(1);
            foreach(var shutter in additionalShutters) shutter.SetClosed(1);
            EndDialogueCamera();dialogueRoot.SetActive(false);
            State = Phase.Weapon; SetObjective("매장 방어 · 보관함에서 " + WeaponCatalog.Names[(int)selected] + " 꺼내기");
            yield return Release(); busy = false;
        }
        // 통화 자세: 휴대폰을 귀 옆 뺨에 세워 화면이 얼굴을 향하게 하고(아래쪽 끝은 입 쪽), 오른손은 그 바깥에서 쥔다.
        // 머리 뼈 축은 리그마다 달라 몸 방향 기준으로 잡고, 머리를 따라 움직이도록 머리 아래 접점에 둔다.
        void PhoneAtEar(AftermathActor mingi)
        {
            var head = mingi.animator ? mingi.animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (!head || !phoneContact || !mingiPhone) return;
            var body = mingi.transform;
            float ear = body.InverseTransformPoint(head.position).y + .06f;
            var phone = body.TransformPoint(new Vector3(.13f, ear - .03f, .06f));
            phoneContact.position = phone + body.right * .05f - body.up * .02f;
            mingiPhone.transform.SetPositionAndRotation(phone, Quaternion.LookRotation(body.forward * .8f - body.up * .6f, -body.right));
        }
        IEnumerator PrepareDefense()
        {
            busy = true; Lock();
            var visual = (selected == WeaponKind.Gatling || selected == WeaponKind.M249) ? gatlingDisplay : pistolDisplay;
            var start = visual.transform.position;
            for (float t = 0; t < .6f; t += Time.deltaTime)
            { visual.transform.position = Vector3.Lerp(start, player.View.transform.position + player.View.transform.forward * .45f - Vector3.up * .3f, t / .6f); yield return null; }
            visual.SetActive(false); visual.transform.position = start;
            var weapon = player.GetComponent<PlayerWeapon>(); weapon.Equip(selected); weapon.GrantMissionAmmo(90);
            var mingi = previous.chapter.mingiActor;
            if (mingiPistol) mingiPistol.SetActive(false);
            if (mingiPhone) mingiPhone.SetActive(true);
            if (mingi) { PhoneAtEar(mingi); mingi.rightContact = phoneContact; mingi.leftContact = null; mingi.reach = 1; }
            // 통화가 끝나는 대사부터는 휴대폰을 내리고 평소 자세로 말한다.
            int hangUp = Mathf.Clamp(phoneDownLine, 0, callLines.Length);
            State = Phase.Call; yield return Dialogue(callLines.Take(hangUp).ToArray(), false);
            if (mingiPhone) mingiPhone.SetActive(false);
            if (mingi) mingi.reach = 0;
            yield return Dialogue(callLines.Skip(hangUp).ToArray(), false, false);
            yield return Dialogue(reopenLines, false, false);
            HideCivilians();
            SetBattleCoverVisible(true);
            State=Phase.Reopening;
            yield return ReopenEntrance();
            EndDialogueCamera(); subtitle.text=""; dialogueRoot.SetActive(false);
            if (mingiPistol) mingiPistol.SetActive(true);
            yield return Release();
            attackers.Clear();coverActors.Clear();
            foreach (var enemy in openingEnemies) if(enemy) enemy.gameObject.SetActive(false);
            DefenseRemaining=Mathf.Max(1,defenseSeconds); vacantSince.Clear();occupiedSlots.Clear();
            State = Phase.Defending; busy = false; InitializeBattle();FillAttackers();
            onDefenseStarted?.Invoke();
        }
        bool SkipAction()
        {
            if(Time.timeScale>0 && Keyboard.current!=null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame)) skip.Skipping=true;
            return skip.Skipping;
        }
        void Shot(Transform shot)
        {
            dialogueSpeaker=null;
            if(shot) conversationCamera.transform.SetPositionAndRotation(shot.position,shot.rotation);
        }
        IEnumerator ReopenEntrance()
        {
            var actor=previous.chapter.mingiActor;
            var agent=actor.GetComponent<UnityEngine.AI.NavMeshAgent>(); bool wasAgent=agent && (agent.enabled || cinematicAgent==agent && cinematicAgentWasEnabled);
            cinematicAgent=agent; cinematicAgentWasEnabled=wasAgent;
            if(agent) agent.enabled=false;
            subtitle.text=""; FrameSpeaker("민기:");
            bool route=switchWalkPath!=null && switchWalkPath.Length>0;
            if(route && !skip.Skipping)
            {
                int nearest=Enumerable.Range(0,switchWalkPath.Length).OrderBy(i=>Vector3.Distance(actor.transform.position,switchWalkPath[i].position)).First();
                foreach(var waypoint in switchWalkPath.Skip(nearest))
                {
                    var point=waypoint.position;
                    while(Vector3.Distance(actor.transform.position,point)>.06f && !SkipAction())
                    {
                        var direction=Vector3.ProjectOnPlane(point-actor.transform.position,Vector3.up);
                        if(direction.sqrMagnitude>.01f) actor.transform.rotation=Quaternion.RotateTowards(actor.transform.rotation,Quaternion.LookRotation(direction),240*Time.deltaTime);
                        actor.walkSpeed=1.8f; actor.transform.position=Vector3.MoveTowards(actor.transform.position,point,1.8f*Time.deltaTime); FrameSpeaker(subtitle.text); yield return null;
                    }
                }
            }
            actor.transform.SetPositionAndRotation(switchStand.position,switchStand.rotation); actor.walkSpeed=0;
            Shot(switchShot);
            actor.rightContact=shutterSwitch; actor.leftContact=null;
            for(float t=0;t<.7f&&!SkipAction();t+=Time.deltaTime) {actor.reach=Mathf.SmoothStep(0,1,t/.7f);yield return null;}
            actor.reach=1;
            for(float t=0;t<.3f&&!SkipAction();t+=Time.deltaTime) yield return null;
            actor.reach=0; actor.rightContact=null; Shot(shutterShot);
            subtitle.text="";
            for(float t=0;t<shutterCloseSeconds&&!SkipAction();t+=Time.deltaTime) {SetFrontClosed(1-Mathf.SmoothStep(0,1,t/shutterCloseSeconds));yield return null;}
            SetFrontClosed(0);
            if(agent && wasAgent) {agent.enabled=true;agent.Warp(actor.transform.position);}
            cinematicAgent=null;
        }
        void FillAttackers()
        {
            if(!reinforcementPrefab || defenseCoverPoints==null || defenseCoverPoints.Length==0) return;
            for(int attempt=0;ActiveAttackers<Mathf.Clamp(Elapsed>=m2UnlockSeconds?maximumAttackers:3,1,10)&&attempt<defenseCoverPoints.Length;attempt++)
            {
                int index=spawnIndex++%defenseCoverPoints.Length;
                if(!SlotUnlocked(index))continue;
                var point=defenseCoverPoints[index];
                if(coverActors.Any(e=>e.Key && e.Key.Health>0 && !e.Key.Npc.IsDead && e.Value && e.Value.cover==point))continue;
                bool replacement=occupiedSlots.Contains(point);
                if(replacement){
                    if(!vacantSince.TryGetValue(point,out var since)){vacantSince[point]=Time.time;continue;}
                    if(Time.time-since<(Elapsed>=m2UnlockSeconds?2.5f:5f))continue;
                }
                var spawn=index>=6 && reinforcementPoints.Length>0?reinforcementPoints[index%reinforcementPoints.Length].position:point.position;
                if(replacement && !TryReinforcementPosition(point,index,out spawn))continue;
                if(!UnityEngine.AI.NavMesh.SamplePosition(spawn,out var hit,2,UnityEngine.AI.NavMesh.AllAreas)) continue;
                var enemy=Instantiate(reinforcementPrefab,hit.position,point.rotation,transform);
                enemy.missionEnemy=true;enemy.usesFirearm=true;enemy.ExternalAttackControl=true;
                enemy.gameObject.SetActive(true); enemy.Provoke(player);
                var cover=enemy.GetComponent<SiegeCoverActor>();if(!cover)cover=enemy.gameObject.AddComponent<SiegeCoverActor>();
                cover.SideGuard=index==5;cover.combatTarget=index==5?previous.chapter.mingiActor.animator.GetBoneTransform(HumanBodyBones.Head):null;
                cover.cover=point;cover.phase=index*.6f;cover.Tick(false,player);
                coverActors.Add(enemy,cover);attackers.Add(enemy); replacements.Add(enemy);
                occupiedSlots.Add(point);vacantSince.Remove(point);
            }
            // Keep only a few recent bodies; never accumulate unbounded mission objects.
            foreach(var corpse in attackers.Where(e=>e && (e.Health<=0 || e.Npc.IsDead)).SkipLast(6).ToArray())
            { attackers.Remove(corpse);coverActors.Remove(corpse); if(replacements.Remove(corpse)) Destroy(corpse.gameObject); }
        }
        bool TryReinforcementPosition(Transform point,int index,out Vector3 position)
        {
            var path=new UnityEngine.AI.NavMeshPath();
            foreach(var offset in new[]{Vector3.right*(index%2==0?-10:10),Vector3.back*10,Vector3.left*10,Vector3.right*10})
            {
                if(!UnityEngine.AI.NavMesh.SamplePosition(point.position+offset,out var hit,2,UnityEngine.AI.NavMesh.AllAreas))continue;
                if(Vector3.Distance(hit.position,point.position)<7 || hit.position.z>=0)continue;
                if(!UnityEngine.AI.NavMesh.CalculatePath(hit.position,point.position,UnityEngine.AI.NavMesh.AllAreas,path) || path.status!=UnityEngine.AI.NavMeshPathStatus.PathComplete)continue;
                position=hit.position;return true;
            }
            position=default;return false;
        }
        void SetFrontClosed(float amount)
        {
            SetEntranceClosed(amount);
            // Saved extra shutters: side entrance first, then the two front windows.
            foreach(var shutter in additionalShutters.Skip(1))shutter.SetClosed(amount);
        }
        void HideCivilians()
        {
            populationHidden=true;
            foreach(var manager in FindObjectsByType<NPCManager>(FindObjectsSortMode.None))
                if(manager.enabled){suspendedPopulation.Add(manager);manager.enabled=false;}
            foreach(var npc in FindObjectsByType<NPCControl>(FindObjectsSortMode.None))
            {
                if(farewellRoot && npc.transform.IsChildOf(farewellRoot.transform))continue;
                var combat=npc.GetComponent<CitizenCombat>();
                if(combat && combat.transform.IsChildOf(transform) || npc.GetComponent<AftermathActor>()==previous.chapter.mingiActor || npc.transform.IsChildOf(player.transform))continue;
                hiddenCivilians.Add(npc.gameObject);npc.gameObject.SetActive(false);
            }
        }
        void RestoreCivilians()
        {
            if(!populationHidden)return;
            foreach(var civilian in hiddenCivilians)if(civilian)civilian.SetActive(true);
            foreach(var manager in suspendedPopulation)if(manager)manager.enabled=true;
            hiddenCivilians.Clear();suspendedPopulation.Clear();populationHidden=false;
        }
        IEnumerator Arrival()
        {
            StopBattlePresentation();
            HideCivilians();
            busy=true;
            foreach(var cover in coverActors.Values)if(cover)cover.Stop();
            // Recovery owns the camera until its ragdoll has finished. Capturing its
            // temporary disabled state here would leave mouse look disabled on release.
            while(player.IsDown || player.avatar && player.avatar.IsPhysical)yield return null;
            Lock(); skip.Skipping=false;
            StartArrivalMusic();
            // Keep cover and civilian suppression during the ensuing faction fight.
            foreach(var enemy in attackers) if(enemy && enemy.isActiveAndEnabled)
            { enemy.EndFight(); enemy.Npc.ExternalControl=true; var a=enemy.GetComponent<UnityEngine.AI.NavMeshAgent>(); if(a && a.enabled && a.isOnNavMesh) a.isStopped=true; }
            BeginDialogueCamera(); dialogueRoot.SetActive(true); Shot(arrivalShot);
            subtitle.text="";
            var ends=arrivalVehicles.Select(v=>v.position).ToArray();
            var center=ends.Aggregate(Vector3.zero,(a,b)=>a+b)/ends.Length+Vector3.up;
            foreach(var offset in new[]{new Vector3(0,5,17),new Vector3(-15,5,8),new Vector3(15,5,8),new Vector3(0,5,-17)})
            {
                var candidate=center+offset;
                bool blocked=Physics.SphereCastAll(center,.18f,offset.normalized,offset.magnitude,~0,QueryTriggerInteraction.Ignore)
                    .Any(h=>!arrivalVehicles.Any(v=>h.transform.IsChildOf(v)) && !h.transform.GetComponentInParent<NPCControl>());
                if(blocked)continue;
                conversationCamera.transform.SetPositionAndRotation(candidate,Quaternion.LookRotation(center-candidate));break;
            }
            for(int i=0;i<arrivalVehicles.Length;i++){arrivalVehicles[i].gameObject.SetActive(true);arrivalVehicles[i].SetPositionAndRotation(arrivalStarts[i].position,Quaternion.LookRotation(ends[i]-arrivalStarts[i].position));}
            StopArrivalEngines();
            foreach(var car in arrivalVehicles){var engine=Audio.GameplayAudio.SiegeAssaultEngine(car);engine.SetVolume(.35f);arrivalEngines.Add(engine);}
            for(float t=0;t<3&&!SkipAction();t+=Time.deltaTime)
            { for(int i=0;i<arrivalVehicles.Length;i++) DriveSiegeCar(arrivalVehicles[i],Vector3.Lerp(arrivalStarts[i].position,ends[i],Mathf.SmoothStep(0,1,t/3))); yield return null; }
            for(int i=0;i<arrivalVehicles.Length;i++)DriveSiegeCar(arrivalVehicles[i],ends[i]);
            StopArrivalEngines();
            for(float t=0;t<1.2f&&!SkipAction();t+=Time.deltaTime) yield return null;
            yield return BeginRearEscape();
        }
        IEnumerator Dialogue(string[] lines, bool release = true, bool resetSkip = true)
        {
            bool holdArrival=State==Phase.Arrival;
            if(holdArrival)SetArrivalDialoguePaused(true);
            Lock(); if(resetSkip) skip.Skipping = false; dialogueRoot.SetActive(true); objective.gameObject.SetActive(false); prompt.text = "";
            BeginDialogueCamera();
            foreach (var line in lines)
            {
                if (skip.Skipping) break;
                subtitle.text = line;
                FrameSpeaker(line);
                // Saved UI owns the bars/hint here; invoking the global overlay as well
                // would draw a second hint over it. Preserve the same input semantics.
                for (float t = 0; t < lineSeconds; t += Time.deltaTime)
                {
                    if (skip.Skipping) break;
                    if (Time.timeScale > 0 && t > .15f && Keyboard.current != null)
                    {
                        if (Keyboard.current.spaceKey.wasPressedThisFrame) { skip.Skipping = true; break; }
                        if (Keyboard.current.fKey.wasPressedThisFrame) break;
                    }
                    yield return null;
                }
            }
            if(holdArrival)SetArrivalDialoguePaused(false);
            if(release) {EndDialogueCamera(); subtitle.text = ""; dialogueRoot.SetActive(false); objective.gameObject.SetActive(true); yield return Release();}
        }
        void SetObjective(string text) { objective.gameObject.SetActive(true); objective.text = text; }
        void LateUpdate()
        {
            KeepAttackersOutside();
            FadeVehicleExplosionLights();
            RefreshM2Hud();
            RefreshFightMarkers();
            TickFactionFight();
            UpdateEscapeMarker();
            RefreshBattlePresentation();
            if(State==Phase.Defending && Time.timeScale>0)
            {
                var weapon=player.GetComponent<PlayerWeapon>();
                weapon.GrantMissionAmmo(Mathf.Max(0,90-weapon.Ammo));
            }
            if (dialogueSpeaker && conversationCamera && conversationCamera.enabled)
                FrameSpeaker(framedDialogue);
            if(alleyFilm && conversationCamera){
                if(Time.time>=nextPopulationCheck){HideCivilians();nextPopulationCheck=Time.time+.5f;}
                UpdateSupportView();if(alleyActiveShot)Shot(alleyActiveShot);
            }
            PoseFarewellEyeContact();PoseSafehouse();
            if (FarewellRunning && alleyActiveShot && conversationCamera)
            {
                PoseFarewellWeapons();
                Shot(alleyActiveShot);
                WoundedFarewellCamera();
            }
            // The shared white overlay already owns the hint during captivity.
            // Chapter-local hints must not be drawn over it.
            var legacyHint = previous ? previous.chapter.skipHint : null;
            if (legacyHint)
            {
                if (!hintCaptured) { originalHintEnabled = legacyHint.enabled; hintCaptured = true; }
                legacyHint.enabled = originalHintEnabled && !StoryCutscene.Active && !farewellHideControls;
                legacyHint.color = Color.white;
            }
            if (dialogueHint)
            {
                dialogueHint.enabled = dialogueRoot.activeSelf && !farewellHideControls; dialogueHint.color = Color.white;
                if(dialogueRoot.activeSelf)
                {
                    dialogueHint.gameObject.SetActive(true); dialogueHint.text=StoryCutscene.Hint;
                    // Dialogue glyphs can rebuild the shared dynamic font atlas between lines.
                    dialogueHint.SetVerticesDirty();
                }
            }
            if (objectiveCard)
            {
                objective.enabled = false;
                bool show = State != Phase.Idle && State!=Phase.Defending && State!=Phase.Failed && !busy && !dialogueRoot.activeSelf;
                objectiveCard.SetActive(show);
                if (show)
                {
                    var plain = System.Text.RegularExpressions.Regex.Replace(objective.text, "<[^>]+>", "");
                    StoryObjectiveCard.Split(plain, "매장 방어", out var title, out var body);
                    objectiveTitle.text = title; objectiveBody.text = body;
                }
            }
            if (State == Phase.Idle) return;
            foreach (var bar in previous.chapter.letterbox)
                if (bar) bar.gameObject.SetActive(false);
            if (!fallbackCard)
            {
                var hud = FindFirstObjectByType<CompactHUD>();
                var order = hud ? hud.transform.Find("Order") : null;
                if (order)
                {
                    fallbackCard = order.GetComponent<CanvasGroup>();
                    if (!fallbackCard) fallbackCard = order.gameObject.AddComponent<CanvasGroup>();
                    fallbackAlpha = fallbackCard.alpha;
                }
            }
            if (fallbackCard) fallbackCard.alpha = 0;
        }
        void Lock()
        {
            if(prompt)prompt.text="";
            if (locked) return; locked = true; move = player.GetComponent<PlayerMove>(); control = move.isControllable; move.isControllable = false;
            cursor = Cursor.lockState; cursorVisible = Cursor.visible;
            foreach (var b in player.GetComponentsInChildren<MonoBehaviour>(true))
                if (b is CameraMove || b is PlayerInteraction || b is PlayerInteract || b is PlayerWeapon || b is PlayerMovement)
                { suspended[b] = b.enabled; b.enabled = false; }
        }
        IEnumerator Release()
        {
            yield return null;
            while (Keyboard.current != null && (Keyboard.current.fKey.isPressed || Keyboard.current.spaceKey.isPressed)) yield return null;
            Unlock();
        }
        void Unlock()
        {
            if (!locked) return;
            if (move) move.isControllable = control;
            foreach (var b in suspended) if (b.Key) b.Key.enabled = b.Value;
            suspended.Clear(); Cursor.lockState = cursor; Cursor.visible = cursorVisible; locked = false;
        }
        void OnDisable()
        {
            StopCaptivityScore();
            StopVehicleAssault();
            convoyEngine.Stop();
            DismountM2();
            StopFarewell();
            StopAlleySequence();
            StopRearEscape();
            StopBattlePresentation();
            SetBattleCoverVisible(false);
            StopAllCoroutines(); StoryCutscene.Exit(this); Unlock();
            if(stagingFade && previous && previous.chapter.blackout)previous.chapter.blackout.color=stagingFadeOriginal;
            stagingFade=false;
            EndDialogueCamera();
            if(cinematicAgent && cinematicAgentWasEnabled) {cinematicAgent.enabled=true;cinematicAgent.Warp(cinematicAgent.transform.position);}
            cinematicAgent=null;
            if(previous && previous.chapter.mingiActor) {previous.chapter.mingiActor.walkSpeed=0;previous.chapter.mingiActor.reach=0;}
            if (dialogueRoot) dialogueRoot.SetActive(false);
            if (prompt) prompt.text = "";
            if (objectiveCard) objectiveCard.SetActive(false);
            if (fallbackCard) fallbackCard.alpha = fallbackAlpha;
            if (hintCaptured && previous && previous.chapter.skipHint) previous.chapter.skipHint.enabled = originalHintEnabled;
            foreach (var enemy in openingEnemies ?? new CitizenCombat[0]) if (enemy && enemy.isActiveAndEnabled) enemy.EndFight();
            foreach(var enemy in replacements) if(enemy) Destroy(enemy.gameObject);
            replacements.Clear(); attackers.Clear();
            coverActors.Clear();RestoreCivilians();
        }
    }
}
