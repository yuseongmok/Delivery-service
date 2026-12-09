using System;
using System.Collections;
using System.Collections.Generic;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 및 헬리콥터 추격전 전환용 공용 비동기 씬 로더.
    /// - Application.backgroundLoadingPriority를 로딩 중 ThreadPriority.High로 끌어올려
    ///   Unity 기본 BelowNormal(프레임당 2ms 제한) 대비 비동기 로딩 속도를 크게 개선한다.
    /// - 컷신 중 백그라운드 프리로드(PreloadScene -> allowSceneActivation = false) 후
    ///   전환 시점에 즉시 활성화(ActivatePreloadedOrLoad)하는 파이프라인을 지원한다.
    /// - JJinCity HUD 스타일(둥근 다크 슬레이트 카드, 오렌지 진행 바, BMJUA 주아체)로
    ///   로딩 진행률을 실시간 표시해 화면 멈춤 체감을 줄인다.
    /// </summary>
    public sealed class Ch4AsyncSceneLoader : MonoBehaviour
    {
        private static readonly Color CardBg = new Color(0.055f, 0.10f, 0.15f, 0.94f);
        private static readonly Color TrackBg = new Color(0.33f, 0.40f, 0.44f, 0.95f);
        private static readonly Color Cream = new Color(0.98f, 0.95f, 0.86f, 1f);
        private static readonly Color MutedCream = new Color(0.76f, 0.78f, 0.76f, 0.92f);
        private static readonly Color Orange = new Color(0.95f, 0.57f, 0.25f, 1f);

        private static Ch4AsyncSceneLoader activeRunner;
        private static AsyncOperation preloadedOperation;
        private static string preloadedSceneName;
        private static ThreadPriority savedPreloadPriority = ThreadPriority.BelowNormal;
        private static bool hasSavedPreloadPriority;

        public static bool IsLoading { get; private set; }
        public static bool HasPendingPreload => preloadedOperation != null && !preloadedOperation.isDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (hasSavedPreloadPriority)
            {
                Application.backgroundLoadingPriority = savedPreloadPriority;
            }
            activeRunner = null;
            preloadedOperation = null;
            preloadedSceneName = null;
            hasSavedPreloadPriority = false;
            IsLoading = false;
        }

        /// <summary>
        /// 컷신·연출이 재생되는 동안 다음 씬을 백그라운드에서 미리 읽어 둔다(allowSceneActivation = false).
        /// 프레임 드롭을 피하기 위해 프리로드 중에는 ThreadPriority.Normal을 사용하고,
        /// 실제 화면 전환 시 ActivatePreloadedOrLoad에서 High로 승격한다.
        /// </summary>
        public static bool PreloadScene(string sceneName)
        {
            if (IsLoading || string.IsNullOrWhiteSpace(sceneName)) return false;
            if (!Application.CanStreamedLevelBeLoaded(sceneName)) return false;

            if (preloadedOperation != null && !preloadedOperation.isDone)
            {
                return string.Equals(preloadedSceneName, sceneName, StringComparison.OrdinalIgnoreCase);
            }

            savedPreloadPriority = Application.backgroundLoadingPriority;
            hasSavedPreloadPriority = true;
            Application.backgroundLoadingPriority = ThreadPriority.Normal;

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op == null)
            {
                RestorePreloadPriorityOnly();
                return false;
            }

            op.allowSceneActivation = false;
            preloadedOperation = op;
            preloadedSceneName = sceneName;
            return true;
        }

        /// <summary>
        /// 프리로드가 진행 중이지만 활성화 없이 씬이 파괴되는 경우 스레드 우선순위만 안전하게 복구한다.
        /// </summary>
        public static void RestorePriorityIfPreloading()
        {
            if (!IsLoading && hasSavedPreloadPriority)
            {
                RestorePreloadPriorityOnly();
            }
        }

        /// <summary>
        /// 새 비동기 로딩을 시작하고 진행률 UI를 표시한다.
        /// </summary>
        public static bool LoadSceneAsync(
            string sceneName,
            string title,
            string subtitle,
            bool startBlack = false,
            Action<bool> onCompleted = null)
        {
            return BeginInternal(sceneName, title, subtitle, startBlack, allowReusePreload: false, onCompleted);
        }

        /// <summary>
        /// PreloadScene으로 미리 로딩해 둔 AsyncOperation이 있으면 이어서 즉시 활성화하고,
        /// 없으면 새로 비동기 로딩을 수행한다.
        /// </summary>
        public static bool ActivatePreloadedOrLoad(
            string sceneName,
            string title,
            string subtitle,
            bool startBlack = true,
            Action<bool> onCompleted = null)
        {
            return BeginInternal(sceneName, title, subtitle, startBlack, allowReusePreload: true, onCompleted);
        }

        private static bool BeginInternal(
            string sceneName,
            string title,
            string subtitle,
            bool startBlack,
            bool allowReusePreload,
            Action<bool> onCompleted)
        {
            if (IsLoading || activeRunner != null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
            {
                onCompleted?.Invoke(false);
                return false;
            }

            AsyncOperation existingOp = null;
            ThreadPriority restorePriority = Application.backgroundLoadingPriority;

            if (preloadedOperation != null && !preloadedOperation.isDone)
            {
                if (allowReusePreload && string.Equals(preloadedSceneName, sceneName, StringComparison.OrdinalIgnoreCase))
                {
                    existingOp = preloadedOperation;
                    if (hasSavedPreloadPriority)
                    {
                        restorePriority = savedPreloadPriority;
                    }
                    preloadedOperation = null;
                    preloadedSceneName = null;
                    hasSavedPreloadPriority = false;
                }
                else
                {
                    // 다른 씬의 미활성 프리로드가 걸려 있으면 중복 LoadSceneAsync가 대기 상태에 빠질 수 있으므로 차단
                    return false;
                }
            }

            IsLoading = true;
            var go = new GameObject("Ch4_AsyncSceneLoader");
            DontDestroyOnLoad(go);

            activeRunner = go.AddComponent<Ch4AsyncSceneLoader>();
            activeRunner.StartCoroutine(activeRunner.RunLoadRoutine(
                sceneName,
                title,
                subtitle,
                startBlack,
                existingOp,
                restorePriority,
                onCompleted));
            return true;
        }

        private static void RestorePreloadPriorityOnly()
        {
            if (hasSavedPreloadPriority)
            {
                Application.backgroundLoadingPriority = savedPreloadPriority;
                hasSavedPreloadPriority = false;
            }
        }

        // UI 요소 및 절차적 리소스 (OnDestroy에서 정리, 공용 폰트는 절대 파괴하지 않음)
        private readonly List<UnityEngine.Object> ownedUiAssets = new List<UnityEngine.Object>();
        private Sprite flatBarSprite;
        private CanvasGroup overlayGroup;
        private CanvasGroup cardGroup;
        private Text titleText;
        private Text percentText;
        private Text subtitleText;
        private Text phaseText;
        private Image progressFill;

        private void OnDestroy()
        {
            for (int i = 0; i < ownedUiAssets.Count; i++)
            {
                if (ownedUiAssets[i] != null)
                {
                    Destroy(ownedUiAssets[i]);
                }
            }
            ownedUiAssets.Clear();

            if (activeRunner == this)
            {
                activeRunner = null;
                IsLoading = false;
            }
        }

        private IEnumerator RunLoadRoutine(
            string sceneName,
            string title,
            string subtitle,
            bool startBlack,
            AsyncOperation existingOp,
            ThreadPriority restorePriority,
            Action<bool> onCompleted)
        {
            bool succeeded = false;
            try
            {
                BuildLoadingOverlay(title, subtitle, startBlack);

                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;

                if (!startBlack)
                {
                    yield return StartCoroutine(FadeCanvasGroup(overlayGroup, 0f, 1f, 0.22f));
                }
                else
                {
                    overlayGroup.alpha = 1f;
                    yield return StartCoroutine(FadeCanvasGroup(cardGroup, 0f, 1f, 0.14f));
                }

                // 메인 로딩 구간: 백그라운드 로딩 우선순위를 High로 승격해 프레임당 로딩 예산 극대화
                Application.backgroundLoadingPriority = ThreadPriority.High;

                AsyncOperation op = existingOp;
                if (op == null)
                {
                    op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
                    if (op == null)
                    {
                        yield break;
                    }
                    op.allowSceneActivation = false;
                }

                float visualProgress = Mathf.Clamp01(op.progress / 0.9f) * 0.92f;
                UpdateProgressVisual(visualProgress, subtitle, "리소스 불러오는 중");
                yield return null;

                while (op.progress < 0.9f)
                {
                    float target = Mathf.Clamp01(op.progress / 0.9f) * 0.92f;
                    visualProgress = Mathf.MoveTowards(visualProgress, target, Time.unscaledDeltaTime * 2.4f);
                    UpdateProgressVisual(visualProgress, subtitle, "리소스 불러오는 중");
                    yield return null;
                }

                // 씬 활성화(오브젝트 깨우기·물리 등록) 직전에 95% 상태를 화면에 먼저 한 프레임 그려 멈춤 체감 완화
                UpdateProgressVisual(0.95f, subtitle, "씬 구성 및 활성화 중");
                yield return null;

                op.allowSceneActivation = true;
                while (!op.isDone)
                {
                    UpdateProgressVisual(0.97f, subtitle, "씬 구성 및 활성화 중");
                    yield return null;
                }

                succeeded = true;
                UpdateProgressVisual(1f, subtitle, "준비 완료");

                // 새 씬의 Director.Start()가 자체 검은 페이드 막을 세팅할 수 있도록 1프레임 대기
                yield return null;
            }
            finally
            {
                Application.backgroundLoadingPriority = restorePriority;
                try
                {
                    onCompleted?.Invoke(succeeded);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }

            // 새 씬의 자체 검은 막(또는 화면) 위로 로딩 카드와 오버레이를 부드럽게 걷어낸다.
            if (cardGroup != null)
            {
                yield return StartCoroutine(FadeCanvasGroup(cardGroup, cardGroup.alpha, 0f, 0.16f));
            }
            if (overlayGroup != null)
            {
                yield return StartCoroutine(FadeCanvasGroup(overlayGroup, overlayGroup.alpha, 0f, 0.22f));
            }

            IsLoading = false;
            if (activeRunner == this) activeRunner = null;
            Destroy(gameObject);
        }

        private void UpdateProgressVisual(float ratio, string baseSubtitle, string phaseLabel)
        {
            float clamped = Mathf.Clamp01(ratio);
            if (progressFill != null)
            {
                progressFill.fillAmount = clamped;
            }
            if (percentText != null)
            {
                percentText.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
            }
            if (subtitleText != null)
            {
                int dotCount = ((int)(Time.unscaledTime * 2.8f) % 3) + 1;
                string dots = dotCount == 1 ? "." : (dotCount == 2 ? ".." : "...");
                string clean = string.IsNullOrEmpty(baseSubtitle) ? "씬을 불러오는 중입니다" : baseSubtitle.TrimEnd('.');
                subtitleText.text = clamped >= 0.999f ? clean : clean + dots;
            }
            if (phaseText != null)
            {
                phaseText.text = phaseLabel;
            }
        }

        private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
        {
            if (group == null) yield break;
            if (duration <= 0.001f)
            {
                group.alpha = to;
                yield break;
            }

            float elapsed = 0f;
            group.alpha = from;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            group.alpha = to;
        }

        private void BuildLoadingOverlay(string title, string subtitle, bool startBlack)
        {
            flatBarSprite = CreateFlatWhiteSprite();
            Font font = Ch4SharedAssets.UIFont;
            Font bodyFont = Ch4SharedAssets.SubtitleFont;

            var canvasGo = new GameObject("LoadingCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 28000;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            overlayGroup = canvasGo.AddComponent<CanvasGroup>();
            overlayGroup.alpha = startBlack ? 1f : 0f;
            overlayGroup.blocksRaycasts = true;
            overlayGroup.interactable = false;

            // 전체 화면 검은 배경 (컷신/디렉터의 검은 페이드 막과 이음매 없이 연결)
            var bgRt = MakeRect(canvasGo.transform, "Backdrop", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bgRt.gameObject.AddComponent<Image>();
            bgImg.color = Color.black;
            bgImg.raycastTarget = true;

            // 하단 중앙 JJinCity 스타일 둥근 로딩 카드
            var cardRt = MakeRect(canvasGo.transform, "LoadingCard", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            cardRt.anchoredPosition = new Vector2(0f, 54f);
            cardRt.sizeDelta = new Vector2(600f, 124f);
            var cardShape = cardRt.gameObject.AddComponent<HudShape>();
            cardShape.Kind = -1;
            cardShape.color = CardBg;
            cardShape.raycastTarget = false;

            cardGroup = cardRt.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = startBlack ? 0f : 1f;

            // 상단 좌측 제목 + 우측 퍼센트
            titleText = MakeText(cardRt, "Title", new Vector2(24f, -14f), new Vector2(440f, 34f), font, 24, Orange, TextAnchor.MiddleLeft);
            titleText.text = string.IsNullOrWhiteSpace(title) ? "LOADING" : title;

            percentText = MakeText(cardRt, "Percent", new Vector2(464f, -14f), new Vector2(112f, 34f), font, 24, Cream, TextAnchor.MiddleRight);
            percentText.text = "0%";

            // 중앙 슬림 진행 바 (flatBarSprite 필수 할당 -> Image.Type.Filled 정상 동작)
            var trackRt = MakeRect(cardRt, "ProgressTrack", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            trackRt.anchoredPosition = new Vector2(24f, -58f);
            trackRt.sizeDelta = new Vector2(552f, 11f);
            var trackImg = trackRt.gameObject.AddComponent<Image>();
            trackImg.color = TrackBg;
            trackImg.raycastTarget = false;

            var fillRt = MakeRect(trackRt, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            progressFill = fillRt.gameObject.AddComponent<Image>();
            progressFill.sprite = flatBarSprite;
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillAmount = 0f;
            progressFill.color = Orange;
            progressFill.raycastTarget = false;

            // 하단 좌측 설명 + 우측 현재 단계
            subtitleText = MakeText(cardRt, "Subtitle", new Vector2(24f, -80f), new Vector2(390f, 28f), bodyFont, 17, Cream, TextAnchor.MiddleLeft);
            subtitleText.text = string.IsNullOrWhiteSpace(subtitle) ? "씬을 불러오는 중입니다..." : subtitle;

            phaseText = MakeText(cardRt, "Phase", new Vector2(414f, -80f), new Vector2(162f, 28f), bodyFont, 16, MutedCream, TextAnchor.MiddleRight);
            phaseText.text = "리소스 불러오는 중";
        }

        private Sprite CreateFlatWhiteSprite()
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, 255);
            }
            tex.SetPixels32(pixels);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            ownedUiAssets.Add(tex);

            Sprite sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            ownedUiAssets.Add(sp);
            return sp;
        }

        private static RectTransform MakeRect(Transform parent, string name, Vector2 min, Vector2 max, Vector2 pivot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            return rt;
        }

        private static Text MakeText(Transform parent, string name, Vector2 pos, Vector2 size, Font font, int fontSize, Color color, TextAnchor align)
        {
            var rt = MakeRect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Normal;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }
    }
}

