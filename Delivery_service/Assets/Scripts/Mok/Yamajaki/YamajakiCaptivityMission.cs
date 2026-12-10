using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeliveryService.Mok
{
    // 야마자키 챕터 "마지막 배달과 묶인 손".
    // 골목 납치 컷신(ChpaterYamajaki.onFinalArrived)이 끝난 암전에서 이어진다.
    // ① 납치실 추궁 컷신 → ② 묶인 손 잠입(셔터 스위치) → ③ 코너 상점 셔터 밖 추격 → ④ 매장 뒷문에서 민기가 손을 풀어 준다.
    // 대사는 모두 F 다음 대사 / Space 건너뛰기이고, 대사와 시간 값은 인스펙터에서 고칠 수 있다.
    public sealed class YamajakiCaptivityMission : MonoBehaviour
    {
        public enum Phase { Idle, Interrogation, Stealth, Pressing, Chase, BackDoor, Complete }

        [System.Serializable]
        public class Line
        {
            [TextArea(1, 3)] public string text;
            [Tooltip("이 줄에서 카메라가 바라볼 대상. 비우면 그대로 둔다.")]
            public Transform look;
            public Line() { }
            public Line(string text, Transform look = null) { this.text = text; this.look = look; }
        }

        [Header("연결")]
        public ChpaterYamajaki chapter;
        public PlayerCombat player;

        [Header("미션 표시")]
        public string missionTitle = "묶인 손";
        [Tooltip("StoryObjectiveCard가 카드로 보여 주는 목표 원문")]
        public Text objective;
        [Tooltip("화면 가운데 미션 제목 카드")]
        public Text titleCard;

        [Header("납치실")]
        public GameObject roomRoot;
        [Tooltip("의자에 앉은 플레이어 자리. 방향은 정면(이현우 쪽)")]
        public Transform chairSeat;
        [Tooltip("잠입 시작 자리(일어선 자리)")]
        public Transform stealthStart;
        [Min(0)] public float seatedDrop = .5f;
        public Transform roomDoor;
        [Tooltip("방 셔터 슬랫 묶음. 위로 말려 올라간다.")]
        public Transform roomShutter;
        [Min(.5f)] public float roomShutterRise = 2.6f;
        public Transform shutterSwitch;
        [Tooltip("스위치 누르는 부분(눌리면 안으로 들어간다)")]
        public Transform switchButton;
        [Min(.5f)] public float switchReach = 1.8f;

        [Header("이현우")]
        public AftermathActor boss;
        public Transform bossStand, bossDoorway, bossGone;

        [Header("부하")]
        public AftermathActor guard;
        public Transform guardOutside, guardReport, guardPost, guardRadioFacing;
        [Tooltip("무전을 받을 때 귀에 대는 무전기")]
        public Transform walkieTalkie;

        [Header("잠입 판정")]
        [Min(1)] public float viewDistance = 26f;
        [Range(10, 90)] public float viewHalfAngle = 55f;
        [Tooltip("무전 받는 동안 등을 돌리고 있는 시간(최소~최대)")]
        public Vector2 radioAwaySeconds = new Vector2(2.5f, 4f);
        [Tooltip("중간에 돌아보는 시간")]
        [Min(.3f)] public float glanceSeconds = 1.8f;
        [Tooltip("보이고 있을 때 발각까지 걸리는 시간")]
        [Min(.1f)] public float spotSeconds = .7f;
        [Tooltip("의자 근처는 원래 서 있으라고 한 자리라 의심받지 않는다.")]
        [Min(0)] public float chairSafeRadius = 1.3f;
        public LayerMask sightBlockers = ~0;

        [Header("셔터 밖 추격 (코너 상점)")]
        [Tooltip("JJinCity 코너 상점 셔터와 같은 자리에 있는 셔터 슬랫 묶음")]
        public Transform[] cornerShutterSlats;
        [Tooltip("셔터 밖 바닥. 방향은 카트가 보이는 쪽")]
        public Transform outsideArrival;
        public Transform guardChaseStart;
        [Min(.5f)] public float guardChaseSpeed = 4.6f;
        [Min(0)] public float guardChaseDelay = .8f;
        [Tooltip("건물에서 이만큼 멀어지면 부하가 건물에서 뛰쳐나온다.")]
        [Min(1)] public float guardSpawnDistance = 10f;
        [Tooltip("모퉁이·충돌 때문에 실제로 내는 달리기 속도 비율. 부하 속도 계산에 쓴다.")]
        [Range(.6f, 1f)] public float effectiveRunFactor = .97f;
        [Tooltip("곧장 뒷문으로 달렸을 때 부하와 남는 간격(m). 작을수록 아슬아슬하다. 부하 속도는 이 값에 맞춰 플레이어보다 조금 빠르게 정해진다.")]
        [Min(0)] public float finishMargin = 2f;
        [Tooltip("뒷문 위치를 알려 주는 화면 표시")]
        public Text backDoorMarker;
        [Tooltip("골목 입구부터 뒷문까지 차례로 보여 줄 안내 지점. 가까이 가면 다음 지점이 나온다. 마지막은 뒷문.")]
        public Transform[] backDoorRoute;
        [Min(1)] public float routeReachDistance = 4f;
        [Tooltip("쫓아오는 부하 발소리 크기(공간음). 가까워질수록 커진다.")]
        [Range(0, 1)] public float chaseStepVolume = .35f;
        [Min(.3f)] public float catchDistance = 1f;
        [Tooltip("골목 철창(철문 회전축). 비우면 피날레(ChapterThreeSiege)의 alleyGate를 쓴다. 지나간 뒤 [F]로 닫아야 부하를 따돌린다.")]
        public Transform alleyGate;
        [Tooltip("철창 닫기 스위치. 비우면 피날레의 gateButton(안쪽 철창 닫기 스위치)을 쓴다. 없으면 철창 가운데에서 닫는다.")]
        public Transform gateButton;
        [Tooltip("철창에서 이 거리 안에 오면 안내 표시가 닫기 스위치를 가리킨다.")]
        [Min(1)] public float gateMarkerDistance = 18f;
        [Min(1)] public float gateReachDistance = 3.2f;
        [Min(.1f)] public float gateCloseSeconds = .45f;
        [TextArea(1, 2)] public string gateBlockedLine = "부하: 이런! 문 열어!";

        [Header("매장 뒷문")]
        public Transform backDoorKnock;
        public Transform backDoorLeaf;
        [Tooltip("문 회전: 닫힘 Y값과 열림 Y값")]
        public float backDoorClosedYaw = 0f, backDoorOpenYaw = -100f;
        public Transform mingiInside, mingiUntie;
        public Transform untieHands;
        public Light[] headlights;
        public Transform headlightFrom, headlightTo;
        [Tooltip("늦은 오후 햇빛 속에서도 보이도록 밝게 둔다.")]
        [Min(0)] public float headlightIntensity = 40f;
        [Tooltip("뒷문 장면 뒤 플레이어가 서는 매장 안쪽 자리")]
        public Transform insideShop;

        [Header("대사 (F 다음 대사 / Space 건너뛰기)")]
        [Min(.5f)] public float lineSeconds = 3.2f;
        public Line[] interrogation =
        {
            new Line("야마자키파 간부 이현우: 어이, 우리 금고를 잘도 털었겠다."),
            new Line("야마자키파 간부 이현우: 돈은 어디 있지? 순순히 말하면 안 아프게 죽여 주지."),
            new Line("플레이어: ...박진웅한테 물어봐."),
            new Line("이현우: 그놈이 시켰다는 건 이미 알고 있지. 그래서 네 손은 깨끗하다는 거냐?"),
            new Line("플레이어: 우리도 속았어. 일을 끝내자마자 없애려 했다고."),
            new Line("이현우: 그건 너네 사정이고. 돈부터 내놔."),
        };
        public Line[] report =
        {
            new Line("부하: 가게 확인했습니다. 다른 놈은 안에 있습니다."),
            new Line("이현우: 내가 갈 때까지 지켜봐. 뒷문도 놓치지 말고."),
        };
        public Line[] standUp = { new Line("부하: 서. 차 오면 바로 나갈 거야.") };
        [TextArea(1, 2)] public string caughtLine = "부하: 너 어디 가?";
        [TextArea(1, 2)] public string alarmLine = "부하: 야! 잡아!";
        [TextArea(1, 2)] public string chaseCaughtLine = "부하: 어딜 도망가!";
        public Line[] knock =
        {
            new Line("민기: 열어 놨는데?"),
            new Line("플레이어: 손을 못 써. 좀 열어."),
        };
        public Line[] untie = { new Line("플레이어: 이현우이 여기로 오고 있어.") };

        [Header("다음 장면")]
        [Tooltip("민기와 매장에서 포위되는 장면(피날레)을 연결한다.")]
        public UnityEvent onSiege;

        public Phase State { get; private set; } = Phase.Idle;
        public float Suspicion { get; private set; }
        public bool GuardWatching => guardWatching;
        public int Retries { get; private set; }

        readonly StoryCutscene.LineSkip skip = new StoryCutscene.LineSkip();
        readonly List<Renderer> hiddenHeld = new List<Renderer>();
        Vector3[] cornerSlatRest;
        Vector3 roomShutterRest;
        bool guardWatching, cameraLocked, pressing;
        float guardTimer, chaseRepath, chaseStartsAt;
        bool guardReleased;
        // 철창: 처음 회전값(열림)을 기억해 추격을 다시 할 때와 뒷문 장면에서 되돌린다(피날레가 열린 철창에서 시작한다).
        Quaternion gateOpen; bool gateKnown, gateClosed, gateClosing, guardBlocked; Coroutine gateRoutine;
        int routeIndex;
        float nextStepAt; bool leftFoot;
        AudioClip[] chaseSteps;
        Text moneyText, moneyPopup;
        AudioSource sfx, loop, steps;
        AudioClip ring, metal, knockClip, tire, ropeDrop, thump, step, radioChirp;
        NavMeshAgent guardAgent;
        Camera View => player ? (player.View ? player.View : player.GetComponentInChildren<Camera>(true)) : null;
        // 골목 납치 컷신은 플레이어 카메라를 바닥(쓰러진 시점)으로 옮겨 둔다. 원래 눈높이 위치를 기억해 되돌린다.
        Vector3 viewRestPosition; bool viewRestKnown;
        void ResetView(float pitch = 0)
        {
            var cam = View; if (!cam) return;
            if (viewRestKnown) cam.transform.localPosition = viewRestPosition;
            // 기록이 없으면(이 장면부터 바로 시작) 전술 자세 피벗 아래의 기본 자리(0)로 둔다.
            else if (cam.transform.parent && player && cam.transform.parent != player.transform) cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        void Awake()
        {
            if (!chapter) chapter = FindFirstObjectByType<ChpaterYamajaki>(FindObjectsInactive.Include);
            if (chapter && chapter.player && !player) player = chapter.player.GetComponent<PlayerCombat>();
            if (!player) player = FindFirstObjectByType<PlayerCombat>(FindObjectsInactive.Include);
            if (chapter) chapter.onFinalArrived.AddListener(Begin);
            if (roomShutter) roomShutterRest = roomShutter.localPosition;
            if (cornerShutterSlats != null) { cornerSlatRest = new Vector3[cornerShutterSlats.Length]; for (int i = 0; i < cornerShutterSlats.Length; i++) if (cornerShutterSlats[i]) cornerSlatRest[i] = cornerShutterSlats[i].localPosition; }
            if (guard) guardAgent = guard.GetComponent<NavMeshAgent>();
            if (guardAgent) guardAgent.enabled = false;
            foreach (var l in headlights) if (l) l.enabled = false;
            if (titleCard) titleCard.gameObject.SetActive(false);
            if (objective) objective.text = "";
            StoryObjectiveCard.Bind(objective, missionTitle);
            // 뒷문 안내 표시는 챕터 마커와 같은 모양을 복제해 쓴다.
            if (!backDoorMarker && chapter && chapter.marker && objective)
            {
                backDoorMarker = Instantiate(chapter.marker, objective.transform.parent);
                backDoorMarker.name = "매장 뒷문 안내 표시";
                var cue = backDoorMarker.GetComponent<StoryInteractionCue>(); if (cue) DestroyImmediate(cue);
                backDoorMarker.gameObject.SetActive(false);
            }
            // 이 챕터는 이야기 진행이라 오른쪽 아래 돈 표시를 쓰지 않는다(JJinCity 이야기 모드와 같게).
            var income = FindFirstObjectByType<IncomeFeedback>(FindObjectsInactive.Include);
            if (income) { moneyText = income.balanceText; moneyPopup = income.popupText; }
            HideMoney();
            SetActors(false);

            sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.spatialBlend = 0;
            loop = gameObject.AddComponent<AudioSource>(); loop.playOnAwake = false; loop.loop = true; loop.spatialBlend = 0;
            ring = Tone("무전 호출음", new[] { 1250f, 0f, 1250f, 0f, 1250f }, .09f, .25f);
            radioChirp = Noise("무전 잡음", .35f, .5f, 2400f);
            metal = Impact("철창 닫힘", 70f, .35f, .9f, 1); // 닫히는 순간 한 번만 둔탁하게 울린다
            knockClip = Impact("노크", 120f, .12f, .7f, 3);
            tire = Tire("타이어 마찰음", 1.6f);
            ropeDrop = Impact("밧줄 풀림", 260f, .08f, .35f, 1);
            thump = Impact("버튼", 180f, .1f, .6f, 1);
            step = Impact("발소리", 95f, .07f, .5f, 1);
            // 쫓아오는 발소리: 낮고 둔한 착지음과 짧은 바닥 긁힘. 좌우 발을 조금 다르게 해 단조롭지 않게 한다.
            chaseSteps = new[] { SoftStep("부하 발소리 왼발", 72f, 11), SoftStep("부하 발소리 오른발", 64f, 23) };
            if (guard)
            {
                steps = guard.gameObject.AddComponent<AudioSource>();
                steps.playOnAwake = false; steps.spatialBlend = 1; steps.minDistance = 2.5f; steps.maxDistance = 22; steps.rolloffMode = AudioRolloffMode.Logarithmic; steps.dopplerLevel = 0;
            }
        }

        void HideMoney()
        {
            if (moneyText && moneyText.enabled) moneyText.enabled = false;
            if (moneyPopup && moneyPopup.enabled) moneyPopup.enabled = false;
        }

        void OnDestroy()
        {
            if (chapter) chapter.onFinalArrived.RemoveListener(Begin);
            foreach (var c in new[] { ring, radioChirp, metal, knockClip, tire, ropeDrop, thump, step }) if (c) Destroy(c);
            if (chaseSteps != null) foreach (var c in chaseSteps) if (c) Destroy(c);
        }

        // ChpaterYamajaki 골목 납치가 완전히 암전된 뒤 호출된다.
        public void Begin()
        {
            if (State != Phase.Idle) return;
            StopAllCoroutines();
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Prepare();
            yield return Interrogation();
            yield return BeginStealth(true);
        }

        // ───────── 준비: 골목 연출을 정리하고 납치실 의자에 앉힌다 ─────────
        void Prepare()
        {
            if (chapter)
            {
                if (chapter.attacker) chapter.attacker.gameObject.SetActive(false);
                if (chapter.fakeCustomer) chapter.fakeCustomer.gameObject.SetActive(false);
                if (chapter.counterBox) chapter.counterBox.SetActive(false);
                if (chapter.cinematicRoot) chapter.cinematicRoot.SetActive(true);
                // 이 장면은 실제 플레이어 시점으로 진행한다. 오프닝용 영화 카메라와 대역은 끈다.
                if (chapter.cinemaCamera) chapter.cinemaCamera.SetActive(false);
                if (chapter.cinematicOnlyObjects != null) foreach (var o in chapter.cinematicOnlyObjects) if (o) o.SetActive(false);
                if (chapter.cutscenePlayer) chapter.cutscenePlayer.gameObject.SetActive(false);
            }
            if (player) player.gameObject.SetActive(true);
            // 배달 미션 카드·마커·돈 표시는 이 장면에서 쓰지 않는다.
            if (chapter)
            {
                if (chapter.objectiveText) chapter.objectiveText.gameObject.SetActive(false);
                if (chapter.marker) chapter.marker.gameObject.SetActive(false);
                if (chapter.gameplayCanvas) chapter.gameplayCanvas.SetActive(false);
            }
            if (roomRoot) roomRoot.SetActive(true);
            SetActors(true);
            HideHeldWeapon(true);
            SetGameplay(false);
            PlacePlayer(chairSeat, -seatedDrop);
            ResetView();
            if (boss && bossStand) boss.transform.SetPositionAndRotation(bossStand.position, bossStand.rotation);
            if (guard && guardOutside) { guard.gameObject.SetActive(true); guard.transform.SetPositionAndRotation(guardOutside.position, guardOutside.rotation); }
            if (roomDoor) roomDoor.localRotation = Quaternion.identity;
            if (roomShutter) roomShutter.localPosition = roomShutterRest;
            if (switchButton) switchButton.localPosition = Vector3.zero;
            if (walkieTalkie) walkieTalkie.gameObject.SetActive(false);
            ResetCornerShutter();
            if (backDoorLeaf) backDoorLeaf.localRotation = Quaternion.Euler(0, backDoorOpenYaw, 0);
            Suspicion = 0;
            Frame(false);
        }

        // ───────── ① 추궁 ─────────
        IEnumerator Interrogation()
        {
            State = Phase.Interrogation;
            skip.Skipping = false;
            StoryCutscene.Enter(this);
            Frame(true);
            Speak("");
            // 감긴 눈이 천천히 뜨인다.
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 1.6f);
                SetEyelids(1 - k); Blackout(1 - k);
                LookAt(boss ? Head(boss) : null, .25f);
                yield return null;
            }
            SetEyelids(0); Blackout(0);

            yield return Lines(interrogation, boss ? Head(boss) : null);

            // 부하가 들어와 보고한다.
            if (!skip.Skipping)
            {
                StartCoroutine(SwingDoor(roomDoor, 0, -95, .6f));
                yield return Walk(guard, guardReport, 2.1f, Head(guard));
            }
            else Place(guard, guardReport);
            if (guard && boss) { guard.lookTarget = Head(boss); guard.lookWeight = .7f; }
            if (boss && guard) { boss.lookTarget = Head(guard); boss.lookWeight = .7f; }
            yield return Lines(report, guard ? Head(guard) : null);

            // 이현우은 부하 한 명에게 플레이어를 넘기고 매장으로 떠난다.
            if (boss) { boss.lookTarget = null; boss.lookWeight = 0; }
            if (!skip.Skipping)
            {
                yield return Walk(boss, bossDoorway, 2.2f, Head(boss));
            }
            if (boss) boss.gameObject.SetActive(false);
            StartCoroutine(SwingDoor(roomDoor, -95, 0, .5f));

            // 미션 제목 카드
            yield return TitleCard("미션 · " + missionTitle);

            // 부하가 플레이어를 의자에서 일으킨다.
            if (guard) { guard.lookTarget = View ? View.transform : null; guard.lookWeight = .8f; }
            if (!skip.Skipping) yield return Walk(guard, guardPost, 2f, Head(guard));
            else Place(guard, guardPost);
            yield return Lines(standUp, guard ? Head(guard) : null);
            yield return StandUp();

            // 무전이 울리고 부하가 고개를 돌려 대답한다.
            if (sfx && ring) sfx.PlayOneShot(ring, .5f);
            yield return Wait(.5f);
            TurnGuardAway(true);
            Speak("");
            Frame(false);
            StoryCutscene.Exit(this);
            skip.Skipping = false;
        }

        IEnumerator StandUp()
        {
            if (!player) yield break;
            Vector3 from = player.transform.position;
            Vector3 to = stealthStart ? stealthStart.position + Vector3.up * PlayerFootOffset() : from + Vector3.up * seatedDrop;
            Quaternion rotFrom = player.transform.rotation, rotTo = stealthStart ? stealthStart.rotation : rotFrom;
            for (float t = 0; t < .9f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / .9f);
                player.transform.SetPositionAndRotation(Vector3.Lerp(from, to, k), Quaternion.Slerp(rotFrom, rotTo, k));
                yield return null;
            }
            player.transform.SetPositionAndRotation(to, rotTo);
        }

        // ───────── ② 묶인 손 잠입 ─────────
        IEnumerator BeginStealth(bool first)
        {
            State = Phase.Stealth;
            Suspicion = 0;
            if (!first)
            {
                PlacePlayer(stealthStart, 0);
                Place(guard, guardPost);
                TurnGuardAway(true);
                if (roomShutter) roomShutter.localPosition = roomShutterRest;
            }
            SetObjective("묶인 손 · 들키지 않고 셔터 스위치에 닿기");
            SetGameplay(true);
            guardTimer = Random.Range(radioAwaySeconds.x, radioAwaySeconds.y) + (first ? 1f : 2.5f);
            yield break;
        }

        // 시민 NPC가 철창 안쪽 골목으로 들어오지 못하게 닫힌 철창 자리를 길찾기에서 막는다.
        // 추격 중 철창이 열려 있을 때만 풀어 부하의 길과 뒷문 거리 계산을 그대로 둔다.
        UnityEngine.AI.NavMeshObstacle gateBlocker; bool gateBlockerTried;
        void SyncGateBlocker()
        {
            if (!gateBlocker)
            {
                if (gateBlockerTried) return; gateBlockerTried = true;
                if (!Gate || !Gate.parent) return;
                var g = new GameObject("철창 NPC 출입 차단");
                g.transform.SetParent(Gate.parent, false); g.transform.localPosition = Gate.localPosition; g.transform.localRotation = Quaternion.identity;
                gateBlocker = g.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                gateBlocker.shape = UnityEngine.AI.NavMeshObstacleShape.Box; gateBlocker.carving = true;
                gateBlocker.center = new Vector3(0, 1, 1.9f); gateBlocker.size = new Vector3(.4f, 2, 3.8f);
            }
            gateBlocker.enabled = State != Phase.Chase || gateClosed;
        }

        void Update()
        {
            SyncGateBlocker();
            // 납치 컷신이 카메라를 옮기기 전, 평소 조작 중의 카메라 위치를 계속 기억해 둔다.
            // (전술 자세 피벗이 실행 중에 카메라 위에 끼어들므로 씬 시작 값은 쓰지 않는다.)
            if (State == Phase.Idle && chapter && player && player.gameObject.activeInHierarchy && View
                && chapter.CurrentStage != ChpaterYamajaki.Stage.Abducted && chapter.CurrentStage != ChpaterYamajaki.Stage.ArrivedFinal)
            { viewRestPosition = View.transform.localPosition; viewRestKnown = true; }
            HidePhoneDuringAbduction(chapter && chapter.CurrentStage == ChpaterYamajaki.Stage.Abducted);
            if (Time.timeScale <= 0) return;
            if (State == Phase.Stealth) UpdateStealth();
            else if (State == Phase.Chase) UpdateChase();
            UpdateBackDoorMarker();
            HideMoney();
        }

        // 골목 납치 컷신(ChpaterYamajaki) 동안 손에 든 핸드폰이 공중에 떠 보이지 않게 모델과 화면을 끈다.
        readonly List<Component> hiddenPhone = new List<Component>();
        void HidePhoneDuringAbduction(bool hide)
        {
            if (!hide) { foreach (var c in hiddenPhone) { if (c is Renderer r && r) r.enabled = true; else if (c is Canvas cv && cv) cv.enabled = true; } hiddenPhone.Clear(); return; }
            if (hiddenPhone.Count > 0 || !player) return;
            var phone = player.GetComponentInChildren<PhoneController>(true);
            if (!phone || !phone.VisualRoot) return;
            foreach (var r in phone.VisualRoot.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; hiddenPhone.Add(r); }
            foreach (var cv in phone.VisualRoot.GetComponentsInChildren<Canvas>(true)) if (cv.enabled) { cv.enabled = false; hiddenPhone.Add(cv); }
        }

        void UpdateStealth()
        {
            // 무전에 대답하는 동안 등을 돌리고, 사이사이 방 쪽을 돌아본다.
            guardTimer -= Time.deltaTime;
            if (guardTimer <= 0)
            {
                TurnGuardAway(guardWatching);
                guardTimer = guardWatching ? Random.Range(radioAwaySeconds.x, radioAwaySeconds.y) : glanceSeconds;
            }
            RotateGuardToward(guardWatching ? (player ? player.transform.position : guard.transform.position + guard.transform.forward) : (guardRadioFacing ? guard.transform.position + guardRadioFacing.forward : guard.transform.position - guard.transform.forward), 5f);

            bool seen = guardWatching && CanGuardSee();
            Suspicion = Mathf.Clamp01(Suspicion + (seen ? Time.deltaTime / spotSeconds : -Time.deltaTime * .6f));
            if (Suspicion >= 1) { StartCoroutine(Caught()); return; }

            if (NearSwitch() && PrologueKeyboard.Pressed(Key.F)) StartCoroutine(PressSwitch());
        }

        bool CanGuardSee()
        {
            if (!guard || !player) return false;
            Vector3 feet = player.transform.position;
            if (chairSeat && Flat(feet - chairSeat.position).magnitude < chairSafeRadius) return false;
            Vector3 eye = Head(guard).position;
            // 부하의 시선은 플레이어 머리(눈높이)를 본다. 낮은 상자 뒤에서는 웅크려야(Ctrl) 머리가 가려진다.
            Vector3 body = View ? View.transform.position : feet + Vector3.up * 2f;
            Vector3 to = body - eye;
            if (to.magnitude > viewDistance) return false;
            if (Vector3.Angle(Flat(guard.transform.forward), Flat(to)) > viewHalfAngle) return false;
            foreach (var hit in Physics.RaycastAll(eye, to.normalized, to.magnitude - .2f, sightBlockers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(player.transform) || hit.transform.IsChildOf(guard.transform)) continue;
                return false;
            }
            return true;
        }

        bool NearSwitch()
        {
            if (!shutterSwitch || !View) return false;
            Vector3 to = shutterSwitch.position - View.transform.position;
            return to.magnitude < switchReach && Vector3.Angle(View.transform.forward, to) < 40;
        }

        IEnumerator Caught()
        {
            State = Phase.Pressing;
            Retries++;
            SetGameplay(false);
            TurnGuardAway(false);
            StoryCutscene.Enter(this);
            Frame(true);
            Speak(caughtLine);
            LookAt(Head(guard), 1);
            yield return Wait(1.1f);
            yield return Fade(0, 1, .45f);
            Speak("");
            Frame(false);
            StoryCutscene.Exit(this);
            // 심문을 반복하지 않고 잠입 시작점에서 다시 한다.
            yield return BeginStealth(false);
            ResetView();
            yield return Fade(1, 0, .6f);
        }

        // ───────── 스위치 → 셔터 → 셔터 밖 ─────────
        IEnumerator PressSwitch()
        {
            if (pressing) yield break;
            pressing = true;
            State = Phase.Pressing;
            SetGameplay(false);
            SetObjective("");
            // 묶인 손으로 버튼을 누른다: 몸을 숙여 버튼 쪽으로 다가간다.
            Quaternion camFrom = View.transform.rotation;
            Quaternion camTo = Quaternion.LookRotation(shutterSwitch.position - View.transform.position);
            Vector3 bodyFrom = player.transform.position;
            Vector3 bodyTo = bodyFrom + Flat(shutterSwitch.position - bodyFrom).normalized * Mathf.Max(0, Flat(shutterSwitch.position - bodyFrom).magnitude - .75f);
            for (float t = 0; t < .45f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / .45f);
                View.transform.rotation = Quaternion.Slerp(camFrom, camTo, k);
                player.transform.position = Vector3.Lerp(bodyFrom, bodyTo, k);
                yield return null;
            }
            if (sfx && thump) sfx.PlayOneShot(thump, .8f);
            if (switchButton) switchButton.localPosition = new Vector3(0, 0, .03f); // 벽 쪽(+Z)으로 눌린다
            yield return Wait(.15f);

            // 셔터가 들린다. 잠입 판정 종료.
            StartCoroutine(RaiseRoomShutter(1.6f));
            StoryCutscene.Enter(this);
            Frame(true);
            // 셔터가 들리는 모습을 잠깐 보고, 소리에 돌아본 부하 쪽으로 고개를 돌린다.
            var shutterView = roomShutter ? roomShutter.position + Vector3.up * 1.3f : shutterSwitch.position;
            for (float t = 0; t < .7f; t += Time.deltaTime) { var d = shutterView - View.transform.position; View.transform.rotation = Quaternion.Slerp(View.transform.rotation, Quaternion.LookRotation(d), .1f); yield return null; }
            TurnGuardAway(false);
            Speak(alarmLine);
            for (float t = 0; t < .6f; t += Time.deltaTime) { LookAt(Head(guard), .12f); yield return null; }
            yield return Wait(.5f);

            // 짧은 암전.
            yield return Fade(0, 1, .4f);
            Speak("");
            Frame(false);
            StoryCutscene.Exit(this);
            if (roomRoot) roomRoot.SetActive(false);
            BeginChaseScene();
            yield return Fade(1, 0, .55f);
            pressing = false;
        }

        IEnumerator RaiseRoomShutter(float seconds)
        {
            if (!roomShutter) yield break;
            Vector3 from = roomShutterRest, to = roomShutterRest + Vector3.up * roomShutterRise;
            for (float t = 0; t < seconds; t += Time.deltaTime) { roomShutter.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, t / seconds)); yield return null; }
            roomShutter.localPosition = to;
        }

        // ───────── ③ 추격 ─────────
        void BeginChaseScene()
        {
            State = Phase.Chase;
            PlacePlayer(outsideArrival, 0);
            ResetView();
            // 부하는 건물 안에 있다가 플레이어가 조금 멀어지면 뛰쳐나온다.
            guardReleased = false;
            routeIndex = 0;
            ResetGate();
            if (guardAgent && guardAgent.enabled) guardAgent.enabled = false;
            if (guard) guard.gameObject.SetActive(false);
            // 두드려야 하는 뒷문은 닫아 둔다.
            if (backDoorLeaf) backDoorLeaf.localRotation = Quaternion.Euler(0, backDoorClosedYaw, 0);
            SetObjective("묶인 손 · 붙잡히지 않고 매장 뒷문으로 가기");
            SetGameplay(true);
        }

        void UpdateChase()
        {
            if (!player) return;
            if (!guardReleased && outsideArrival && Flat(player.transform.position - outsideArrival.position).magnitude >= guardSpawnDistance) ReleaseGuard();
            if (CanCloseGate() && PrologueKeyboard.Pressed(Key.F)) { gateRoutine = StartCoroutine(CloseGate()); return; }
            bool atDoor = backDoorKnock && Flat(player.transform.position - backDoorKnock.position).magnitude < 1.8f;
            if (guardReleased && guard && guardAgent && guardAgent.enabled && guardAgent.isOnNavMesh)
            {
                guardAgent.isStopped = false;
                // 철창에 막힌 부하는 철창 앞까지만 온다. 철창을 안 닫고 뒷문에 오면 부하가 전력으로 덮친다.
                if (guardBlocked) { if (Time.time >= chaseRepath) { chaseRepath = Time.time + .5f; guardAgent.SetDestination(GuardSideOfGate()); } }
                else if (Time.time >= chaseRepath) { chaseRepath = Time.time + .2f; guardAgent.SetDestination(player.transform.position); }
                if (atDoor && !gateClosed && !guardBlocked) guardAgent.speed = Mathf.Max(guardAgent.speed, PlayerRunSpeed() + 4);
                float speed = guardAgent.velocity.magnitude;
                guard.walkSpeed = speed;
                // 달리는 속도에 맞춰 발을 딛는다(보폭 약 2m). 등 뒤에서 점점 가까워지는 소리로 긴장감을 준다.
                if (steps && chaseSteps != null && speed > .8f && Time.time >= nextStepAt)
                {
                    nextStepAt = Time.time + Mathf.Clamp(2f / speed, .26f, .5f);
                    leftFoot = !leftFoot;
                    steps.pitch = Random.Range(.94f, 1.04f);
                    steps.PlayOneShot(chaseSteps[leftFoot ? 0 : 1], chaseStepVolume * Random.Range(.85f, 1f) * SuppliedAudio.Volume);
                }
                if (!guardBlocked && Flat(guard.transform.position - player.transform.position).magnitude < catchDistance) { StartCoroutine(ChaseCaught()); return; }
            }
            // 철창을 닫지 않았으면 문을 두드릴 틈 없이 붙잡힌다.
            if (atDoor && (gateClosed || !Gate) && PrologueKeyboard.Pressed(Key.F))
                StartCoroutine(BackDoor());
        }

        Transform Gate
        {
            get
            {
                if (!alleyGate || !gateButton) { var siege = FindFirstObjectByType<DeliveryService.Yun.ChapterThreeSiege>(FindObjectsInactive.Include); if (siege) { if (!alleyGate) alleyGate = siege.alleyGate; if (!gateButton) gateButton = siege.gateButton; } }
                if (alleyGate && !gateKnown) { gateOpen = alleyGate.localRotation; gateKnown = true; }
                return alleyGate;
            }
        }
        // 철창 가운데(회전축에서 닫힌 문짝 방향으로 문 폭의 절반).
        Vector3 GateCenter => Gate ? Gate.parent.TransformPoint(Gate.localPosition + Vector3.forward * 1.9f) : Vector3.zero;
        // 닫힌 철창 면에서 부하 쪽으로 1.2m 떨어진 자리.
        Vector3 GuardSideOfGate()
        {
            var normal = Flat(Gate.parent ? Gate.parent.TransformDirection(Vector3.right) : Vector3.right).normalized;
            return GateCenter + normal * (Vector3.Dot(guard.transform.position - GateCenter, normal) >= 0 ? 1.2f : -1.2f);
        }
        // 뒷문까지 남은 길이 철창보다 짧으면 철창을 지나온 것이다.
        bool PastGate(Vector3 at) => backDoorKnock && PathLength(at, backDoorKnock.position) < PathLength(GateCenter, backDoorKnock.position) - .5f;
        bool CanCloseGate() => State == Phase.Chase && Gate && !gateClosed && !gateClosing && player && Flat(player.transform.position - GateSwitch).magnitude < gateReachDistance && PastGate(player.transform.position);
        Vector3 GateSwitch => Gate && gateButton ? gateButton.position : GateCenter;

        void ResetGate()
        {
            if (gateRoutine != null) { StopCoroutine(gateRoutine); gateRoutine = null; }
            gateClosed = gateClosing = guardBlocked = false;
            if (Gate) { Gate.localRotation = gateOpen; Physics.SyncTransforms(); }
        }

        IEnumerator CloseGate()
        {
            gateClosing = true;
            // 부하가 아직 철창 앞쪽이면 막힌다. 이미 지나왔으면 닫아도 소용없다.
            guardBlocked = !guardReleased || !guard || !PastGate(guard.transform.position);
            var from = Gate.localRotation;
            for (float t = 0; t < gateCloseSeconds; t += Time.deltaTime) { Gate.localRotation = Quaternion.Slerp(from, Quaternion.identity, Mathf.SmoothStep(0, 1, t / gateCloseSeconds)); yield return null; }
            Gate.localRotation = Quaternion.identity; Physics.SyncTransforms();
            if (sfx && metal) sfx.PlayOneShot(metal, SuppliedAudio.Volume);
            gateClosed = true; gateClosing = false;
            if (guardBlocked && State == Phase.Chase) Speak(gateBlockedLine);
            yield return new WaitForSeconds(2.5f);
            if (State == Phase.Chase) Speak("");
        }

        // 건물에서 부하가 뛰쳐나온다. 속도는 곧장 뒷문으로 뛰면 finishMargin만큼 앞서 도착하도록, 플레이어 달리기보다 조금 빠르게 정한다.
        void ReleaseGuard()
        {
            guardReleased = true;
            if (!guard || !guardChaseStart || !player) return;
            guard.gameObject.SetActive(true);
            TurnGuardAway(false);
            if (walkieTalkie) walkieTalkie.gameObject.SetActive(false);
            guard.reach = 0; guard.lookTarget = View ? View.transform : null; guard.lookWeight = .6f;
            Place(guard, guardChaseStart);
            if (!guardAgent || !NavMesh.SamplePosition(guard.transform.position, out var hit, 3, NavMesh.AllAreas)) return;
            guardAgent.enabled = true; guardAgent.Warp(hit.position);
            float run = PlayerRunSpeed();
            float lead = PathLength(hit.position, player.transform.position);
            float remaining = backDoorKnock ? PathLength(player.transform.position, backDoorKnock.position) : 40f;
            float closing = Mathf.Max(.5f, lead - catchDistance - finishMargin);
            // 부하는 항상 플레이어 최고 속도보다 조금 빠르다. 실제로 곧장 달렸을 때(effectiveRunFactor) finishMargin만큼 남도록 맞춘다.
            float pace = run * effectiveRunFactor;
            guardAgent.speed = Mathf.Max(run + .15f, pace + closing / Mathf.Max(1f, remaining / pace));
            // 움직이는 목표에 다가갈 때 감속하지 않게 한다(감속하면 실제 속도가 설정보다 낮아진다).
            guardAgent.autoBraking = false;
            guardAgent.acceleration = 40; guardAgent.angularSpeed = 900; guardAgent.stoppingDistance = .2f; guardAgent.isStopped = false;
            guardAgent.SetDestination(player.transform.position);
        }

        float PlayerRunSpeed()
        {
            var move = player ? player.GetComponent<PlayerMove>() : null;
            var field = typeof(PlayerMove).GetField("runSpeed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return move && field != null ? (float)field.GetValue(move) : 6f;
        }

        static float PathLength(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out var a, 3, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 3, NavMesh.AllAreas)) return Vector3.Distance(from, to);
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.corners.Length < 2) return Vector3.Distance(from, to);
            float length = 0; for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return length;
        }

        // 추격 중에는 매장 뒷문을 화면 표시로 안내한다.
        void UpdateBackDoorMarker()
        {
            if (!backDoorMarker) return;
            bool show = State == Phase.Chase && backDoorKnock && View;
            backDoorMarker.gameObject.SetActive(show);
            if (!show) return;
            var group = backDoorMarker.GetComponent<CanvasGroup>(); if (group) group.alpha = 1;
            // 가까이 간 안내 지점은 넘기고 다음 지점을 보여 준다(뒤쪽 지점에 먼저 닿아도 그 다음으로 넘어간다).
            int count = backDoorRoute != null ? backDoorRoute.Length : 0;
            for (int i = count - 1; i >= routeIndex; i--)
                if (backDoorRoute[i] && Flat(player.transform.position - backDoorRoute[i].position).magnitude < routeReachDistance) { routeIndex = i + 1; break; }
            bool atDoor = routeIndex >= count;
            Vector3 target = atDoor ? backDoorKnock.position : backDoorRoute[routeIndex].position + Vector3.up * 1.6f;
            if (atDoor) target += Vector3.up * 1.6f;
            string label = atDoor ? "매장 뒷문" : routeIndex == 0 ? "골목 입구" : "골목";
            // 철창 근처에서는 닫기 스위치를 가리킨다.
            if (Gate && !gateClosed && !gateClosing && Flat(player.transform.position - GateCenter).magnitude < gateMarkerDistance) { target = GateSwitch + Vector3.up * .3f; label = "철창 닫기 스위치 [F]"; }
            StoryTargetDiamond.Place(backDoorMarker, View, target, player.transform.position, label);
        }

        IEnumerator ChaseCaught()
        {
            State = Phase.Pressing;
            Retries++;
            SetGameplay(false);
            if (guardAgent && guardAgent.enabled) guardAgent.isStopped = true;
            guard.walkSpeed = 0;
            StoryCutscene.Enter(this);
            Frame(true);
            Speak(chaseCaughtLine);
            LookAt(Head(guard), 1);
            yield return Wait(1f);
            yield return Fade(0, 1, .45f);
            Speak(""); Frame(false); StoryCutscene.Exit(this);
            BeginChaseScene();
            yield return Fade(1, 0, .55f);
        }

        // ───────── ④ 매장 뒷문 ─────────
        IEnumerator BackDoor()
        {
            State = Phase.BackDoor;
            SetGameplay(false);
            SetObjective("");
            // 부하는 모퉁이 너머에서 놓쳤다.
            if (guardAgent && guardAgent.enabled) { guardAgent.isStopped = true; guardAgent.enabled = false; }
            if (guard) guard.gameObject.SetActive(false);
            ResetGate();
            skip.Skipping = false;
            StoryCutscene.Enter(this);
            Frame(true);

            // 민기는 문 안쪽에 있다. 문은 닫혀 있다.
            var mingi = chapter ? chapter.mingiActor : null;
            var mingiAgent = mingi ? mingi.GetComponent<NavMeshAgent>() : null;
            bool agentWas = mingiAgent && mingiAgent.enabled;
            if (mingiAgent) mingiAgent.enabled = false;
            if (mingi) { mingi.gameObject.SetActive(true); Place(mingi, mingiInside); mingi.walkSpeed = 0; }
            if (backDoorLeaf) backDoorLeaf.localRotation = Quaternion.Euler(0, backDoorClosedYaw, 0);

            // 문 앞으로 서서 두드린다.
            Vector3 from = player.transform.position; Quaternion rotFrom = player.transform.rotation;
            Vector3 to = backDoorKnock.position + Vector3.up * PlayerFootOffset();
            for (float t = 0; t < .5f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / .5f);
                player.transform.SetPositionAndRotation(Vector3.Lerp(from, to, k), Quaternion.Slerp(rotFrom, backDoorKnock.rotation, k));
                View.transform.localRotation = Quaternion.Slerp(View.transform.localRotation, Quaternion.identity, k);
                yield return null;
            }
            for (int i = 0; i < 3; i++) { if (sfx && knockClip) sfx.PlayOneShot(knockClip, .9f); yield return Wait(.28f); }

            yield return Lines(knock, null);

            // 민기가 문을 연다.
            yield return SwingDoor(backDoorLeaf, backDoorClosedYaw, backDoorOpenYaw, .7f);
            if (mingi) { mingi.lookTarget = View.transform; mingi.lookWeight = .8f; }
            if (!skip.Skipping && mingi && mingiUntie) yield return Walk(mingi, mingiUntie, 1.1f, Head(mingi));
            else Place(mingi, mingiUntie);
            // 묶인 손을 보고 바로 풀어 준다.
            if (mingi && untieHands)
            {
                mingi.leftContact = mingi.rightContact = untieHands;
                for (float t = 0; t < .7f; t += Time.deltaTime) { mingi.reach = Mathf.SmoothStep(0, 1, t / .7f); LookAt(Head(mingi), .05f); yield return null; }
                if (sfx && ropeDrop) sfx.PlayOneShot(ropeDrop, .9f);
                yield return Wait(.5f);
                for (float t = 0; t < .5f; t += Time.deltaTime) { mingi.reach = 1 - t / .5f; yield return null; }
                mingi.reach = 0;
            }
            yield return Lines(untie, mingi ? Head(mingi) : null);

            // 민기가 대답하려는 순간 밖에서 타이어 소리. 헤드라이트가 뒷문 유리를 훑고 멈춘다.
            if (sfx && tire) sfx.PlayOneShot(tire, .8f);
            foreach (var l in headlights) if (l) { l.enabled = true; l.intensity = 0; }
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 1.6f);
                foreach (var l in headlights) if (l && headlightFrom && headlightTo)
                {
                    l.transform.rotation = Quaternion.Slerp(headlightFrom.rotation, headlightTo.rotation, k);
                    l.intensity = Mathf.Lerp(0, headlightIntensity, Mathf.Clamp01(t * 2));
                }
                if (mingi) { mingi.lookTarget = headlights.Length > 0 && headlights[0] ? headlights[0].transform : headlightTo; mingi.lookWeight = k; }
                // 빛은 등 뒤에서 들어와 문과 민기를 훑는다. 시선은 민기에게 둔다.
                if (mingi) LookAt(Head(mingi), .04f);
                yield return null;
            }
            yield return Wait(1.2f);

            // 매장이 포위되며 다음 장면으로.
            yield return Fade(0, 1, .8f);
            foreach (var l in headlights) if (l) l.enabled = false;
            Speak(""); Frame(false); StoryCutscene.Exit(this);
            if (mingi) { mingi.lookTarget = null; mingi.lookWeight = 0; }
            if (mingiAgent && agentWas) { mingiAgent.enabled = true; if (mingi) mingiAgent.Warp(mingi.transform.position); }
            if (backDoorLeaf) backDoorLeaf.localRotation = Quaternion.Euler(0, backDoorClosedYaw, 0);
            // 손이 풀렸으니 무기와 상호작용을 돌려준다.
            HideHeldWeapon(false);
            PlacePlayer(insideShop ? insideShop : backDoorKnock, 0);
            State = Phase.Complete;
            SetActors(false);
            if (roomRoot) roomRoot.SetActive(false);
            onSiege?.Invoke();
            SetObjective(onSiege != null && onSiege.GetPersistentEventCount() > 0 ? "" : "포위된 매장 · 민기와 함께 버티기 (다음 장면 연결 예정)");
            SetGameplay(true, true);
            yield return Fade(1, 0, .8f);
        }

        // 발표용 치트: 잠입은 스위치를 누른 장면으로, 추격은 뒷문 장면으로 넘긴다. 연출 중에는 쓰지 않는다.
        public bool DeveloperComplete()
        {
            if (State == Phase.Stealth && !pressing) { StartCoroutine(PressSwitch()); return true; }
            if (State == Phase.Chase) { if (gateRoutine != null) { StopCoroutine(gateRoutine); gateRoutine = null; } StartCoroutine(BackDoor()); return true; }
            return false;
        }

        // ───────── 공통 ─────────
        IEnumerator Lines(Line[] lines, Transform defaultLook)
        {
            if (lines == null) yield break;
            foreach (var line in lines)
            {
                if (skip.Skipping) break;
                Speak(line.text);
                var look = line.look ? line.look : defaultLook;
                var wait = StoryCutscene.WaitLine(lineSeconds, skip);
                while (wait.MoveNext()) { if (look) LookAt(look, .06f); yield return wait.Current; }
            }
            Speak("");
        }

        IEnumerator TitleCard(string text)
        {
            if (!titleCard || skip.Skipping) yield break;
            titleCard.text = text;
            titleCard.gameObject.SetActive(true);
            var c = titleCard.color;
            for (float t = 0; t < 2.2f && !skip.Skipping; t += Time.deltaTime)
            {
                c.a = Mathf.Clamp01(t / .35f) * Mathf.Clamp01((2.2f - t) / .4f);
                titleCard.color = c;
                if (StoryCutscene.SkipPressed()) skip.Skipping = true;
                yield return null;
            }
            titleCard.gameObject.SetActive(false);
        }

        IEnumerator Walk(AftermathActor actor, Transform target, float speed, Transform cameraLook)
        {
            if (!actor || !target) yield break;
            actor.gameObject.SetActive(true);
            var body = actor.transform;
            for (float guardTime = 0; guardTime < 12f; guardTime += Time.deltaTime)
            {
                Vector3 to = target.position - body.position; to.y = 0;
                if (to.magnitude < .08f || skip.Skipping) break;
                body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(to), Time.deltaTime * 8);
                body.position = Vector3.MoveTowards(body.position, new Vector3(target.position.x, body.position.y, target.position.z), speed * Time.deltaTime);
                actor.walkSpeed = speed;
                if (cameraLook) LookAt(cameraLook, .05f);
                yield return null;
            }
            actor.walkSpeed = 0;
            for (float t = 0; t < .35f && !skip.Skipping; t += Time.deltaTime) { body.rotation = Quaternion.Slerp(body.rotation, target.rotation, Time.deltaTime * 8); yield return null; }
            body.SetPositionAndRotation(new Vector3(target.position.x, body.position.y, target.position.z), target.rotation);
        }

        IEnumerator SwingDoor(Transform door, float fromYaw, float toYaw, float seconds)
        {
            if (!door) yield break;
            for (float t = 0; t < seconds; t += Time.deltaTime) { door.localRotation = Quaternion.Euler(0, Mathf.Lerp(fromYaw, toYaw, Mathf.SmoothStep(0, 1, t / seconds)), 0); yield return null; }
            door.localRotation = Quaternion.Euler(0, toYaw, 0);
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                if (StoryCutscene.Active && StoryCutscene.SkipPressed()) { skip.Skipping = true; }
                if (skip.Skipping && State == Phase.Interrogation) yield break;
                yield return null;
            }
        }

        IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime) { Blackout(Mathf.Lerp(from, to, t / seconds)); yield return null; }
            Blackout(to);
        }

        void TurnGuardAway(bool away)
        {
            guardWatching = !away;
            if (!guard) return;
            // 무전 받는 동안은 무전기를 귀에 댄다.
            if (walkieTalkie) walkieTalkie.gameObject.SetActive(away && State != Phase.Chase);
            guard.rightContact = away && walkieTalkie ? walkieTalkie : null;
            guard.reach = away && walkieTalkie ? .9f : 0;
            guard.lookTarget = away ? null : (View ? View.transform : null);
            guard.lookWeight = away ? 0 : .8f;
            if (away && sfx && radioChirp && State == Phase.Stealth) sfx.PlayOneShot(radioChirp, .25f);
        }

        void RotateGuardToward(Vector3 point, float speed)
        {
            if (!guard) return;
            Vector3 to = Flat(point - guard.transform.position);
            if (to.sqrMagnitude < .01f) return;
            guard.transform.rotation = Quaternion.Slerp(guard.transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * speed);
        }

        void LookAt(Transform target, float weight)
        {
            if (!target || !View) return;
            var desired = Quaternion.LookRotation(target.position - View.transform.position);
            View.transform.rotation = Quaternion.Slerp(View.transform.rotation, desired, weight >= 1 ? 1 : weight);
        }

        // 조작 잠금·해제. 손이 묶인 동안 공격·무기·오토바이 상호작용은 쓰지 않는다.
        void SetGameplay(bool on, bool handsFree = false)
        {
            if (!player) return;
            var move = player.GetComponent<PlayerMove>();
            var look = player.GetComponentInChildren<CameraMove>(true);
            var cc = player.GetComponent<CharacterController>();
            var interaction = player.GetComponent<PlayerInteraction>();
            var weapon = player.GetComponent<PlayerWeapon>();
            if (cc) cc.enabled = on;
            if (move) move.isControllable = on;
            if (look) { if (on) look.SyncViewFromTransform(); look.enabled = on; look.isControllable = on; }
            player.enabled = on;
            player.AttacksLocked = !handsFree;
            if (interaction) interaction.enabled = on && handsFree;
            if (weapon) weapon.enabled = handsFree;
            if (View) View.enabled = true;
            cameraLocked = !on;
            if (handsFree && chapter && chapter.gameplayCanvas) chapter.gameplayCanvas.SetActive(true);
            if (handsFree) foreach (var canvas in player.GetComponentsInChildren<Canvas>(true)) if (canvas.renderMode != RenderMode.WorldSpace) canvas.enabled = true;
        }

        void HideHeldWeapon(bool hide)
        {
            if (!View) return;
            if (hide)
            {
                hiddenHeld.Clear();
                foreach (Transform child in View.transform)
                    if (child.name.StartsWith("Held ")) foreach (var r in child.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hiddenHeld.Add(r); }
            }
            else { foreach (var r in hiddenHeld) if (r) r.enabled = true; hiddenHeld.Clear(); }
        }

        float PlayerFootOffset()
        {
            var cc = player ? player.GetComponent<CharacterController>() : null;
            // 발바닥이 지정 자리에 닿도록 컨트롤러 중심 높이만큼 띄운다.
            return cc ? cc.height * .5f - cc.center.y + cc.skinWidth + .02f : 0;
        }

        void PlacePlayer(Transform at, float drop)
        {
            if (!player || !at) return;
            var cc = player.GetComponent<CharacterController>();
            bool was = cc && cc.enabled;
            if (cc) cc.enabled = false;
            player.transform.SetPositionAndRotation(at.position + Vector3.up * (PlayerFootOffset() + drop), Quaternion.Euler(0, at.eulerAngles.y, 0));
            Physics.SyncTransforms();
            if (cc) cc.enabled = was;
        }

        static void Place(AftermathActor actor, Transform at)
        {
            if (!actor || !at) return;
            actor.gameObject.SetActive(true);
            actor.transform.SetPositionAndRotation(at.position, at.rotation);
            actor.walkSpeed = 0;
        }

        void SetActors(bool on)
        {
            if (boss) boss.gameObject.SetActive(on);
            if (guard) guard.gameObject.SetActive(on);
        }

        void ResetCornerShutter()
        {
            if (cornerShutterSlats == null || cornerSlatRest == null) return;
            for (int i = 0; i < cornerShutterSlats.Length; i++) if (cornerShutterSlats[i]) cornerShutterSlats[i].localPosition = cornerSlatRest[i];
        }

        // 코너 상점 셔터를 위로 말아 올린 상태로 보여 준다(슬랫을 맨 위에 겹친다).
        void OpenCornerShutter()
        {
            if (cornerShutterSlats == null || cornerSlatRest == null) return;
            float top = float.MinValue;
            foreach (var p in cornerSlatRest) top = Mathf.Max(top, p.y);
            for (int i = 0; i < cornerShutterSlats.Length; i++)
                if (cornerShutterSlats[i]) cornerShutterSlats[i].localPosition = new Vector3(cornerSlatRest[i].x, top - (i % 3) * .05f, cornerSlatRest[i].z);
        }

        static Transform Head(AftermathActor actor)
        {
            if (!actor) return null;
            var a = actor.animator;
            var head = a && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Head) : null;
            return head ? head : actor.transform;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        void SetObjective(string text) { if (objective) objective.text = text; }

        void Speak(string text)
        {
            if (chapter && chapter.dialogueText) { chapter.dialogueText.gameObject.SetActive(!string.IsNullOrEmpty(text)); chapter.dialogueText.text = text; }
        }

        // 레터박스와 안내는 공통 StoryCutscene 오버레이가 그린다(챕터 자막 캔버스의 레터박스는 쓰지 않는다).
        void Frame(bool on)
        {
            if (!chapter) return;
            if (chapter.cinematicRoot) chapter.cinematicRoot.SetActive(true);
            if (chapter.letterbox != null) foreach (var bar in chapter.letterbox) if (bar) bar.gameObject.SetActive(false);
            if (chapter.skipHint) chapter.skipHint.gameObject.SetActive(false);
            if (!on && chapter.dialogueText) chapter.dialogueText.gameObject.SetActive(false);
        }

        void Blackout(float alpha)
        {
            if (!chapter || !chapter.blackout) return;
            chapter.blackout.gameObject.SetActive(true);
            var c = chapter.blackout.color; c.a = Mathf.Clamp01(alpha); chapter.blackout.color = c;
            chapter.blackout.raycastTarget = false;
        }

        void SetEyelids(float closed)
        {
            if (!chapter) return;
            closed = Mathf.Clamp01(closed);
            bool show = closed > .001f;
            if (chapter.eyelidTop) { chapter.eyelidTop.gameObject.SetActive(show); chapter.eyelidTop.anchorMin = new Vector2(-.05f, 1f - .62f * closed); chapter.eyelidTop.anchorMax = new Vector2(1.05f, 1.02f); }
            if (chapter.eyelidBottom) { chapter.eyelidBottom.gameObject.SetActive(show); chapter.eyelidBottom.anchorMin = new Vector2(-.05f, -.02f); chapter.eyelidBottom.anchorMax = new Vector2(1.05f, .62f * closed); }
        }

        void OnGUI()
        {
            if (Time.timeScale <= 0) return;
            if (State == Phase.Stealth)
            {
                // 의심 게이지와 부하 상태(무전 중 / 돌아봄)
                float w = Screen.width * .2f, x = (Screen.width - w) * .5f, y = Screen.height * .17f;
                var old = GUI.color;
                var style = new GUIStyle(GUI.skin.label) { font = MokUIFont.Font, fontSize = Mathf.RoundToInt(Screen.height / 1080f * 24), alignment = TextAnchor.MiddleCenter };
                style.normal.textColor = guardWatching ? new Color(1, .45f, .2f) : new Color(.85f, .9f, .95f);
                GUI.Label(new Rect(x - 100, y - 42, w + 200, 36), guardWatching ? "부하가 이쪽을 본다 · 몸을 숨기세요" : "부하가 무전에 대답하는 중", style);
                if (Suspicion > 0)
                {
                    GUI.color = new Color(.1f, .1f, .1f, .9f); GUI.DrawTexture(new Rect(x, y, w, 10), Texture2D.whiteTexture);
                    GUI.color = new Color(1, .4f, .15f); GUI.DrawTexture(new Rect(x, y, w * Suspicion, 10), Texture2D.whiteTexture);
                }
                GUI.color = old;
                if (NearSwitch()) DrawPrompt("[F] 묶인 손으로 스위치 누르기");
            }
            else if (CanCloseGate())
                DrawPrompt("[F] 철창 닫기");
            else if (State == Phase.Chase && backDoorKnock && player && Flat(player.transform.position - backDoorKnock.position).magnitude < 1.8f)
                DrawPrompt(gateClosed || !Gate ? "[F] 뒷문 두드리기" : "철창을 닫지 않았다!");
        }

        static void DrawPrompt(string text)
        {
            var style = new GUIStyle(GUI.skin.label) { font = MokUIFont.Font, fontSize = Mathf.RoundToInt(Screen.height / 1080f * 26), alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(0, Screen.height * .68f, Screen.width, 40), text, style);
        }

        // ───────── 합성 효과음 ─────────
        static AudioClip Tone(string name, float[] freqs, float segment, float volume)
        {
            int rate = 22050, per = Mathf.RoundToInt(segment * rate); var data = new float[per * freqs.Length];
            for (int s = 0; s < freqs.Length; s++) for (int i = 0; i < per; i++) { float t = i / (float)rate; float env = Mathf.Sin(Mathf.PI * i / per); data[s * per + i] = freqs[s] <= 0 ? 0 : Mathf.Sin(2 * Mathf.PI * freqs[s] * t) * env * volume; }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        static AudioClip Noise(string name, float seconds, float volume, float band)
        {
            int rate = 22050, n = Mathf.RoundToInt(seconds * rate); var data = new float[n]; var rnd = new System.Random(7); float lp = 0;
            for (int i = 0; i < n; i++) { float x = (float)(rnd.NextDouble() * 2 - 1); lp += (x - lp) * Mathf.Clamp01(band / rate * 6); float env = Mathf.Min(1, i / (rate * .02f)) * Mathf.Clamp01((n - i) / (rate * .08f)); data[i] = (x - lp) * env * volume * .5f; }
            var clip = AudioClip.Create(name, n, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        static AudioClip Impact(string name, float freq, float seconds, float volume, int count)
        {
            int rate = 22050, per = Mathf.RoundToInt(seconds * rate); var data = new float[per * count]; var rnd = new System.Random(3);
            for (int c = 0; c < count; c++) for (int i = 0; i < per; i++) { float t = i / (float)rate; float env = Mathf.Exp(-t * 30); data[c * per + i] = (Mathf.Sin(2 * Mathf.PI * freq * t) + (float)(rnd.NextDouble() * 2 - 1) * .3f) * env * volume; }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        // 부드러운 발소리: 짧게 떨어지는 저음 착지와 걸러 낸 잡음. 날카로운 고음이 없어 시끄럽지 않다.
        static AudioClip SoftStep(string name, float freq, int seed)
        {
            int rate = 22050, n = Mathf.RoundToInt(.16f * rate); var data = new float[n]; var rnd = new System.Random(seed); float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float body = Mathf.Sin(2 * Mathf.PI * freq * t * (1 - t * 1.5f)) * Mathf.Exp(-t * 38);
                float x = (float)(rnd.NextDouble() * 2 - 1); lp += (x - lp) * .12f; // 고음을 걸러 낸 바닥 긁힘
                float scuff = lp * Mathf.Exp(-t * 22) * .6f;
                float attack = Mathf.Clamp01(t / .004f);
                data[i] = (body * .8f + scuff) * attack * .5f;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false); clip.SetData(data, 0); return clip;
        }

        static AudioClip Tire(string name, float seconds)
        {
            int rate = 22050, n = Mathf.RoundToInt(seconds * rate); var data = new float[n]; var rnd = new System.Random(5); float phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, k = t / seconds;
                float f = Mathf.Lerp(1900, 1100, k); phase += 2 * Mathf.PI * f / rate;
                float env = Mathf.Clamp01(t * 8) * Mathf.Clamp01((seconds - t) * 3);
                data[i] = (Mathf.Sin(phase) * .35f + (float)(rnd.NextDouble() * 2 - 1) * .45f) * env * .4f;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false); clip.SetData(data, 0); return clip;
        }
    }
}
