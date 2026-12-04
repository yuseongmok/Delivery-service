using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전용 게임플레이 HUD (Jua 폰트 MokUIFont.Font 사용).
    /// - 좌측 상단 미션 목표 카드
    /// - 3D-2D 목적지 거리 마커 ("회담장 입구 · 42m" 등, 화면 밖 가장자리 고정 지원)
    /// - 슬로우 모션 경비원 3명 제압 전용 UI (타이머 바 + 남은 인원 + 각 경비원 마커)
    /// - 상단 중앙 중간보스(박진웅의 오른팔) 체력바 + 페이즈/잔상 회피 쿨다운 표시
    /// - 좌측 하단 플레이어 HP / [Z] 은엄폐 / [Shift] 달리기 안내
    /// - 우측 하단 무기 상태 ([X] 빈손 토글, 이속 버프/디버프, 권총 탄약 / 게틀링 과열 쿨다운 게이지)
    /// - 중앙 조준점 + 히트마커 + 피격 비네트 + 상호작용 안내([F] 헬기 탑승)
    /// </summary>
    public sealed class Ch4HudUI : MonoBehaviour
    {
        private Canvas hudCanvas;
        private CanvasGroup gameplayHudGroup;

        // 좌측 상단 목표 카드
        private GameObject objectiveCard;
        private Text objectiveCaption;
        private Text objectiveBody;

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

        // 좌측 하단 플레이어 HP & 은엄폐
        private Image playerHpFill;
        private Text playerHpText;
        private Text coverHintText;

        // 우측 하단 무기 & 과열 게이지
        private Text weaponNameText;
        private Text weaponBuffText;
        private Text weaponAmmoText;
        private GameObject heatBarRoot;
        private Image heatBarFill;
        private Text heatStatusText;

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
        private Ch4PlayerCover playerCover;
        private Ch4CutscenePlayer cutscenePlayer;
        private Ch4MidBossAI trackedBoss;
        private List<Ch4EnemyUnit> trackedAmbushGuards;
        private bool slowMoHudActive;

        private void Awake()
        {
            BuildHUD();
        }

        public void BindSystems(
            Ch4PlayerMotor motor,
            Ch4PlayerVitality vitality,
            Ch4PlayerWeaponController weapon,
            Ch4PlayerCover cover,
            Ch4CutscenePlayer cutscene)
        {
            if (playerWeapon != null) playerWeapon.OnHitConfirmed -= HandleHitConfirmed;

            playerMotor = motor;
            playerVitality = vitality;
            playerWeapon = weapon;
            playerCover = cover;
            cutscenePlayer = cutscene;

            if (playerWeapon != null) playerWeapon.OnHitConfirmed += HandleHitConfirmed;
        }

        public void SetObjective(string caption, string body)
        {
            bool show = !string.IsNullOrWhiteSpace(body);
            if (objectiveCard != null) objectiveCard.SetActive(show);
            if (objectiveCaption != null) objectiveCaption.text = caption ?? "CHAPTER 4";
            if (objectiveBody != null) objectiveBody.text = body ?? "";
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
        }

        private void HandleHitConfirmed(bool isHeadshot, bool killed)
        {
            hitmarkerTimer = killed ? 0.24f : 0.14f;
            hitmarkerColor = killed
                ? new Color(1f, 0.22f, 0.18f, 1f)
                : isHeadshot
                    ? new Color(1f, 0.75f, 0.18f, 1f)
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

            // 1) 좌측 상단 목표 카드 (StoryObjectiveCard 스타일)
            var objRect = MakeRect(go.transform, "ObjectiveCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            objRect.anchoredPosition = new Vector2(32f, -32f);
            objRect.sizeDelta = new Vector2(560f, 108f);
            objRect.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.06f, 0.09f, 0.84f);
            objectiveCard = objRect.gameObject;

            var objAccent = MakeRect(objRect, "Accent", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            objAccent.anchoredPosition = new Vector2(0f, -14f);
            objAccent.sizeDelta = new Vector2(5f, 78f);
            objAccent.gameObject.AddComponent<Image>().color = new Color(1f, 0.48f, 0.16f);

            objectiveCaption = MakeText(objRect, "Caption", new Vector2(22f, -12f), new Vector2(520f, 28f), font, 20, new Color(1f, 0.6f, 0.26f), TextAnchor.UpperLeft);
            objectiveBody = MakeText(objRect, "Body", new Vector2(22f, -44f), new Vector2(520f, 56f), font, 25, new Color(1f, 0.96f, 0.88f), TextAnchor.UpperLeft);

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
            smRect.anchoredPosition = new Vector2(0f, -36f);
            smRect.sizeDelta = new Vector2(680f, 114f);
            smRect.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.03f, 0.04f, 0.84f);
            slowMoRoot = smRect.gameObject;

            slowMoTitleText = MakeText(smRect, "SlowMoTitle", new Vector2(0f, -10f), new Vector2(660f, 34f), font, 26, new Color(1f, 0.84f, 0.28f), TextAnchor.MiddleCenter, true);
            slowMoTitleText.text = "지금이다! 뒤돌아선 경비원 3명을 모두 제압하라!";

            slowMoCountText = MakeText(smRect, "SlowMoCount", new Vector2(0f, -46f), new Vector2(660f, 28f), font, 22, Color.white, TextAnchor.MiddleCenter, true);

            var smBarBg = MakeRect(smRect, "SlowMoBarBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            smBarBg.anchoredPosition = new Vector2(0f, 14f);
            smBarBg.sizeDelta = new Vector2(600f, 14f);
            smBarBg.gameObject.AddComponent<Image>().color = new Color(0.22f, 0.22f, 0.25f, 0.9f);

            var smBarFill = MakeRect(smBarBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            smBarFill.offsetMin = Vector2.zero;
            smBarFill.offsetMax = Vector2.zero;
            slowMoTimerFill = smBarFill.gameObject.AddComponent<Image>();
            slowMoTimerFill.type = Image.Type.Filled;
            slowMoTimerFill.fillMethod = Image.FillMethod.Horizontal;
            slowMoTimerFill.color = new Color(1f, 0.36f, 0.16f, 1f);
            slowMoRoot.SetActive(false);

            // 경비원 3명 개별 타겟 마커 풀
            for (int i = 0; i < 4; i++)
            {
                var gm = MakeRect(go.transform, "AmbushGuardMarker_" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                gm.sizeDelta = new Vector2(140f, 44f);
                var gText = gm.gameObject.AddComponent<Text>();
                gText.font = font;
                gText.fontSize = 21;
                gText.alignment = TextAnchor.MiddleCenter;
                gText.color = new Color(1f, 0.28f, 0.22f, 1f);
                gText.text = "▼ 제압";
                AddOutline(gm.gameObject);
                gm.gameObject.SetActive(false);
                ambushGuardMarkers.Add(gm);
                ambushGuardMarkerTexts.Add(gText);
            }

            // 4) 상단 중앙 중간보스(박진웅의 오른팔) 체력바
            var bossRect = MakeRect(go.transform, "MidBossBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            bossRect.anchoredPosition = new Vector2(0f, -26f);
            bossRect.sizeDelta = new Vector2(740f, 94f);
            bossRect.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.04f, 0.07f, 0.86f);
            bossBarRoot = bossRect.gameObject;

            bossNameText = MakeText(bossRect, "BossName", new Vector2(24f, -10f), new Vector2(400f, 32f), font, 26, new Color(1f, 0.88f, 0.82f), TextAnchor.MiddleLeft);
            bossPatternText = MakeText(bossRect, "BossPattern", new Vector2(400f, -12f), new Vector2(316f, 28f), font, 20, new Color(0.5f, 0.88f, 1f), TextAnchor.MiddleRight);

            var hpBg = MakeRect(bossRect, "BossHpBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            hpBg.anchoredPosition = new Vector2(0f, 26f);
            hpBg.sizeDelta = new Vector2(692f, 22f);
            hpBg.gameObject.AddComponent<Image>().color = new Color(0.18f, 0.14f, 0.16f, 0.95f);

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
            bossHpFill.type = Image.Type.Filled;
            bossHpFill.fillMethod = Image.FillMethod.Horizontal;
            bossHpFill.color = new Color(0.92f, 0.16f, 0.22f, 1f);

            // 보스 잔상 회피 쿨다운 미니 바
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

            // 5) 좌측 하단 플레이어 HP & 은엄폐 안내
            var pPanel = MakeRect(go.transform, "PlayerPanel", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            pPanel.anchoredPosition = new Vector2(32f, 32f);
            pPanel.sizeDelta = new Vector2(380f, 96f);
            pPanel.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.06f, 0.09f, 0.82f);

            playerHpText = MakeText(pPanel, "HPText", new Vector2(16f, -10f), new Vector2(348f, 28f), font, 21, Color.white, TextAnchor.MiddleLeft);

            var pHpBg = MakeRect(pPanel, "HPBg", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            pHpBg.anchoredPosition = new Vector2(16f, -42f);
            pHpBg.sizeDelta = new Vector2(348f, 14f);
            pHpBg.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.22f, 0.9f);

            var pHpFillRt = MakeRect(pHpBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            pHpFillRt.offsetMin = Vector2.zero;
            pHpFillRt.offsetMax = Vector2.zero;
            playerHpFill = pHpFillRt.gameObject.AddComponent<Image>();
            playerHpFill.type = Image.Type.Filled;
            playerHpFill.fillMethod = Image.FillMethod.Horizontal;
            playerHpFill.color = new Color(0.26f, 0.86f, 0.42f, 1f);

            coverHintText = MakeText(pPanel, "CoverHint", new Vector2(16f, -63f), new Vector2(352f, 26f), font, 16, new Color(0.76f, 0.88f, 1f), TextAnchor.MiddleLeft);

            // 6) 우측 하단 무기 상태 + 게틀링 과열 게이지
            var wPanel = MakeRect(go.transform, "WeaponPanel", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f));
            wPanel.anchoredPosition = new Vector2(-32f, 32f);
            wPanel.sizeDelta = new Vector2(380f, 122f);
            wPanel.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.06f, 0.09f, 0.82f);

            weaponNameText = MakeText(wPanel, "WeaponName", new Vector2(16f, -10f), new Vector2(210f, 30f), font, 24, Color.white, TextAnchor.MiddleLeft);
            weaponAmmoText = MakeText(wPanel, "WeaponAmmo", new Vector2(226f, -10f), new Vector2(138f, 30f), font, 22, new Color(1f, 0.86f, 0.42f), TextAnchor.MiddleRight);
            weaponBuffText = MakeText(wPanel, "WeaponBuff", new Vector2(16f, -44f), new Vector2(348f, 24f), font, 17, new Color(0.78f, 0.88f, 0.96f), TextAnchor.MiddleLeft);

            var heatRootRt = MakeRect(wPanel, "HeatGroup", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            heatRootRt.anchoredPosition = new Vector2(0f, 12f);
            heatRootRt.sizeDelta = new Vector2(-32f, 38f);
            heatBarRoot = heatRootRt.gameObject;

            heatStatusText = MakeText(heatRootRt, "HeatLabel", new Vector2(0f, 0f), new Vector2(348f, 20f), font, 16, new Color(1f, 0.72f, 0.35f), TextAnchor.MiddleLeft);

            var hBg = MakeRect(heatRootRt, "HeatBg", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            hBg.anchoredPosition = new Vector2(0f, 0f);
            hBg.sizeDelta = new Vector2(0f, 12f);
            hBg.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.22f, 0.95f);

            var hFill = MakeRect(hBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            hFill.offsetMin = Vector2.zero;
            hFill.offsetMax = Vector2.zero;
            heatBarFill = hFill.gameObject.AddComponent<Image>();
            heatBarFill.type = Image.Type.Filled;
            heatBarFill.fillMethod = Image.FillMethod.Horizontal;
            heatBarFill.color = new Color(1f, 0.56f, 0.14f, 1f);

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
            intRect.sizeDelta = new Vector2(420f, 52f);
            intRect.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.07f, 0.1f, 0.85f);
            interactPromptText = MakeText(intRect, "Text", Vector2.zero, new Vector2(400f, 44f), font, 24, new Color(1f, 0.92f, 0.56f), TextAnchor.MiddleCenter, true);
            interactPromptRoot = intRect.gameObject;
            interactPromptRoot.SetActive(false);

            // 9) 중앙 알림 배너 (체크포인트 재도전 / 슬로우 모션 재도전 등)
            var banRect = MakeRect(go.transform, "CenterBanner", new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f));
            banRect.sizeDelta = new Vector2(680f, 68f);
            banRect.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.04f, 0.05f, 0.86f);
            centerBannerText = MakeText(banRect, "Text", Vector2.zero, new Vector2(650f, 56f), font, 27, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleCenter, true);
            centerBannerRoot = banRect.gameObject;
            centerBannerRoot.SetActive(false);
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
            Vector2 anc = centeredAnchor ? new Vector2(0.5f, 1f) : new Vector2(0f, 1f);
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

            UpdateWaypointMarker();
            UpdateAmbushGuardMarkers();
            UpdateBossBar();
            UpdatePlayerStatus();
            UpdateWeaponStatus();
            UpdateHitmarkerAndVignette();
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
                    Vector3 head = trackedAmbushGuards[i].AimTarget.position + Vector3.up * 0.45f;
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
                playerHpFill.fillAmount = playerVitality.HealthRatio;
                playerHpFill.color = playerVitality.HealthRatio > 0.35f
                    ? new Color(0.24f, 0.84f, 0.44f, 1f)
                    : new Color(0.95f, 0.24f, 0.2f, 1f);
                playerHpText.text = $"체력  {playerVitality.CurrentHealth} / {playerVitality.maxHealth}";
            }

            if (coverHintText != null)
            {
                if (playerCover != null && playerCover.IsInCover)
                {
                    coverHintText.text = playerCover.IsPeeking
                        ? "은엄폐 피킹 사격 중 · [Z] 해제"
                        : "은엄폐 중 · 좌/우클릭 사격 · [Z] 해제";
                    coverHintText.color = new Color(0.45f, 0.95f, 0.72f);
                }
                else if (playerCover != null && playerCover.HasNearbyCover)
                {
                    coverHintText.text = "[Z] 근처 오브젝트 은엄폐 가능 · [Shift] 달리기";
                    coverHintText.color = new Color(1f, 0.88f, 0.45f);
                }
                else
                {
                    coverHintText.text = "[Z] 은엄폐 · [Shift] 달리기 · [Ctrl] 웅크리기";
                    coverHintText.color = new Color(0.75f, 0.84f, 0.92f);
                }
            }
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
                weaponNameText.text = "빈손";
                weaponAmmoText.text = "[X] 꺼내기";
                weaponBuffText.text = "무기 버프/디버프 해제 · 기본 이동속도";
                heatBarRoot.SetActive(false);
                return;
            }

            if (playerWeapon.SelectedWeapon == WeaponKind.Gatling)
            {
                weaponNameText.text = "게틀링건";
                weaponAmmoText.text = "[X] 넣기";
                weaponBuffText.text = "고화력 연사 · 이동속도 감소 (-26%)";
                heatBarRoot.SetActive(true);
                heatBarFill.fillAmount = playerWeapon.GatlingHeat;

                if (playerWeapon.IsOverheated)
                {
                    float flash = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 18f);
                    heatBarFill.color = new Color(1f, 0.14f, 0.12f, flash);
                    heatStatusText.text = "과열! 냉각 대기 중...";
                    heatStatusText.color = new Color(1f, 0.34f, 0.3f);
                }
                else
                {
                    heatBarFill.color = Color.Lerp(new Color(0.95f, 0.72f, 0.2f), new Color(1f, 0.24f, 0.12f), playerWeapon.GatlingHeat);
                    heatStatusText.text = $"총열 온도  {Mathf.RoundToInt(playerWeapon.GatlingHeat * 100f)}%";
                    heatStatusText.color = new Color(1f, 0.82f, 0.45f);
                }
            }
            else
            {
                weaponNameText.text = "권총";
                weaponAmmoText.text = playerWeapon.IsReloading ? "재장전..." : $"{playerWeapon.PistolAmmo} / ∞";
                weaponBuffText.text = "기동력 증가 (+24%) · [R] 재장전 · [X] 넣기";
                heatBarRoot.SetActive(false);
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
    }
}

