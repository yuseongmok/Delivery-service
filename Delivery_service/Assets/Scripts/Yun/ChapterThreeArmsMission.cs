using System;
using System.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
using DeliveryService.Mok.Navigation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.AI;

namespace DeliveryService.Yun
{
    // Saved UI and props live in the scene. Only chapter progress survives scene travel.
    public sealed class ChapterThreeArmsMission : MonoBehaviour, IInteractable
    {
        public enum Stage { Meet, Choose, ReadSlip, Compare, Carry, Purchase, Complete, GatlingTravel, GatlingDelivery, GatlingArrived, GatlingReturn, GatlingComplete, GatlingChase, GatlingCargoReady, GatlingRetry, CargoSearch, CargoBattle }
        public enum ScreenKind { None, Dialogue, Candidates, Slip, Box, Purchase }
        public ChapterThreeArmsPoint[] recoveryCrates;
        public Transform recoveryCargoStand;
        public CitizenCombat[] recoveryGuards;
        static int recoveryMask;
        static WeaponKind selectedRifle=WeaponKind.M107;
        readonly List<CitizenCombat> recoveryAttackers=new List<CitizenCombat>();
        public static bool HasM2=>progress==Stage.GatlingComplete;
        static bool unlocked;
        static Stage progress;
        static int credit;
        static bool granted;
        static WeaponKind? purchasedWeapon;
        static bool restartingChapter;
        static int searchedMask, fragmentMask, carriedIndex = -1;
        static bool assembled;
        public int FragmentCount => ((fragmentMask & 1) != 0 ? 1 : 0) + ((fragmentMask & 2) != 0 ? 1 : 0) + ((fragmentMask & 4) != 0 ? 1 : 0);
        public static bool HasPurchasedWeapon => purchasedWeapon.HasValue;
        public static WeaponKind? PurchasedWeapon => purchasedWeapon;
        public static bool Owns(WeaponKind kind) => (purchasedWeapon.HasValue && purchasedWeapon.Value == kind)||HasM2&&(kind==WeaponKind.M107||kind==WeaponKind.M249||kind==WeaponKind.M2_50cal);
        public bool InvoiceAssembled => assembled;
        readonly List<int> assemblyOrder = new List<int>();
        public string[] fragmentTexts = { "318-", "B", "DS-" };
        public GameObject shade, inspectionPanel, previewStage;
        public Transform previewPivot;
        public TextMesh previewCode;
        [Header("Gatling request: destination only")]
        public NavigationPlace gatlingParking, gatlingDestination;
        public Text destinationMarker;
        public NavigationPlace gatlingMerchant;
        public GameObject gatlingCargoRoot;
        public ChapterThreeArmsPoint[] gatlingBlockers;
        public ChapterThreeArmsPoint gatlingCargo;
        public Vector3[] blockerStart, blockerEnd;
        static int clearedBlockers;
        bool movingBlocker;
        public int ClearedBlockers => clearedBlockers;
        public bool GatlingOwned => progress == Stage.GatlingComplete;
        [Header("Saved Seoan thief chase")]
        public ChapterThreeArmsPoint thief;
        public NavMeshAgent thiefAgent;
        public AftermathActor thiefActor;
        public Transform thiefCarry, chaseRestart;
        public Transform[] chaseRoute;
        public Camera chaseCamera;
        [Min(1)] public float thiefSpeed = 5.2f, catchDistance = 2.7f, escapeDistance = 38f, escapeGrace = 4f;
        [TextArea(2, 5)] public string[] chaseIntro = { "플레이어: 잠깐! 그거 가져가면 안 되는데!", "도둑: 벌써 주인이 왔다고?" };
        [TextArea(2, 5)] public string[] chaseCaught = { "도둑: 알았어! 놓고 가면 되잖아!", "플레이어: 반송 상자부터 챙기자." };
        [TextArea(2, 5)] public string[] chaseLost = { "플레이어: 놓쳤어. 골목 입구에서 다시 따라붙자." };
        int chaseWaypoint;
        float farTime, stuckTime;
        bool fleeing;
        public int ChaseWaypoint => chaseWaypoint;
        bool ChasePhase => progress == Stage.GatlingArrived || progress == Stage.GatlingChase || progress == Stage.GatlingCargoReady || progress == Stage.GatlingRetry || progress==Stage.CargoSearch || progress==Stage.CargoBattle;
        [TextArea(2, 5)] public string[] cargoBriefing = { "플레이어: 반송 상자는 안쪽에 있네. 앞에 쌓인 짐부터 옮겨야겠어.", "플레이어: 통로 쪽 작은 상자를 빼고, 옆의 적재물을 밀면 꺼낼 수 있겠어." };
        [Min(1)] public float parkingArrivalRadius = 7f, deliveryArrivalRadius = 3f;
        [TextArea(2, 5)] public string[] gatlingBriefing = {
            "무기상: 반송 하나야. 서안골목 주소 찍어 놨어.",
            "플레이어: 가져다주는 게 아니라 가져오는 거지?",
            "무기상: 응. 이번엔 빈손으로 가.",
            "무기상: 골목 안에는 오토바이 못 들어가. 입구에 세우고 걸어 들어가." };
        Stage routedStage = (Stage)(-1);
        NavigationManager missionNavigation;
        public Text inspectionHint, assemblyStatus;
        public Button[] fragmentButtons;
        public Button clearAssemblyButton;
        public Camera previewCamera;
        [Min(10)] public float inspectionRotateSpeed = 100;
        ChapterThreeArmsPoint shaking;
        Vector3 shakeRest;
        Quaternion shakeRotation;
        Material previewFontInstance;
        public Stage State => progress;
        public int MissionCredit => credit;
        public bool Available => !GameModeSession.IsChallenge && (unlocked || enableStandaloneTest);
        public bool ModalOpen => screen != ScreenKind.None;
        public ScreenKind CurrentScreen => screen;

