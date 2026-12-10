using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전용 게임플레이 HUD.
    /// JJinCity의 CompactHUD / StoryObjectiveCard와 동일한 비주얼 언어(둥근 다크 슬레이트 카드,
    /// 오렌지 아이콘·슬림 게이지 바, 크림색 BMJUA 주아체)로 통일한다.
    /// </summary>
    public sealed partial class Ch4HudUI : MonoBehaviour
    {
        // JJinCity CompactHUD / StoryObjectiveCard 공용 컬러 팔레트
        private static readonly Color CardBg = new Color(0.055f, 0.10f, 0.15f, 0.86f);
        private static readonly Color CardBgDark = new Color(0.035f, 0.065f, 0.09f, 0.88f);
        private static readonly Color TrackBg = new Color(0.33f, 0.40f, 0.44f, 0.95f);
        private static readonly Color Cream = new Color(0.98f, 0.95f, 0.86f, 1f);
        private static readonly Color MutedCream = new Color(0.76f, 0.78f, 0.76f, 0.92f);
        private static readonly Color Orange = new Color(0.95f, 0.57f, 0.25f, 1f);
        private static readonly Color WarmTrail = new Color(0.98f, 0.84f, 0.62f, 0.78f);
        private static readonly Color Danger = new Color(0.94f, 0.29f, 0.22f, 1f);
        private static readonly Color Positive = new Color(0.57f, 0.86f, 0.65f, 1f);

        private Canvas hudCanvas;
        private CanvasGroup gameplayHudGroup;

        // 절차적 UI 스프라이트 & 텍스처 (OnDestroy에서 정리, 공용 폰트 에셋은 절대 파괴하지 않음)
        private readonly List<Object> ownedUiAssets = new List<Object>();
        private Sprite flatBarSprite;
        private Sprite redTriangleSprite;
        private Sprite edgeThreatSprite;
        private Sprite hpCrossSprite;
        private Sprite slideIconSprite;
        private Sprite gatlingIconSprite;
        private Sprite pistolIconSprite;
        private Sprite handIconSprite;

        // 좌측 상단 목표 카드 (JJinCity StoryObjectiveCard / CompactHUD 스타일)
        private GameObject objectiveCard;
        private Text objectiveCaption;
        private Text objectiveBody;

        // 상단 중앙 전투 섬멸 진행 바 (전투 파트 1·2)
        private GameObject combatProgressRoot;
        private Text combatProgressTitleText;
        private Text combatProgressCountText;
        private Image combatProgressFill;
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

        // 좌측 하단 플레이어 체력 & 슬라이드 카드 (2번째 사진 연료/내구도 UI 스타일)
        private Image playerHpIcon;
        private Image playerHpFill;
        private Image playerHpTrailFill;
        private Text playerHpStatusText;
        private Image slideIcon;
        private Image slideCooldownFill;
        private Text slideStatusText;
        private Text playerActionHintText;
        private float playerHpTrailRatio = 1f;
        private bool wasSlideCooling;
        private float slideReadyFlashTimer;

        // 우측 하단 무기 카드 (좌측 하단과 대칭되는 2번째 사진 스타일)
        private Image weaponIconImage;
        private Text weaponNameText;
        private Text weaponAmmoMainText;
        private Text weaponGaugeLabelText;
        private Text weaponGaugeValueText;
        private GameObject heatBarRoot;
        private Image heatBarFill;
        private GameObject pistolMagRoot;
        private readonly List<Image> pistolBulletPips = new List<Image>();
        private GameObject pistolReloadBarRoot;
        private Image pistolReloadFill;
        private Text weaponBuffText;
        private Text weaponHolsterHintText;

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
            if (objectiveCaption != null) objectiveCaption.text = string.IsNullOrWhiteSpace(caption) ? "CHAPTER 4" : caption;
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
                    : $"처치 {safeElim} / {safeTotal}  ·  남은 적 {remaining}명";
                combatProgressCountText.color = allCleared ? Positive : Cream;
            }
            if (combatProgressFill != null)
            {
                combatProgressFill.color = allCleared ? Positive : Orange;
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
                ? Danger
                : isHeadshot
                    ? Orange
                    : Cream;
        }

        private void BuildHUD()
        {
            var go = new GameObject("Ch4_GameplayHUD");
            go.transform.SetParent(transform, false);
            hudCanvas = go.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // GameSettingsPanel(400)과 SaveDialog(32000) 아래에 배치해 ESC 설정창/Alt+F4 저장 팝업을 가리지 않는다.
            hudCanvas.sortingOrder = 120;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            gameplayHudGroup = go.AddComponent<CanvasGroup>();
            gameplayHudGroup.blocksRaycasts = false;
            gameplayHudGroup.interactable = false;

            Font font = Ch4SharedAssets.UIFont;
            Font bodyFont = Ch4SharedAssets.SubtitleFont;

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

            // 1) 좌측 상단 목표 카드 (JJinCity '다음 이야기' 카드와 동일한 둥근 카드 + 오렌지 제목 + 크림 본문)
            var objRect = MakeRoundedCard(go.transform, "ObjectiveCard", new Vector2(0f, 1f), new Vector2(28f, -28f), new Vector2(460f, 108f), CardBg);
            objectiveCard = objRect.gameObject;

            objectiveCaption = MakeText(objRect, "Caption", new Vector2(18f, -12f), new Vector2(424f, 28f), font, 23, Orange, TextAnchor.UpperLeft);
            objectiveBody = MakeText(objRect, "Body", new Vector2(18f, -46f), new Vector2(424f, 54f), font, 21, Cream, TextAnchor.UpperLeft);

            // 1-B) 상단 중앙 전투 파트 적 섬멸 진행 바
            BuildCombatProgressBar(go.transform, font);

            // 2) 3D-2D 목적지 거리 마커
            markerRoot = MakeRect(go.transform, "WaypointMarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            markerRoot.sizeDelta = new Vector2(300f, 62f);

            var diaRect = MakeRect(markerRoot, "Diamond", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f));
            diaRect.anchoredPosition = new Vector2(0f, -14f);
            diaRect.sizeDelta = new Vector2(16f, 16f);
            diaRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            markerDiamond = diaRect.gameObject.AddComponent<Image>();
            markerDiamond.color = Orange;
            markerDiamond.raycastTarget = false;

            var mTextRect = MakeRect(markerRoot, "Label", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            mTextRect.anchoredPosition = new Vector2(0f, 2f);
            mTextRect.sizeDelta = new Vector2(320f, 34f);
            markerText = mTextRect.gameObject.AddComponent<Text>();
            markerText.font = bodyFont;
            markerText.fontStyle = FontStyle.Normal;
            markerText.fontSize = 22;
            markerText.alignment = TextAnchor.MiddleCenter;
            markerText.color = Cream;
            markerText.raycastTarget = false;
            AddSoftShadow(mTextRect.gameObject);
            markerRoot.gameObject.SetActive(false);

            // 3) 슬로우 모션 경비원 3명 제압 HUD
            var smRect = MakeRoundedCard(go.transform, "SlowMoPanel", new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(640f, 108f), CardBgDark);
            slowMoRoot = smRect.gameObject;

            slowMoTitleText = MakeText(smRect, "SlowMoTitle", new Vector2(0f, 28f), new Vector2(600f, 32f), font, 24, Orange, TextAnchor.MiddleCenter, true);
            slowMoTitleText.text = "지금이다! 뒤돌아선 경비원 3명을 모두 제압하라!";

            slowMoCountText = MakeText(smRect, "SlowMoCount", new Vector2(0f, -2f), new Vector2(600f, 24f), bodyFont, 20, Cream, TextAnchor.MiddleCenter, true);

            var smBarBg = MakeRect(smRect, "SlowMoBarBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            smBarBg.anchoredPosition = new Vector2(0f, 16f);
            smBarBg.sizeDelta = new Vector2(560f, 10f);
            var smBgImg = smBarBg.gameObject.AddComponent<Image>();
            smBgImg.color = TrackBg;
            smBgImg.raycastTarget = false;

            var smBarFill = MakeRect(smBarBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            smBarFill.offsetMin = Vector2.zero;
            smBarFill.offsetMax = Vector2.zero;
            slowMoTimerFill = smBarFill.gameObject.AddComponent<Image>();
            slowMoTimerFill.sprite = flatBarSprite;
            slowMoTimerFill.type = Image.Type.Filled;
            slowMoTimerFill.fillMethod = Image.FillMethod.Horizontal;
            slowMoTimerFill.color = Orange;
            slowMoTimerFill.raycastTarget = false;
            slowMoRoot.SetActive(false);

            // 경비원 3명 개별 타겟 마커 풀 ("▼ 제압")
            for (int i = 0; i < 4; i++)
            {
                var gm = MakeRect(go.transform, "AmbushGuardMarker_" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                gm.sizeDelta = new Vector2(140f, 44f);
                var gText = gm.gameObject.AddComponent<Text>();
                gText.font = bodyFont;
                gText.fontStyle = FontStyle.Normal;
                gText.fontSize = 22;
                gText.alignment = TextAnchor.MiddleCenter;
                gText.color = Danger;
                gText.text = "▼ 제압";
                gText.raycastTarget = false;
                AddSoftShadow(gm.gameObject);
                gm.gameObject.SetActive(false);
                ambushGuardMarkers.Add(gm);
                ambushGuardMarkerTexts.Add(gText);
            }

            // 4) 상단 중앙 중간보스(김평오) 체력바
            var bossRect = MakeRoundedCard(go.transform, "MidBossBar", new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(680f, 88f), CardBgDark);
            bossBarRoot = bossRect.gameObject;

            bossNameText = MakeText(bossRect, "BossName", new Vector2(20f, -12f), new Vector2(360f, 28f), font, 23, Orange, TextAnchor.MiddleLeft);
            bossPatternText = MakeText(bossRect, "BossPattern", new Vector2(380f, -13f), new Vector2(280f, 26f), bodyFont, 19, Cream, TextAnchor.MiddleRight);

            var hpBg = MakeRect(bossRect, "BossHpBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            hpBg.anchoredPosition = new Vector2(0f, 24f);
            hpBg.sizeDelta = new Vector2(640f, 14f);
            var hpBgImg = hpBg.gameObject.AddComponent<Image>();
            hpBgImg.color = TrackBg;
            hpBgImg.raycastTarget = false;

            var trailRt = MakeRect(hpBg, "Trail", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            trailRt.offsetMin = Vector2.zero;
            trailRt.offsetMax = Vector2.zero;
            bossHpTrailFill = trailRt.gameObject.AddComponent<Image>();
            bossHpTrailFill.sprite = flatBarSprite;
            bossHpTrailFill.type = Image.Type.Filled;
            bossHpTrailFill.fillMethod = Image.FillMethod.Horizontal;
            bossHpTrailFill.color = WarmTrail;
            bossHpTrailFill.raycastTarget = false;

            var fillRt = MakeRect(hpBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            bossHpFill = fillRt.gameObject.AddComponent<Image>();
            bossHpFill.sprite = flatBarSprite;
            bossHpFill.type = Image.Type.Filled;
            bossHpFill.fillMethod = Image.FillMethod.Horizontal;
            bossHpFill.color = Danger;
            bossHpFill.raycastTarget = false;

            var dodgeBg = MakeRect(bossRect, "DodgeCdBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            dodgeBg.anchoredPosition = new Vector2(0f, 11f);
            dodgeBg.sizeDelta = new Vector2(640f, 5f);
            var dodgeBgImg = dodgeBg.gameObject.AddComponent<Image>();
            dodgeBgImg.color = new Color(0.22f, 0.27f, 0.31f, 0.9f);
            dodgeBgImg.raycastTarget = false;

            var dodgeFillRt = MakeRect(dodgeBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            dodgeFillRt.offsetMin = Vector2.zero;
            dodgeFillRt.offsetMax = Vector2.zero;
            bossDodgeFill = dodgeFillRt.gameObject.AddComponent<Image>();
            bossDodgeFill.sprite = flatBarSprite;
            bossDodgeFill.type = Image.Type.Filled;
            bossDodgeFill.fillMethod = Image.FillMethod.Horizontal;
            bossDodgeFill.color = Orange;
            bossDodgeFill.raycastTarget = false;

            bossBarRoot.SetActive(false);

            // 5) 좌측 하단 체력/슬라이드 카드 (2번째 사진 연료·내구도 UI 스타일)
            BuildPlayerVitalityCard(go.transform, font, bodyFont);

            // 6) 우측 하단 무기/탄약·과열 카드 (좌측 하단과 대칭되는 2번째 사진 스타일)
            BuildWeaponCard(go.transform, font, bodyFont);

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
            hitmarkerImage.raycastTarget = false;

            // 8) 상호작용 안내 프롬프트 ([F] 헬기 탑승)
            var intRect = MakeRoundedCard(go.transform, "InteractPrompt", new Vector2(0.5f, 0.24f), Vector2.zero, new Vector2(380f, 52f), CardBg);
            intRect.pivot = new Vector2(0.5f, 0.5f);
            interactPromptText = MakeText(intRect, "Text", Vector2.zero, new Vector2(360f, 40f), font, 23, Orange, TextAnchor.MiddleCenter, true);
            interactPromptRoot = intRect.gameObject;
            interactPromptRoot.SetActive(false);

            // 9) 중앙 알림 배너
            var banRect = MakeRoundedCard(go.transform, "CenterBanner", new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(640f, 64f), CardBgDark);
            banRect.pivot = new Vector2(0.5f, 0.5f);
            centerBannerText = MakeText(banRect, "Text", Vector2.zero, new Vector2(610f, 50f), font, 25, Cream, TextAnchor.MiddleCenter, true);
            centerBannerRoot = banRect.gameObject;
            centerBannerRoot.SetActive(false);
        }

        private void BuildCombatProgressBar(Transform parent, Font font)
        {
            var rt = MakeRoundedCard(parent, "CombatProgressPanel", new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(540f, 74f), CardBg);
            combatProgressRoot = rt.gameObject;

            combatProgressTitleText = MakeText(rt, "Title", new Vector2(18f, -12f), new Vector2(260f, 26f), font, 20, Orange, TextAnchor.MiddleLeft);
            combatProgressCountText = MakeText(rt, "Count", new Vector2(260f, -12f), new Vector2(262f, 26f), Ch4SharedAssets.SubtitleFont, 18, Cream, TextAnchor.MiddleRight);

            var bgRt = MakeRect(rt, "ProgressBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            bgRt.anchoredPosition = new Vector2(0f, 16f);
            bgRt.sizeDelta = new Vector2(504f, 10f);
            var bgImg = bgRt.gameObject.AddComponent<Image>();
            bgImg.color = TrackBg;
            bgImg.raycastTarget = false;

            var fillRt = MakeRect(bgRt, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            combatProgressFill = fillRt.gameObject.AddComponent<Image>();
            combatProgressFill.sprite = flatBarSprite;
            combatProgressFill.type = Image.Type.Filled;
            combatProgressFill.fillMethod = Image.FillMethod.Horizontal;
            combatProgressFill.fillAmount = 0f;
            combatProgressFill.color = Orange;
            combatProgressFill.raycastTarget = false;

            combatProgressRoot.SetActive(false);
        }

        private void BuildPlayerVitalityCard(Transform parent, Font font, Font bodyFont)
        {
            // JJinCity 2번째 사진 좌측 하단 '연료 / 내구도' 카드 스타일:
            // 둥근 다크 슬레이트 배경 + 좌측 오렌지 아이콘 + 상단 크림 라벨 + 슬림 오렌지 가로 바 2줄 구성
            var card = MakeRoundedCard(parent, "PlayerVitalityCard", Vector2.zero, new Vector2(28f, 28f), new Vector2(348f, 134f), CardBg);

            // Row 1: 체력
            var hpIconRt = MakeRect(card, "HpIcon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            hpIconRt.anchoredPosition = new Vector2(14f, -15f);
            hpIconRt.sizeDelta = new Vector2(28f, 28f);
            playerHpIcon = hpIconRt.gameObject.AddComponent<Image>();
            playerHpIcon.sprite = hpCrossSprite;
            playerHpIcon.color = Orange;
            playerHpIcon.raycastTarget = false;

            var hpLabel = MakeText(card, "HpLabel", new Vector2(52f, -11f), new Vector2(90f, 22f), font, 19, Cream, TextAnchor.MiddleLeft);
            hpLabel.text = "체력";

            playerHpStatusText = MakeText(card, "HpStatus", new Vector2(132f, -11f), new Vector2(198f, 22f), bodyFont, 16, MutedCream, TextAnchor.MiddleRight);
            playerHpStatusText.text = "120 / 120";

            var hpTrackRt = MakeRect(card, "HpTrack", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            hpTrackRt.anchoredPosition = new Vector2(52f, -38f);
            hpTrackRt.sizeDelta = new Vector2(278f, 9f);
            var hpTrackImg = hpTrackRt.gameObject.AddComponent<Image>();
            hpTrackImg.color = TrackBg;
            hpTrackImg.raycastTarget = false;

            var hpTrailRt = MakeRect(hpTrackRt, "Trail", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            hpTrailRt.offsetMin = Vector2.zero;
            hpTrailRt.offsetMax = Vector2.zero;
            playerHpTrailFill = hpTrailRt.gameObject.AddComponent<Image>();
            playerHpTrailFill.sprite = flatBarSprite;
            playerHpTrailFill.type = Image.Type.Filled;
            playerHpTrailFill.fillMethod = Image.FillMethod.Horizontal;
            playerHpTrailFill.color = WarmTrail;
            playerHpTrailFill.raycastTarget = false;

            var hpFillRt = MakeRect(hpTrackRt, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            hpFillRt.offsetMin = Vector2.zero;
            hpFillRt.offsetMax = Vector2.zero;
            playerHpFill = hpFillRt.gameObject.AddComponent<Image>();
            playerHpFill.sprite = flatBarSprite;
            playerHpFill.type = Image.Type.Filled;
            playerHpFill.fillMethod = Image.FillMethod.Horizontal;
            playerHpFill.color = Orange;
            playerHpFill.raycastTarget = false;

            // Row 2: 슬라이드 쿨타임 (체력 바로 아래, 연료/내구도 2줄 구조와 동일)
            var slideIconRt = MakeRect(card, "SlideIcon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            slideIconRt.anchoredPosition = new Vector2(14f, -61f);
            slideIconRt.sizeDelta = new Vector2(28f, 28f);
            slideIcon = slideIconRt.gameObject.AddComponent<Image>();
            slideIcon.sprite = slideIconSprite;
            slideIcon.color = Orange;
            slideIcon.raycastTarget = false;

            var slideLabel = MakeText(card, "SlideLabel", new Vector2(52f, -57f), new Vector2(100f, 22f), font, 19, Cream, TextAnchor.MiddleLeft);
            slideLabel.text = "슬라이드";

            slideStatusText = MakeText(card, "SlideStatus", new Vector2(150f, -57f), new Vector2(180f, 22f), bodyFont, 16, Orange, TextAnchor.MiddleRight);
            slideStatusText.text = "준비 완료";

            var slideTrackRt = MakeRect(card, "SlideTrack", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            slideTrackRt.anchoredPosition = new Vector2(52f, -84f);
            slideTrackRt.sizeDelta = new Vector2(278f, 9f);
            var slideTrackImg = slideTrackRt.gameObject.AddComponent<Image>();
            slideTrackImg.color = TrackBg;
            slideTrackImg.raycastTarget = false;

            var slideFillRt = MakeRect(slideTrackRt, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            slideFillRt.offsetMin = Vector2.zero;
            slideFillRt.offsetMax = Vector2.zero;
            slideCooldownFill = slideFillRt.gameObject.AddComponent<Image>();
            slideCooldownFill.sprite = flatBarSprite;
            slideCooldownFill.type = Image.Type.Filled;
            slideCooldownFill.fillMethod = Image.FillMethod.Horizontal;
            slideCooldownFill.fillAmount = 1f;
            slideCooldownFill.color = Orange;
            slideCooldownFill.raycastTarget = false;

            // 하단 간결 조작 안내
            BuildBulletTimeRow(card, font);
            playerActionHintText = MakeText(card, "ActionHints", new Vector2(16f, -148f), new Vector2(316f, 22f), bodyFont, 14, MutedCream, TextAnchor.MiddleLeft);
            playerActionHintText.supportRichText = true;
            playerActionHintText.text = "[Shift+Z] 슬라이드  ·  [Q/E] 피킹  ·  [Ctrl] 앉기";
        }

        private void BuildWeaponCard(Transform parent, Font font, Font bodyFont)
        {
            // 좌측 하단 체력 카드와 완전히 대칭되는 JJinCity 스타일 우측 하단 총기 카드
            var card = MakeRoundedCard(parent, "WeaponCard", new Vector2(1f, 0f), new Vector2(-28f, 28f), new Vector2(348f, 134f), CardBg);

            // Row 1: 무기 아이콘 + 이름 + 탄약 수
            var iconRt = MakeRect(card, "WeaponIcon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            iconRt.anchoredPosition = new Vector2(14f, -15f);
            iconRt.sizeDelta = new Vector2(36f, 24f);
            weaponIconImage = iconRt.gameObject.AddComponent<Image>();
            weaponIconImage.sprite = gatlingIconSprite;
            weaponIconImage.color = Orange;
            weaponIconImage.raycastTarget = false;

            weaponNameText = MakeText(card, "WeaponName", new Vector2(58f, -11f), new Vector2(144f, 28f), font, 22, Cream, TextAnchor.MiddleLeft);
            weaponNameText.text = "게틀링건";

            weaponAmmoMainText = MakeText(card, "AmmoMain", new Vector2(198f, -11f), new Vector2(134f, 28f), font, 22, Orange, TextAnchor.MiddleRight);
            weaponAmmoMainText.text = "∞";

            // Row 2: 게이지 라벨 & 수치 (총열 온도 / 탄창)
            weaponGaugeLabelText = MakeText(card, "GaugeLabel", new Vector2(16f, -54f), new Vector2(170f, 22f), font, 18, Cream, TextAnchor.MiddleLeft);
            weaponGaugeLabelText.text = "총열 온도";

            weaponGaugeValueText = MakeText(card, "GaugeValue", new Vector2(186f, -54f), new Vector2(146f, 22f), bodyFont, 16, MutedCream, TextAnchor.MiddleRight);
            weaponGaugeValueText.text = "0%";

            // 게틀링 과열 바 (슬림 9px 가로 바)
            var hBg = MakeRect(card, "HeatTrack", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            hBg.anchoredPosition = new Vector2(16f, -82f);
            hBg.sizeDelta = new Vector2(316f, 9f);
            var hBgImg = hBg.gameObject.AddComponent<Image>();
            hBgImg.color = TrackBg;
            hBgImg.raycastTarget = false;
            heatBarRoot = hBg.gameObject;

            var hFill = MakeRect(hBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            hFill.offsetMin = Vector2.zero;
            hFill.offsetMax = Vector2.zero;
            heatBarFill = hFill.gameObject.AddComponent<Image>();
            heatBarFill.sprite = flatBarSprite;
            heatBarFill.type = Image.Type.Filled;
            heatBarFill.fillMethod = Image.FillMethod.Horizontal;
            heatBarFill.color = Orange;
            heatBarFill.raycastTarget = false;

            // 권총 탄창 15발 슬림 세그먼트 & 재장전 바
            var magRootRt = MakeRect(card, "PistolMagGroup", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            magRootRt.anchoredPosition = new Vector2(16f, -82f);
            magRootRt.sizeDelta = new Vector2(316f, 9f);
            pistolMagRoot = magRootRt.gameObject;

            pistolBulletPips.Clear();
            const int pipCount = 15;
            float totalWidth = 316f;
            float gap = 3f;
            float pipWidth = (totalWidth - gap * (pipCount - 1)) / pipCount;
            for (int i = 0; i < pipCount; i++)
            {
                var pipRt = MakeRect(magRootRt, "BulletPip_" + i, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                pipRt.anchoredPosition = new Vector2(i * (pipWidth + gap), 0f);
                pipRt.sizeDelta = new Vector2(pipWidth, 9f);
                var pipImg = pipRt.gameObject.AddComponent<Image>();
                pipImg.color = Orange;
                pipImg.raycastTarget = false;
                pistolBulletPips.Add(pipImg);
            }

            var reloadRt = MakeRect(magRootRt, "ReloadBar", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            reloadRt.offsetMin = Vector2.zero;
            reloadRt.offsetMax = Vector2.zero;
            var rBgImg = reloadRt.gameObject.AddComponent<Image>();
            rBgImg.color = TrackBg;
            rBgImg.raycastTarget = false;
            pistolReloadBarRoot = reloadRt.gameObject;

            var rFillRt = MakeRect(reloadRt, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            rFillRt.offsetMin = Vector2.zero;
            rFillRt.offsetMax = Vector2.zero;
            pistolReloadFill = rFillRt.gameObject.AddComponent<Image>();
            pistolReloadFill.sprite = flatBarSprite;
            pistolReloadFill.type = Image.Type.Filled;
            pistolReloadFill.fillMethod = Image.FillMethod.Horizontal;
            pistolReloadFill.color = Orange;
            pistolReloadFill.raycastTarget = false;

            pistolReloadBarRoot.SetActive(false);
            pistolMagRoot.SetActive(false);

            // 하단 간결 무기 특성 & [X] 키 안내
            weaponBuffText = MakeText(card, "BuffText", new Vector2(16f, -104f), new Vector2(210f, 22f), bodyFont, 14, MutedCream, TextAnchor.MiddleLeft);
            weaponHolsterHintText = MakeText(card, "HolsterHint", new Vector2(220f, -104f), new Vector2(112f, 22f), bodyFont, 14, Orange, TextAnchor.MiddleRight);
            weaponHolsterHintText.text = "[X] 무기 넣기";
        }

        private static RectTransform MakeRoundedCard(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color bgColor)
        {
            var rt = MakeRect(parent, name, anchor, anchor, anchor);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var shape = rt.gameObject.AddComponent<HudShape>();
            shape.Kind = -1;
            shape.color = bgColor;
            shape.raycastTarget = false;
            return rt;
        }

        private static void CreateCrossLine(Transform parent, Vector2 pos, Vector2 size)
        {
            var rt = MakeRect(parent, "Line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.98f, 0.95f, 0.86f, 0.90f);
            img.raycastTarget = false;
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
            txt.fontStyle = FontStyle.Normal;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static void AddSoftShadow(GameObject go)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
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
            UpdateBulletTimeRow();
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
                img.color = new Color(1f, 0.18f, 0.14f, 0.96f);
                triUsed++;
            }

            EnsureEdgeThreatSlot(edgeUsed);
            var edgeRt = edgeThreatPool[edgeUsed];
            var edgeImg = edgeThreatImages[edgeUsed];
            edgeRt.gameObject.SetActive(true);

            Vector2 dirFromCenter = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (!inFront) dirFromCenter = -dirFromCenter;
            if (dirFromCenter.sqrMagnitude < 0.0004f) dirFromCenter = Vector2.up;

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

            float angleDeg = Mathf.Atan2(dirFromCenter.y, dirFromCenter.x) * Mathf.Rad2Deg - 90f;
            edgeRt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

            float pulse = 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 8f + edgeUsed * 1.3f);
            float alpha = onScreen ? 0.50f * pulse : 0.94f * pulse;
            float width = onScreen ? 132f : 178f;
            float height = onScreen ? 28f : 38f;
            edgeRt.sizeDelta = new Vector2(width, height);
            edgeImg.color = new Color(1f, 0.14f, 0.10f, alpha);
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
            // 보스가 사용하는 스킬명은 체력바에 노출하지 않고, 자세와 선딜레이로 예측하도록 체력 수치만 표시한다.
            bossPatternText.text = $"{trackedBoss.CurrentHealth:N0} / {trackedBoss.maxHealth:N0}";

            float hp = trackedBoss.HealthRatio;
            bossHpFill.fillAmount = hp;
            if (bossTrailRatio < hp) bossTrailRatio = hp;
            else bossTrailRatio = Mathf.MoveTowards(bossTrailRatio, hp, Time.unscaledDeltaTime * 0.45f);
            bossHpTrailFill.fillAmount = bossTrailRatio;

            bossDodgeFill.fillAmount = trackedBoss.DodgeReadyRatio;
            bossDodgeFill.color = trackedBoss.DodgeReadyRatio >= 0.99f ? Orange : TrackBg;
        }

        private void UpdatePlayerStatus()
        {
            bool sprinting = playerMotor != null && playerMotor.IsSprinting;
            bool crouching = playerMotor != null && playerMotor.IsCrouching;
            bool sliding = playerMotor != null && playerMotor.IsSliding;
            bool slideReady = playerMotor == null || playerMotor.IsSlideReady;
            float slideRatio = playerMotor != null ? playerMotor.SlideReadyRatio : 1f;
            float slideRemain = playerMotor != null ? playerMotor.SlideCooldownRemaining : 0f;
            float lean = playerMotor != null ? playerMotor.LeanAmount : 0f;

            if (playerVitality != null)
            {
                float ratio = playerVitality.HealthRatio;
                playerHpFill.fillAmount = ratio;
                if (playerHpTrailRatio < ratio) playerHpTrailRatio = ratio;
                else playerHpTrailRatio = Mathf.MoveTowards(playerHpTrailRatio, ratio, Time.unscaledDeltaTime * 0.55f);
                playerHpTrailFill.fillAmount = playerHpTrailRatio;

                bool critical = ratio <= 0.30f;
                Color hpColor = critical ? Danger : Orange;
                playerHpFill.color = hpColor;
                playerHpIcon.color = hpColor;

                string tag = critical ? "위험!" : (sliding ? "슬라이드" : (lean < -0.15f ? "좌피킹" : (lean > 0.15f ? "우피킹" : "")));
                playerHpStatusText.text = string.IsNullOrEmpty(tag)
                    ? $"{playerVitality.CurrentHealth} / {playerVitality.maxHealth}"
                    : $"{playerVitality.CurrentHealth} / {playerVitality.maxHealth} · {tag}";
                playerHpStatusText.color = critical ? Danger : (string.IsNullOrEmpty(tag) ? Cream : Orange);
            }

            if (wasSlideCooling && slideReady) slideReadyFlashTimer = 0.75f;
            wasSlideCooling = !slideReady;
            if (slideReadyFlashTimer > 0f) slideReadyFlashTimer = Mathf.Max(0f, slideReadyFlashTimer - Time.unscaledDeltaTime);

            if (slideCooldownFill != null)
            {
                slideCooldownFill.fillAmount = slideRatio;
                if (sliding)
                {
                    slideCooldownFill.color = Cream;
                    slideIcon.color = Cream;
                    slideStatusText.text = "슬라이드 중!";
                    slideStatusText.color = Orange;
                }
                else if (slideReady)
                {
                    Color readyCol = slideReadyFlashTimer > 0.1f ? Color.Lerp(Orange, Cream, slideReadyFlashTimer) : Orange;
                    slideCooldownFill.color = readyCol;
                    slideIcon.color = readyCol;
                    slideStatusText.text = sprinting ? "사용 가능 [Z]" : "준비 완료";
                    slideStatusText.color = sprinting ? Cream : Orange;
                }
                else
                {
                    slideCooldownFill.color = new Color(0.68f, 0.45f, 0.26f, 0.9f);
                    slideIcon.color = MutedCream;
                    slideStatusText.text = $"쿨타임 {slideRemain:F1}s";
                    slideStatusText.color = MutedCream;
                }
            }

            if (playerActionHintText != null)
            {
                string slidePart = sliding || (slideReady && sprinting)
                    ? "<color=#F29140>[Shift+Z] 슬라이드</color>"
                    : "[Shift+Z] 슬라이드";
                string leanPart = Mathf.Abs(lean) > 0.15f
                    ? "<color=#F29140>[Q/E] 피킹</color>"
                    : "[Q/E] 피킹";
                string crouchPart = crouching
                    ? "<color=#F29140>[Ctrl] 앉기</color>"
                    : "[Ctrl] 앉기";
                playerActionHintText.text = $"{slidePart}  ·  {leanPart}  ·  {crouchPart}";
            }
        }

        private void UpdateWeaponStatus()
        {
            if (playerWeapon == null) return;

            if (crosshairRoot != null)
            {
                crosshairRoot.SetActive(!playerWeapon.SniperScopeVisible && playerWeapon.IsWeaponDrawn && (playerMotor == null || !playerMotor.ControlLocked));
            }

            if (!playerWeapon.IsWeaponDrawn)
            {
                weaponIconImage.sprite = handIconSprite;
                weaponIconImage.color = MutedCream;
                weaponNameText.text = "빈손";
                weaponAmmoMainText.text = "대기";
                weaponAmmoMainText.color = MutedCream;
                weaponGaugeLabelText.text = "무기 수납됨";
                weaponGaugeValueText.text = "";
                heatBarRoot.SetActive(true);
                heatBarFill.fillAmount = 0f;
                pistolMagRoot.SetActive(false);
                weaponBuffText.text = "기본 이동속도";
                weaponHolsterHintText.text = "[X] 무기 꺼내기";
                return;
            }

            if (playerWeapon.IsChapterThreeGun) { UpdateRifleHud(); return; }
            weaponHolsterHintText.text = "[X] 무기 넣기";

            if (playerWeapon.SelectedWeapon == WeaponKind.Gatling)
            {
                weaponIconImage.sprite = gatlingIconSprite;
                weaponNameText.text = "게틀링건";
                heatBarRoot.SetActive(true);
                pistolMagRoot.SetActive(false);
                heatBarFill.fillAmount = playerWeapon.GatlingHeat;
                int heatPct = Mathf.RoundToInt(playerWeapon.GatlingHeat * 100f);
                weaponGaugeValueText.text = $"{heatPct}%";

                if (playerWeapon.IsOverheated)
                {
                    float flash = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 16f);
                    Color warn = new Color(Danger.r, Danger.g, Danger.b, flash);
                    weaponIconImage.color = warn;
                    weaponAmmoMainText.text = "과열!";
                    weaponAmmoMainText.color = Danger;
                    weaponGaugeLabelText.text = "강제 냉각 중...";
                    weaponGaugeLabelText.color = Danger;
                    weaponGaugeValueText.color = Danger;
                    heatBarFill.color = warn;
                    weaponBuffText.text = "사격 일시 중지";
                }
                else
                {
                    Color heatCol = playerWeapon.GatlingHeat > 0.72f ? Danger : Orange;
                    weaponIconImage.color = Orange;
                    weaponAmmoMainText.text = "∞";
                    weaponAmmoMainText.color = Orange;
                    weaponGaugeLabelText.text = "총열 온도";
                    weaponGaugeLabelText.color = Cream;
                    weaponGaugeValueText.color = playerWeapon.GatlingHeat > 0.72f ? Danger : Cream;
                    heatBarFill.color = heatCol;
                    weaponBuffText.text = "고화력 연사 · 이속 -26%";
                }
            }
            else
            {
                weaponIconImage.sprite = pistolIconSprite;
                weaponIconImage.color = Orange;
                weaponNameText.text = "권총";
                heatBarRoot.SetActive(false);
                pistolMagRoot.SetActive(true);

                if (playerWeapon.IsReloading)
                {
                    weaponAmmoMainText.text = "재장전";
                    weaponAmmoMainText.color = Orange;
                    weaponGaugeLabelText.text = "재장전 중...";
                    weaponGaugeLabelText.color = Orange;
                    weaponGaugeValueText.text = $"{Mathf.RoundToInt(playerWeapon.ReloadProgress * 100f)}%";
                    weaponGaugeValueText.color = Cream;
                    pistolReloadBarRoot.SetActive(true);
                    pistolReloadFill.fillAmount = playerWeapon.ReloadProgress;
                    for (int i = 0; i < pistolBulletPips.Count; i++)
                    {
                        pistolBulletPips[i].gameObject.SetActive(false);
                    }
                }
                else
                {
                    int ammo = playerWeapon.PistolAmmo;
                    bool low = ammo <= 3;
                    weaponAmmoMainText.text = $"{ammo} / ∞";
                    weaponAmmoMainText.color = low ? Danger : Orange;
                    weaponGaugeLabelText.text = "탄창";
                    weaponGaugeLabelText.color = Cream;
                    weaponGaugeValueText.text = $"{ammo} / {playerWeapon.pistolMagazineSize}";
                    weaponGaugeValueText.color = low ? Danger : Cream;
                    pistolReloadBarRoot.SetActive(false);

                    for (int i = 0; i < pistolBulletPips.Count; i++)
                    {
                        pistolBulletPips[i].gameObject.SetActive(true);
                        bool loaded = i < ammo;
                        pistolBulletPips[i].color = loaded ? (low ? Danger : Orange) : TrackBg;
                    }
                }

                weaponBuffText.text = "기동력 +24% · [R] 재장전";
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
        // 절차적 아이콘 & 경고 스프라이트 생성
        // =========================================================================

        private void BuildProceduralSprites()
        {
            flatBarSprite = CreateFlatWhiteSprite();
            redTriangleSprite = CreateInvertedTriangleSprite(48);
            edgeThreatSprite = CreateEdgeThreatSprite(160, 40);
            hpCrossSprite = CreateHpCrossSprite(32);
            slideIconSprite = CreateSlideIconSprite(32);
            gatlingIconSprite = CreateGatlingIconSprite(44, 26);
            pistolIconSprite = CreatePistolIconSprite(44, 26);
            handIconSprite = CreateHandIconSprite(44, 26);
        }

        private Sprite CreateFlatWhiteSprite()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            return RegisterSprite(tex);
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

        private Sprite CreateInvertedTriangleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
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
                float outer = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f - cx) / cx);
                    float horizFade = Mathf.Clamp01(1f - nx * nx);
                    float depthFade = Mathf.Pow(outer, 2.2f);
                    float glowAlpha = horizFade * depthFade * 0.92f;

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
                    bool cross = (dx <= 4.2f && dy <= 11.5f) || (dy <= 4.2f && dx <= 11.5f);
                    tex.SetPixel(x, y, cross ? Color.white : Color.clear);
                }
            }
            return RegisterSprite(tex);
        }

        private Sprite CreateSlideIconSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            ClearTexture(tex);
            // 우측으로 치고 나가는 이중 대시 화살표 (슬라이드 직관 아이콘)
            for (int y = 6; y < size - 6; y++)
            {
                float dy = Mathf.Abs(y - size * 0.5f);
                int tip1 = (int)(17f - dy * 0.85f);
                int tip2 = (int)(27f - dy * 0.85f);
                for (int x = 4; x < size - 3; x++)
                {
                    bool chev1 = x <= tip1 && x >= tip1 - 4;
                    bool chev2 = x <= tip2 && x >= tip2 - 4;
                    if (chev1 || chev2) tex.SetPixel(x, y, Color.white);
                }
            }
            return RegisterSprite(tex);
        }

        private Sprite CreateGatlingIconSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            ClearTexture(tex);
            FillRect(tex, 4, 8, 16, 18, Color.white);
            FillRect(tex, 16, 15, 40, 17, Color.white);
            FillRect(tex, 16, 12, 41, 14, Color.white);
            FillRect(tex, 16, 9, 40, 11, Color.white);
            FillRect(tex, 31, 8, 34, 18, Color.white);
            FillRect(tex, 6, 18, 15, 21, Color.white);
            FillRect(tex, 8, 4, 15, 8, Color.white);
            return RegisterSprite(tex);
        }

        private Sprite CreatePistolIconSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            ClearTexture(tex);
            FillRect(tex, 10, 15, 36, 21, Color.white);
            FillRect(tex, 11, 5, 17, 15, Color.white);
            FillRect(tex, 17, 11, 24, 13, Color.white);
            return RegisterSprite(tex);
        }

        private Sprite CreateHandIconSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            ClearTexture(tex);
            FillRect(tex, 15, 5, 29, 14, Color.white);
            FillRect(tex, 15, 14, 18, 22, Color.white);
            FillRect(tex, 19, 14, 22, 23, Color.white);
            FillRect(tex, 23, 14, 26, 22, Color.white);
            FillRect(tex, 27, 14, 30, 20, Color.white);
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
