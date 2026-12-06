using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전용 게임플레이 HUD (Jua 폰트 MokUIFont.Font 사용).
    /// - 좌측 상단 미션 목표 카드
    /// - 상단 중앙 전투 파트 1·2 적 섬멸 진행 바 (처치 수 / 남은 수 바 형식)
    /// - 플레이어를 발각한 적 머리 위 빨간 역삼각형 마커 + 화면 테두리 붉은색 방향 경고 표시
    /// - 3D-2D 목적지 거리 마커 ("회담장 입구 · 42m" 등, 화면 밖 가장자리 고정 지원)
    /// - 슬로우 모션 경비원 3명 제압 전용 UI (타이머 바 + 남은 인원 + 각 경비원 "▼ 제압" 마커)
    /// - 상단 중앙 중간보스(박진웅의 오른팔) 체력바 + 페이즈/잔상 회피 쿨다운 표시
    /// - 좌측 하단 전술 플레이어 HP 패널 (대미지 트레일 바, 상태 배지, 동적 키캡 안내)
    /// - 우측 하단 전술 무기 패널 (무기 아이콘, 권총 15발 탄창 스트립/재장전 바, 게틀링 분할 과열 게이지)
    /// - 중앙 조준점 + 히트마커 + 피격 비네트 + 상호작용 안내([F] 헬기 탑승)
    /// </summary>
    public sealed class Ch4HudUI : MonoBehaviour
    {
        private Canvas hudCanvas;
        private CanvasGroup gameplayHudGroup;

        // 절차적 UI 스프라이트 & 텍스처 (OnDestroy에서 정리, 공용 폰트 에셋은 절대 파괴하지 않음)
        private readonly List<Object> ownedUiAssets = new List<Object>();
        private Sprite panelSprite;
        private Sprite pillSprite;
        private Sprite barFillSprite;
        private Sprite redTriangleSprite;
        private Sprite edgeThreatSprite;
        private Sprite hpCrossSprite;
        private Sprite gatlingIconSprite;
        private Sprite pistolIconSprite;
        private Sprite handIconSprite;

        // 좌측 상단 목표 카드
        private GameObject objectiveCard;
        private Text objectiveCaption;
        private Text objectiveBody;

        // 상단 중앙 전투 섬멸 진행 바 (전투 파트 1·2)
        private GameObject combatProgressRoot;
        private Text combatProgressTitleText;
        private Text combatProgressCountText;
        private Image combatProgressFill;
        private Image combatProgressAccent;
        private bool combatProgressActive;
        private float combatProgressTargetRatio;
        private float combatProgressVisualRatio;

        // 발각된 적 머리 위 빨간 역삼각형 & 화면 테두리 붉은 방향 표시 풀
        private Transform threatOverlayLayer;
        private readonly List<RectTransform> overheadTrianglePool = new List<RectTransform>();
        private readonly List<Image> overheadTriangleImages = new List<Image>();
        private readonly List<RectTransform> edgeThreatPool = new List<RectTransform>();
        private readonly List<Image> edgeThreatImages = new List<Image>();

        // 3D-2D 메인 목적지 거리 마커
        private RectTransform markerRoot;
        private Text markerText;
        private Image markerDiamond;
        private Transform currentWaypointTarget;
        private string currentWaypointTitle = "";
        private Vector3 currentWaypointOffset = new Vector3(0f, 1.8f, 0f);

        // 슬로우 모션 경비원 3명 전용 UI
        private GameObject slowMoRoot;
        private Text slowMoTitleText;
        private Text slowMoCountText;
        private Image slowMoTimerFill;
        private readonly List<RectTransform> ambushGuardMarkers = new List<RectTransform>();
        private readonly List<Text> ambushGuardMarkerTexts = new List<Text>();

        // 상단 중앙 중간보스 체력바
        private GameObject bossBarRoot;
        private Text bossNameText;
        private Text bossPatternText;
        private Image bossHpFill;
        private Image bossHpTrailFill;
        private Image bossDodgeFill;
        private float bossTrailRatio = 1f;

        // 좌측 하단 플레이어 HP 전술 패널
        private Image playerPanelAccent;
        private Image playerHpIcon;
        private Image playerHpFill;
        private Image playerHpTrailFill;
        private Text playerHpValueText;
        private Text playerHpMaxText;
        private Image playerStatusPillBg;
        private Text playerStatusPillText;
        private Image keySlideBg;
        private Text keySlideText;
        private Image keyLeanBg;
        private Text keyLeanText;
        private Image keySprintBg;
        private Text keySprintText;
        private Image keyCrouchBg;
        private Text keyCrouchText;
        private float playerHpTrailRatio = 1f;

        // 좌측 하단 슬라이드 쿨타임 카드 (HP 패널 바로 위)
        private Image slidePanelBg;
        private Image slidePanelAccent;
        private Image slideKeyPillBg;
        private Text slideKeyPillText;
        private Text slideStatusText;
        private Image slideCooldownFill;
        private bool wasSlideCooling;
        private float slideReadyFlashTimer;

        // 우측 하단 무기 전술 패널
        private Image weaponPanelAccent;
        private Image weaponIconImage;
        private Text weaponNameText;
        private Text weaponAmmoMainText;
        private Text weaponAmmoSubText;
        private Image weaponBuffPillBg;
        private Text weaponBuffText;
        private Text weaponHolsterHintText;

        // 게틀링 과열 그룹
        private GameObject heatBarRoot;
        private Image heatBarFill;
        private Text heatStatusText;
        private Text heatPercentText;

        // 권총 탄창 스트립 & 재장전 바 그룹
        private GameObject pistolMagRoot;
        private readonly List<Image> pistolBulletPips = new List<Image>();
        private GameObject pistolReloadBarRoot;
        private Image pistolReloadFill;
        private Text pistolReloadText;

        // 중앙 조준점 & 히트마커 & 상호작용 프롬프트 & 피격 비네트 & 알림 배너
        private GameObject crosshairRoot;
        private Image hitmarkerImage;
        private float hitmarkerTimer;
        private Color hitmarkerColor = Color.white;
        private GameObject interactPromptRoot;
        private Text interactPromptText;
        private Image damageVignette;
        private GameObject centerBannerRoot;
        private Text centerBannerText;
        private float centerBannerTimer;

        private Ch4PlayerMotor playerMotor;
        private Ch4PlayerVitality playerVitality;
        private Ch4PlayerWeaponController playerWeapon;
        private Ch4CutscenePlayer cutscenePlayer;
        private Ch4MidBossAI trackedBoss;
        private List<Ch4EnemyUnit> trackedAmbushGuards;
        private bool slowMoHudActive;

        private void Awake()
        {
            BuildProceduralSprites();
            BuildHUD();
        }

        private void OnDestroy()
        {
            if (playerWeapon != null) playerWeapon.OnHitConfirmed -= HandleHitConfirmed;
            for (int i = 0; i < ownedUiAssets.Count; i++)
            {
                if (ownedUiAssets[i] != null) Destroy(ownedUiAssets[i]);
            }
            ownedUiAssets.Clear();
        }

        public void BindSystems(
            Ch4PlayerMotor motor,
            Ch4PlayerVitality vitality,
            Ch4PlayerWeaponController weapon,
            Ch4CutscenePlayer cutscene)
        {
            if (playerWeapon != null) playerWeapon.OnHitConfirmed -= HandleHitConfirmed;

            playerMotor = motor;
            playerVitality = vitality;
            playerWeapon = weapon;
            cutscenePlayer = cutscene;
            playerHpTrailRatio = vitality != null ? vitality.HealthRatio : 1f;
            wasSlideCooling = false;
            slideReadyFlashTimer = 0f;

            if (playerWeapon != null) playerWeapon.OnHitConfirmed += HandleHitConfirmed;
        }

        public void SetObjective(string caption, string body)
        {
            bool show = !string.IsNullOrWhiteSpace(body);
            if (objectiveCard != null) objectiveCard.SetActive(show);
            if (objectiveCaption != null) objectiveCaption.text = caption ?? "CHAPTER 4";
            if (objectiveBody != null) objectiveBody.text = body ?? "";
        }

        public void SetCombatProgressBar(bool active, string title, int eliminated, int total)
        {
            combatProgressActive = active;
            if (combatProgressRoot == null) return;

            bool blockedByPriorityBar = slowMoHudActive || (trackedBoss != null && trackedBoss.CombatActive && trackedBoss.IsAlive);
            combatProgressRoot.SetActive(active && !blockedByPriorityBar);
            if (!active) return;

            int safeTotal = Mathf.Max(1, total);
            int safeElim = Mathf.Clamp(eliminated, 0, safeTotal);
            int remaining = Mathf.Max(0, safeTotal - safeElim);
            bool allCleared = remaining == 0;

            combatProgressTargetRatio = safeElim / (float)safeTotal;
            if (combatProgressTitleText != null) combatProgressTitleText.text = string.IsNullOrWhiteSpace(title) ? "적 섬멸 현황" : title;
            if (combatProgressCountText != null)
            {
                combatProgressCountText.text = allCleared
                    ? $"처치 완료  {safeElim} / {safeTotal}"
                    : $"처치  {safeElim} / {safeTotal}   ·   남은 적 {remaining}명";
                combatProgressCountText.color = allCleared
                    ? new Color(0.38f, 0.96f, 0.58f, 1f)
                    : new Color(1f, 0.92f, 0.78f, 1f);
            }
            if (combatProgressFill != null)
            {
                combatProgressFill.color = allCleared
                    ? new Color(0.24f, 0.88f, 0.52f, 1f)
                    : Color.Lerp(new Color(0.96f, 0.34f, 0.20f, 1f), new Color(1f, 0.74f, 0.22f, 1f), combatProgressTargetRatio);
            }
            if (combatProgressAccent != null)
            {
                combatProgressAccent.color = allCleared
                    ? new Color(0.28f, 0.94f, 0.56f, 1f)
                    : new Color(1f, 0.42f, 0.22f, 1f);
            }
        }

        public void SetWaypoint(Transform target, string title, Vector3? worldOffset = null)
        {
            currentWaypointTarget = target;
            currentWaypointTitle = title ?? "";
            currentWaypointOffset = worldOffset ?? new Vector3(0f, 1.8f, 0f);
            if (markerRoot != null) markerRoot.gameObject.SetActive(target != null);
        }

        public void ClearWaypoint()
        {
            currentWaypointTarget = null;
            if (markerRoot != null) markerRoot.gameObject.SetActive(false);
        }

        public void SetInteractPrompt(string text)
        {
            bool show = !string.IsNullOrWhiteSpace(text);
            if (interactPromptRoot != null) interactPromptRoot.SetActive(show);
            if (interactPromptText != null) interactPromptText.text = text ?? "";
        }

        public void ShowCenterBanner(string message, float seconds = 2.4f)
        {
            if (centerBannerRoot == null || centerBannerText == null) return;
            centerBannerText.text = message;
            centerBannerRoot.SetActive(true);
            centerBannerTimer = seconds;
        }

        public void SetSlowMoAmbushUI(bool active, float remainingRatio, int remainingGuards, int totalGuards, List<Ch4EnemyUnit> guards)
        {
            slowMoHudActive = active;
            trackedAmbushGuards = guards;
            if (slowMoRoot != null) slowMoRoot.SetActive(active);
            if (active && combatProgressRoot != null) combatProgressRoot.SetActive(false);

            if (active)
            {
                if (slowMoTimerFill != null) slowMoTimerFill.fillAmount = Mathf.Clamp01(remainingRatio);
                if (slowMoCountText != null) slowMoCountText.text = $"남은 경비원: {remainingGuards} / {totalGuards}";
            }
            else
            {
                for (int i = 0; i < ambushGuardMarkers.Count; i++)
                {
                    if (ambushGuardMarkers[i] != null) ambushGuardMarkers[i].gameObject.SetActive(false);
                }
            }
        }

        public void SetTrackedBoss(Ch4MidBossAI boss)
        {
            trackedBoss = boss;
            bossTrailRatio = boss != null ? boss.HealthRatio : 1f;
            if (boss != null && combatProgressRoot != null) combatProgressRoot.SetActive(false);
        }

        private void HandleHitConfirmed(bool isHeadshot, bool killed)
        {
            hitmarkerTimer = killed ? 0.24f : 0.14f;
            hitmarkerColor = killed
                ? new Color(1f, 0.22f, 0.18f, 1f)
                : isHeadshot
                    ? new Color(1f, 0.78f, 0.20f, 1f)
                    : Color.white;
        }

        private void BuildHUD()
        {
            var go = new GameObject("Ch4_GameplayHUD");
            go.transform.SetParent(transform, false);
            hudCanvas = go.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 4100;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            gameplayHudGroup = go.AddComponent<CanvasGroup>();
            gameplayHudGroup.blocksRaycasts = false;
            gameplayHudGroup.interactable = false;

            Font font = Ch4SharedAssets.UIFont;

            // 피격 붉은 비네트
            var vigRect = MakeRect(go.transform, "DamageVignette", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            vigRect.offsetMin = Vector2.zero;
            vigRect.offsetMax = Vector2.zero;
            damageVignette = vigRect.gameObject.AddComponent<Image>();
            damageVignette.color = new Color(0.85f, 0.06f, 0.04f, 0f);
            damageVignette.raycastTarget = false;

            // 발각된 적 머리 위 빨간 역삼각형 & 화면 테두리 방향 경고 전용 레이어
            var threatRt = MakeRect(go.transform, "ThreatOverlayLayer", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            threatRt.offsetMin = Vector2.zero;
            threatRt.offsetMax = Vector2.zero;
            threatOverlayLayer = threatRt;

            // 1) 좌측 상단 목표 카드
            var objRect = MakeRect(go.transform, "ObjectiveCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            objRect.anchoredPosition = new Vector2(30f, -28f);
            objRect.sizeDelta = new Vector2(520f, 102f);
            ApplyPanelStyle(objRect.gameObject, new Color(0.05f, 0.07f, 0.11f, 0.86f));
            objectiveCard = objRect.gameObject;

            var objAccent = MakeRect(objRect, "Accent", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            objAccent.anchoredPosition = new Vector2(10f, -14f);
            objAccent.sizeDelta = new Vector2(4f, 74f);
            objAccent.gameObject.AddComponent<Image>().color = new Color(1f, 0.50f, 0.18f);

            objectiveCaption = MakeText(objRect, "Caption", new Vector2(26f, -12f), new Vector2(480f, 26f), font, 19, new Color(1f, 0.64f, 0.28f), TextAnchor.UpperLeft);
            objectiveBody = MakeText(objRect, "Body", new Vector2(26f, -42f), new Vector2(480f, 52f), font, 23, new Color(0.98f, 0.96f, 0.91f), TextAnchor.UpperLeft);

            // 1-B) 상단 중앙 전투 파트 적 섬멸 진행 바
            BuildCombatProgressBar(go.transform, font);

            // 2) 3D-2D 목적지 거리 마커
            markerRoot = MakeRect(go.transform, "WaypointMarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            markerRoot.sizeDelta = new Vector2(300f, 62f);

            var diaRect = MakeRect(markerRoot, "Diamond", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f));
            diaRect.anchoredPosition = new Vector2(0f, -14f);
            diaRect.sizeDelta = new Vector2(18f, 18f);
            diaRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            markerDiamond = diaRect.gameObject.AddComponent<Image>();
            markerDiamond.color = new Color(1f, 0.62f, 0.18f, 0.96f);

            var mTextRect = MakeRect(markerRoot, "Label", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            mTextRect.anchoredPosition = new Vector2(0f, 2f);
            mTextRect.sizeDelta = new Vector2(320f, 34f);
            markerText = mTextRect.gameObject.AddComponent<Text>();
            markerText.font = font;
            markerText.fontSize = 22;
            markerText.alignment = TextAnchor.MiddleCenter;
            markerText.color = new Color(1f, 0.95f, 0.82f);
            AddOutline(mTextRect.gameObject);
            markerRoot.gameObject.SetActive(false);

            // 3) 슬로우 모션 경비원 3명 제압 HUD
            var smRect = MakeRect(go.transform, "SlowMoPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            smRect.anchoredPosition = new Vector2(0f, -28f);
            smRect.sizeDelta = new Vector2(680f, 114f);
            ApplyPanelStyle(smRect.gameObject, new Color(0.10f, 0.04f, 0.05f, 0.90f));
            slowMoRoot = smRect.gameObject;

            slowMoTitleText = MakeText(smRect, "SlowMoTitle", new Vector2(0f, 34f), new Vector2(660f, 34f), font, 26, new Color(1f, 0.84f, 0.28f), TextAnchor.MiddleCenter, true);
            slowMoTitleText.text = "지금이다! 뒤돌아선 경비원 3명을 모두 제압하라!";

            slowMoCountText = MakeText(smRect, "SlowMoCount", new Vector2(0f, 2f), new Vector2(660f, 26f), font, 22, Color.white, TextAnchor.MiddleCenter, true);

            var smBarBg = MakeRect(smRect, "SlowMoBarBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            smBarBg.anchoredPosition = new Vector2(0f, 16f);
            smBarBg.sizeDelta = new Vector2(600f, 14f);
            smBarBg.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.14f, 0.17f, 0.95f);

            var smBarFill = MakeRect(smBarBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            smBarFill.offsetMin = Vector2.zero;
            smBarFill.offsetMax = Vector2.zero;
            slowMoTimerFill = smBarFill.gameObject.AddComponent<Image>();
            slowMoTimerFill.sprite = barFillSprite;
            slowMoTimerFill.type = Image.Type.Filled;
            slowMoTimerFill.fillMethod = Image.FillMethod.Horizontal;
            slowMoTimerFill.color = new Color(1f, 0.36f, 0.16f, 1f);
            slowMoRoot.SetActive(false);

            // 경비원 3명 개별 타겟 마커 풀 ("▼ 제압")
            for (int i = 0; i < 4; i++)
            {
                var gm = MakeRect(go.transform, "AmbushGuardMarker_" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                gm.sizeDelta = new Vector2(140f, 44f);
                var gText = gm.gameObject.AddComponent<Text>();
                gText.font = font;
                gText.fontSize = 22;
                gText.alignment = TextAnchor.MiddleCenter;
                gText.color = new Color(1f, 0.24f, 0.20f, 1f);
                gText.text = "▼ 제압";
                AddOutline(gm.gameObject);
                gm.gameObject.SetActive(false);
                ambushGuardMarkers.Add(gm);
                ambushGuardMarkerTexts.Add(gText);
            }

            // 4) 상단 중앙 중간보스(박진웅의 오른팔) 체력바
            var bossRect = MakeRect(go.transform, "MidBossBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            bossRect.anchoredPosition = new Vector2(0f, -26f);
            bossRect.sizeDelta = new Vector2(740f, 96f);
            ApplyPanelStyle(bossRect.gameObject, new Color(0.06f, 0.04f, 0.08f, 0.90f));
            bossBarRoot = bossRect.gameObject;

            bossNameText = MakeText(bossRect, "BossName", new Vector2(24f, -10f), new Vector2(400f, 32f), font, 26, new Color(1f, 0.88f, 0.82f), TextAnchor.MiddleLeft);
            bossPatternText = MakeText(bossRect, "BossPattern", new Vector2(400f, -12f), new Vector2(316f, 28f), font, 20, new Color(0.5f, 0.88f, 1f), TextAnchor.MiddleRight);

            var hpBg = MakeRect(bossRect, "BossHpBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            hpBg.anchoredPosition = new Vector2(0f, 26f);
            hpBg.sizeDelta = new Vector2(692f, 22f);
            hpBg.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.12f, 0.15f, 0.95f);

            var trailRt = MakeRect(hpBg, "Trail", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            trailRt.offsetMin = Vector2.zero;
            trailRt.offsetMax = Vector2.zero;
            bossHpTrailFill = trailRt.gameObject.AddComponent<Image>();
            bossHpTrailFill.type = Image.Type.Filled;
            bossHpTrailFill.fillMethod = Image.FillMethod.Horizontal;
            bossHpTrailFill.color = new Color(1f, 0.75f, 0.35f, 0.9f);

            var fillRt = MakeRect(hpBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            bossHpFill = fillRt.gameObject.AddComponent<Image>();
            bossHpFill.sprite = barFillSprite;
            bossHpFill.type = Image.Type.Filled;
            bossHpFill.fillMethod = Image.FillMethod.Horizontal;
            bossHpFill.color = new Color(0.92f, 0.16f, 0.22f, 1f);

            var dodgeBg = MakeRect(bossRect, "DodgeCdBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            dodgeBg.anchoredPosition = new Vector2(0f, 10f);
            dodgeBg.sizeDelta = new Vector2(692f, 7f);
            dodgeBg.gameObject.AddComponent<Image>().color = new Color(0.14f, 0.18f, 0.22f, 0.85f);

            var dodgeFillRt = MakeRect(dodgeBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            dodgeFillRt.offsetMin = Vector2.zero;
            dodgeFillRt.offsetMax = Vector2.zero;
            bossDodgeFill = dodgeFillRt.gameObject.AddComponent<Image>();
            bossDodgeFill.type = Image.Type.Filled;
            bossDodgeFill.fillMethod = Image.FillMethod.Horizontal;
            bossDodgeFill.color = new Color(0.32f, 0.84f, 1f, 0.95f);

            bossBarRoot.SetActive(false);

            // 5) 좌측 하단 전술 플레이어 HP 패널 + 슬라이드 쿨타임 카드
            BuildPlayerVitalityPanel(go.transform, font);
            BuildSlideCooldownPanel(go.transform, font);

            // 6) 우측 하단 전술 무기 패널
            BuildWeaponPanel(go.transform, font);

            // 7) 중앙 조준점 & 히트마커
            var crossRect = MakeRect(go.transform, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            crossRect.sizeDelta = new Vector2(24f, 24f);
            crosshairRoot = crossRect.gameObject;
            CreateCrossLine(crossRect, new Vector2(0f, 7f), new Vector2(2f, 7f));
            CreateCrossLine(crossRect, new Vector2(0f, -7f), new Vector2(2f, 7f));
            CreateCrossLine(crossRect, new Vector2(7f, 0f), new Vector2(7f, 2f));
            CreateCrossLine(crossRect, new Vector2(-7f, 0f), new Vector2(7f, 2f));

            var hitRt = MakeRect(go.transform, "Hitmarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            hitRt.sizeDelta = new Vector2(16f, 16f);
            hitRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            hitmarkerImage = hitRt.gameObject.AddComponent<Image>();
            hitmarkerImage.color = new Color(1f, 1f, 1f, 0f);

            // 8) 상호작용 안내 프롬프트 ([F] 헬기 탑승)
            var intRect = MakeRect(go.transform, "InteractPrompt", new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.5f));
            intRect.sizeDelta = new Vector2(420f, 54f);
            ApplyPanelStyle(intRect.gameObject, new Color(0.05f, 0.07f, 0.11f, 0.90f));
            interactPromptText = MakeText(intRect, "Text", Vector2.zero, new Vector2(400f, 44f), font, 24, new Color(1f, 0.92f, 0.56f), TextAnchor.MiddleCenter, true);
            interactPromptRoot = intRect.gameObject;
            interactPromptRoot.SetActive(false);

            // 9) 중앙 알림 배너
            var banRect = MakeRect(go.transform, "CenterBanner", new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f));
            banRect.sizeDelta = new Vector2(680f, 68f);
            ApplyPanelStyle(banRect.gameObject, new Color(0.07f, 0.04f, 0.06f, 0.90f));
            centerBannerText = MakeText(banRect, "Text", Vector2.zero, new Vector2(650f, 56f), font, 27, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleCenter, true);
            centerBannerRoot = banRect.gameObject;
            centerBannerRoot.SetActive(false);
        }

        private void BuildCombatProgressBar(Transform parent, Font font)
        {
            var rt = MakeRect(parent, "CombatProgressPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            rt.anchoredPosition = new Vector2(0f, -26f);
            rt.sizeDelta = new Vector2(580f, 82f);
            ApplyPanelStyle(rt.gameObject, new Color(0.05f, 0.07f, 0.11f, 0.88f));
            combatProgressRoot = rt.gameObject;

            var accentRt = MakeRect(rt, "TopAccent", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            accentRt.offsetMin = new Vector2(12f, -4f);
            accentRt.offsetMax = new Vector2(-12f, -1f);
            combatProgressAccent = accentRt.gameObject.AddComponent<Image>();
            combatProgressAccent.color = new Color(1f, 0.42f, 0.22f, 1f);

            combatProgressTitleText = MakeText(rt, "Title", new Vector2(20f, -12f), new Vector2(300f, 26f), font, 20, new Color(0.98f, 0.94f, 0.86f), TextAnchor.MiddleLeft);
            AddOutline(combatProgressTitleText.gameObject);

            combatProgressCountText = MakeText(rt, "Count", new Vector2(280f, -12f), new Vector2(280f, 26f), font, 20, new Color(1f, 0.90f, 0.72f), TextAnchor.MiddleRight);
            AddOutline(combatProgressCountText.gameObject);

            var bgRt = MakeRect(rt, "ProgressBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            bgRt.anchoredPosition = new Vector2(0f, 16f);
            bgRt.sizeDelta = new Vector2(540f, 18f);
            var bgImg = bgRt.gameObject.AddComponent<Image>();
            bgImg.sprite = pillSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.14f, 0.16f, 0.22f, 0.95f);

            var fillRt = MakeRect(bgRt, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            combatProgressFill = fillRt.gameObject.AddComponent<Image>();
            combatProgressFill.sprite = barFillSprite;
            combatProgressFill.type = Image.Type.Filled;
            combatProgressFill.fillMethod = Image.FillMethod.Horizontal;
            combatProgressFill.fillAmount = 0f;
            combatProgressFill.color = new Color(0.96f, 0.34f, 0.20f, 1f);

            combatProgressRoot.SetActive(false);
        }

        private void BuildPlayerVitalityPanel(Transform parent, Font font)
        {
            var pPanel = MakeRect(parent, "PlayerPanel", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            pPanel.anchoredPosition = new Vector2(30f, 28f);
            pPanel.sizeDelta = new Vector2(448f, 122f);
            ApplyPanelStyle(pPanel.gameObject, new Color(0.05f, 0.07f, 0.11f, 0.88f));

            // 좌측 컬러 포인트 바
            var accRt = MakeRect(pPanel, "LeftAccent", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));
            accRt.offsetMin = new Vector2(8f, 12f);
            accRt.offsetMax = new Vector2(13f, -12f);
            playerPanelAccent = accRt.gameObject.AddComponent<Image>();
            playerPanelAccent.color = new Color(0.24f, 0.88f, 0.50f, 1f);

            // 의료 십자/방패 아이콘
            var iconRt = MakeRect(pPanel, "HpIcon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            iconRt.anchoredPosition = new Vector2(24f, -15f);
            iconRt.sizeDelta = new Vector2(28f, 28f);
            playerHpIcon = iconRt.gameObject.AddComponent<Image>();
            playerHpIcon.sprite = hpCrossSprite;
            playerHpIcon.color = new Color(0.32f, 0.94f, 0.56f, 1f);

            var hpLabel = MakeText(pPanel, "HpLabel", new Vector2(60f, -17f), new Vector2(50f, 24f), font, 18, new Color(0.68f, 0.78f, 0.88f), TextAnchor.MiddleLeft);
            hpLabel.text = "체력";

            playerHpValueText = MakeText(pPanel, "HpValue", new Vector2(106f, -10f), new Vector2(88f, 36f), font, 31, Color.white, TextAnchor.MiddleLeft);
            AddOutline(playerHpValueText.gameObject);

            playerHpMaxText = MakeText(pPanel, "HpMax", new Vector2(174f, -18f), new Vector2(90f, 24f), font, 18, new Color(0.60f, 0.70f, 0.80f), TextAnchor.MiddleLeft);

            // 우측 상단 상태 배지 (안정 / 슬라이드 / 피킹 / 위험)
            var statusRt = MakeRect(pPanel, "StatusPill", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            statusRt.anchoredPosition = new Vector2(-16f, -14f);
            statusRt.sizeDelta = new Vector2(126f, 28f);
            playerStatusPillBg = statusRt.gameObject.AddComponent<Image>();
            playerStatusPillBg.sprite = pillSprite;
            playerStatusPillBg.type = Image.Type.Sliced;
            playerStatusPillBg.color = new Color(0.12f, 0.34f, 0.24f, 0.9f);
            playerStatusPillText = MakeText(statusRt, "Text", Vector2.zero, new Vector2(120f, 26f), font, 15, new Color(0.55f, 1f, 0.74f), TextAnchor.MiddleCenter, true);
            playerStatusPillText.text = "전투 안정";

            // 이중 레이어 체력 바 (대미지 트레일 + 분할 그라데이션)
            var hpBg = MakeRect(pPanel, "HPBg", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            hpBg.anchoredPosition = new Vector2(24f, -52f);
            hpBg.sizeDelta = new Vector2(408f, 20f);
            var hpBgImg = hpBg.gameObject.AddComponent<Image>();
            hpBgImg.sprite = pillSprite;
            hpBgImg.type = Image.Type.Sliced;
            hpBgImg.color = new Color(0.12f, 0.15f, 0.20f, 0.96f);

            var trailRt = MakeRect(hpBg, "Trail", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            trailRt.offsetMin = new Vector2(2f, 2f);
            trailRt.offsetMax = new Vector2(-2f, -2f);
            playerHpTrailFill = trailRt.gameObject.AddComponent<Image>();
            playerHpTrailFill.type = Image.Type.Filled;
            playerHpTrailFill.fillMethod = Image.FillMethod.Horizontal;
            playerHpTrailFill.color = new Color(1f, 0.64f, 0.26f, 0.85f);

            var fillRt = MakeRect(hpBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            playerHpFill = fillRt.gameObject.AddComponent<Image>();
            playerHpFill.sprite = barFillSprite;
            playerHpFill.type = Image.Type.Filled;
            playerHpFill.fillMethod = Image.FillMethod.Horizontal;
            playerHpFill.color = new Color(0.24f, 0.88f, 0.48f, 1f);

            // 하단 전술 키캡 배지 4개 (Z 슬라이드 / Q·E 피킹 / Shift 달리기 / Ctrl 앉기)
            CreateActionKeyBadge(pPanel, new Vector2(24f, -84f), 108f, "[Z] 슬라이드", font, out keySlideBg, out keySlideText);
            CreateActionKeyBadge(pPanel, new Vector2(138f, -84f), 100f, "[Q/E] 피킹", font, out keyLeanBg, out keyLeanText);
            CreateActionKeyBadge(pPanel, new Vector2(244f, -84f), 96f, "[Shift] 달리기", font, out keySprintBg, out keySprintText);
            CreateActionKeyBadge(pPanel, new Vector2(346f, -84f), 86f, "[Ctrl] 앉기", font, out keyCrouchBg, out keyCrouchText);
        }

        private void BuildSlideCooldownPanel(Transform parent, Font font)
        {
            var sPanel = MakeRect(parent, "SlideCooldownPanel", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            sPanel.anchoredPosition = new Vector2(30f, 160f);
            sPanel.sizeDelta = new Vector2(316f, 58f);
            ApplyPanelStyle(sPanel.gameObject, new Color(0.05f, 0.08f, 0.13f, 0.88f));
            slidePanelBg = sPanel.GetComponent<Image>();

            // 좌측 컬러 포인트 바
            var accRt = MakeRect(sPanel, "SlideAccent", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));
            accRt.offsetMin = new Vector2(8f, 10f);
            accRt.offsetMax = new Vector2(13f, -10f);
            slidePanelAccent = accRt.gameObject.AddComponent<Image>();
            slidePanelAccent.color = new Color(0.22f, 0.90f, 1f, 1f);

            // [Shift+Z] 키 배지
            var keyRt = MakeRect(sPanel, "SlideKeyPill", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            keyRt.anchoredPosition = new Vector2(22f, -9f);
            keyRt.sizeDelta = new Vector2(82f, 22f);
            slideKeyPillBg = keyRt.gameObject.AddComponent<Image>();
            slideKeyPillBg.sprite = pillSprite;
            slideKeyPillBg.type = Image.Type.Sliced;
            slideKeyPillBg.color = new Color(0.10f, 0.34f, 0.44f, 0.95f);
            slideKeyPillText = MakeText(keyRt, "Text", Vector2.zero, new Vector2(78f, 20f), font, 13, new Color(0.74f, 0.98f, 1f), TextAnchor.MiddleCenter, true);
            slideKeyPillText.text = "Shift + Z";

            var titleText = MakeText(sPanel, "Title", new Vector2(110f, -8f), new Vector2(84f, 24f), font, 18, Color.white, TextAnchor.MiddleLeft);
            titleText.text = "슬라이드";
            AddOutline(titleText.gameObject);

            slideStatusText = MakeText(sPanel, "Status", new Vector2(184f, -9f), new Vector2(118f, 22f), font, 15, new Color(0.48f, 0.98f, 1f), TextAnchor.MiddleRight);
            slideStatusText.text = "준비 완료";
            AddOutline(slideStatusText.gameObject);

            // 5초 쿨타임 게이지 바
            var bgRt = MakeRect(sPanel, "SlideBarBg", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            bgRt.anchoredPosition = new Vector2(22f, -38f);
            bgRt.sizeDelta = new Vector2(280f, 12f);
            var bgImg = bgRt.gameObject.AddComponent<Image>();
            bgImg.sprite = pillSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.12f, 0.15f, 0.21f, 0.96f);

            var fillRt = MakeRect(bgRt, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            slideCooldownFill = fillRt.gameObject.AddComponent<Image>();
            slideCooldownFill.sprite = barFillSprite;
            slideCooldownFill.type = Image.Type.Filled;
            slideCooldownFill.fillMethod = Image.FillMethod.Horizontal;
            slideCooldownFill.fillAmount = 1f;
            slideCooldownFill.color = new Color(0.22f, 0.90f, 1f, 1f);
        }

        private void BuildWeaponPanel(Transform parent, Font font)
        {
            var wPanel = MakeRect(parent, "WeaponPanel", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f));
            wPanel.anchoredPosition = new Vector2(-30f, 28f);
            wPanel.sizeDelta = new Vector2(448f, 142f);
            ApplyPanelStyle(wPanel.gameObject, new Color(0.05f, 0.07f, 0.11f, 0.88f));

            // 우측 컬러 포인트 바
            var accRt = MakeRect(wPanel, "RightAccent", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f));
            accRt.offsetMin = new Vector2(-13f, 12f);
            accRt.offsetMax = new Vector2(-8f, -12f);
            weaponPanelAccent = accRt.gameObject.AddComponent<Image>();
            weaponPanelAccent.color = new Color(1f, 0.68f, 0.22f, 1f);

            // 무기 아이콘 + 이름
            var iconRt = MakeRect(wPanel, "WeaponIcon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            iconRt.anchoredPosition = new Vector2(20f, -15f);
            iconRt.sizeDelta = new Vector2(44f, 26f);
            weaponIconImage = iconRt.gameObject.AddComponent<Image>();
            weaponIconImage.sprite = gatlingIconSprite;
            weaponIconImage.color = new Color(1f, 0.84f, 0.44f, 1f);

            weaponNameText = MakeText(wPanel, "WeaponName", new Vector2(72f, -12f), new Vector2(180f, 34f), font, 26, Color.white, TextAnchor.MiddleLeft);
            AddOutline(weaponNameText.gameObject);

            // 우측 대형 탄약 / 상태 표시
            weaponAmmoMainText = MakeText(wPanel, "AmmoMain", new Vector2(246f, -10f), new Vector2(118f, 36f), font, 30, new Color(1f, 0.88f, 0.44f), TextAnchor.MiddleRight);
            AddOutline(weaponAmmoMainText.gameObject);
            weaponAmmoSubText = MakeText(wPanel, "AmmoSub", new Vector2(368f, -18f), new Vector2(56f, 24f), font, 17, new Color(0.62f, 0.72f, 0.82f), TextAnchor.MiddleLeft);

            // 중단 A: 게틀링 과열 게이지 그룹
            var heatRootRt = MakeRect(wPanel, "HeatGroup", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            heatRootRt.anchoredPosition = new Vector2(0f, -54f);
            heatRootRt.sizeDelta = new Vector2(-42f, 44f);
            heatBarRoot = heatRootRt.gameObject;

            heatStatusText = MakeText(heatRootRt, "HeatLabel", new Vector2(0f, 0f), new Vector2(260f, 20f), font, 16, new Color(1f, 0.78f, 0.42f), TextAnchor.MiddleLeft);
            heatPercentText = MakeText(heatRootRt, "HeatPct", new Vector2(260f, 0f), new Vector2(146f, 20f), font, 16, new Color(1f, 0.88f, 0.56f), TextAnchor.MiddleRight);

            var hBg = MakeRect(heatRootRt, "HeatBg", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            hBg.anchoredPosition = new Vector2(0f, 2f);
            hBg.sizeDelta = new Vector2(0f, 18f);
            var hBgImg = hBg.gameObject.AddComponent<Image>();
            hBgImg.sprite = pillSprite;
            hBgImg.type = Image.Type.Sliced;
            hBgImg.color = new Color(0.14f, 0.14f, 0.18f, 0.96f);

            var hFill = MakeRect(hBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            hFill.offsetMin = new Vector2(2f, 2f);
            hFill.offsetMax = new Vector2(-2f, -2f);
            heatBarFill = hFill.gameObject.AddComponent<Image>();
            heatBarFill.sprite = barFillSprite;
            heatBarFill.type = Image.Type.Filled;
            heatBarFill.fillMethod = Image.FillMethod.Horizontal;
            heatBarFill.color = new Color(1f, 0.58f, 0.14f, 1f);

            // 중단 B: 권총 15발 시각 탄창 스트립 + 재장전 바
            var magRootRt = MakeRect(wPanel, "PistolMagGroup", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            magRootRt.anchoredPosition = new Vector2(0f, -56f);
            magRootRt.sizeDelta = new Vector2(-42f, 40f);
            pistolMagRoot = magRootRt.gameObject;

            pistolBulletPips.Clear();
            const int pipCount = 15;
            float totalWidth = 406f;
            float gap = 5f;
            float pipWidth = (totalWidth - gap * (pipCount - 1)) / pipCount;
            for (int i = 0; i < pipCount; i++)
            {
                var pipRt = MakeRect(magRootRt, "BulletPip_" + i, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                pipRt.anchoredPosition = new Vector2(i * (pipWidth + gap), 4f);
                pipRt.sizeDelta = new Vector2(pipWidth, 20f);
                var pipImg = pipRt.gameObject.AddComponent<Image>();
                pipImg.sprite = pillSprite;
                pipImg.type = Image.Type.Sliced;
                pipImg.color = new Color(1f, 0.84f, 0.34f, 1f);
                pistolBulletPips.Add(pipImg);
            }

            var reloadRt = MakeRect(magRootRt, "ReloadBar", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            reloadRt.anchoredPosition = new Vector2(0f, 0f);
            reloadRt.sizeDelta = new Vector2(0f, 10f);
            reloadRt.gameObject.AddComponent<Image>().color = new Color(0.14f, 0.18f, 0.24f, 0.95f);
            pistolReloadBarRoot = reloadRt.gameObject;

            var rFillRt = MakeRect(reloadRt, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            rFillRt.offsetMin = Vector2.zero;
            rFillRt.offsetMax = Vector2.zero;
            pistolReloadFill = rFillRt.gameObject.AddComponent<Image>();
            pistolReloadFill.type = Image.Type.Filled;
            pistolReloadFill.fillMethod = Image.FillMethod.Horizontal;
            pistolReloadFill.color = new Color(0.36f, 0.88f, 1f, 1f);

            pistolReloadText = MakeText(magRootRt, "ReloadTxt", new Vector2(0f, 0f), new Vector2(406f, 22f), font, 16, new Color(0.45f, 0.92f, 1f), TextAnchor.MiddleCenter);
            pistolReloadText.text = "재장전 중...";
            pistolReloadBarRoot.SetActive(false);
            pistolReloadText.gameObject.SetActive(false);
            pistolMagRoot.SetActive(false);

            // 하단 무기 버프 태그 + [X] 토글 키캡
            var buffPillRt = MakeRect(wPanel, "BuffPill", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            buffPillRt.anchoredPosition = new Vector2(20f, 12f);
            buffPillRt.sizeDelta = new Vector2(270f, 28f);
            weaponBuffPillBg = buffPillRt.gameObject.AddComponent<Image>();
            weaponBuffPillBg.sprite = pillSprite;
            weaponBuffPillBg.type = Image.Type.Sliced;
            weaponBuffPillBg.color = new Color(0.18f, 0.15f, 0.10f, 0.92f);
            weaponBuffText = MakeText(buffPillRt, "BuffText", Vector2.zero, new Vector2(262f, 26f), font, 15, new Color(1f, 0.84f, 0.52f), TextAnchor.MiddleCenter, true);

            var holRt = MakeRect(wPanel, "HolsterPill", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f));
            holRt.anchoredPosition = new Vector2(-22f, 12f);
            holRt.sizeDelta = new Vector2(126f, 28f);
            var holImg = holRt.gameObject.AddComponent<Image>();
            holImg.sprite = pillSprite;
            holImg.type = Image.Type.Sliced;
            holImg.color = new Color(0.13f, 0.16f, 0.22f, 0.95f);
            weaponHolsterHintText = MakeText(holRt, "Text", Vector2.zero, new Vector2(120f, 26f), font, 15, new Color(0.86f, 0.92f, 0.98f), TextAnchor.MiddleCenter, true);
            weaponHolsterHintText.text = "[X] 무기 넣기";
        }

        private void CreateActionKeyBadge(Transform parent, Vector2 pos, float width, string label, Font font, out Image bg, out Text txt)
        {
            var rt = MakeRect(parent, "Badge_" + label, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, 26f);
            bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = pillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.12f, 0.15f, 0.21f, 0.92f);

            txt = MakeText(rt, "Label", Vector2.zero, new Vector2(width - 6f, 24f), font, 15, new Color(0.76f, 0.85f, 0.94f), TextAnchor.MiddleCenter, true);
            txt.text = label;
        }

        private void ApplyPanelStyle(GameObject go, Color bgColor)
        {
            var img = go.AddComponent<Image>();
            img.sprite = panelSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = false;
        }

        private static void CreateCrossLine(Transform parent, Vector2 pos, Vector2 size)
        {
            var rt = MakeRect(parent, "Line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.88f);
        }

        private static RectTransform MakeRect(Transform parent, string name, Vector2 min, Vector2 max, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        private static Text MakeText(Transform parent, string name, Vector2 pos, Vector2 size, Font font, int fontSize, Color color, TextAnchor align, bool centeredAnchor = false)
        {
            Vector2 anc = centeredAnchor ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);
            var rt = MakeRect(parent, name, anc, anc, anc);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static void AddOutline(GameObject go)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private void LateUpdate()
        {
            bool hideGameplay = cutscenePlayer != null && cutscenePlayer.IsPlaying && !slowMoHudActive;
            if (gameplayHudGroup != null)
            {
                gameplayHudGroup.alpha = hideGameplay ? 0f : 1f;
            }

            if (centerBannerTimer > 0f)
            {
                centerBannerTimer -= Time.unscaledDeltaTime;
                if (centerBannerTimer <= 0f && centerBannerRoot != null) centerBannerRoot.SetActive(false);
            }

            if (hideGameplay) return;

            UpdateCombatProgressBarVisual();
            UpdateDetectedEnemyIndicators();
            UpdateWaypointMarker();
            UpdateAmbushGuardMarkers();
            UpdateBossBar();
            UpdatePlayerStatus();
            UpdateWeaponStatus();
            UpdateHitmarkerAndVignette();
        }

        private void UpdateCombatProgressBarVisual()
        {
            if (combatProgressRoot == null) return;
            bool blocked = slowMoHudActive || (trackedBoss != null && trackedBoss.CombatActive && trackedBoss.IsAlive);
            bool shouldShow = combatProgressActive && !blocked;
            if (combatProgressRoot.activeSelf != shouldShow) combatProgressRoot.SetActive(shouldShow);
            if (!shouldShow || combatProgressFill == null) return;

            combatProgressVisualRatio = Mathf.MoveTowards(combatProgressVisualRatio, combatProgressTargetRatio, Time.unscaledDeltaTime * 2.2f);
            combatProgressFill.fillAmount = combatProgressVisualRatio;
        }

        /// <summary>
        /// 플레이어를 발각한 모든 적(HasDetectedPlayer)에 대해:
        /// 1) 시야 내 머리 위 빨간 역삼각형(▼) 표시
        /// 2) 화면 테두리에 해당 적 방향을 붉은색으로 표시
        /// </summary>
        private void UpdateDetectedEnemyIndicators()
        {
            Camera cam = playerMotor != null ? playerMotor.PlayerCamera : Camera.main;
            var coord = Ch4CombatCoordinator.Instance;

            int triUsed = 0;
            int edgeUsed = 0;

            if (cam != null && cam.isActiveAndEnabled && coord != null && !slowMoHudActive)
            {
                var units = coord.AllUnits;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == null || !u.IsAlive || !u.CombatActive || !u.HasDetectedPlayer || u.IsAmbushVulnerable) continue;
                    PlaceThreatMarkersForTarget(cam, u.AimTarget.position, ref triUsed, ref edgeUsed);
                }

                var boss = coord.MidBoss;
                if (boss != null && boss.IsAlive && boss.CombatActive && boss.HasDetectedPlayer)
                {
                    PlaceThreatMarkersForTarget(cam, boss.AimTarget.position, ref triUsed, ref edgeUsed);
                }
            }

            for (int i = triUsed; i < overheadTrianglePool.Count; i++)
            {
                if (overheadTrianglePool[i] != null) overheadTrianglePool[i].gameObject.SetActive(false);
            }
            for (int i = edgeUsed; i < edgeThreatPool.Count; i++)
            {
                if (edgeThreatPool[i] != null) edgeThreatPool[i].gameObject.SetActive(false);
            }
        }

        private void PlaceThreatMarkersForTarget(Camera cam, Vector3 aimWorldPos, ref int triUsed, ref int edgeUsed)
        {
            Vector3 headMarkerWorld = aimWorldPos + Vector3.up * 0.48f;
            Vector3 vp = cam.WorldToViewportPoint(headMarkerWorld);
            bool inFront = vp.z > 0.1f;
            bool onScreen = inFront && vp.x >= 0.03f && vp.x <= 0.97f && vp.y >= 0.04f && vp.y <= 0.95f;

            // 1) 화면 안에 있는 발각 적 머리 위 빨간 역삼각형
            if (onScreen)
            {
                EnsureOverheadTriangleSlot(triUsed);
                var rt = overheadTrianglePool[triUsed];
                var img = overheadTriangleImages[triUsed];
                rt.gameObject.SetActive(true);

                float dist = Vector3.Distance(cam.transform.position, aimWorldPos);
                float size = Mathf.Lerp(26f, 17f, Mathf.Clamp01((dist - 6f) / 36f));
                float bob = Mathf.Sin(Time.unscaledTime * 5.2f + triUsed) * 3.0f;

                rt.anchorMin = new Vector2(vp.x, vp.y);
                rt.anchorMax = new Vector2(vp.x, vp.y);
                rt.anchoredPosition = new Vector2(0f, 6f + bob);
                rt.sizeDelta = new Vector2(size, size);
                img.color = new Color(1f, 0.16f, 0.14f, 0.96f);
                triUsed++;
            }

            // 2) 화면 테두리 붉은색 위치 표시 (발각한 모든 적의 방향을 테두리에 표시, 화면 밖/후방일수록 강하게 강조)
            EnsureEdgeThreatSlot(edgeUsed);
            var edgeRt = edgeThreatPool[edgeUsed];
            var edgeImg = edgeThreatImages[edgeUsed];
            edgeRt.gameObject.SetActive(true);

            Vector2 dirFromCenter = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (!inFront) dirFromCenter = -dirFromCenter;
            if (dirFromCenter.sqrMagnitude < 0.0004f) dirFromCenter = Vector2.up;

            // 화면 정중앙에서 적 방향 광선이 화면 외곽 테두리(0.015~0.985)에 닿는 정확한 점 계산
            float halfW = 0.486f;
            float halfH = 0.478f;
            float tx = Mathf.Abs(dirFromCenter.x) > 0.0001f ? halfW / Mathf.Abs(dirFromCenter.x) : float.MaxValue;
            float ty = Mathf.Abs(dirFromCenter.y) > 0.0001f ? halfH / Mathf.Abs(dirFromCenter.y) : float.MaxValue;
            float tEdge = Mathf.Min(tx, ty);

            Vector2 borderPos = new Vector2(
                Mathf.Clamp(0.5f + dirFromCenter.x * tEdge, 0.014f, 0.986f),
                Mathf.Clamp(0.5f + dirFromCenter.y * tEdge, 0.022f, 0.978f));

            edgeRt.anchorMin = borderPos;
            edgeRt.anchorMax = borderPos;
            edgeRt.anchoredPosition = Vector2.zero;

            // 텍스처 상단(+Y)이 화면 바깥(적 방향)을 향하도록 회전
            float angleDeg = Mathf.Atan2(dirFromCenter.y, dirFromCenter.x) * Mathf.Rad2Deg - 90f;
            edgeRt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

            float pulse = 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 8f + edgeUsed * 1.3f);
            float alpha = onScreen ? 0.50f * pulse : 0.94f * pulse;
            float width = onScreen ? 132f : 178f;
            float height = onScreen ? 28f : 38f;
            edgeRt.sizeDelta = new Vector2(width, height);
            edgeImg.color = new Color(1f, 0.12f, 0.10f, alpha);
            edgeUsed++;
        }

        private void EnsureOverheadTriangleSlot(int index)
        {
            while (overheadTrianglePool.Count <= index)
            {
                var rt = MakeRect(threatOverlayLayer, "DetectedTri_" + overheadTrianglePool.Count, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f));
                rt.sizeDelta = new Vector2(22f, 22f);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = redTriangleSprite;
                img.raycastTarget = false;
                rt.gameObject.SetActive(false);
                overheadTrianglePool.Add(rt);
                overheadTriangleImages.Add(img);
            }
        }

        private void EnsureEdgeThreatSlot(int index)
        {
            while (edgeThreatPool.Count <= index)
            {
                var rt = MakeRect(threatOverlayLayer, "EdgeThreat_" + edgeThreatPool.Count, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f));
                rt.sizeDelta = new Vector2(168f, 36f);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = edgeThreatSprite;
                img.raycastTarget = false;
                rt.gameObject.SetActive(false);
                edgeThreatPool.Add(rt);
                edgeThreatImages.Add(img);
            }
        }

        private void UpdateWaypointMarker()
        {
            if (markerRoot == null || currentWaypointTarget == null) return;
            Camera cam = playerMotor != null ? playerMotor.PlayerCamera : Camera.main;
            if (cam == null || !cam.isActiveAndEnabled) { markerRoot.gameObject.SetActive(false); return; }

            markerRoot.gameObject.SetActive(true);
            Vector3 targetPos = currentWaypointTarget.position + currentWaypointOffset;
            Vector3 observerPos = playerMotor != null ? playerMotor.transform.position : cam.transform.position;
            PlaceScreenMarker(markerRoot, cam, targetPos);

            float dist = Vector3.Distance(observerPos, currentWaypointTarget.position);
            markerText.text = $"{currentWaypointTitle} · {dist:0}m";
        }

        private void UpdateAmbushGuardMarkers()
        {
            if (!slowMoHudActive || trackedAmbushGuards == null) return;
            Camera cam = playerMotor != null ? playerMotor.PlayerCamera : Camera.main;
            if (cam == null) return;

            for (int i = 0; i < ambushGuardMarkers.Count; i++)
            {
                bool valid = i < trackedAmbushGuards.Count && trackedAmbushGuards[i] != null && trackedAmbushGuards[i].IsAlive;
                ambushGuardMarkers[i].gameObject.SetActive(valid);
                if (valid)
                {
                    Vector3 head = trackedAmbushGuards[i].AimTarget.position + Vector3.up * 0.48f;
                    PlaceScreenMarker(ambushGuardMarkers[i], cam, head);
                }
            }
        }

        private static void PlaceScreenMarker(RectTransform rt, Camera cam, Vector3 worldPos)
        {
            Vector3 vp = cam.WorldToViewportPoint(worldPos);
            bool behind = vp.z <= 0f;
            Vector2 delta = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (behind) delta = -delta;
            if (behind && delta.sqrMagnitude < 0.001f) delta = Vector2.down;

            bool outside = behind || vp.x < 0.07f || vp.x > 0.93f || vp.y < 0.14f || vp.y > 0.84f;
            if (outside)
            {
                float edge = Mathf.Min(0.43f / Mathf.Max(0.001f, Mathf.Abs(delta.x)), 0.34f / Mathf.Max(0.001f, Mathf.Abs(delta.y)));
                vp.x = 0.5f + delta.x * edge;
                vp.y = 0.5f + delta.y * edge;
            }

            Vector2 clamped = new Vector2(Mathf.Clamp(vp.x, 0.07f, 0.93f), Mathf.Clamp(vp.y, 0.14f, 0.84f));
            rt.anchorMin = clamped;
            rt.anchorMax = clamped;
            rt.anchoredPosition = Vector2.zero;
        }

        private void UpdateBossBar()
        {
            if (bossBarRoot == null) return;
            bool show = trackedBoss != null && trackedBoss.CombatActive && trackedBoss.IsAlive;
            bossBarRoot.SetActive(show);
            if (!show) return;

            bossNameText.text = trackedBoss.bossDisplayName + (trackedBoss.IsPhase2 ? "  [2페이즈]" : "");
            bossPatternText.text = trackedBoss.CurrentPatternLabel + (trackedBoss.DodgeReadyRatio >= 0.99f ? " · 회피 준비" : "");

            float hp = trackedBoss.HealthRatio;
            bossHpFill.fillAmount = hp;
            bossTrailRatio = Mathf.MoveTowards(bossTrailRatio, hp, Time.deltaTime * 0.45f);
            bossHpTrailFill.fillAmount = bossTrailRatio;

            bossDodgeFill.fillAmount = trackedBoss.DodgeReadyRatio;
            bossDodgeFill.color = trackedBoss.DodgeReadyRatio >= 0.99f
                ? new Color(0.35f, 0.94f, 1f, 1f)
                : new Color(0.35f, 0.55f, 0.72f, 0.75f);
        }

        private void UpdatePlayerStatus()
        {
            if (playerVitality != null)
            {
                float ratio = playerVitality.HealthRatio;
                playerHpFill.fillAmount = ratio;
                if (playerHpTrailRatio < ratio) playerHpTrailRatio = ratio;
                else playerHpTrailRatio = Mathf.MoveTowards(playerHpTrailRatio, ratio, Time.unscaledDeltaTime * 0.55f);
                playerHpTrailFill.fillAmount = playerHpTrailRatio;

                Color hpColor;
                if (ratio > 0.55f) hpColor = new Color(0.22f, 0.88f, 0.50f, 1f);
                else if (ratio > 0.30f) hpColor = new Color(0.98f, 0.72f, 0.20f, 1f);
                else hpColor = new Color(0.98f, 0.22f, 0.20f, 1f);

                playerHpFill.color = hpColor;
                playerPanelAccent.color = hpColor;
                playerHpIcon.color = hpColor;
                playerHpValueText.text = playerVitality.CurrentHealth.ToString();
                playerHpMaxText.text = $"/ {playerVitality.maxHealth}";

                // 우측 상단 상태 배지 갱신
                float leanVal = playerMotor != null ? playerMotor.LeanAmount : 0f;
                bool leaningLeft = leanVal < -0.15f;
                bool leaningRight = leanVal > 0.15f;
                bool slidingNow = playerMotor != null && playerMotor.IsSliding;
                bool sprintingNow = playerMotor != null && playerMotor.IsSprinting;

                if (ratio <= 0.30f)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 10f);
                    playerStatusPillBg.color = new Color(0.55f, 0.10f, 0.12f, 0.92f * pulse);
                    playerStatusPillText.text = "체력 위험!";
                    playerStatusPillText.color = new Color(1f, 0.72f, 0.70f);
                }
                else if (slidingNow)
                {
                    playerStatusPillBg.color = new Color(0.10f, 0.42f, 0.56f, 0.96f);
                    playerStatusPillText.text = "슬라이드!";
                    playerStatusPillText.color = new Color(0.66f, 0.98f, 1f);
                }
                else if (leaningLeft || leaningRight)
                {
                    playerStatusPillBg.color = new Color(0.24f, 0.28f, 0.44f, 0.94f);
                    playerStatusPillText.text = leaningLeft ? "좌측 피킹" : "우측 피킹";
                    playerStatusPillText.color = new Color(0.76f, 0.92f, 1f);
                }
                else if (sprintingNow)
                {
                    playerStatusPillBg.color = new Color(0.12f, 0.36f, 0.28f, 0.94f);
                    playerStatusPillText.text = "전력 질주";
                    playerStatusPillText.color = new Color(0.64f, 1f, 0.80f);
                }
                else
                {
                    playerStatusPillBg.color = new Color(0.10f, 0.30f, 0.22f, 0.90f);
                    playerStatusPillText.text = "전투 안정";
                    playerStatusPillText.color = new Color(0.54f, 0.98f, 0.72f);
                }
            }

            // 하단 동적 키캡 배지 & 슬라이드 쿨타임 카드 갱신
            bool sprinting = playerMotor != null && playerMotor.IsSprinting;
            bool crouching = playerMotor != null && playerMotor.IsCrouching;
            bool sliding = playerMotor != null && playerMotor.IsSliding;
            bool slideReady = playerMotor == null || playerMotor.IsSlideReady;
            float slideRatio = playerMotor != null ? playerMotor.SlideReadyRatio : 1f;
            float slideRemain = playerMotor != null ? playerMotor.SlideCooldownRemaining : 0f;
            float lean = playerMotor != null ? playerMotor.LeanAmount : 0f;

            if (wasSlideCooling && slideReady)
            {
                slideReadyFlashTimer = 0.85f;
            }
            wasSlideCooling = !slideReady;
            if (slideReadyFlashTimer > 0f)
            {
                slideReadyFlashTimer = Mathf.Max(0f, slideReadyFlashTimer - Time.unscaledDeltaTime);
            }

            // 1) 슬라이드 쿨타임 전용 UI 카드
            if (slideCooldownFill != null)
            {
                slideCooldownFill.fillAmount = slideRatio;
                float flash = Mathf.Clamp01(slideReadyFlashTimer / 0.85f);

                if (sliding)
                {
                    slideCooldownFill.color = new Color(1f, 0.84f, 0.32f, 1f);
                    slidePanelAccent.color = new Color(1f, 0.84f, 0.32f, 1f);
                    slidePanelBg.color = new Color(0.08f, 0.14f, 0.22f, 0.92f);
                    slideKeyPillBg.color = new Color(0.46f, 0.36f, 0.10f, 0.96f);
                    slideKeyPillText.color = new Color(1f, 0.95f, 0.65f);
                    slideStatusText.text = "슬라이드 중!";
                    slideStatusText.color = new Color(1f, 0.90f, 0.45f);
                }
                else if (slideReady)
                {
                    float readyPulse = sprinting ? (0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 9f)) : 1f;
                    Color baseCyan = Color.Lerp(new Color(0.18f, 0.88f, 1f, 1f), Color.white, flash * 0.65f);
                    slideCooldownFill.color = baseCyan;
                    slidePanelAccent.color = baseCyan;
                    slidePanelBg.color = Color.Lerp(
                        new Color(0.05f, 0.09f, 0.14f, 0.88f),
                        new Color(0.10f, 0.26f, 0.34f, 0.94f),
                        Mathf.Max(flash, sprinting ? 0.35f * readyPulse : 0f));
                    slideKeyPillBg.color = sprinting
                        ? new Color(0.12f, 0.48f, 0.60f, 0.98f)
                        : new Color(0.10f, 0.32f, 0.42f, 0.94f);
                    slideKeyPillText.color = sprinting ? Color.white : new Color(0.74f, 0.98f, 1f);
                    slideStatusText.text = flash > 0.15f
                        ? "충전 완료!"
                        : (sprinting ? "사용 가능! [Z]" : "준비 완료");
                    slideStatusText.color = sprinting || flash > 0.15f
                        ? new Color(0.62f, 1f, 1f)
                        : new Color(0.42f, 0.94f, 0.82f);
                }
                else
                {
                    Color coolColor = Color.Lerp(new Color(0.78f, 0.48f, 0.18f, 0.95f), new Color(0.24f, 0.72f, 0.86f, 0.95f), slideRatio);
                    slideCooldownFill.color = coolColor;
                    slidePanelAccent.color = coolColor;
                    slidePanelBg.color = new Color(0.05f, 0.07f, 0.11f, 0.86f);
                    slideKeyPillBg.color = new Color(0.14f, 0.16f, 0.22f, 0.90f);
                    slideKeyPillText.color = new Color(0.56f, 0.64f, 0.74f);
                    slideStatusText.text = $"쿨타임 {slideRemain:F1}s";
                    slideStatusText.color = new Color(0.96f, 0.74f, 0.42f);
                }
            }

            // 2) 플레이어 패널 하단 키캡 4개
            if (sliding)
            {
                keySlideBg.color = new Color(0.46f, 0.36f, 0.10f, 0.96f);
                keySlideText.text = "[Z] 슬라이드!";
                keySlideText.color = new Color(1f, 0.94f, 0.62f);
            }
            else if (slideReady && sprinting)
            {
                keySlideBg.color = new Color(0.10f, 0.46f, 0.56f, 0.98f);
                keySlideText.text = "[Z] 슬라이드!";
                keySlideText.color = new Color(0.74f, 1f, 1f);
            }
            else if (slideReady)
            {
                keySlideBg.color = new Color(0.10f, 0.24f, 0.30f, 0.92f);
                keySlideText.text = "[Z] 슬라이드";
                keySlideText.color = new Color(0.62f, 0.92f, 0.98f);
            }
            else
            {
                keySlideBg.color = new Color(0.12f, 0.14f, 0.20f, 0.88f);
                keySlideText.text = $"[Z] {slideRemain:F1}s";
                keySlideText.color = new Color(0.62f, 0.68f, 0.76f);
            }

            if (lean < -0.15f)
            {
                keyLeanBg.color = new Color(0.14f, 0.42f, 0.54f, 0.96f);
                keyLeanText.text = "[Q] 좌피킹";
                keyLeanText.color = new Color(0.76f, 1f, 1f);
            }
            else if (lean > 0.15f)
            {
                keyLeanBg.color = new Color(0.14f, 0.42f, 0.54f, 0.96f);
                keyLeanText.text = "[E] 우피킹";
                keyLeanText.color = new Color(0.76f, 1f, 1f);
            }
            else
            {
                keyLeanBg.color = new Color(0.12f, 0.15f, 0.21f, 0.90f);
                keyLeanText.text = "[Q/E] 피킹";
                keyLeanText.color = new Color(0.74f, 0.83f, 0.92f);
            }

            keySprintBg.color = sprinting ? new Color(0.16f, 0.42f, 0.26f, 0.95f) : new Color(0.12f, 0.15f, 0.21f, 0.90f);
            keySprintText.color = sprinting ? new Color(0.68f, 1f, 0.80f) : new Color(0.74f, 0.83f, 0.92f);

            keyCrouchBg.color = crouching ? new Color(0.22f, 0.32f, 0.48f, 0.95f) : new Color(0.12f, 0.15f, 0.21f, 0.90f);
            keyCrouchText.color = crouching ? new Color(0.76f, 0.92f, 1f) : new Color(0.74f, 0.83f, 0.92f);
        }

        private void UpdateWeaponStatus()
        {
            if (playerWeapon == null) return;

            if (crosshairRoot != null)
            {
                crosshairRoot.SetActive(playerWeapon.IsWeaponDrawn && (playerMotor == null || !playerMotor.ControlLocked));
            }

            if (!playerWeapon.IsWeaponDrawn)
            {
                weaponIconImage.sprite = handIconSprite;
                weaponIconImage.color = new Color(0.72f, 0.80f, 0.90f, 1f);
                weaponPanelAccent.color = new Color(0.48f, 0.56f, 0.68f, 1f);
                weaponNameText.text = "빈손";
                weaponAmmoMainText.text = "대기";
                weaponAmmoMainText.color = new Color(0.76f, 0.84f, 0.92f, 1f);
                weaponAmmoSubText.text = "";
                weaponBuffPillBg.color = new Color(0.14f, 0.17f, 0.22f, 0.92f);
                weaponBuffText.text = "기본 이동속도 (버프/디버프 해제)";
                weaponBuffText.color = new Color(0.78f, 0.86f, 0.94f);
                weaponHolsterHintText.text = "[X] 무기 꺼내기";
                heatBarRoot.SetActive(false);
                pistolMagRoot.SetActive(false);
                return;
            }

            weaponHolsterHintText.text = "[X] 무기 넣기";

            if (playerWeapon.SelectedWeapon == WeaponKind.Gatling)
            {
                weaponIconImage.sprite = gatlingIconSprite;
                weaponNameText.text = "게틀링건";
                weaponAmmoSubText.text = "";
                heatBarRoot.SetActive(true);
                pistolMagRoot.SetActive(false);
                heatBarFill.fillAmount = playerWeapon.GatlingHeat;
                int heatPct = Mathf.RoundToInt(playerWeapon.GatlingHeat * 100f);
                heatPercentText.text = $"{heatPct}%";

                if (playerWeapon.IsOverheated)
                {
                    float flash = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 18f);
                    Color warn = new Color(1f, 0.18f, 0.16f, flash);
                    weaponPanelAccent.color = warn;
                    weaponIconImage.color = warn;
                    weaponAmmoMainText.text = "과열!";
                    weaponAmmoMainText.color = new Color(1f, 0.34f, 0.30f, 1f);
                    heatBarFill.color = warn;
                    heatStatusText.text = "강제 냉각 대기 중...";
                    heatStatusText.color = new Color(1f, 0.42f, 0.38f);
                    weaponBuffPillBg.color = new Color(0.38f, 0.10f, 0.10f, 0.92f);
                    weaponBuffText.text = "과열 경고 · 사격 일시 중지";
                    weaponBuffText.color = new Color(1f, 0.72f, 0.68f);
                }
                else
                {
                    Color heatCol = Color.Lerp(new Color(0.98f, 0.74f, 0.22f), new Color(1f, 0.24f, 0.14f), playerWeapon.GatlingHeat);
                    weaponPanelAccent.color = heatCol;
                    weaponIconImage.color = new Color(1f, 0.84f, 0.42f, 1f);
                    weaponAmmoMainText.text = "∞";
                    weaponAmmoMainText.color = new Color(1f, 0.88f, 0.46f, 1f);
                    heatBarFill.color = heatCol;
                    heatStatusText.text = "총열 온도";
                    heatStatusText.color = new Color(0.98f, 0.84f, 0.52f);
                    weaponBuffPillBg.color = new Color(0.24f, 0.17f, 0.09f, 0.92f);
                    weaponBuffText.text = "고화력 연사 · 이동속도 -26%";
                    weaponBuffText.color = new Color(1f, 0.82f, 0.48f);
                }
            }
            else
            {
                weaponIconImage.sprite = pistolIconSprite;
                weaponIconImage.color = new Color(0.46f, 0.90f, 1f, 1f);
                weaponPanelAccent.color = new Color(0.32f, 0.84f, 1f, 1f);
                weaponNameText.text = "권총";
                heatBarRoot.SetActive(false);
                pistolMagRoot.SetActive(true);

                if (playerWeapon.IsReloading)
                {
                    weaponAmmoMainText.text = "R";
                    weaponAmmoMainText.color = new Color(0.45f, 0.92f, 1f, 1f);
                    weaponAmmoSubText.text = "장전";
                    pistolReloadBarRoot.SetActive(true);
                    pistolReloadText.gameObject.SetActive(true);
                    pistolReloadFill.fillAmount = playerWeapon.ReloadProgress;
                    for (int i = 0; i < pistolBulletPips.Count; i++)
                    {
                        pistolBulletPips[i].gameObject.SetActive(false);
                    }
                }
                else
                {
                    int ammo = playerWeapon.PistolAmmo;
                    weaponAmmoMainText.text = ammo.ToString();
                    weaponAmmoMainText.color = ammo <= 3 ? new Color(1f, 0.36f, 0.28f, 1f) : new Color(1f, 0.90f, 0.46f, 1f);
                    weaponAmmoSubText.text = "/ ∞";
                    pistolReloadBarRoot.SetActive(false);
                    pistolReloadText.gameObject.SetActive(false);

                    for (int i = 0; i < pistolBulletPips.Count; i++)
                    {
                        pistolBulletPips[i].gameObject.SetActive(true);
                        bool loaded = i < ammo;
                        pistolBulletPips[i].color = loaded
                            ? (ammo <= 3 ? new Color(1f, 0.36f, 0.26f, 1f) : new Color(1f, 0.84f, 0.34f, 1f))
                            : new Color(0.16f, 0.19f, 0.25f, 0.72f);
                    }
                }

                weaponBuffPillBg.color = new Color(0.09f, 0.24f, 0.32f, 0.92f);
                weaponBuffText.text = "기동력 +24% · [R] 재장전";
                weaponBuffText.color = new Color(0.56f, 0.94f, 1f);
            }
        }

        private void UpdateHitmarkerAndVignette()
        {
            if (hitmarkerImage != null)
            {
                if (hitmarkerTimer > 0f)
                {
                    hitmarkerTimer -= Time.unscaledDeltaTime;
                    Color c = hitmarkerColor;
                    c.a = Mathf.Clamp01(hitmarkerTimer * 6f);
                    hitmarkerImage.color = c;
                }
                else
                {
                    hitmarkerImage.color = new Color(1f, 1f, 1f, 0f);
                }
            }

            if (damageVignette != null && playerVitality != null)
            {
                float lowHpPulse = playerVitality.HealthRatio < 0.3f
                    ? (0.14f + 0.08f * Mathf.Sin(Time.unscaledTime * 5f))
                    : 0f;
                float alpha = Mathf.Clamp01(Mathf.Max(playerVitality.DamageFlashAlpha * 0.45f, lowHpPulse));
                damageVignette.color = new Color(0.82f, 0.05f, 0.05f, alpha);
            }
        }

        // =========================================================================
        // 절차적 전술 HUD 스프라이트 생성 (외부 에셋 의존 없이 선명한 퀄리티 확보)
        // =========================================================================

        private void BuildProceduralSprites()
        {
            panelSprite = CreateBeveledPanelSprite(64, 64, 8, 12);
            pillSprite = CreateBeveledPanelSprite(32, 32, 6, 8);
            barFillSprite = CreateSegmentedBarSprite(128, 16);
            redTriangleSprite = CreateInvertedTriangleSprite(48);
            edgeThreatSprite = CreateEdgeThreatSprite(160, 40);
            hpCrossSprite = CreateHpCrossSprite(32);
            gatlingIconSprite = CreateGatlingIconSprite(44, 26);
            pistolIconSprite = CreatePistolIconSprite(44, 26);
            handIconSprite = CreateHandIconSprite(44, 26);
        }

        private Sprite RegisterSprite(Texture2D tex, Vector4 border = default)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            ownedUiAssets.Add(tex);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            ownedUiAssets.Add(sp);
            return sp;
        }

        private Sprite CreateBeveledPanelSprite(int w, int h, int cornerCut, int sliceBorder)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    int cornerDist = dx + dy;

                    if (cornerDist < cornerCut)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    bool isBorder = dx == 0 || dy == 0 || cornerDist == cornerCut || cornerDist == cornerCut + 1;
                    if (isBorder)
                    {
                        float rim = Mathf.Lerp(0.45f, 0.95f, v);
                        tex.SetPixel(x, y, new Color(rim, rim, rim, 0.52f));
                    }
                    else
                    {
                        float grad = Mathf.Lerp(0.84f, 1.0f, v);
                        tex.SetPixel(x, y, new Color(grad, grad, grad, 1f));
                    }
                }
            }
            return RegisterSprite(tex, new Vector4(sliceBorder, sliceBorder, sliceBorder, sliceBorder));
        }

        private Sprite CreateSegmentedBarSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                // 상단 은은한 광택 하이라이트 + 하단 깊은 음영
                float sheen = v > 0.68f ? Mathf.Lerp(1.0f, 1.18f, (v - 0.68f) / 0.32f) : Mathf.Lerp(0.76f, 1.0f, v / 0.68f);
                for (int x = 0; x < w; x++)
                {
                    bool tick = (x % 16 == 0) && x > 0;
                    float seg = tick ? 0.72f : 1f;
                    float val = Mathf.Clamp01(sheen * seg);
                    tex.SetPixel(x, y, new Color(val, val, val, 1f));
                }
            }
            return RegisterSprite(tex);
        }

        private Sprite CreateInvertedTriangleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                // y=0 하단 꼭짓점, y=size-1 상단 밑변
                float t = (y - 4f) / (size - 8f);
                float maxHalfW = t * (half - 4f);

                for (int x = 0; x < size; x++)
                {
                    if (t < 0f || t > 1f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float dx = Mathf.Abs((x + 0.5f) - half);
                    float edgeDist = maxHalfW - dx;
                    float topDist = (size - 4f) - y;
                    float minEdge = Mathf.Min(edgeDist, topDist);

                    if (minEdge < -0.8f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                    else if (minEdge < 2.2f)
                    {
                        float a = Mathf.Clamp01((minEdge + 0.8f) / 1.2f);
                        tex.SetPixel(x, y, new Color(0.08f, 0.02f, 0.02f, a * 0.96f));
                    }
                    else
                    {
                        // 선명한 내부 밝기 그라데이션 (Color 곱셈으로 빨간색 적용)
                        float bright = Mathf.Lerp(0.82f, 1f, t);
                        tex.SetPixel(x, y, new Color(bright, bright, bright, 1f));
                    }
                }
            }
            return RegisterSprite(tex);
        }

        private Sprite CreateEdgeThreatSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            float cx = w * 0.5f;

            for (int y = 0; y < h; y++)
            {
                // y = h-1 이 화면 최외곽 테두리쪽, y = 0 이 화면 안쪽
                float outer = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f - cx) / cx);
                    // 부드러운 호(아크) 형태의 붉은 테두리 글로우
                    float horizFade = Mathf.Clamp01(1f - nx * nx);
                    float depthFade = Mathf.Pow(outer, 2.2f);
                    float glowAlpha = horizFade * depthFade * 0.92f;

                    // 중앙에 적 방향을 가리키는 날카로운 화살촉 강조
                    float tipDistX = Mathf.Abs(x + 0.5f - cx);
                    float arrowSpan = Mathf.Lerp(16f, 0f, Mathf.Clamp01((outer - 0.52f) / 0.44f));
                    bool inArrow = outer >= 0.52f && outer <= 0.96f && tipDistX <= arrowSpan;
                    float finalAlpha = inArrow ? Mathf.Max(glowAlpha, 0.98f) : glowAlpha;

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(finalAlpha)));
                }
            }
            return RegisterSprite(tex);
        }

        private Sprite CreateHpCrossSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - c);
                    float dy = Mathf.Abs(y + 0.5f - c);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool cross = (dx <= 3.6f && dy <= 10.5f) || (dy <= 3.6f && dx <= 10.5f);
                    bool ring = r >= 12.2f && r <= 14.5f;
                    tex.SetPixel(x, y, (cross || ring) ? Color.white : Color.clear);
                }
            }
            return RegisterSprite(tex);
        }

        private Sprite CreateGatlingIconSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            ClearTexture(tex);
            FillRect(tex, 4, 8, 16, 18, Color.white);   // 리시버 본체
            FillRect(tex, 16, 15, 40, 17, Color.white); // 상단 총열
            FillRect(tex, 16, 12, 41, 14, Color.white); // 중단 총열
            FillRect(tex, 16, 9, 40, 11, Color.white);  // 하단 총열
            FillRect(tex, 31, 8, 34, 18, Color.white);  // 총열 클램프
            FillRect(tex, 6, 18, 15, 21, Color.white);  // 상단 핸들
            FillRect(tex, 8, 4, 15, 8, Color.white);    // 탄약 드럼
            return RegisterSprite(tex);
        }

        private Sprite CreatePistolIconSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            ClearTexture(tex);
            FillRect(tex, 10, 15, 36, 21, Color.white); // 슬라이드/총열
            FillRect(tex, 11, 5, 17, 15, Color.white);  // 손잡이
            FillRect(tex, 17, 11, 24, 13, Color.white); // 방아쇠 울
            return RegisterSprite(tex);
        }

        private Sprite CreateHandIconSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            ClearTexture(tex);
            FillRect(tex, 15, 5, 29, 14, Color.white);  // 손바닥
            FillRect(tex, 15, 14, 18, 22, Color.white); // 손가락 1
            FillRect(tex, 19, 14, 22, 23, Color.white); // 손가락 2
            FillRect(tex, 23, 14, 26, 22, Color.white); // 손가락 3
            FillRect(tex, 27, 14, 30, 20, Color.white); // 손가락 4
            return RegisterSprite(tex);
        }

        private static void ClearTexture(Texture2D tex)
        {
            var clear = new Color32[tex.width * tex.height];
            tex.SetPixels32(clear);
        }

        private static void FillRect(Texture2D tex, int xMin, int yMin, int xMax, int yMax, Color col)
        {
            for (int y = Mathf.Clamp(yMin, 0, tex.height); y < Mathf.Clamp(yMax, 0, tex.height); y++)
            {
                for (int x = Mathf.Clamp(xMin, 0, tex.width); x < Mathf.Clamp(xMax, 0, tex.width); x++)
                {
                    tex.SetPixel(x, y, col);
                }
            }
        }
    }
}