        [Header("NewHarborCity handoff (no interaction here)")]
        public MissionManager introduction;
        public bool handoffOnly;
        [Header("Editor testing only; normal play unlocks after Mingi's conversation")]
        public bool enableStandaloneTest;
        [Header("Existing merchant and saved props")]
        public WeaponMerchant legacyMerchant;
        public GameObject props;
        public ChapterThreeArmsPoint slip;
        public ChapterThreeArmsPoint[] boxes;
        public Transform handoverRest;
        public string slipCode = "DS-318-B";
        [Min(0)] public int pistolPrice = 25000;
        [Header("Scene Canvas")]
        public GameObject ui, dialoguePanel, candidatesPanel, detailPanel, purchasePanel, objectivePanel;
        public Text objective, prompt, subtitle, detailTitle, detailBody, notice, purchaseSummary;
        public Button nextButton, skipButton, closeButton, pistolButton, gatlingButton, smgButton, takeButton, buyButton;
        [Header("Dialogue (F: next / Space: skip this conversation)")]
        [TextArea(2, 5)] public string[] greeting = {
            "무기상: 실장이 보냈지? 지갑 넣어. 요 며칠 사람 하나 모자라서 내가 더 손해야.",
            "플레이어: 나보고 일하라고?", "무기상: 도난당한 화물을 회수해 줘. 끝내면 M107, M249, M2 세 무기를 전부 주지." };
        [TextArea(2, 5)] public string[] briefing = {
            "무기상: 아까 들어온 상자 둘이 바뀌었어. 카운터에 내 전표 있을 거야.",
            "플레이어: 이런 건 우리 가게서도 맨날 하는데.", "무기상: 그럼 오늘은 틀리지 마." };
        [TextArea(2, 5)] public string[] wrongBox = { "직원: 앞번호는 같아요. 끝에 거 보세요." };
        [TextArea(2, 5)] public string[] accepted = { "무기상: 맞네. 이거 찾느라 나머지 상자까지 다 뜯을 뻔했어." };
        [TextArea(2, 5)] public string[] settlement = {
            "무기상: 일한 값이랑 물건값이랑, 이걸로 끝. 영수증은?",
            "플레이어: 됐어. 가게 장부에 쓸 일도 아니고." };

