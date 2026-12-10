using System;
using System.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
using DeliveryService.Woong.Ch4;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeliveryService.Woong.Helicopter
{
    /// <summary>
    /// Helicopter 씬 전용 HUD 및 컷신/자막/페이드 오버레이.
    /// 2번째 사진(CompactHUD / StoryObjectiveCard)과 동일한 둥근 다크 슬레이트 카드,
    /// 오렌지 아이콘·슬림 게이지 바, 크림색 BMJUA 주아체 스타일로 통일한다.
    /// </summary>
    public sealed partial class HelicopterHudUI : MonoBehaviour
    {
        private static readonly Color CardBg = new Color(0.055f, 0.10f, 0.15f, 0.86f);
        private static readonly Color CardBgDark = new Color(0.035f, 0.065f, 0.09f, 0.88f);
        private static readonly Color TrackBg = new Color(0.33f, 0.40f, 0.44f, 0.95f);
        private static readonly Color Cream = new Color(0.98f, 0.95f, 0.86f, 1f);
        private static readonly Color MutedCream = new Color(0.76f, 0.78f, 0.76f, 0.92f);
        private static readonly Color Orange = new Color(0.95f, 0.57f, 0.25f, 1f);
        private static readonly Color WarmTrail = new Color(0.98f, 0.84f, 0.62f, 0.78f);
        private static readonly Color Danger = new Color(0.94f, 0.29f, 0.22f, 1f);
        private static readonly Color Positive = new Color(0.57f, 0.86f, 0.65f, 1f);
        private static readonly Color CoolZone = new Color(0.38f, 0.86f, 0.98f, 0.92f);

        public bool IsCutscenePlaying { get; private set; }
        public bool WasSkipped { get; private set; }

        private readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>();
        private Sprite flatBarSprite;
        private Sprite rotorIconSprite;
        private Sprite gatlingIconSprite;
        private Sprite offscreenArrowSprite;

        private PlayerHelicopterController playerHeli;
        private EnemyHelicopterAI enemyHeli;

        // 게임플레이 HUD 캔버스
        private Canvas hudCanvas;
        private CanvasGroup hudGroup;
        private Image damageFlashOverlay;

        // 좌측 상단 목표 / 튜토리얼 카드
        private RectTransform objectiveCardRt;
        private Text objectiveCaptionText;
        private Text objectiveBodyText;
        private GameObject tutorialChecklistRoot;
        private Text tutorialChecklistText;
        private GameObject tutorialProgressBarRoot;
        private Image tutorialProgressFill;

        // 상단 중앙 박진웅 헬기 보스 체력바
        private GameObject bossBarRoot;
        private Text bossTitleText;
        private Text bossPhaseText;
        private Image bossHpTrailFill;
        private Image bossHpFill;
        private float bossTrailRatio = 1f;

        // 경고 배너 (미사일 / 거리 이탈 / 기체 파괴 / 알림)
        private GameObject warningBannerRoot;
        private HudShape warningBannerBg;
        private Text warningBannerText;
        private GameObject centerBannerRoot;
        private Text centerBannerText;
        private float centerBannerTimer;

        // 좌측 하단 헬기 상태 카드 (2번째 사진 연료/내구도 UI 스타일)
        private HudShape hpWrenchIcon;
        private Text hpStatusText;
        private Image hpBarTrailFill;
        private Image hpBarFill;
        private float playerHpTrailRatio = 1f;
        private Image rpmIcon;
        private Text rpmStatusText;
        private Image rpmBarFill;

        // 우측 하단 헬기 게틀링/과열·플레어 카드 (좌측 하단과 대칭)
        private Image weaponIcon;
        private Text weaponStatusText;
        private Text heatLabelText;
        private Text heatPctText;
        private Image heatBarFill;
        private RectTransform activeCoolZoneRt;
        private RectTransform heatCursorRt;
        private Text weaponHintText;

        // 화면 중앙 액티브 쿨링 타이밍 바 (과열 / 쿨링 성공 시 중앙에 표시)
        private GameObject centerCoolRoot;
        private Image centerCoolFill;
        private RectTransform centerCoolZoneRt;
        private RectTransform centerCoolCursorRt;
        private Text centerCoolText;

        // 중앙 조준점 / 락온 / 히트마커 / 예측 리드 박스 / 화면 밖 적 화살표 / 적 미사일 마커 풀
        private GameObject crosshairRoot;
        private readonly List<Image> crosshairLines = new List<Image>();
        private GameObject hitmarkerRoot;
        private Text lockOnText;
        private RectTransform leadBoxRt;
        private readonly List<Image> leadBoxEdges = new List<Image>();
        // 우클릭 유도 미사일 락온 타겟 박스 & 게이지
        private RectTransform missileLockBoxRt;
        private readonly List<Image> missileLockEdges = new List<Image>();
        private Image missileLockFill;
        private Text missileLockLabel;
        private RectTransform offscreenArrowRt;
        private Image offscreenArrowImg;
        private RectTransform offscreenDistRt;
        private Text offscreenDistText;
        private Transform missileMarkerLayer;
        private readonly List<RectTransform> missileMarkerPool = new List<RectTransform>();
        private readonly List<Text> missileMarkerLabels = new List<Text>();

        // 컷신/레터박스/자막/페이드 캔버스
        private Canvas cutsceneCanvas;
        private Image fadeImage;
        private RectTransform topLetterbox;
        private RectTransform bottomLetterbox;
        private GameObject locationBadgeRoot;
        private Text locationHeaderText;
        private GameObject subtitleRoot;
        private Text speakerText;
        private Text bodyText;
        private GameObject controlsHintRoot;
        private bool letterboxActive;
        private float letterboxBlend;
        private AudioSource voiceBlipAudio;

        private void Awake()
        {
            BuildSprites();
            BuildGameplayHud();
            BuildCutsceneOverlay();
            EnsureVoiceAudio();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedAssets.Count; i++)
            {
                if (ownedAssets[i] != null) Destroy(ownedAssets[i]);
            }
            ownedAssets.Clear();
        }

        public void BindHelicopters(PlayerHelicopterController player, EnemyHelicopterAI enemy)
        {
            playerHeli = player;
            enemyHeli = enemy;
            playerHpTrailRatio = player != null ? Mathf.Clamp01(player.CurrentHealth / Mathf.Max(1f, player.maxHealth)) : 1f;
            bossTrailRatio = enemy != null ? enemy.HealthRatio : 1f;
        }

        public void SetObjective(string caption, string body, string checklistRichText = null, float? progressRatio = null)
        {
            if (objectiveCardRt == null) return;
            bool show = !string.IsNullOrWhiteSpace(body) || !string.IsNullOrWhiteSpace(checklistRichText);
            objectiveCardRt.gameObject.SetActive(show);
            if (!show) return;

            objectiveCaptionText.text = string.IsNullOrWhiteSpace(caption) ? "CHAPTER 4 · 공중전" : caption;
            objectiveBodyText.text = body ?? "";

            bool hasChecklist = !string.IsNullOrWhiteSpace(checklistRichText);
            tutorialChecklistRoot.SetActive(hasChecklist);
            if (hasChecklist) tutorialChecklistText.text = checklistRichText;

            bool hasBar = progressRatio.HasValue;
            tutorialProgressBarRoot.SetActive(hasBar);
            if (hasBar) tutorialProgressFill.fillAmount = Mathf.Clamp01(progressRatio.Value);

            float h = 104f;
            if (hasChecklist)
            {
                int lineCount = checklistRichText.Split('\n').Length;
                h += 14f + lineCount * 24f;
            }
            if (hasBar) h += 20f;
            objectiveCardRt.sizeDelta = new Vector2(468f, h);
        }

        public void ShowCenterBanner(string message, float seconds = 2.2f)
        {
            if (playerHeli != null && playerHeli.DoorGunnerMode) return;
            if (centerBannerRoot == null || centerBannerText == null) return;
            centerBannerText.text = message;
            centerBannerRoot.SetActive(true);
            centerBannerTimer = seconds;
        }

        public void SetBlackImmediate(float alpha)
        {
            if (fadeImage != null) fadeImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
        }

        public IEnumerator FadeOut(float seconds = 0.8f)
        {
            float dur = Mathf.Max(0.05f, seconds);
            float startA = fadeImage != null ? fadeImage.color.a : 0f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                SetBlackImmediate(Mathf.Lerp(startA, 1f, Mathf.SmoothStep(0f, 1f, t / dur)));
                yield return null;
            }
            SetBlackImmediate(1f);
        }

        public IEnumerator FadeIn(float seconds = 0.9f)
        {
            float dur = Mathf.Max(0.05f, seconds);
            float startA = fadeImage != null ? fadeImage.color.a : 1f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                SetBlackImmediate(Mathf.Lerp(startA, 0f, Mathf.SmoothStep(0f, 1f, t / dur)));
                yield return null;
            }
            SetBlackImmediate(0f);
        }

        public IEnumerator PlayDialogueSequence(Ch4DialogueLine[] lines, bool keepLetterboxAfter = false)
        {
            if (lines == null || lines.Length == 0) yield break;

            IsCutscenePlaying = true;
            WasSkipped = false;
            letterboxActive = true;
            subtitleRoot.SetActive(true);
            controlsHintRoot.SetActive(false);

            string activeHeader = "";

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (!string.IsNullOrEmpty(line.locationHeader)) activeHeader = line.locationHeader;
                bool showLoc = !string.IsNullOrWhiteSpace(activeHeader);
                locationBadgeRoot.SetActive(showLoc);
                if (showLoc) locationHeaderText.text = activeHeader;

                string speaker = line.speaker ?? "";
                string fullText = StorySpeakerColors.Format(speaker.Replace(" [무전]", "") + ": " + GameDialogue.Resolve(line.text ?? ""));
                speakerText.gameObject.SetActive(false);
                speakerText.color = ResolveSpeakerColor(speaker);
                bodyText.color = Color.white; bodyText.supportRichText=true; StorySpeakerColors.ApplySize(bodyText);

                bool isNarration = speaker.Contains("상황");
                bool useRadio = speaker.Contains("무전") || speaker.Contains("실장") || speaker.Contains("조종사");
                float basePitch = ResolveLowVoicePitch(speaker);

                int totalLen = (line.text ?? "").Length;
                int revealed = 0;
                float charAccum = 0f;
                float punctPause = 0f;
                float nextBlipAt = 0f;
                bool typingDone = true;
                bodyText.text = typingDone ? fullText : "";

                float typeDur = totalLen / 26f;
                float autoSec = Mathf.Max(line.autoAdvanceSeconds, StoryCutscene.ReadingSeconds(line.text));
                float shownAt = Time.unscaledTime;
                float elapsed = 0f;

                yield return null;

                while (true)
                {
                    if (Time.timeScale <= 0f || Ch4SharedAssets.IsBlockingOverlayOpen()) { yield return null; continue; }

                    float udt = Time.unscaledDeltaTime;
                    elapsed += udt;

                    if (!typingDone)
                    {
                        if (punctPause > 0f)
                        {
                            punctPause -= udt;
                        }
                        else
                        {
                            charAccum += udt * 26f;
                            int step = Mathf.FloorToInt(charAccum);
                            if (step > 0)
                            {
                                charAccum -= step;
                                int prev = revealed;
                                revealed = Mathf.Min(totalLen, revealed + step);
                                bodyText.text = fullText.Substring(0, revealed);

                                char lastCh = fullText[revealed - 1];
                                bool speakable = !char.IsWhiteSpace(lastCh) && !IsPausePunct(lastCh);
                                if (!isNarration && speakable && Time.unscaledTime >= nextBlipAt)
                                {
                                    PlayLowVoiceBlip(basePitch, useRadio, lastCh);
                                    nextBlipAt = Time.unscaledTime + 0.068f;
                                }

                                for (int k = prev; k < revealed; k++)
                                {
                                    if (IsPausePunct(fullText[k])) { punctPause = 0.09f; break; }
                                }
                                if (revealed >= totalLen) typingDone = true;
                            }
                        }
                    }

                    bool canInput = Time.unscaledTime - shownAt >= 0.2f;
                    if (canInput && Ch4Input.KeyPressed(Key.Space, KeyCode.Space))
                    {
                        WasSkipped = true;
                        bodyText.text = fullText;
                        break;
                    }
                    if (canInput && Ch4Input.KeyPressed(Key.F, KeyCode.F))
                    {
                        if (!typingDone)
                        {
                            typingDone = true;
                            revealed = totalLen;
                            bodyText.text = fullText;
                            shownAt = Time.unscaledTime;
                        }
                        else
                        {
                            break;
                        }
                    }
                    if (elapsed >= autoSec)
                    {
                        bodyText.text = fullText;
                        break;
                    }

                    yield return null;
                }

                if (WasSkipped) break;
            }

            subtitleRoot.SetActive(false);
            controlsHintRoot.SetActive(false);
            locationBadgeRoot.SetActive(false);
            if (!keepLetterboxAfter)
            {
                letterboxActive = false;
                IsCutscenePlaying = false;
            }

            float waitRelease = 0.35f;
            while (waitRelease > 0f && (Ch4Input.KeyHeld(Key.Space, KeyCode.Space) || Ch4Input.KeyHeld(Key.F, KeyCode.F)))
            {
                waitRelease -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        public void EndCutsceneOverlay()
        {
            subtitleRoot.SetActive(false);
            controlsHintRoot.SetActive(false);
            locationBadgeRoot.SetActive(false);
            letterboxActive = false;
            IsCutscenePlaying = false;
        }

        private void BuildGameplayHud()
        {
            var go = new GameObject("Helicopter_GameplayHUD");
            go.transform.SetParent(transform, false);
            hudCanvas = go.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // GameSettingsPanel(400)과 SaveDialog(32000) 아래에 위치하도록 정렬 순서 설정
            hudCanvas.sortingOrder = 120;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            hudGroup = go.AddComponent<CanvasGroup>();
            hudGroup.blocksRaycasts = false;
            hudGroup.interactable = false;

            Font font = Ch4SharedAssets.UIFont;
            Font bodyFont = Ch4SharedAssets.SubtitleFont;

            // 피격 붉은 플래시
            var dmgRt = MakeRect(go.transform, "DamageFlash", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            dmgRt.offsetMin = Vector2.zero;
            dmgRt.offsetMax = Vector2.zero;
            damageFlashOverlay = dmgRt.gameObject.AddComponent<Image>();
            damageFlashOverlay.color = new Color(0.88f, 0.12f, 0.10f, 0f);
            damageFlashOverlay.raycastTarget = false;

            // 날아오는 적 미사일 표시 레이어
            var mLayerRt = MakeRect(go.transform, "MissileMarkerLayer", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            mLayerRt.offsetMin = Vector2.zero;
            mLayerRt.offsetMax = Vector2.zero;
            missileMarkerLayer = mLayerRt;

            // 1) 좌측 상단 목표 / 튜토리얼 카드
            objectiveCardRt = MakeRoundedCard(go.transform, "ObjectiveCard", new Vector2(0f, 1f), new Vector2(28f, -28f), new Vector2(468f, 108f), CardBg);
            objectiveCaptionText = MakeText(objectiveCardRt, "Caption", new Vector2(18f, -12f), new Vector2(432f, 28f), font, 23, Orange, TextAnchor.UpperLeft);
            objectiveBodyText = MakeText(objectiveCardRt, "Body", new Vector2(18f, -44f), new Vector2(432f, 52f), bodyFont, 19, Cream, TextAnchor.UpperLeft);

            var checkRt = MakeRect(objectiveCardRt, "TutorialChecklist", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            checkRt.anchoredPosition = new Vector2(18f, -100f);
            checkRt.sizeDelta = new Vector2(432f, 110f);
            tutorialChecklistText = checkRt.gameObject.AddComponent<Text>();
            tutorialChecklistText.font = bodyFont;
            tutorialChecklistText.fontStyle = FontStyle.Normal;
            tutorialChecklistText.fontSize = 18;
            tutorialChecklistText.lineSpacing = 1.15f;
            tutorialChecklistText.color = Cream;
            tutorialChecklistText.supportRichText = true;
            tutorialChecklistText.alignment = TextAnchor.UpperLeft;
            tutorialChecklistText.horizontalOverflow = HorizontalWrapMode.Wrap;
            tutorialChecklistText.verticalOverflow = VerticalWrapMode.Overflow;
            tutorialChecklistText.raycastTarget = false;
            tutorialChecklistRoot = checkRt.gameObject;
            tutorialChecklistRoot.SetActive(false);

            var tBarBg = MakeRect(objectiveCardRt, "TutorialProgressBg", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            tBarBg.offsetMin = new Vector2(18f, 14f);
            tBarBg.offsetMax = new Vector2(-18f, 23f);
            var tBgImg = tBarBg.gameObject.AddComponent<Image>();
            tBgImg.color = TrackBg;
            tBgImg.raycastTarget = false;
            tutorialProgressBarRoot = tBarBg.gameObject;

            var tBarFill = MakeRect(tBarBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            tBarFill.offsetMin = Vector2.zero;
            tBarFill.offsetMax = Vector2.zero;
            tutorialProgressFill = tBarFill.gameObject.AddComponent<Image>();
            tutorialProgressFill.sprite = flatBarSprite;
            tutorialProgressFill.type = Image.Type.Filled;
            tutorialProgressFill.fillMethod = Image.FillMethod.Horizontal;
            tutorialProgressFill.color = Orange;
            tutorialProgressFill.raycastTarget = false;
            tutorialProgressBarRoot.SetActive(false);

            // 2) 상단 중앙 박진웅 헬리콥터 체력 카드
            var bossRt = MakeRoundedCard(go.transform, "BossHeliCard", new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(680f, 84f), CardBgDark);
            bossBarRoot = bossRt.gameObject;
            bossTitleText = MakeText(bossRt, "BossTitle", new Vector2(20f, -12f), new Vector2(210f, 28f), font, 23, Orange, TextAnchor.MiddleLeft);
            bossTitleText.text = "박진웅 헬리콥터";
            bossPhaseText = MakeText(bossRt, "BossPhase", new Vector2(220f, -13f), new Vector2(440f, 26f), bodyFont, 18, Cream, TextAnchor.MiddleRight);

            var bHpBg = MakeRect(bossRt, "HpTrack", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            bHpBg.anchoredPosition = new Vector2(0f, 18f);
            bHpBg.sizeDelta = new Vector2(640f, 14f);
            bHpBg.gameObject.AddComponent<Image>().color = TrackBg;

            var bTrailRt = MakeRect(bHpBg, "Trail", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            bTrailRt.offsetMin = Vector2.zero;
            bTrailRt.offsetMax = Vector2.zero;
            bossHpTrailFill = bTrailRt.gameObject.AddComponent<Image>();
            bossHpTrailFill.sprite = flatBarSprite;
            bossHpTrailFill.type = Image.Type.Filled;
            bossHpTrailFill.fillMethod = Image.FillMethod.Horizontal;
            bossHpTrailFill.color = WarmTrail;
            bossHpTrailFill.raycastTarget = false;

            var bFillRt = MakeRect(bHpBg, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            bFillRt.offsetMin = Vector2.zero;
            bFillRt.offsetMax = Vector2.zero;
            bossHpFill = bFillRt.gameObject.AddComponent<Image>();
            bossHpFill.sprite = flatBarSprite;
            bossHpFill.type = Image.Type.Filled;
            bossHpFill.fillMethod = Image.FillMethod.Horizontal;
            bossHpFill.color = Orange;
            bossHpFill.raycastTarget = false;
            bossBarRoot.SetActive(false);

            // 3) 경고 배너 (미사일 접근 / 거리 이탈 / 기체 파괴)
            var warnRt = MakeRoundedCard(go.transform, "WarningBanner", new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(840f, 56f), new Color(0.32f, 0.06f, 0.06f, 0.90f));
            warningBannerBg = warnRt.GetComponent<HudShape>();
            warningBannerText = MakeText(warnRt, "Text", Vector2.zero, new Vector2(800f, 44f), font, 21, Cream, TextAnchor.MiddleCenter, true);
            warningBannerRoot = warnRt.gameObject;
            warningBannerRoot.SetActive(false);

            // 4) 중앙 알림 배너
            var banRt = MakeRoundedCard(go.transform, "CenterBanner", new Vector2(0.5f, 0.66f), Vector2.zero, new Vector2(640f, 60f), CardBgDark);
            banRt.pivot = new Vector2(0.5f, 0.5f);
            centerBannerText = MakeText(banRt, "Text", Vector2.zero, new Vector2(610f, 46f), font, 24, Orange, TextAnchor.MiddleCenter, true);
            centerBannerRoot = banRt.gameObject;
            centerBannerRoot.SetActive(false);

            // 5) 좌측 하단 헬기 상태 카드 (2번째 사진 연료·내구도 카드 스타일)
            BuildHeliStatusCard(go.transform, font, bodyFont);

            // 6) 우측 하단 헬기 게틀링/과열·유도 미사일·플레어 카드
            BuildHeliWeaponCard(go.transform, font, bodyFont);

            // 7) 중앙 조준점 / 중앙 액티브 쿨링 바 / 히트마커 / LOCK-ON / 리드 예측 박스 / 락온 미사일 박스 / 화면 밖 적 화살표
            BuildCombatReticles(go.transform, font, bodyFont);
            BuildCenterActiveCoolingBar(go.transform, font, bodyFont);
        }

        private void BuildHeliStatusCard(Transform parent, Font font, Font bodyFont)
        {
            var card = MakeRoundedCard(parent, "HeliStatusCard", Vector2.zero, new Vector2(28f, 28f), new Vector2(382f, 136f), CardBg);

            // Row 1: 헬기 내구도 (2번째 사진의 스패너 아이콘 HudShape Kind=1 그대로 사용)
            var wrenchRt = MakeRect(card, "DurabilityIcon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            wrenchRt.anchoredPosition = new Vector2(14f, -14f);
            wrenchRt.sizeDelta = new Vector2(28f, 28f);
            hpWrenchIcon = wrenchRt.gameObject.AddComponent<HudShape>();
            hpWrenchIcon.Kind = 1;
            hpWrenchIcon.color = Orange;

            var hpLbl = MakeText(card, "HpLabel", new Vector2(52f, -11f), new Vector2(96f, 22f), font, 19, Cream, TextAnchor.MiddleLeft);
            hpLbl.text = "내구도";

            hpStatusText = MakeText(card, "HpStatus", new Vector2(150f, -11f), new Vector2(214f, 22f), bodyFont, 16, Cream, TextAnchor.MiddleRight);
            hpStatusText.text = "500 / 500";

            var hpTrack = MakeRect(card, "HpTrack", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            hpTrack.anchoredPosition = new Vector2(52f, -38f);
            hpTrack.sizeDelta = new Vector2(312f, 9f);
            hpTrack.gameObject.AddComponent<Image>().color = TrackBg;

            var hpTrailRt = MakeRect(hpTrack, "Trail", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            hpTrailRt.offsetMin = Vector2.zero;
            hpTrailRt.offsetMax = Vector2.zero;
            hpBarTrailFill = hpTrailRt.gameObject.AddComponent<Image>();
            hpBarTrailFill.sprite = flatBarSprite;
            hpBarTrailFill.type = Image.Type.Filled;
            hpBarTrailFill.fillMethod = Image.FillMethod.Horizontal;
            hpBarTrailFill.color = WarmTrail;
            hpBarTrailFill.raycastTarget = false;

            var hpFillRt = MakeRect(hpTrack, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            hpFillRt.offsetMin = Vector2.zero;
            hpFillRt.offsetMax = Vector2.zero;
            hpBarFill = hpFillRt.gameObject.AddComponent<Image>();
            hpBarFill.sprite = flatBarSprite;
            hpBarFill.type = Image.Type.Filled;
            hpBarFill.fillMethod = Image.FillMethod.Horizontal;
            hpBarFill.color = Orange;
            hpBarFill.raycastTarget = false;

            // Row 2: 엔진 출력 (RPM) + 속도·고도
            var rotorRt = MakeRect(card, "RotorIcon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rotorRt.anchoredPosition = new Vector2(14f, -60f);
            rotorRt.sizeDelta = new Vector2(28f, 28f);
            rpmIcon = rotorRt.gameObject.AddComponent<Image>();
            rpmIcon.sprite = rotorIconSprite;
            rpmIcon.color = Orange;
            rpmIcon.raycastTarget = false;

            var rpmLbl = MakeText(card, "RpmLabel", new Vector2(52f, -57f), new Vector2(72f, 22f), font, 19, Cream, TextAnchor.MiddleLeft);
            rpmLbl.text = "출력";

            rpmStatusText = MakeText(card, "RpmStatus", new Vector2(116f, -57f), new Vector2(248f, 22f), bodyFont, 15, MutedCream, TextAnchor.MiddleRight);
            rpmStatusText.text = "100% · 0m/s · 130m";

            var rpmTrack = MakeRect(card, "RpmTrack", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rpmTrack.anchoredPosition = new Vector2(52f, -84f);
            rpmTrack.sizeDelta = new Vector2(312f, 9f);
            rpmTrack.gameObject.AddComponent<Image>().color = TrackBg;

            var rpmFillRt = MakeRect(rpmTrack, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            rpmFillRt.offsetMin = Vector2.zero;
            rpmFillRt.offsetMax = Vector2.zero;
            rpmBarFill = rpmFillRt.gameObject.AddComponent<Image>();
            rpmBarFill.sprite = flatBarSprite;
            rpmBarFill.type = Image.Type.Filled;
            rpmBarFill.fillMethod = Image.FillMethod.Horizontal;
            rpmBarFill.color = Orange;
            rpmBarFill.raycastTarget = false;

            var hint = MakeText(card, "FlightHint", new Vector2(16f, -104f), new Vector2(350f, 22f), bodyFont, 14, MutedCream, TextAnchor.MiddleLeft);
            hint.text = "실장 자동 조종 · 마우스로 기총 조준";
        }

        private void BuildHeliWeaponCard(Transform parent, Font font, Font bodyFont)
        {
            var card = MakeRoundedCard(parent, "HeliWeaponCard", new Vector2(1f, 0f), new Vector2(-28f, 28f), new Vector2(404f, 136f), CardBg);

            var iconRt = MakeRect(card, "WeaponIcon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            iconRt.anchoredPosition = new Vector2(14f, -15f);
            iconRt.sizeDelta = new Vector2(36f, 24f);
            weaponIcon = iconRt.gameObject.AddComponent<Image>();
            weaponIcon.sprite = gatlingIconSprite;
            weaponIcon.color = Orange;
            weaponIcon.raycastTarget = false;

            var title = MakeText(card, "WeaponName", new Vector2(58f, -11f), new Vector2(160f, 28f), font, 21, Cream, TextAnchor.MiddleLeft);
            title.text = "헬기 무장";

            weaponStatusText = MakeText(card, "WeaponStatus", new Vector2(216f, -11f), new Vector2(172f, 28f), font, 19, Orange, TextAnchor.MiddleRight);
            weaponStatusText.text = "사격 가능";

            heatLabelText = MakeText(card, "HeatLabel", new Vector2(16f, -54f), new Vector2(190f, 22f), font, 18, Cream, TextAnchor.MiddleLeft);
            heatLabelText.text = "총열 온도";

            heatPctText = MakeText(card, "HeatPct", new Vector2(210f, -54f), new Vector2(178f, 22f), bodyFont, 16, MutedCream, TextAnchor.MiddleRight);
            heatPctText.text = "0%";

            var hTrack = MakeRect(card, "HeatTrack", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            hTrack.anchoredPosition = new Vector2(16f, -82f);
            hTrack.sizeDelta = new Vector2(372f, 10f);
            hTrack.gameObject.AddComponent<Image>().color = TrackBg;

            activeCoolZoneRt = MakeRect(hTrack, "ActiveCoolZone", new Vector2(0.32f, 0f), new Vector2(0.54f, 1f), new Vector2(0.5f, 0.5f));
            activeCoolZoneRt.offsetMin = Vector2.zero;
            activeCoolZoneRt.offsetMax = Vector2.zero;
            var coolImg = activeCoolZoneRt.gameObject.AddComponent<Image>();
            coolImg.color = CoolZone;
            coolImg.raycastTarget = false;
            activeCoolZoneRt.gameObject.SetActive(false);

            var hFillRt = MakeRect(hTrack, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            hFillRt.offsetMin = Vector2.zero;
            hFillRt.offsetMax = Vector2.zero;
            heatBarFill = hFillRt.gameObject.AddComponent<Image>();
            heatBarFill.sprite = flatBarSprite;
            heatBarFill.type = Image.Type.Filled;
            heatBarFill.fillMethod = Image.FillMethod.Horizontal;
            heatBarFill.color = Orange;
            heatBarFill.raycastTarget = false;

            heatCursorRt = MakeRect(hTrack, "Cursor", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f));
            heatCursorRt.sizeDelta = new Vector2(4f, 16f);
            var curImg = heatCursorRt.gameObject.AddComponent<Image>();
            curImg.color = Cream;
            curImg.raycastTarget = false;
            heatCursorRt.gameObject.SetActive(false);

            weaponHintText = MakeText(card, "WeaponHint", new Vector2(16f, -104f), new Vector2(372f, 22f), bodyFont, 14, MutedCream, TextAnchor.MiddleLeft);
            weaponHintText.supportRichText = true;
            weaponHintText.text = "[우클릭] 락온 미사일  ·  [F] 플레어  ·  [좌클릭] 게틀링";
        }

        private void BuildCenterActiveCoolingBar(Transform parent, Font font, Font bodyFont)
        {
            // 과열 시 플레이어가 화면 중앙 조준점에서 시선을 떼지 않고 [R] 액티브 쿨링 타이밍을 맞출 수 있는 중앙 바
            var card = MakeRoundedCard(parent, "CenterActiveCooling", new Vector2(0.5f, 0.5f), new Vector2(0f, -86f), new Vector2(304f, 62f), CardBgDark);
            card.pivot = new Vector2(0.5f, 0.5f);
            centerCoolRoot = card.gameObject;

            var track = MakeRect(card, "Track", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            track.anchoredPosition = new Vector2(0f, -14f);
            track.sizeDelta = new Vector2(264f, 14f);
            track.gameObject.AddComponent<Image>().color = TrackBg;

            var fillRt = MakeRect(track, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            centerCoolFill = fillRt.gameObject.AddComponent<Image>();
            centerCoolFill.sprite = flatBarSprite;
            centerCoolFill.type = Image.Type.Filled;
            centerCoolFill.fillMethod = Image.FillMethod.Horizontal;
            centerCoolFill.color = Danger;
            centerCoolFill.raycastTarget = false;

            // 파란색 [R] 액티브 쿨링 성공 구간 (게이지 위에 또렷하게 표시)
            centerCoolZoneRt = MakeRect(track, "SweetSpot", new Vector2(0.32f, 0f), new Vector2(0.54f, 1f), new Vector2(0.5f, 0.5f));
            centerCoolZoneRt.offsetMin = Vector2.zero;
            centerCoolZoneRt.offsetMax = Vector2.zero;
            var zImg = centerCoolZoneRt.gameObject.AddComponent<Image>();
            zImg.color = CoolZone;
            zImg.raycastTarget = false;

            centerCoolCursorRt = MakeRect(track, "TimingPin", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f));
            centerCoolCursorRt.sizeDelta = new Vector2(5f, 22f);
            var pinImg = centerCoolCursorRt.gameObject.AddComponent<Image>();
            pinImg.color = Color.white;
            pinImg.raycastTarget = false;

            centerCoolText = MakeText(card, "CoolHint", new Vector2(0f, -14f), new Vector2(284f, 24f), bodyFont, 17, CoolZone, TextAnchor.MiddleCenter, true);
            centerCoolText.text = "파란 구간에서 [R] 즉시 냉각!";
            centerCoolRoot.SetActive(false);
        }

        private void BuildCombatReticles(Transform parent, Font font, Font bodyFont)
        {
            var crossRt = MakeRect(parent, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            crossRt.sizeDelta = new Vector2(48f, 48f);
            crosshairRoot = crossRt.gameObject;
            crosshairLines.Clear();
            crosshairLines.Add(CreateReticleLine(crossRt, new Vector2(-16f, 0f), new Vector2(14f, 3f)));
            crosshairLines.Add(CreateReticleLine(crossRt, new Vector2(16f, 0f), new Vector2(14f, 3f)));
            crosshairLines.Add(CreateReticleLine(crossRt, new Vector2(0f, 16f), new Vector2(3f, 14f)));
            crosshairLines.Add(CreateReticleLine(crossRt, new Vector2(0f, -16f), new Vector2(3f, 14f)));

            var hitRt = MakeRect(parent, "Hitmarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            hitRt.sizeDelta = new Vector2(24f, 24f);
            hitmarkerRoot = hitRt.gameObject;
            CreateReticleLine(hitRt, new Vector2(-8f, 8f), new Vector2(7f, 3f), Orange).rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            CreateReticleLine(hitRt, new Vector2(8f, 8f), new Vector2(7f, 3f), Orange).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            CreateReticleLine(hitRt, new Vector2(-8f, -8f), new Vector2(7f, 3f), Orange).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            CreateReticleLine(hitRt, new Vector2(8f, -8f), new Vector2(7f, 3f), Orange).rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            hitmarkerRoot.SetActive(false);

            lockOnText = MakeText(parent, "LockOn", new Vector2(0f, -38f), new Vector2(320f, 28f), bodyFont, 18, Danger, TextAnchor.MiddleCenter, true);
            lockOnText.text = "[ LOCK-ON ]";
            AddSoftShadow(lockOnText.gameObject);
            lockOnText.gameObject.SetActive(false);

            leadBoxRt = MakeRect(parent, "LeadBox", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            leadBoxRt.sizeDelta = new Vector2(28f, 28f);
            leadBoxEdges.Clear();
            leadBoxEdges.Add(CreateEdge(leadBoxRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero));
            leadBoxEdges.Add(CreateEdge(leadBoxRt, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 2f)));
            leadBoxEdges.Add(CreateEdge(leadBoxRt, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(2f, 0f)));
            leadBoxEdges.Add(CreateEdge(leadBoxRt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-2f, 0f), Vector2.zero));
            leadBoxRt.gameObject.SetActive(false);

            // 우클릭 유도 미사일 락온 타겟 박스 & 충전 바
            missileLockBoxRt = MakeRect(parent, "MissileLockBox", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            missileLockBoxRt.sizeDelta = new Vector2(96f, 96f);
            missileLockEdges.Clear();
            missileLockEdges.Add(CreateEdge(missileLockBoxRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero));
            missileLockEdges.Add(CreateEdge(missileLockBoxRt, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f)));
            missileLockEdges.Add(CreateEdge(missileLockBoxRt, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 0f)));
            missileLockEdges.Add(CreateEdge(missileLockBoxRt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-3f, 0f), Vector2.zero));

            var mlTrack = MakeRect(missileLockBoxRt, "LockBarBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f));
            mlTrack.anchoredPosition = new Vector2(0f, -10f);
            mlTrack.sizeDelta = new Vector2(116f, 8f);
            mlTrack.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.08f, 0.12f, 0.88f);

            var mlFillRt = MakeRect(mlTrack, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            mlFillRt.offsetMin = Vector2.zero;
            mlFillRt.offsetMax = Vector2.zero;
            missileLockFill = mlFillRt.gameObject.AddComponent<Image>();
            missileLockFill.sprite = flatBarSprite;
            missileLockFill.type = Image.Type.Filled;
            missileLockFill.fillMethod = Image.FillMethod.Horizontal;
            missileLockFill.color = CoolZone;
            missileLockFill.raycastTarget = false;

            missileLockLabel = MakeText(missileLockBoxRt, "LockLabel", new Vector2(0f, -34f), new Vector2(260f, 24f), bodyFont, 16, CoolZone, TextAnchor.MiddleCenter, true);
            missileLockLabel.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            missileLockLabel.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            missileLockLabel.text = "LOCKING...";
            AddSoftShadow(missileLockLabel.gameObject);
            missileLockBoxRt.gameObject.SetActive(false);

            offscreenArrowRt = MakeRect(parent, "OffscreenEnemyArrow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            offscreenArrowRt.sizeDelta = new Vector2(54f, 54f);
            offscreenArrowImg = offscreenArrowRt.gameObject.AddComponent<Image>();
            offscreenArrowImg.sprite = offscreenArrowSprite;
            offscreenArrowImg.color = Danger;
            offscreenArrowImg.raycastTarget = false;
            offscreenArrowRt.gameObject.SetActive(false);

            offscreenDistRt = MakeRect(parent, "OffscreenEnemyDist", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            offscreenDistRt.sizeDelta = new Vector2(100f, 28f);
            offscreenDistText = offscreenDistRt.gameObject.AddComponent<Text>();
            offscreenDistText.font = bodyFont;
            offscreenDistText.fontStyle = FontStyle.Normal;
            offscreenDistText.fontSize = 19;
            offscreenDistText.color = Danger;
            offscreenDistText.alignment = TextAnchor.MiddleCenter;
            offscreenDistText.raycastTarget = false;
            AddSoftShadow(offscreenDistRt.gameObject);
            offscreenDistRt.gameObject.SetActive(false);
        }

        private void BuildCutsceneOverlay()
        {
            var go = new GameObject("Helicopter_CutsceneCanvas");
            go.transform.SetParent(transform, false);
            cutsceneCanvas = go.AddComponent<Canvas>();
            cutsceneCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // GameSettingsPanel(400)과 SaveDialog(32000) 아래에 위치하도록 정렬 순서 설정
            cutsceneCanvas.sortingOrder = 220;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Font font = Ch4SharedAssets.UIFont;
            Font subFont = Ch4SharedAssets.SubtitleFont;

            topLetterbox = MakeRect(go.transform, "TopLetterbox", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            topLetterbox.sizeDelta = Vector2.zero;
            var topImg = topLetterbox.gameObject.AddComponent<Image>();
            topImg.color = Color.black;
            topImg.raycastTarget = false;

            bottomLetterbox = MakeRect(go.transform, "BottomLetterbox", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            bottomLetterbox.sizeDelta = Vector2.zero;
            var botImg = bottomLetterbox.gameObject.AddComponent<Image>();
            botImg.color = Color.black;
            botImg.raycastTarget = false;

            var locRt = MakeRoundedCard(go.transform, "LocationBadge", new Vector2(0f, 1f), new Vector2(36f, -134f), new Vector2(520f, 54f), CardBg);
            var accRt = MakeRect(locRt, "Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            accRt.anchoredPosition = new Vector2(10f, 0f);
            accRt.sizeDelta = new Vector2(4f, 30f);
            accRt.gameObject.AddComponent<Image>().color = Orange;
            locationHeaderText = MakeText(locRt, "HeaderText", new Vector2(24f, -8f), new Vector2(480f, 38f), font, 24, Cream, TextAnchor.MiddleLeft);
            locationBadgeRoot = locRt.gameObject;
            locationBadgeRoot.SetActive(false);

            var subRt = MakeRect(go.transform, "SubtitleArea", new Vector2(0.10f, .09f), new Vector2(0.90f, .19f), new Vector2(0.5f, 0f));
            subRt.offsetMin = subRt.offsetMax = Vector2.zero;
            subtitleRoot = subRt.gameObject;

            var spkRt = MakeRect(subRt, "Speaker", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            spkRt.anchoredPosition = new Vector2(0f, -2f);
            spkRt.sizeDelta = new Vector2(0f, 34f);
            speakerText = spkRt.gameObject.AddComponent<Text>();
            speakerText.font = subFont;
            speakerText.fontStyle = FontStyle.Normal;
            speakerText.fontSize = 24;
            speakerText.lineSpacing = 1.15f;
            speakerText.alignment = TextAnchor.MiddleCenter;
            speakerText.color = Orange;
            speakerText.raycastTarget = false;
            AddSoftShadow(spkRt.gameObject);

            var bodyRt = MakeRect(subRt, "Body", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            bodyRt.offsetMin = new Vector2(20f, 0f);
            bodyRt.offsetMax = new Vector2(-20f, 0f);
            bodyText = bodyRt.gameObject.AddComponent<Text>();
            bodyText.font = subFont;
            bodyText.fontStyle = FontStyle.Normal;
            bodyText.fontSize = 32;
            bodyText.lineSpacing = 1.15f;
            bodyText.alignment = TextAnchor.MiddleCenter;
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyText.color = new Color(1f, 0.97f, 0.90f);
            bodyText.raycastTarget = false;
            AddSoftShadow(bodyRt.gameObject);
            var subtitleOutline = bodyRt.gameObject.AddComponent<UnityEngine.UI.Outline>();
            subtitleOutline.effectColor = new Color(0, 0, 0, .8f);
            subtitleOutline.effectDistance = new Vector2(1, -1);
            subtitleRoot.SetActive(false);

            var hintRt = MakeRect(go.transform, "ControlsHint", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f));
            hintRt.anchoredPosition = new Vector2(-36f, 16f);
            hintRt.sizeDelta = new Vector2(460f, 36f);
            var hintTxt = hintRt.gameObject.AddComponent<Text>();
            hintTxt.font = subFont;
            hintTxt.fontStyle = FontStyle.Normal;
            hintTxt.fontSize = 20;
            hintTxt.lineSpacing = 1.15f;
            hintTxt.alignment = TextAnchor.MiddleRight;
            hintTxt.color = new Color(0.92f, 0.92f, 0.88f, 0.92f);
            hintTxt.text = "";
            hintTxt.raycastTarget = false;
            AddSoftShadow(hintRt.gameObject);
            controlsHintRoot = hintRt.gameObject;
            controlsHintRoot.SetActive(false);

            var fadeRt = MakeRect(go.transform, "BlackFade", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            fadeRt.offsetMin = Vector2.zero;
            fadeRt.offsetMax = Vector2.zero;
            fadeImage = fadeRt.gameObject.AddComponent<Image>();
            fadeImage.color = new Color(0f, 0f, 0f, 0f);
            fadeImage.raycastTarget = false;
        }

        private void LateUpdate()
        {
            float targetLb = letterboxActive ? 1f : 0f;
            if (!Mathf.Approximately(letterboxBlend, targetLb))
            {
                letterboxBlend = Mathf.MoveTowards(letterboxBlend, targetLb, Time.unscaledDeltaTime * 4.5f);
                float sm = Mathf.SmoothStep(0f, 1f, letterboxBlend);
                topLetterbox.sizeDelta = new Vector2(0f, 1080f * 0.09f * sm);
                bottomLetterbox.sizeDelta = new Vector2(0f, 1080f * 0.09f * sm);
            }

            if (centerBannerTimer > 0f)
            {
                centerBannerTimer -= Time.unscaledDeltaTime;
                if (centerBannerTimer <= 0f && centerBannerRoot != null) centerBannerRoot.SetActive(false);
            }

            bool hideHud = IsCutscenePlaying || playerHeli == null || !playerHeli.IsPiloting;
            if (hudGroup != null) hudGroup.alpha = hideHud ? 0f : 1f;
            if (hideHud) return;

            UpdateHeliStatusCard();
            UpdateHeliWeaponCard();
            UpdateCenterActiveCoolingBar();
            UpdateBossBarAndWarnings();
            UpdateReticlesAndMarkers();
            UpdateIncomingMissileMarkers();
        }

        private void UpdateHeliStatusCard()
        {
            float hpRatio = Mathf.Clamp01(playerHeli.CurrentHealth / Mathf.Max(1f, playerHeli.maxHealth));
            hpBarFill.fillAmount = hpRatio;
            if (playerHpTrailRatio < hpRatio) playerHpTrailRatio = hpRatio;
            else playerHpTrailRatio = Mathf.MoveTowards(playerHpTrailRatio, hpRatio, Time.unscaledDeltaTime * 0.5f);
            hpBarTrailFill.fillAmount = playerHpTrailRatio;

            bool lowHp = hpRatio <= 0.25f;
            Color hpCol = lowHp ? Danger : Orange;
            hpBarFill.color = hpCol;
            hpWrenchIcon.color = hpCol;
            hpStatusText.text = $"{playerHeli.CurrentHealth:0} / {playerHeli.maxHealth:0}";
            hpStatusText.color = lowHp ? Danger : Cream;

            float rpm = Mathf.Clamp01(playerHeli.CurrentRpm);
            rpmBarFill.fillAmount = rpm;
            rpmBarFill.color = playerHeli.IsAirborne ? Orange : MutedCream;
            rpmIcon.color = playerHeli.IsAirborne ? Orange : MutedCream;
            rpmStatusText.text = $"{Mathf.RoundToInt(rpm * 100f)}%  ·  {playerHeli.CurrentVelocity.magnitude:0}m/s  ·  {playerHeli.CurrentAltitude:0}m";

            if (damageFlashOverlay != null)
            {
                float a = Mathf.Clamp01(playerHeli.DamageFlashTimer * 0.5f);
                damageFlashOverlay.color = new Color(0.88f, 0.12f, 0.10f, a);
            }
        }

        private void UpdateHeliWeaponCard()
        {
            float heat = Mathf.Clamp01(playerHeli.CurrentHeat);
            bool overheated = playerHeli.IsOverheated;
            bool coolSuccess = playerHeli.ActiveCoolSuccessTimer > 0f;

            heatBarFill.fillAmount = heat;
            heatPctText.text = $"{Mathf.RoundToInt(heat * 100f)}%";

            string missileHint = playerHeli.IsMissileLocked
                ? "<color=#FF4A38>[우클릭] 발사!</color>"
                : (playerHeli.IsMissileSalvoReady
                    ? (playerHeli.FlareCounterBoostTimer > 0f
                        ? "<color=#61DBFA>[우클릭] 락온 2배!</color>"
                        : "<color=#61DBFA>[우클릭] 미사일</color>")
                    : $"[우클릭] {playerHeli.MissileSalvoCooldownRemaining:F1}s");

            string flareHint = playerHeli.IsFlareReady
                ? "<color=#F29140>[F] 플레어</color>"
                : $"[F] {playerHeli.FlareCooldownRemaining:F1}s";

            if (overheated)
            {
                float flash = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 16f);
                Color warn = new Color(Danger.r, Danger.g, Danger.b, flash);
                weaponIcon.color = warn;
                weaponStatusText.text = "과열!";
                weaponStatusText.color = Danger;
                heatBarFill.color = warn;
                heatLabelText.text = playerHeli.ActiveCoolLocked ? "강제 냉각 대기..." : "중앙 게이지 [R]";
                heatLabelText.color = playerHeli.ActiveCoolLocked ? Danger : CoolZone;
                heatPctText.color = Danger;

                activeCoolZoneRt.gameObject.SetActive(!playerHeli.ActiveCoolLocked);
                activeCoolZoneRt.anchorMin = new Vector2(playerHeli.activeCoolMin, 0f);
                activeCoolZoneRt.anchorMax = new Vector2(playerHeli.activeCoolMax, 1f);
                heatCursorRt.gameObject.SetActive(true);
                heatCursorRt.anchorMin = new Vector2(heat, 0.5f);
                heatCursorRt.anchorMax = new Vector2(heat, 0.5f);
                weaponHintText.text = $"{missileHint}  ·  {flareHint}  ·  [R] 냉각";
            }
            else if (coolSuccess)
            {
                weaponIcon.color = Positive;
                weaponStatusText.text = "쿨링 성공!";
                weaponStatusText.color = Positive;
                heatBarFill.color = Positive;
                heatLabelText.text = "총열 온도";
                heatLabelText.color = Cream;
                heatPctText.color = Positive;
                activeCoolZoneRt.gameObject.SetActive(false);
                heatCursorRt.gameObject.SetActive(false);
                weaponHintText.text = $"{missileHint}  ·  {flareHint}  ·  [좌클릭] 사격";
            }
            else
            {
                bool locked = playerHeli.IsMissileLocked || playerHeli.HasTargetLock;
                weaponIcon.color = playerHeli.IsMissileLocked ? Danger : (locked ? Orange : Orange);
                weaponStatusText.text = playerHeli.IsMissileLocked
                    ? "MISSILE READY!"
                    : (playerHeli.IsLockingMissile
                        ? $"LOCK {Mathf.RoundToInt(playerHeli.MissileLockProgress * 100f)}%"
                        : (playerHeli.HasTargetLock ? "LOCK-ON" : "사격 가능"));
                weaponStatusText.color = playerHeli.IsMissileLocked ? Danger : (playerHeli.IsLockingMissile ? CoolZone : Orange);
                heatBarFill.color = heat > 0.72f ? Danger : Orange;
                heatLabelText.text = "총열 온도";
                heatLabelText.color = Cream;
                heatPctText.color = heat > 0.72f ? Danger : Cream;
                activeCoolZoneRt.gameObject.SetActive(false);
                heatCursorRt.gameObject.SetActive(false);
                weaponHintText.text = $"{missileHint}  ·  {flareHint}  ·  [좌클릭] 사격";
            }
        }

        private void UpdateCenterActiveCoolingBar()
        {
            if (centerCoolRoot == null) return;

            bool overheated = playerHeli.IsOverheated && !playerHeli.IsDestroyed && !playerHeli.IsChaseFailed;
            bool coolSuccess = playerHeli.ActiveCoolSuccessTimer > 0f;
            bool show = overheated || coolSuccess;
            if (centerCoolRoot.activeSelf != show) centerCoolRoot.SetActive(show);
            if (!show) return;

            if (overheated)
            {
                float heat = Mathf.Clamp01(playerHeli.CurrentHeat);
                centerCoolFill.fillAmount = heat;
                centerCoolFill.color = Danger;

                bool canActiveCool = !playerHeli.ActiveCoolLocked;
                centerCoolZoneRt.gameObject.SetActive(canActiveCool);
                centerCoolZoneRt.anchorMin = new Vector2(playerHeli.activeCoolMin, 0f);
                centerCoolZoneRt.anchorMax = new Vector2(playerHeli.activeCoolMax, 1f);

                centerCoolCursorRt.gameObject.SetActive(true);
                centerCoolCursorRt.anchorMin = new Vector2(heat, 0.5f);
                centerCoolCursorRt.anchorMax = new Vector2(heat, 0.5f);

                bool inSweetSpot = canActiveCool && heat >= playerHeli.activeCoolMin && heat <= playerHeli.activeCoolMax;
                centerCoolText.text = !canActiveCool
                    ? "타이밍 실패 · 자동 냉각 대기 중..."
                    : (inSweetSpot ? "지금 [R] 키 입력!" : "파란 구간에서 [R] 즉시 냉각");
                centerCoolText.color = !canActiveCool ? Danger : (inSweetSpot ? Cream : CoolZone);
            }
            else
            {
                centerCoolFill.fillAmount = 1f;
                centerCoolFill.color = Positive;
                centerCoolZoneRt.gameObject.SetActive(false);
                centerCoolCursorRt.gameObject.SetActive(false);
                centerCoolText.text = "액티브 쿨링 성공!";
                centerCoolText.color = Positive;
            }
        }

        private void UpdateBossBarAndWarnings()
        {
            bool showBoss = enemyHeli != null && enemyHeli.gameObject.activeInHierarchy && enemyHeli.State != EnemyHelicopterAI.AIState.IdleWaiting;
            bossBarRoot.SetActive(showBoss);
            if (showBoss)
            {
                string phaseLabel = enemyHeli.State switch
                {
                    EnemyHelicopterAI.AIState.TakeoffEscape => "도시 상공 이탈 중 · 추격하세요!",
                    EnemyHelicopterAI.AIState.Phase1_Combat => "1페이즈 · 도시 상공 추격전",
                    EnemyHelicopterAI.AIState.Phase2_RetreatToOcean => "HP 40% 이하 · 바다 상공으로 도주!",
                    EnemyHelicopterAI.AIState.Phase2_OceanBoss => "2페이즈 결전 · 바다 상공",
                    EnemyHelicopterAI.AIState.Crashing => "격추 성공! 바다로 추락 중!",
                    _ => "격추 완료"
                };
                bossPhaseText.text = $"{enemyHeli.CurrentHealth:N0} / {enemyHeli.maxHealth:N0}  ·  {phaseLabel}";

                float hp = enemyHeli.HealthRatio;
                bossHpFill.fillAmount = hp;
                if (bossTrailRatio < hp) bossTrailRatio = hp;
                else bossTrailRatio = Mathf.MoveTowards(bossTrailRatio, hp, Time.unscaledDeltaTime * 0.45f);
                bossHpTrailFill.fillAmount = bossTrailRatio;
                bossHpFill.color = hp <= 0.40f ? Danger : Orange;
            }

            if (playerHeli.IsDestroyed)
            {
                warningBannerRoot.SetActive(true);
                warningBannerBg.color = new Color(0.28f, 0.05f, 0.05f, 0.94f);
                warningBannerText.text = "기체 파괴!  [R] 키를 눌러 박진웅 헬기전부터 다시 도전하세요";
                warningBannerText.color = Cream;
            }
            else if (playerHeli.IsChaseFailed)
            {
                warningBannerRoot.SetActive(true);
                warningBannerBg.color = new Color(0.28f, 0.05f, 0.05f, 0.92f);
                warningBannerText.text = "추격 실패 - 박진웅 헬기를 놓쳤습니다!  [R] 키로 보스전 다시 시작";
                warningBannerText.color = Cream;
            }
            else if (playerHeli.IsOutOfRange)
            {
                warningBannerRoot.SetActive(true);
                float pulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 12f);
                warningBannerBg.color = new Color(0.38f, 0.08f, 0.05f, 0.90f * pulse);
                warningBannerText.text = $"타겟 이탈 ({playerHeli.CurrentEnemyDist:0}m)  ·  {playerHeli.EscapeCountdown:0.0}초 안에 거리를 좁히세요!";
                warningBannerText.color = Cream;
            }
            else if (!playerHeli.DoorGunnerMode && playerHeli.MissileWarningTimer > 0f && Mathf.Sin(Time.unscaledTime * 15f) > -0.2f)
            {
                warningBannerRoot.SetActive(true);
                warningBannerBg.color = new Color(0.42f, 0.05f, 0.05f, 0.92f);
                string counterTip = playerHeli.IsFlareReady
                    ? "지금 [F] 플레어 전개! (교란 시 냉각+락온 2배)"
                    : "[C] 터보 급기동 또는 기총 요격!";
                warningBannerText.text = $"[ 경고 ] {playerHeli.MissileWarningLabel}  ·  {counterTip}";
                warningBannerText.color = Cream;
            }
            else
            {
                warningBannerRoot.SetActive(false);
            }
        }

        private void UpdateReticlesAndMarkers()
        {
            bool showCross = !playerHeli.ControlsLocked && !playerHeli.IsChaseFailed && !playerHeli.IsDestroyed;
            crosshairRoot.SetActive(showCross);
            Color cCol = playerHeli.IsOverheated
                ? new Color(0.6f, 0.6f, 0.6f, 0.7f)
                : (playerHeli.HasTargetLock ? Danger : Cream);
            for (int i = 0; i < crosshairLines.Count; i++) crosshairLines[i].color = cCol;

            hitmarkerRoot.SetActive(showCross && playerHeli.HitMarkerTimer > 0f);
            bool showMissilePrompt = showCross && (playerHeli.IsMissileLocked || playerHeli.IsLockingMissile);
            if (showMissilePrompt)
            {
                lockOnText.gameObject.SetActive(true);
                if (playerHeli.IsMissileLocked)
                {
                    lockOnText.text = playerHeli.IsHoldingRightClickLock
                        ? "[ LOCKED · 우클릭 놓으면 미사일 발사! ]"
                        : "[ LOCKED · 우클릭 미사일 발사! ]";
                    lockOnText.color = Danger;
                }
                else
                {
                    lockOnText.text = $"[ 락온 중 {Mathf.RoundToInt(playerHeli.MissileLockProgress * 100f)}% ]";
                    lockOnText.color = CoolZone;
                }
            }
            else
            {
                lockOnText.gameObject.SetActive(showCross && playerHeli.HasTargetLock && !playerHeli.IsOverheated);
                lockOnText.text = "[ LOCK-ON ]";
                lockOnText.color = Danger;
            }

            Camera cam = playerHeli.helicopterCamera;
            bool enemyCombat = cam != null && cam.isActiveAndEnabled && enemyHeli != null && enemyHeli.gameObject.activeInHierarchy
                               && !enemyHeli.IsDead && enemyHeli.State != EnemyHelicopterAI.AIState.IdleWaiting;
            if (!enemyCombat)
            {
                leadBoxRt.gameObject.SetActive(false);
                if (missileLockBoxRt != null) missileLockBoxRt.gameObject.SetActive(false);
                offscreenArrowRt.gameObject.SetActive(false);
                offscreenDistRt.gameObject.SetActive(false);
                return;
            }

            Vector3 enemyPos = enemyHeli.transform.position;
            Vector3 vp = cam.WorldToViewportPoint(enemyPos);
            bool onScreen = vp.z > 0.1f && vp.x >= 0.03f && vp.x <= 0.97f && vp.y >= 0.03f && vp.y <= 0.97f;

            if (onScreen)
            {
                offscreenArrowRt.gameObject.SetActive(false);
                offscreenDistRt.gameObject.SetActive(false);

                // 우클릭 유도 미사일 락온 타겟 박스 업데이트
                if (missileLockBoxRt != null)
                {
                    float lp = playerHeli.MissileLockProgress;
                    bool showLockBox = playerHeli.IsMissileLocked || playerHeli.IsLockingMissile || lp > 0.02f;
                    missileLockBoxRt.gameObject.SetActive(showLockBox);
                    if (showLockBox)
                    {
                        missileLockBoxRt.anchorMin = new Vector2(vp.x, vp.y);
                        missileLockBoxRt.anchorMax = new Vector2(vp.x, vp.y);
                        missileLockBoxRt.anchoredPosition = Vector2.zero;
                        float boxSz = Mathf.Lerp(118f, 58f, lp);
                        missileLockBoxRt.sizeDelta = new Vector2(boxSz, boxSz);
                        missileLockBoxRt.localRotation = Quaternion.Euler(0f, 0f, playerHeli.IsMissileLocked ? 45f : Mathf.Lerp(0f, 45f, lp));

                        Color boxCol = playerHeli.IsMissileLocked ? Danger : Color.Lerp(CoolZone, Orange, lp);
                        for (int i = 0; i < missileLockEdges.Count; i++) missileLockEdges[i].color = boxCol;
                        missileLockFill.fillAmount = Mathf.Clamp01(lp);
                        missileLockFill.color = boxCol;
                        missileLockLabel.color = boxCol;
                        missileLockLabel.text = playerHeli.IsMissileLocked
                            ? "LOCKED! [우클릭 발사]"
                            : $"LOCKING {Mathf.RoundToInt(lp * 100f)}%";
                    }
                }

                if (playerHeli.HasPredictedLead)
                {
                    Vector3 lvp = cam.WorldToViewportPoint(playerHeli.PredictedLeadWorldPos);
                    if (lvp.z > 0.1f)
                    {
                        leadBoxRt.gameObject.SetActive(true);
                        leadBoxRt.anchorMin = new Vector2(lvp.x, lvp.y);
                        leadBoxRt.anchorMax = new Vector2(lvp.x, lvp.y);
                        leadBoxRt.anchoredPosition = Vector2.zero;
                        float sz = playerHeli.HasTargetLock ? 30f : 22f;
                        leadBoxRt.sizeDelta = new Vector2(sz, sz);
                        Color bCol = playerHeli.HasTargetLock ? Danger : Orange;
                        for (int i = 0; i < leadBoxEdges.Count; i++) leadBoxEdges[i].color = bCol;
                    }
                    else leadBoxRt.gameObject.SetActive(false);
                }
                else leadBoxRt.gameObject.SetActive(false);
                return;
            }

            leadBoxRt.gameObject.SetActive(false);
            if (missileLockBoxRt != null) missileLockBoxRt.gameObject.SetActive(false);

            Vector3 localPos = cam.transform.InverseTransformPoint(enemyPos);
            Vector2 dir = new Vector2(localPos.x, localPos.y);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.down;
            dir.Normalize();

            float halfW = 0.45f;
            float halfH = 0.43f;
            float tx = Mathf.Abs(dir.x) > 0.0001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.0001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
            Vector2 edgePos = new Vector2(0.5f, 0.5f) + dir * Mathf.Min(tx, ty);

            offscreenArrowRt.gameObject.SetActive(true);
            offscreenArrowRt.anchorMin = edgePos;
            offscreenArrowRt.anchorMax = edgePos;
            offscreenArrowRt.anchoredPosition = Vector2.zero;
            float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            offscreenArrowRt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

            float distMeters = Vector3.Distance(playerHeli.transform.position, enemyPos);
            offscreenDistRt.gameObject.SetActive(true);
            offscreenDistRt.anchorMin = edgePos;
            offscreenDistRt.anchorMax = edgePos;
            offscreenDistRt.anchoredPosition = -dir * 42f;
            offscreenDistText.text = $"{distMeters:0}m";
        }

        private void UpdateIncomingMissileMarkers()
        {
            Camera cam = playerHeli != null ? playerHeli.helicopterCamera : null;
            int used = 0;

            if (cam != null && cam.isActiveAndEnabled && !playerHeli.IsDestroyed)
            {
                var missiles = HelicopterCombatProjectile.ActiveEnemyMissiles;
                for (int i = 0; i < missiles.Count && used < 8; i++)
                {
                    var m = missiles[i];
                    if (m == null || m.IsDiverted) continue;
                    Vector3 vp = cam.WorldToViewportPoint(m.transform.position);
                    if (vp.z <= 1f || vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.02f || vp.y > 0.98f) continue;

                    EnsureMissileMarkerSlot(used);
                    var rt = missileMarkerPool[used];
                    rt.gameObject.SetActive(true);
                    rt.anchorMin = new Vector2(vp.x, vp.y);
                    rt.anchorMax = new Vector2(vp.x, vp.y);
                    rt.anchoredPosition = Vector2.zero;
                    if (used < missileMarkerLabels.Count && missileMarkerLabels[used] != null)
                    {
                        float distM = Vector3.Distance(playerHeli.transform.position, m.transform.position);
                        missileMarkerLabels[used].text = $"미사일 {distM:0}m";
                    }
                    used++;
                }
            }

            for (int i = used; i < missileMarkerPool.Count; i++)
            {
                if (missileMarkerPool[i] != null) missileMarkerPool[i].gameObject.SetActive(false);
            }
        }

        private void EnsureMissileMarkerSlot(int index)
        {
            Font font = Ch4SharedAssets.SubtitleFont;
            while (missileMarkerPool.Count <= index)
            {
                var root = MakeRect(missileMarkerLayer, "MissileMarker_" + missileMarkerPool.Count, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                root.sizeDelta = new Vector2(116f, 44f);

                var dia = MakeRect(root, "Diamond", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                dia.sizeDelta = new Vector2(14f, 14f);
                dia.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var img = dia.gameObject.AddComponent<Image>();
                img.color = Danger;
                img.raycastTarget = false;

                var lbl = MakeText(root, "Tag", new Vector2(0f, 18f), new Vector2(116f, 22f), font, 14, Danger, TextAnchor.MiddleCenter, true);
                lbl.text = "미사일";
                AddSoftShadow(lbl.gameObject);

                root.gameObject.SetActive(false);
                missileMarkerPool.Add(root);
                missileMarkerLabels.Add(lbl);
            }
        }

        private void EnsureVoiceAudio()
        {
            if (voiceBlipAudio != null) return;
            voiceBlipAudio = gameObject.AddComponent<AudioSource>();
            voiceBlipAudio.playOnAwake = false;
            voiceBlipAudio.loop = false;
            voiceBlipAudio.spatialBlend = 0f;
            voiceBlipAudio.priority = 64;
        }

        private void PlayLowVoiceBlip(float basePitch, bool radioTone, char ch)
        {
            EnsureVoiceAudio();
            AudioClip clip = radioTone ? Ch4SharedAssets.RadioVoiceBlipClip : Ch4SharedAssets.VoiceBlipClip;
            if (clip == null) return;
            float inflection = (((int)ch % 7) - 3) * 0.014f;
            voiceBlipAudio.pitch = Mathf.Clamp(basePitch + inflection, 0.48f, 1.05f);
            voiceBlipAudio.PlayOneShot(clip, Mathf.Clamp01(0.60f * SuppliedAudio.Volume));
        }

        private static float ResolveLowVoicePitch(string speaker)
        {
            if (string.IsNullOrWhiteSpace(speaker)) return 0.84f;
            if (speaker.Contains("박진웅")) return 0.74f;
            if (speaker.Contains("플레이어")) return 0.86f;
            if (speaker.Contains("실장")) return 0.88f;
            if (speaker.Contains("조종사") || speaker.Contains("무전")) return 0.92f;
            return 0.82f;
        }

        private static Color ResolveSpeakerColor(string speaker)
        {
            if (speaker.Contains("박진웅")) return Danger;
            if (speaker.Contains("무전") || speaker.Contains("조종사") || speaker.Contains("실장")) return Orange;
            return Cream;
        }

        private static bool IsPausePunct(char c)
        {
            return c == '.' || c == ',' || c == '…' || c == '?' || c == '!' || c == '~' || c == ':' || c == ';';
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

        private static Image CreateReticleLine(Transform parent, Vector2 pos, Vector2 size, Color? color = null)
        {
            var rt = MakeRect(parent, "Line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color ?? Cream;
            img.raycastTarget = false;
            return img;
        }

        private static Image CreateEdge(Transform parent, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            var rt = MakeRect(parent, "Edge", min, max, new Vector2(0.5f, 0.5f));
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Orange;
            img.raycastTarget = false;
            return img;
        }

        private static void AddSoftShadow(GameObject go)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private void BuildSprites()
        {
            flatBarSprite = CreateFlatWhiteSprite();
            rotorIconSprite = CreateRotorIconSprite(32);
            gatlingIconSprite = CreateGatlingIconSprite(44, 26);
            offscreenArrowSprite = CreateRightArrowSprite(48);
        }

        private Sprite CreateFlatWhiteSprite()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            return RegisterSprite(tex);
        }

        private Sprite RegisterSprite(Texture2D tex)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            ownedAssets.Add(tex);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            ownedAssets.Add(sp);
            return sp;
        }

        private Sprite CreateRotorIconSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool hub = r <= 4.0f;
                    bool bladeH = Mathf.Abs(dy) <= 2.3f && Mathf.Abs(dx) <= 13.5f;
                    bool bladeV = Mathf.Abs(dx) <= 2.3f && Mathf.Abs(dy) <= 13.5f;
                    tex.SetPixel(x, y, (hub || bladeH || bladeV) ? Color.white : Color.clear);
                }
            }
            return RegisterSprite(tex);
        }

        private Sprite CreateGatlingIconSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(new Color32[w * h]);
            FillRect(tex, 4, 8, 16, 18, Color.white);
            FillRect(tex, 16, 15, 40, 17, Color.white);
            FillRect(tex, 16, 12, 41, 14, Color.white);
            FillRect(tex, 16, 9, 40, 11, Color.white);
            FillRect(tex, 31, 8, 34, 18, Color.white);
            FillRect(tex, 6, 18, 15, 21, Color.white);
            FillRect(tex, 8, 4, 15, 8, Color.white);
            return RegisterSprite(tex);
        }

        private Sprite CreateRightArrowSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float ny = (y / (float)(size - 1)) * 2f - 1f;
                    float tipLimit = (1f - nx) * 0.56f;
                    bool inBody = nx >= -0.65f && nx <= 0.92f && Mathf.Abs(ny) <= tipLimit && nx >= (Mathf.Abs(ny) * 0.45f - 0.65f);
                    tex.SetPixel(x, y, inBody ? Color.white : Color.clear);
                }
            }
            return RegisterSprite(tex);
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