        ScreenKind screen;
        PlayerCombat player;
        ChapterThreeArmsPoint inspected, carried;
        string[] lines;
        int line;
        Action afterDialogue;
        readonly Dictionary<Behaviour, bool> suspended = new Dictionary<Behaviour, bool>();
        CursorLockMode previousLock;
        bool previousVisible, locked, legacyEnabled;
        float inputAfter;
        int openedFrame;
        Coroutine releasing;
        bool handingOver;
        CanvasGroup oldOrderVisibility;
        float findHudAfter;
        Vector3 boxRestPosition;
        Quaternion boxRestRotation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            ClearPuzzle();
            restartingChapter = false;
            unlocked = false; progress = Stage.Meet; credit = 0; granted = false; purchasedWeapon = null;
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
        }
        static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (restartingChapter && scene.name == "NewHarborCity")
            {
                ClearPuzzle();
                unlocked = false; progress = Stage.Meet; credit = 0; granted = false; purchasedWeapon = null;
                restartingChapter = false;
            }
            if (scene.name != "Lobby" && scene.name != "BankPrologue") return;
            ClearPuzzle();
            unlocked = false; progress = Stage.Meet; credit = 0; granted = false; purchasedWeapon = null;
        }
        public static void PrepareChapterRestart()
        {
            ClearPuzzle();
            restartingChapter = true;
            unlocked = false; progress = Stage.Meet; credit = 0; granted = false; purchasedWeapon = null;
        }
        static void ClearPuzzle() { recoveryMask=0;selectedRifle=WeaponKind.M107; searchedMask = fragmentMask = clearedBlockers = 0; carriedIndex = -1; assembled = false; }
        void ObserveIntroduction()
        {
            if (restartingChapter) return;
            if (introduction && !GameModeSession.IsChallenge &&
                (introduction.State == MissionManager.MissionState.GoToDestination || introduction.State == MissionManager.MissionState.Completed))
                unlocked = true;
        }
        void Awake()
        {
            if (handoffOnly) return;
            legacyEnabled = legacyMerchant && legacyMerchant.enabled;
            ui.SetActive(false); if (dialoguePanel) dialoguePanel.SetActive(false); props.SetActive(false);
            if (nextButton) nextButton.onClick.AddListener(Next);
            if (skipButton) skipButton.onClick.AddListener(Skip);
            closeButton.onClick.AddListener(Close);
            pistolButton.onClick.AddListener(ChoosePistol);
            gatlingButton.onClick.AddListener(ChooseGatling);
            smgButton.onClick.AddListener(PreviewSmg);
            takeButton.onClick.AddListener(TakeInspectedBox);
            buyButton.onClick.AddListener(BuyPistol);
            if (fragmentButtons != null) for (int i = 0; i < fragmentButtons.Length; i++) { int piece = i; fragmentButtons[i].onClick.AddListener(() => PlaceFragment(piece)); }
            if (clearAssemblyButton) clearAssemblyButton.onClick.AddListener(ClearAssembly);
            if (previewStage) previewStage.SetActive(false);
            if (previewCode) { previewFontInstance = previewCode.GetComponent<Renderer>().material; Font.textureRebuilt += RefreshPreviewFont; RefreshPreviewFont(previewCode.font); }
        }
        void Start()
        {
            player = FindFirstObjectByType<PlayerCombat>();
            // The story reward survives the existing single-scene tunnel travel in this session.
            if ((granted || progress == Stage.GatlingComplete) && player)
            {
                var weapon = player.GetComponent<PlayerWeapon>();
                if (weapon && !weapon.HasWeapon) weapon.Equip(purchasedWeapon??selectedRifle);
            }
            if (handoffOnly) { ObserveIntroduction(); return; }
            RefreshAvailability();
            if (Available && progress == Stage.Carry) AttachCorrectBox();
            if(Available&&(progress==Stage.CargoSearch||progress==Stage.CargoBattle||progress==Stage.GatlingCargoReady)){if(recoveryCargoStand)gatlingCargo.transform.SetPositionAndRotation(recoveryCargoStand.position,recoveryCargoStand.rotation);PrepareRecoveryGuards();if(progress==Stage.CargoBattle)BeginRecoveryBattle();}
        }
        void RefreshAvailability()
        {
            if (gatlingCargoRoot) gatlingCargoRoot.SetActive(Available && (progress == Stage.GatlingDelivery || progress == Stage.GatlingReturn || ChasePhase));
            if (!movingBlocker && gatlingBlockers != null)
                for (int i = 0; i < gatlingBlockers.Length; i++) if (gatlingBlockers[i]) gatlingBlockers[i].transform.localPosition = i < clearedBlockers ? blockerEnd[i] : blockerStart[i];
            if (progress == Stage.GatlingReturn && !carried && player && gatlingCargo) AttachGatlingCargo();
            if (legacyMerchant) legacyMerchant.enabled = Available ? false : legacyEnabled;
            props.SetActive(Available && progress >= Stage.ReadSlip && progress <= Stage.Carry);
            if (objectivePanel) objectivePanel.SetActive(Available && !ModalOpen);
            objective.gameObject.SetActive(Available && !ModalOpen);
            if (!Available) prompt.text = "";
        }
        public void Interact(ToppingInventory inventory)
        {
            if (!Available) { if (legacyMerchant) legacyMerchant.Interact(inventory); return; }
            if (inventory) player = inventory.GetComponent<PlayerCombat>();
            if (!CanInteract() || handingOver) return;
            switch (progress)
            {
                case Stage.Meet: Talk(greeting, () => { progress = Stage.Choose; ChooseGatling(); }); break;
                case Stage.Choose: ChooseGatling(); break;
                case Stage.Carry: StartCoroutine(Handover()); break;
                case Stage.Purchase: ShowPurchase(); break;
                case Stage.Complete: Talk(new[] { "무기상: 거래는 끝났어. 물건 잘 챙겨." }, Close); break;
                case Stage.GatlingTravel:
                case Stage.GatlingDelivery: Talk(new[] { "무기상: 서안골목 운반책을 찾아. 화물을 빼돌린 조직원들과 연결돼 있어." }, Close); break;
                case Stage.GatlingArrived:
                case Stage.GatlingChase:
                case Stage.GatlingCargoReady:
                case Stage.CargoSearch:
                case Stage.CargoBattle:
                case Stage.GatlingRetry: Talk(new[] { "무기상: 서안골목에서 반송 상자를 회수해 와." }, Close); break;
                case Stage.GatlingReturn: StartCoroutine(ReturnGatlingCargo()); break;
                case Stage.GatlingComplete: Talk(new[] { "무기상: M107, M249, M2 세 무기는 모두 매장으로 보냈어." }, Close); break;
                default: Talk(new[] { assembled ? "무기상: 전표와 상자 표식을 끝까지 대조해 봐." : "무기상: 옆에 있는 상자들을 흔들어 봐. 찢어진 전표 조각부터 찾아야 해." }, Close); break;
            }
        }
        bool CanInteract() => Available && !ModalOpen && !shaking && !handingOver && !movingBlocker && Time.timeScale > 0 && player && player.CanAct;
        public void Inspect(ChapterThreeArmsPoint point, ToppingInventory inventory)
        {
            if (inventory) player = inventory.GetComponent<PlayerCombat>();
            if (CanInteract() && point && point.mission == this)
            {
                if(progress==Stage.CargoSearch){int n=point==gatlingCargo?0:Array.IndexOf(recoveryCrates,point);if(n>=0){InspectRecoveryCrate(n);return;}}
                if (progress == Stage.GatlingDelivery && (point == gatlingCargo || point == thief)) { BeginChaseIntro(); return; }
                if (progress == Stage.GatlingChase && point == thief) { TryCatchThief(); return; }
                if (progress == Stage.GatlingCargoReady && point == gatlingCargo)
                { progress = Stage.GatlingReturn; AttachGatlingCargo(); return; }
            }
            if (!CanInteract() || !point || point.mission != this || progress < Stage.ReadSlip || progress > Stage.Compare) return;
            if (point == slip)
            {
                if (!assembled && FragmentCount < 3) { Talk(new[] { $"플레이어: 전표가 찢어져 있어. 상자에서 조각을 더 찾아야겠어. ({FragmentCount}/3)" }, Close); return; }
                ShowAssembly(); return;
            }
            if (!assembled)
            {
                StartCoroutine(SearchBox(point)); return;
            }
            inspected = point;
            previewCode.text = point.code;
            previewCode.transform.localPosition = point.markPosition;
            previewCode.transform.localRotation = Quaternion.Euler(point.markEuler);
            previewPivot.localRotation = Quaternion.Euler(18, 25, 0);
            inspectionHint.text = "전표: " + slipCode + "\n방향키 / WASD로 상자 회전 · 상자 화면 좌클릭으로 선택 · ESC 닫기";
            Show(ScreenKind.Box);
        }
        IEnumerator SearchBox(ChapterThreeArmsPoint point)
        {
            int index = Array.IndexOf(boxes, point);
            if (index < 0) yield break;
            if ((searchedMask & (1 << index)) != 0) { Talk(new[] { "플레이어: 이 상자는 이미 확인했어." }, Close); yield break; }
            shaking = point; shakeRest = point.transform.position; shakeRotation = point.transform.rotation; Lock();
            float t = 0;
            while (t < .9f)
            {
                t += Time.deltaTime;
                point.transform.position = shakeRest + Vector3.up * Mathf.Sin(Mathf.Clamp01(t / .9f) * Mathf.PI) * .28f + point.transform.right * Mathf.Sin(t * 38) * .035f;
                point.transform.rotation = shakeRotation * Quaternion.Euler(0, 0, Mathf.Sin(t * 38) * 7);
                yield return null;
            }
            RestoreShake(); searchedMask |= 1 << index;
            bool found = point.fragment >= 0 && point.fragment < 3 && (fragmentMask & (1 << point.fragment)) == 0;
            if (found) fragmentMask |= 1 << point.fragment;
            Talk(new[] { found ? $"플레이어: 전표 조각이다. ({FragmentCount}/3)" : "플레이어: 여기에는 없어." }, () => { if (FragmentCount == 3) ShowAssembly(); else Close(); });
        }
        void RestoreShake() { if (shaking) shaking.transform.SetPositionAndRotation(shakeRest, shakeRotation); shaking = null; }
        void ShowAssembly()
        {
            assemblyOrder.Clear(); detailTitle.text = assembled ? "복원한 입고 전표" : "찢어진 전표 맞추기";
            detailBody.text = assembled ? slipCode : "조각의 글자와 연결 순서를 보고 왼쪽부터 이어 붙이세요.";
            Show(ScreenKind.Slip); RefreshAssembly();
        }
        void RefreshAssembly()
        {
            string result = ""; foreach (int i in assemblyOrder) result += fragmentTexts[i];
            assemblyStatus.text = assembled ? "복원 완료 · 상자를 돌려 표식을 비교하세요." : "이어 붙인 전표: " + (result.Length == 0 ? "_  _  _" : result);
            for (int i = 0; i < fragmentButtons.Length; i++) { fragmentButtons[i].gameObject.SetActive(!assembled); fragmentButtons[i].interactable = !assemblyOrder.Contains(i); }
            clearAssemblyButton.gameObject.SetActive(!assembled);
        }
        public void ClearAssembly() { if (screen != ScreenKind.Slip || assembled || Time.timeScale <= 0) return; assemblyOrder.Clear(); RefreshAssembly(); }
        public void PlaceFragment(int index)
        {
            if (screen != ScreenKind.Slip || assembled || FragmentCount != 3 || index < 0 || index >= 3 || assemblyOrder.Contains(index) || Time.timeScale <= 0) return;
            assemblyOrder.Add(index); RefreshAssembly();
            if (assemblyOrder.Count != 3) return;
            string combined = ""; foreach (int i in assemblyOrder) combined += fragmentTexts[i];
            if (combined != slipCode) { assemblyStatus.text = "이어지는 표식이 맞지 않습니다. 다시 놓기를 눌러 재조립하세요."; return; }
            assembled = true; progress = Stage.Compare; detailBody.text = slipCode; detailTitle.text = "복원한 입고 전표"; RefreshAssembly();
        }
        public void RotateInspection(Vector2 direction)
        {
            if (screen != ScreenKind.Box || Time.timeScale <= 0) return;
            previewPivot.Rotate(Vector3.up, -direction.x * inspectionRotateSpeed * Time.deltaTime, Space.World);
            previewPivot.Rotate(Vector3.right, direction.y * inspectionRotateSpeed * Time.deltaTime, Space.World);
        }
        void RefreshPreviewFont(Font changed)
        {
            if (previewCode && previewFontInstance && changed == previewCode.font)
                previewFontInstance.mainTexture = changed.material.mainTexture;
        }
        public void ChoosePistol()
        {
            if (screen != ScreenKind.Candidates || progress != Stage.Choose || Time.timeScale <= 0) return;
            selectedRifle=WeaponKind.M107;ChooseGatling();
        }
        public void ChooseGatling()
        {
            if (progress != Stage.Choose || Time.timeScale <= 0) return;
            selectedRifle=WeaponKind.M107;
            if (!gatlingParking || !gatlingDestination) { notice.text = "배송지 연결을 확인해 주세요."; return; }
            Talk(gatlingBriefing, () => { progress = Stage.GatlingTravel; var loan=player?player.GetComponent<PlayerWeapon>():null;if(loan){loan.Equip(selectedRifle);loan.GrantMissionAmmo(selectedRifle==WeaponKind.M107?30:180);} Close(); RefreshAvailability(); });
        }
        // Match NewHarborCity MissionManager: dynamically spawned bikes may not be
        // present in PlayerCombat's initial bike snapshot, and riding disables the player.
        MotorcycleController GetActiveMarkerBike()
        {
            if (player && player.RiddenBike) return player.RiddenBike;
            foreach (var bike in FindObjectsByType<MotorcycleController>(FindObjectsSortMode.None))
                if (bike && bike.isDriven) return bike;
            return null;
        }
        Camera GetMarkerCamera(MotorcycleController bike)
        {
            if (bike && bike.bikeCamera)
            {
                var camera = bike.bikeCamera.GetComponentInChildren<Camera>();
                if (camera && camera.isActiveAndEnabled) return camera;
            }
            if (player && player.View && player.View.isActiveAndEnabled) return player.View;
            if (player)
            {
                var camera = player.GetComponentInChildren<Camera>();
                if (camera && camera.isActiveAndEnabled) return camera;
            }
            return Camera.main;
        }
        void UpdateGatlingTravel()
        {
            bool travelling = Available && (progress == Stage.GatlingTravel || progress == Stage.GatlingDelivery || progress == Stage.GatlingReturn || ChasePhase);
            if (destinationMarker) destinationMarker.gameObject.SetActive(travelling && !ModalOpen);
            if (!travelling)
            {
                routedStage = (Stage)(-1);
                if (missionNavigation && (missionNavigation.SelectedPlace == gatlingParking || missionNavigation.SelectedPlace == gatlingDestination || missionNavigation.SelectedPlace == gatlingMerchant)) missionNavigation.StopGuidance();
            }
            if (!travelling || !player || !gatlingParking || !gatlingDestination) return;
            var target = progress == Stage.GatlingReturn ? gatlingMerchant : progress == Stage.GatlingTravel ? gatlingParking : gatlingDestination;
            if (!target) return;
            if (!missionNavigation) missionNavigation = FindFirstObjectByType<NavigationManager>();
            if (routedStage != progress && missionNavigation)
            {
                if (ChasePhase) missionNavigation.StopGuidance();
                else missionNavigation.SelectPlace(target);
                routedStage = progress;
            }
            var activeBike = GetActiveMarkerBike();
            var markerCamera = GetMarkerCamera(activeBike);
            var observer = activeBike ? activeBike.transform.position : player.transform.position;
            if (destinationMarker) destinationMarker.gameObject.SetActive(!ModalOpen && markerCamera && (activeBike || player.gameObject.activeInHierarchy));
            var markerPosition = target.Destination.position + Vector3.up;
            string markerTitle = target.displayName;
            if (ChasePhase)
            {
                bool ready = progress == Stage.GatlingCargoReady || progress==Stage.CargoSearch || progress==Stage.CargoBattle;
                markerPosition = ready ? gatlingCargo.transform.position + Vector3.up * .7f : thief.transform.position + Vector3.up * 2.1f;
                if(progress==Stage.CargoSearch){int next=(recoveryMask&1)==0?0:(recoveryMask&2)==0?1:2;var targetPoint=next==0?gatlingCargo:recoveryCrates[next];markerPosition=targetPoint.transform.position+Vector3.up*.7f;}
                markerTitle = ready ? (progress==Stage.CargoSearch?"조직원 화물 · 표식 조사":"M2 화물 회수") : "도둑 추격 · 가까이서 F";
            }
            if (destinationMarker && markerCamera) StoryTargetDiamond.Place(destinationMarker, markerCamera, markerPosition, observer, markerTitle);
            if (Time.timeScale <= 0 || ModalOpen || locked || player.IsDown || PoliceControl.IsArrestInProgress) return;
            if (progress == Stage.GatlingReturn || ChasePhase) return;
            var delta = observer - target.Destination.position;
            float height = Mathf.Abs(delta.y); delta.y = 0;
            if (height > 3 || delta.magnitude > (progress == Stage.GatlingTravel ? parkingArrivalRadius : deliveryArrivalRadius)) return;
            if (progress == Stage.GatlingTravel) progress = Stage.GatlingDelivery;
            else if (!activeBike)
            {
                BeginChaseIntro();
                if (missionNavigation && missionNavigation.SelectedPlace == gatlingDestination) missionNavigation.StopGuidance();
                if (destinationMarker) destinationMarker.gameObject.SetActive(false);
            }
        }
        public void BeginChaseIntro()
        {
            if (!Available || !player || chaseRoute == null || chaseRoute.Length < 2) return;
            progress = Stage.GatlingArrived; RefreshAvailability(); fleeing = false;
            PrepareRecoveryGuards();
            thief.gameObject.SetActive(true); thiefAgent.enabled = true;
            thiefAgent.Warp(chaseRoute[0].position); thiefAgent.isStopped = true;
            thief.transform.rotation = Quaternion.LookRotation(chaseRoute[1].position - chaseRoute[0].position);
            thiefActor.reach = 1; thiefActor.walkSpeed = 0;
            foreach (var c in gatlingCargo.GetComponentsInChildren<Collider>()) c.enabled = false;
            gatlingCargo.transform.SetPositionAndRotation(thiefCarry.position, thiefCarry.rotation);
            if (chaseCamera) chaseCamera.enabled = true;
            Talk(chaseIntro, StartThiefChase);
        }
        void StartThiefChase()
        {
            if (chaseCamera) chaseCamera.enabled = false;
            progress = Stage.GatlingChase; chaseWaypoint = 1; farTime = stuckTime = 0;
            var forward = thief.transform.position - player.transform.position; forward.y = 0;
            if (forward.sqrMagnitude > .01f) player.transform.rotation = Quaternion.LookRotation(forward);
            if (player.View) player.View.transform.LookAt(thief.transform.position + Vector3.up * 1.2f);
            player.GetComponentInChildren<CameraMove>(true)?.SyncViewFromTransform();
            Close();
            thiefAgent.speed = thiefSpeed;
            SetChaseDestination(chaseRoute[1].position);
        }
        public bool TryCatchThief()
        {
            if (progress != Stage.GatlingChase || !CanInteract() || player.RiddenBike || Vector3.Distance(player.transform.position, thief.transform.position) > catchDistance) return false;
            var start = player.View.transform.position;
            if (Physics.Linecast(start, thief.transform.position + Vector3.up, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(thief.transform) && !hit.transform.IsChildOf(player.transform)) return false;
            progress = Stage.CargoSearch; recoveryMask=0; thiefAgent.isStopped = true; thiefActor.walkSpeed = 0;
            StartCoroutine(DropStolenCargo()); return true;
        }
        IEnumerator DropStolenCargo()
        {
            handingOver = true; Lock();
            Vector3 from = gatlingCargo.transform.position;
            Vector3 end = thief.transform.position - thief.transform.forward * .65f;
            if (NavMesh.SamplePosition(end, out var ground, 1.5f, NavMesh.AllAreas)) end = ground.position;
            for (float t = 0; t < .65f; t += Time.deltaTime)
            {
                float blend = Mathf.Clamp01(t / .65f);
                gatlingCargo.transform.position = Vector3.Lerp(from, end, blend);
                thiefActor.reach = 1 - blend; yield return null;
            }
            gatlingCargo.transform.position = end;
            foreach (var c in gatlingCargo.GetComponentsInChildren<Collider>()) c.enabled = true;
            handingOver = false;
            Talk(chaseCaught, () => { Close(); fleeing = true; SetChaseDestination(chaseRoute[chaseRoute.Length - 1].position); if(recoveryCargoStand)gatlingCargo.transform.SetPositionAndRotation(recoveryCargoStand.position,recoveryCargoStand.rotation); });
        }
        bool SetChaseDestination(Vector3 destination)
        {
            // Compute now, instead of treating an asynchronous request's zero remaining
            // distance as arrival. Retrying also discards the previous pursuit path.
            var path = new NavMeshPath();
            if (!thiefAgent.CalculatePath(destination, path) || path.status != NavMeshPathStatus.PathComplete)
                return false;
            thiefAgent.ResetPath();
            thiefAgent.SetPath(path);
            thiefAgent.isStopped = false;
            return true;
        }
        void TickChase()
        {
            if (!thiefAgent || !thiefAgent.isActiveAndEnabled || !thiefAgent.isOnNavMesh) return;
            if (progress == Stage.GatlingRetry && !ModalOpen && !player.IsDown && !PoliceControl.IsArrestInProgress) ShowChaseRetry();
            // `locked` includes waiting for the dialogue key/mouse release. That is
            // player input protection, not a reason to stop an already-started chase.
            bool pause = Time.timeScale <= 0 || ModalOpen || handingOver || !Available;
            thiefAgent.isStopped = pause || !(progress == Stage.GatlingChase || fleeing);
            thiefActor.walkSpeed = thiefAgent.isStopped ? 0 : thiefAgent.velocity.magnitude;
            thiefActor.animator.SetFloat("RunRate", Mathf.Clamp(thiefActor.walkSpeed / 4.2f, .8f, 1.3f));
            if (pause) return;
            if (fleeing)
            {
                if (!thiefAgent.pathPending && Vector3.Distance(thief.transform.position, chaseRoute[chaseRoute.Length - 1].position) < .7f) { fleeing = false; thief.gameObject.SetActive(false); }
                return;
            }
            if (progress != Stage.GatlingChase) return;
            if (PrologueKeyboard.Pressed(Key.F) && TryCatchThief()) return;
            float distance = Vector3.Distance(player.transform.position, thief.transform.position);
            farTime = distance > escapeDistance ? farTime + Time.deltaTime : 0;
            stuckTime = thiefAgent.velocity.sqrMagnitude < .04f && !thiefAgent.pathPending ? stuckTime + Time.deltaTime : 0;
            if (farTime >= escapeGrace || stuckTime > 6 || player.IsDown) { LoseThief(); return; }
            if (!thiefAgent.pathPending && Vector3.Distance(thief.transform.position, chaseRoute[chaseWaypoint].position) < .65f)
            {
                chaseWaypoint++;
                if (chaseWaypoint >= chaseRoute.Length) { LoseThief(); return; }
                SetChaseDestination(chaseRoute[chaseWaypoint].position);
            }
        }
        public void LoseThief()
        {
            if (progress != Stage.GatlingChase) return;
            progress = Stage.GatlingRetry; thiefAgent.isStopped = true; thiefActor.walkSpeed = 0;
            ShowChaseRetry();
        }
        void ShowChaseRetry()
        {
            Talk(chaseLost, () => {
                var controller = player.GetComponent<CharacterController>();
                bool wasEnabled = controller && controller.enabled;
                if (controller) controller.enabled = false;
                float feet = controller ? controller.height * .5f - controller.center.y + .1f : .1f;
                player.transform.SetPositionAndRotation(chaseRestart.position + Vector3.up * feet, chaseRestart.rotation);
                if (controller) controller.enabled = wasEnabled;
                BeginChaseIntro();
            });
        }
        int RecoveryCount=>((recoveryMask&1)!=0?1:0)+((recoveryMask&2)!=0?1:0)+((recoveryMask&4)!=0?1:0);
        void InspectRecoveryCrate(int index){
            if((recoveryMask&(1<<index))!=0){Talk(new[]{"플레이어: 이 화물은 확인했어. 나머지를 찾자."},Close);return;}
            recoveryMask|=1<<index;
            var text=new[]{"플레이어: M2 본체 번호가 맞아. 거치대와 탄약도 찾아야 해.","플레이어: 매장에 고정할 거치대야. 이게 없으면 설치할 수 없어.","플레이어: 탄약도 여기 있어. 이제 전부 챙길 수 있겠어."};
            Talk(new[]{text[index]},()=>{Close();if(RecoveryCount==3)Talk(new[]{"조직원: 거기! 우리 물건에 손대지 마!","플레이어: 들켰어. 반출로부터 확보하자!"},BeginRecoveryBattle);});
        }
        void BeginRecoveryBattle(){
            Close();progress=Stage.CargoBattle;
            var gun=player.GetComponent<PlayerWeapon>();if(gun){gun.Equip(selectedRifle);gun.GrantMissionAmmo(120);}
            if(recoveryAttackers.Count==0)PrepareRecoveryGuards();
            foreach(var enemy in recoveryAttackers)if(enemy&&enemy.Health>0)enemy.Provoke(player);
        }
        void PrepareRecoveryGuards(){
            foreach(var old in recoveryAttackers)if(old)Destroy(old.gameObject);recoveryAttackers.Clear();
            foreach(var template in recoveryGuards??new CitizenCombat[0]){if(!template)continue;var enemy=Instantiate(template,template.transform.position,template.transform.rotation);enemy.missionEnemy=true;enemy.ExternalAttackControl=false;enemy.gameObject.SetActive(true);enemy.Npc.ExternalControl=true;var agent=enemy.GetComponent<NavMeshAgent>();if(agent&&agent.isOnNavMesh)agent.isStopped=true;recoveryAttackers.Add(enemy);}
        }
        void TickRecovery(){
            bool searching=Available&&(progress==Stage.CargoSearch||progress==Stage.CargoBattle||progress==Stage.GatlingCargoReady);
            foreach(var crate in recoveryCrates??new ChapterThreeArmsPoint[0])if(crate){bool visible=searching&&crate!=recoveryCrates[0];if(crate.gameObject.activeSelf!=visible)crate.gameObject.SetActive(visible);}
            if(progress==Stage.CargoSearch&&player&&!ModalOpen){foreach(var enemy in recoveryAttackers)if(enemy&&enemy.Health>0&&Vector3.Distance(enemy.transform.position,player.transform.position)<5)enemy.Provoke(player);}
            if(progress!=Stage.CargoBattle||ModalOpen||!player||Time.timeScale<=0)return;
            if(player.IsDown){foreach(var enemy in recoveryAttackers)if(enemy)enemy.EndFight();return;}
            int alive=0;foreach(var enemy in recoveryAttackers)if(enemy&&enemy.Health>0){alive++;if(!enemy.IsAggressive)enemy.Provoke(player);}
            if(alive==0&&recoveryAttackers.Count>0){progress=Stage.GatlingCargoReady;Talk(new[]{"플레이어: 길은 확보했어. 화물을 챙겨 무기상에게 돌아가자."},Close);}
        }
        void AttachGatlingCargo()
        {
            if (!gatlingCargo || carried) return;
            carried = gatlingCargo; boxRestPosition = carried.transform.position; boxRestRotation = carried.transform.rotation;
            foreach (var collider in carried.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }
        IEnumerator ReturnGatlingCargo()
        {
            if (!carried) AttachGatlingCargo();
            if (!carried) yield break;
            handingOver = true; Lock();
            var from = carried.transform.position;
            for (float t = 0; t < .8f; t += Time.deltaTime)
            {
                carried.transform.position = Vector3.Lerp(from, handoverRest.position, Mathf.SmoothStep(0, 1, t / .8f));
                yield return null;
            }
            RestoreCarried(); progress = Stage.GatlingComplete; handingOver = false; granted=true; selectedRifle=WeaponKind.M107;
            // 권총 구매와 같은 방식으로 보상 무기를 손에 쥐여 준다. 다음 챕터 컷신은 들고 있던 무기를 보여 준다.
            var gatlingWeapon = player ? player.GetComponent<PlayerWeapon>() : null;
            if (gatlingWeapon && WeaponCatalog.Model(WeaponKind.Gatling)) {gatlingWeapon.Equip(selectedRifle);gatlingWeapon.GrantMissionAmmo(180);}
            purchasedWeapon = selectedRifle;
            Talk(new[] { "무기상: 본체, 거치대, 탄약까지 전부 돌아왔군.", "무기상: 약속대로 M107, M249, M2 중기관총을 모두 너희 매장으로 보내지.", "플레이어: 이번에는 우리가 지킬 차례야." },
                () => { Close(); StorySceneFade.FadeOutAndLoad("YamajakiChapter"); });
        }
        public void PreviewSmg() { if(screen!=ScreenKind.Candidates)return;selectedRifle=WeaponKind.M249;ChooseGatling(); }
        public void TakeInspectedBox()
        {
            if (screen != ScreenKind.Box || progress != Stage.Compare || !inspected || Time.timeScale <= 0) return;
            if (!assembled || Time.unscaledTime < inputAfter) return;
            carriedIndex = Array.IndexOf(boxes, inspected);
            progress = Stage.Carry;
            AttachCorrectBox();
            Close();
        }
        void AttachCorrectBox()
        {
            if (!player) return;
            for (int i = 0; i < boxes.Length; i++)
                if (i == carriedIndex && boxes[i])
                {
                    var box = boxes[i];
                    carried = box; boxRestPosition = box.transform.position; boxRestRotation = box.transform.rotation;
                    foreach (var c in box.GetComponentsInChildren<Collider>()) c.enabled = false;
                    break;
                }
        }
        IEnumerator Handover()
        {
            if (!carried) AttachCorrectBox();
            if (!carried) yield break;
            handingOver = true; Lock();
            var from = carried.transform.position; var rotation = carried.transform.rotation;
            float elapsed = 0;
            while (elapsed < .8f)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / .8f));
                carried.transform.SetPositionAndRotation(Vector3.Lerp(from, handoverRest.position, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * .1f, Quaternion.Slerp(rotation, handoverRest.rotation, t));
                yield return null;
            }
            bool correct = carried.code == slipCode;
            RestoreCarried(); carriedIndex = -1;
            if (!correct)
            {
                progress = Stage.Compare; handingOver = false;
                Talk(wrongBox, Close); yield break;
            }
            credit = Mathf.Max(0, pistolPrice); progress = Stage.Purchase;
            handingOver = false;
            RefreshAvailability(); Talk(accepted, ShowPurchase);
        }
        void ShowPurchase()
        {
            purchaseSummary.text = $"권총 · 바뀐 전표\n\n의뢰 대금  {credit:N0}원\n권총 가격  {pistolPrice:N0}원\n\n의뢰 대금으로 정산 · 추가 부담 0원";
            Show(ScreenKind.Purchase);
        }
        public void BuyPistol()
        {
            if (screen != ScreenKind.Purchase || progress != Stage.Purchase || granted || credit < pistolPrice || Time.timeScale <= 0) return;
            var weapon = player ? player.GetComponent<PlayerWeapon>() : null;
            if (!weapon || !WeaponCatalog.Model(WeaponKind.Pistol)) { purchaseSummary.text = "권총 지급 연결을 확인해야 합니다. 정산 대금은 보존됩니다."; return; }
            // Escrow: the earned fee pays for exactly one weapon, without touching daily sales.
            weapon.Equip(WeaponKind.Pistol); purchasedWeapon = WeaponKind.Pistol;
            credit -= pistolPrice; granted = true; progress = Stage.Complete;
            Talk(settlement, () => { Close(); StorySceneFade.FadeOutAndLoad("YamajakiChapter"); });
        }
        // 발표용 치트: 고른 의뢰의 보상 무기를 주고 다음 장면(YamajakiChapter)으로 넘어간다.
        // 아직 고르지 않았으면 권총 의뢰로 처리한다.
        public bool DeveloperComplete()
        {
            if (handoffOnly || !Available || progress == Stage.Complete || progress == Stage.GatlingComplete) return false;
            bool gatling = progress >= Stage.GatlingTravel;
            StopAllCoroutines(); RestoreShake(); RestoreCarried(); movingBlocker = false; handingOver = false;
            if (previewStage) previewStage.SetActive(false); if (chaseCamera) chaseCamera.enabled = false;
            ui.SetActive(false); if (dialoguePanel) dialoguePanel.SetActive(false); screen = ScreenKind.None; Unlock();
            var kind = selectedRifle;
            var weapon = player ? player.GetComponent<PlayerWeapon>() : null;
            if (weapon && WeaponCatalog.Model(kind)) weapon.Equip(kind);
            purchasedWeapon = kind; granted = !gatling; progress = Stage.GatlingComplete;
            StorySceneFade.FadeOutAndLoad("YamajakiChapter");
            return true;
        }
        void Talk(string[] dialogue, Action completed)
        {
            StoryCutscene.ResetAutoAdvance(this); lines = dialogue; line = 0; afterDialogue = completed;
            Show(ScreenKind.Dialogue);
            foreach (var barName in new[] { "Top letterbox", "Bottom letterbox", "Dialogue controls" })
            {
                var bar = dialoguePanel.transform.Find(barName);
                if (bar) bar.gameObject.SetActive(true);
            }
            if (lines == null || lines.Length == 0) FinishDialogue(); else subtitle.text = lines[0];
        }
        public void Next()
        {
            if (screen != ScreenKind.Dialogue || Time.timeScale <= 0 || Time.unscaledTime < inputAfter) return;
            if (++line >= lines.Length) FinishDialogue(); else { subtitle.text = lines[line]; inputAfter = Time.unscaledTime + .2f; }
        }
        public void Skip()
        {
            if (screen == ScreenKind.Dialogue && Time.timeScale > 0 && Time.unscaledTime >= inputAfter) FinishDialogue();
        }
        void FinishDialogue() { var callback = afterDialogue; afterDialogue = null; callback?.Invoke(); }
        void Show(ScreenKind kind)
        {
            Lock(); screen = kind; openedFrame = Time.frameCount; inputAfter = Time.unscaledTime + .2f;
            ui.SetActive(true);
            if (shade) shade.SetActive(kind != ScreenKind.Dialogue);
            dialoguePanel.SetActive(kind == ScreenKind.Dialogue);
            candidatesPanel.SetActive(kind == ScreenKind.Candidates);
            detailPanel.SetActive(kind == ScreenKind.Slip);
            if (inspectionPanel) inspectionPanel.SetActive(kind == ScreenKind.Box);
            if (previewStage) previewStage.SetActive(kind == ScreenKind.Box);
            purchasePanel.SetActive(kind == ScreenKind.Purchase);
            takeButton.gameObject.SetActive(kind == ScreenKind.Box);
            closeButton.gameObject.SetActive(kind != ScreenKind.Dialogue);
            if (kind == ScreenKind.Candidates) notice.text = "M107 또는 M249 선택 · 의뢰 완료 시 M2_50cal도 반드시 확보";
        }
        public void Close()
        {
            if (handingOver || shaking) return;
            if (previewStage) previewStage.SetActive(false);
            ui.SetActive(false); if (dialoguePanel) dialoguePanel.SetActive(false); screen = ScreenKind.None; afterDialogue = null;
            if (releasing != null) StopCoroutine(releasing);
            releasing = StartCoroutine(ReleaseAfterInput());
        }
        IEnumerator ReleaseAfterInput()
        {
            yield return null;
            // A skipped line must not also become a jump, shot or world interaction.
            while (Keyboard.current != null && (Keyboard.current.spaceKey.isPressed || Keyboard.current.fKey.isPressed) || Mouse.current != null && Mouse.current.leftButton.isPressed) yield return null;
            Cursor.lockState = previousLock; Cursor.visible = previousVisible;
            yield return null; // Consume the cursor recenter delta before restoring camera input.
            Unlock(); releasing = null;
        }
        void Lock()
        {
            if (releasing != null) { StopCoroutine(releasing); releasing = null; }
            if (locked || !player) return;
            locked = true; previousLock = Cursor.lockState; previousVisible = Cursor.visible;
            gravityMove = player.GetComponent<PlayerMove>();
            if (gravityMove)
            {
                previousControllable = gravityMove.isControllable;
                gravityMove.isControllable = false;
            }
            foreach (var b in player.GetComponentsInChildren<MonoBehaviour>(true))
                if (b is PlayerMovement || b is CameraMove || b is PlayerInteraction || b is PlayerInteract || b is PlayerWeapon)
                { suspended[b] = b.enabled; b.enabled = false; }
            var phone = FindFirstObjectByType<PhoneController>();
            if (phone) { suspended[phone] = phone.enabled; phone.enabled = false; }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        void Unlock()
        {
            if (!locked) return;
            if (gravityMove) gravityMove.isControllable = previousControllable;
            gravityMove = null;
            foreach (var pair in suspended) if (pair.Key) pair.Key.enabled = pair.Value;
            suspended.Clear(); locked = false;
            Cursor.lockState = previousLock; Cursor.visible = previousVisible;
        }
        // Keep PlayerMove enabled so its gravity-only branch can land an airborne player.
        PlayerMove gravityMove;
        bool previousControllable;
        void Update()
        {
            if (handoffOnly) { ObserveIntroduction(); return; }
            if (!player) player = FindFirstObjectByType<PlayerCombat>(FindObjectsInactive.Include);
            RefreshAvailability();
            UpdateGatlingTravel();
            TickChase();
            TickRecovery();
            if (!Available) return;
            if (progress == Stage.Carry && !carried && player) AttachCorrectBox();
            objective.text = progress == Stage.Meet || progress == Stage.Choose ? "대비 · 무기상과 이야기하기" :
                progress == Stage.ReadSlip ? (FragmentCount == 3 ? "바뀐 전표 · 카운터에서 전표 조각 이어 붙이기" : $"바뀐 전표 · 상자에서 전표 조각 찾기 ({FragmentCount}/3)") :
                progress == Stage.Compare ? "바뀐 전표 · 전표와 상자 끝번호 대조" :
                progress == Stage.Carry ? "바뀐 전표 · 상자를 무기상에게 인계" :
                progress == Stage.Purchase ? "바뀐 전표 · 의뢰 대금으로 권총 구매" :
                progress == Stage.GatlingTravel ? "반송된 상자 · 서안골목 입구로 이동" :
                progress == Stage.GatlingDelivery ? "반송된 상자 · 내려서 지정 배송지로 이동" :
                progress == Stage.GatlingArrived ? "반송된 상자 · 도둑 발견" :
                progress == Stage.GatlingChase ? "반송된 상자 · 도둑 추격 (가까이서 F)" :
                progress == Stage.GatlingRetry ? "반송된 상자 · 추격 다시 시작" :
                progress == Stage.CargoSearch ? $"도난 화물 회수 · 화물 표식 확인 ({RecoveryCount}/3)" :
                progress == Stage.CargoBattle ? "도난 화물 회수 · 조직원들을 제압하고 반출로 확보" :
                progress == Stage.GatlingCargoReady ? "도난 화물 회수 · M2 화물 챙기기" :
                progress == Stage.GatlingReturn ? "반송된 상자 · 무기상에게 상자 반납" :
                progress == Stage.GatlingComplete ? "도난 화물 회수 완료 · M107 · M249 · M2 확보" : "바뀐 전표 완료 · 권총 확보";
            int separator=objective.text.IndexOf(" · ",StringComparison.Ordinal);if(separator>=0)objective.text=objective.text.Substring(separator+3);
            prompt.text = "";
            if (player && (player.IsDown || PoliceControl.IsArrestInProgress) && (locked || handingOver))
            { StopAllCoroutines(); RestoreShake(); movingBlocker = false; handingOver = false; if (previewStage) previewStage.SetActive(false); if (chaseCamera) chaseCamera.enabled = false; if (ChasePhase) progress = Stage.GatlingRetry; ui.SetActive(false); if (dialoguePanel) dialoguePanel.SetActive(false); screen = ScreenKind.None; Unlock(); return; }
            if (Time.timeScale <= 0) return;
            if (ModalOpen)
            {
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                if (Time.frameCount <= openedFrame || Time.unscaledTime < inputAfter) return;
                if (screen == ScreenKind.Dialogue)
                { if (PrologueKeyboard.Pressed(Key.Space)) Skip(); else if (StoryCutscene.AutoAdvance(this,subtitle.text)) Next(); }
                else if (PrologueKeyboard.Pressed(Key.Escape)) Close();
                else if (screen == ScreenKind.Box)
                {
                    var keyboard = Keyboard.current;
                    if (keyboard != null) RotateInspection(new Vector2((keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed ? 1 : 0) - (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed ? 1 : 0), (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed ? 1 : 0) - (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed ? 1 : 0)));
                }
            }
            else if (!handingOver && player && player.CanAct && player.View && TryArmsRay(out var hit))
            {
                var point = hit.collider.GetComponentInParent<ChapterThreeArmsPoint>();
                if(point&&point.mission==this&&PrologueKeyboard.Pressed(Key.F)&&CanInteract())Inspect(point,player.GetComponent<ToppingInventory>());
                if (point && point.mission == this) prompt.text = progress==Stage.CargoSearch ? "[F] 화물 표식 확인" : progress==Stage.CargoBattle ? "조직원을 제압해 반출로를 확보하세요" : ChasePhase ? (point == thief ? "[F] 도둑 붙잡기" : "[F] 반송 상자 회수") : point == slip ? "[F] 전표 작업대" : assembled ? "[F] 상자 돌려 보기" : "[F] 상자를 들어 흔들기";
                else if (hit.collider.GetComponentInParent<ChapterThreeArmsMission>() == this) prompt.text = "[F] 무기상과 이야기하기";
            }
        }
        bool TryArmsRay(out RaycastHit hit){
            hit=default;var hits=Physics.RaycastAll(player.View.transform.position,player.View.transform.forward,3f,~0,QueryTriggerInteraction.Ignore);Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var candidate in hits){if(candidate.transform.IsChildOf(player.transform))continue;hit=candidate;return true;}return false;
        }
        void LateUpdate()
        {
            if (thiefCarry && gatlingCargo && (progress == Stage.GatlingArrived || progress == Stage.GatlingChase || progress == Stage.GatlingRetry))
                gatlingCargo.transform.SetPositionAndRotation(thiefCarry.position, thiefCarry.rotation);
            if (screen == ScreenKind.Box && previewCode) RefreshPreviewFont(previewCode.font);
            if (!handoffOnly)
            {
                // Suppress only the obsolete "next story" card, preserving the vehicle gauges.
                if (!oldOrderVisibility && Time.unscaledTime >= findHudAfter)
                {
                    findHudAfter = Time.unscaledTime + 1;
                    var hud = FindFirstObjectByType<CompactHUD>();
                    var order = hud ? hud.transform.Find("Order") : null;
                    if (order) oldOrderVisibility = order.gameObject.AddComponent<CanvasGroup>();
                }
                if (oldOrderVisibility) oldOrderVisibility.alpha = Available ? 0 : 1;
            }
            if (carried && !handingOver && player && player.View)
            {
                var mount = progress == Stage.GatlingReturn && player.RiddenBike ? player.RiddenBike.transform : player.View.transform;
                var offset = mount == player.View.transform ? new Vector3(0, -.42f, .9f) : new Vector3(0, .7f, -.7f);
                carried.transform.SetPositionAndRotation(mount.TransformPoint(offset), Quaternion.Euler(0, mount.eulerAngles.y, 0));
            }
        }
        void RestoreCarried()
        {
            if (!carried) return;
            carried.transform.SetPositionAndRotation(boxRestPosition, boxRestRotation);
            foreach (var c in carried.GetComponentsInChildren<Collider>()) c.enabled = true;
            carried = null;
        }
        void OnDisable()
        {
            ObserveIntroduction(); StopAllCoroutines(); handingOver = false; releasing = null;
            movingBlocker = false;
            if (chaseCamera) chaseCamera.enabled = false;
            if (thiefAgent && thiefAgent.isActiveAndEnabled && thiefAgent.isOnNavMesh) thiefAgent.isStopped = true;
            RestoreShake(); if (previewStage) previewStage.SetActive(false);
            if (ui) ui.SetActive(false); if (dialoguePanel) dialoguePanel.SetActive(false);
            if (objective) objective.gameObject.SetActive(false);
            if (objectivePanel) objectivePanel.SetActive(false);
            if (destinationMarker) destinationMarker.gameObject.SetActive(false);
            if (missionNavigation && (missionNavigation.SelectedPlace == gatlingParking || missionNavigation.SelectedPlace == gatlingDestination || missionNavigation.SelectedPlace == gatlingMerchant)) missionNavigation.StopGuidance();
            if (prompt) prompt.text = "";
            screen = ScreenKind.None; Unlock(); RestoreCarried();
            if (legacyMerchant) legacyMerchant.enabled = legacyEnabled;
            if (oldOrderVisibility) oldOrderVisibility.alpha = 1;
        }
        void OnDestroy() { Font.textureRebuilt -= RefreshPreviewFont; if (previewFontInstance) Destroy(previewFontInstance); if (oldOrderVisibility) Destroy(oldOrderVisibility); }
    }
}
