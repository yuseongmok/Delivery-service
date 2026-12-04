using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전용 컷신·자막·페이드·레터박스 시퀀서.
    /// - 페이드 인/아웃, 상/하단 검은 레터박스 바, 장소 표제(예: '같은 시각, 회담장 안'),
    ///   우측 하단 'F [다음 대사] / Space [건너뛰기]' 안내와 실제 F/Space 입력을 모두 지원한다.
    /// - 대사 종료 시 레터박스와 자막·안내를 함께 숨긴다.
    /// - Space 건너뛰기 시에도 남은 연출 비트 콜백을 누락 없이 반영해 스토리 상태를 보존한다.
    /// </summary>
    public sealed class Ch4CutscenePlayer : MonoBehaviour
    {
        [Header("연출 카메라 (비우면 자동 생성)")]
        public Camera cutsceneCamera;

        [Header("타이밍 설정")]
        [Min(0.1f)] public float defaultFadeSeconds = 0.75f;
        [Min(0.05f)] public float inputDebounceSeconds = 0.2f;
        [Range(0.06f, 0.18f)] public float topLetterboxRatio = 0.105f;
        [Range(0.08f, 0.22f)] public float bottomLetterboxRatio = 0.145f;

        public bool IsPlaying { get; private set; }
        public bool LetterboxActive { get; private set; }
        public bool WasSkipped { get; private set; }

        private Canvas overlayCanvas;
        private Image fadeImage;
        private RectTransform topBar;
        private RectTransform bottomBar;
        private GameObject locationBadgeRoot;
        private Text locationHeaderText;
        private GameObject subtitleRoot;
        private Text speakerText;
        private Text bodyText;
        private GameObject controlsHintRoot;
        private Text controlsHintText;

        private Camera suspendedPlayerCamera;
        private AudioListener suspendedPlayerListener;
        private AudioListener cutsceneListener;
        private float letterboxBlend;
        private float cameraShakeIntensity;
        private float cameraShakeTimer;
        private Vector3 cameraAnchorPos;
        private Quaternion cameraAnchorRot;
        private bool cameraActive;

        private void Awake()
        {
            BuildOverlayUI();
            EnsureCutsceneCamera();
        }

        private void EnsureCutsceneCamera()
        {
            if (cutsceneCamera == null)
            {
                var go = new GameObject("Ch4_CutsceneCamera");
                go.transform.SetParent(transform, false);
                cutsceneCamera = go.AddComponent<Camera>();
                cutsceneCamera.fieldOfView = 52f;
                cutsceneCamera.nearClipPlane = 0.1f;
                cutsceneCamera.farClipPlane = 1000f;
            }

            cutsceneListener = cutsceneCamera.GetComponent<AudioListener>();
            if (cutsceneListener == null) cutsceneListener = cutsceneCamera.gameObject.AddComponent<AudioListener>();
            cutsceneCamera.enabled = false;
            cutsceneListener.enabled = false;
        }

        private void BuildOverlayUI()
        {
            var canvasGo = new GameObject("Ch4_CutsceneCanvas");
            canvasGo.transform.SetParent(transform, false);
            overlayCanvas = canvasGo.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 5200;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Font font = Ch4SharedAssets.UIFont;

            // 상단 검은 레터박스 바
            topBar = CreateRect(canvasGo.transform, "TopLetterbox", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            topBar.sizeDelta = new Vector2(0f, 0f);
            var topImg = topBar.gameObject.AddComponent<Image>();
            topImg.color = Color.black;
            topImg.raycastTarget = false;

            // 하단 검은 레터박스 바
            bottomBar = CreateRect(canvasGo.transform, "BottomLetterbox", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            bottomBar.sizeDelta = new Vector2(0f, 0f);
            var botImg = bottomBar.gameObject.AddComponent<Image>();
            botImg.color = Color.black;
            botImg.raycastTarget = false;

            // 장소 표제 (좌측 상단 레터박스 아래: '같은 시각, 회담장 안' 등)
            var locRect = CreateRect(canvasGo.transform, "LocationBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            locRect.anchoredPosition = new Vector2(54f, -138f);
            locRect.sizeDelta = new Vector2(560f, 54f);
            var locBg = locRect.gameObject.AddComponent<Image>();
            locBg.color = new Color(0.05f, 0.06f, 0.09f, 0.78f);
            locBg.raycastTarget = false;

            var locAccent = CreateRect(locRect, "Accent", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));
            locAccent.sizeDelta = new Vector2(6f, 0f);
            var accentImg = locAccent.gameObject.AddComponent<Image>();
            accentImg.color = new Color(0.95f, 0.42f, 0.16f, 1f);
            accentImg.raycastTarget = false;

            var locTextRect = CreateRect(locRect, "HeaderText", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            locTextRect.offsetMin = new Vector2(22f, 4f);
            locTextRect.offsetMax = new Vector2(-16f, -4f);
            locationHeaderText = locTextRect.gameObject.AddComponent<Text>();
            locationHeaderText.font = font;
            locationHeaderText.fontSize = 27;
            locationHeaderText.alignment = TextAnchor.MiddleLeft;
            locationHeaderText.color = new Color(1f, 0.94f, 0.84f);
            locationHeaderText.raycastTarget = false;
            locationBadgeRoot = locRect.gameObject;
            locationBadgeRoot.SetActive(false);

            // 하단 자막 영역
            var subRect = CreateRect(canvasGo.transform, "SubtitleArea", new Vector2(0.12f, 0f), new Vector2(0.88f, 0f), new Vector2(0.5f, 0f));
            subRect.anchoredPosition = new Vector2(0f, 18f);
            subRect.sizeDelta = new Vector2(0f, 134f);
            subtitleRoot = subRect.gameObject;

            var spkRect = CreateRect(subRect, "Speaker", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            spkRect.anchoredPosition = new Vector2(0f, -2f);
            spkRect.sizeDelta = new Vector2(0f, 36f);
            speakerText = spkRect.gameObject.AddComponent<Text>();
            speakerText.font = font;
            speakerText.fontSize = 26;
            speakerText.alignment = TextAnchor.MiddleCenter;
            speakerText.color = new Color(1f, 0.72f, 0.28f);
            speakerText.raycastTarget = false;
            AddShadow(spkRect.gameObject);

            var bodyRect = CreateRect(subRect, "Body", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            bodyRect.offsetMin = new Vector2(20f, 8f);
            bodyRect.offsetMax = new Vector2(-20f, -38f);
            bodyText = bodyRect.gameObject.AddComponent<Text>();
            bodyText.font = font;
            bodyText.fontSize = 31;
            bodyText.alignment = TextAnchor.UpperCenter;
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyText.color = Color.white;
            bodyText.raycastTarget = false;
            AddShadow(bodyRect.gameObject);

            subtitleRoot.SetActive(false);

            // 우측 하단 조작 안내: F [다음 대사] / Space [건너뛰기]
            var hintRect = CreateRect(canvasGo.transform, "ControlsHint", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f));
            hintRect.anchoredPosition = new Vector2(-36f, 16f);
            hintRect.sizeDelta = new Vector2(460f, 36f);
            controlsHintText = hintRect.gameObject.AddComponent<Text>();
            controlsHintText.font = font;
            controlsHintText.fontSize = 21;
            controlsHintText.alignment = TextAnchor.MiddleRight;
            controlsHintText.color = new Color(0.88f, 0.88f, 0.88f, 0.92f);
            controlsHintText.text = "F [다음 대사] / Space [건너뛰기]";
            controlsHintText.raycastTarget = false;
            AddShadow(hintRect.gameObject);
            controlsHintRoot = hintRect.gameObject;
            controlsHintRoot.SetActive(false);

            // 전체 화면 페이드 (가장 위 레이어)
            var fadeRect = CreateRect(canvasGo.transform, "BlackFade", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            fadeRect.offsetMin = Vector2.zero;
            fadeRect.offsetMax = Vector2.zero;
            fadeImage = fadeRect.gameObject.AddComponent<Image>();
            fadeImage.color = new Color(0f, 0f, 0f, 0f);
            fadeImage.raycastTarget = false;
        }

        private static RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        private static void AddShadow(GameObject go)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        public void SetLetterbox(bool active, bool immediate = false)
        {
            LetterboxActive = active;
            if (immediate)
            {
                letterboxBlend = active ? 1f : 0f;
                ApplyLetterboxHeights();
            }
        }

        public void SetBlackImmediate(float alpha)
        {
            if (fadeImage != null)
            {
                fadeImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
            }
        }

        public IEnumerator FadeOut(float seconds = -1f)
        {
            float dur = seconds > 0f ? seconds : defaultFadeSeconds;
            float startAlpha = fadeImage != null ? fadeImage.color.a : 0f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float a = Mathf.Lerp(startAlpha, 1f, Mathf.SmoothStep(0f, 1f, elapsed / dur));
                SetBlackImmediate(a);
                yield return null;
            }
            SetBlackImmediate(1f);
        }

        public IEnumerator FadeIn(float seconds = -1f)
        {
            float dur = seconds > 0f ? seconds : defaultFadeSeconds;
            float startAlpha = fadeImage != null ? fadeImage.color.a : 1f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float a = Mathf.Lerp(startAlpha, 0f, Mathf.SmoothStep(0f, 1f, elapsed / dur));
                SetBlackImmediate(a);
                yield return null;
            }
            SetBlackImmediate(0f);
        }

        public void ActivateCutsceneCamera(Camera playerCamera, Vector3 position, Quaternion rotation, float fov = 52f)
        {
            EnsureCutsceneCamera();
            if (playerCamera != null && playerCamera != cutsceneCamera)
            {
                suspendedPlayerCamera = playerCamera;
                suspendedPlayerCamera.enabled = false;
                suspendedPlayerListener = playerCamera.GetComponent<AudioListener>();
                if (suspendedPlayerListener != null) suspendedPlayerListener.enabled = false;
            }

            cameraAnchorPos = position;
            cameraAnchorRot = rotation;
            cutsceneCamera.fieldOfView = fov;
            cutsceneCamera.transform.SetPositionAndRotation(position, rotation);
            cutsceneCamera.enabled = true;
            if (cutsceneListener != null) cutsceneListener.enabled = true;
            cameraActive = true;
        }

        public void MoveCutsceneCamera(Vector3 position, Quaternion rotation, float fov = 52f)
        {
            cameraAnchorPos = position;
            cameraAnchorRot = rotation;
            if (cutsceneCamera != null)
            {
                cutsceneCamera.fieldOfView = fov;
                cutsceneCamera.transform.SetPositionAndRotation(position, rotation);
            }
        }

        public void LookCutsceneCameraAt(Vector3 worldTarget)
        {
            if (cutsceneCamera == null) return;
            Vector3 dir = worldTarget - cameraAnchorPos;
            if (dir.sqrMagnitude > 0.001f)
            {
                cameraAnchorRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                cutsceneCamera.transform.rotation = cameraAnchorRot;
            }
        }

        public void ShakeCutsceneCamera(float intensity, float duration)
        {
            cameraShakeIntensity = Mathf.Max(cameraShakeIntensity, intensity);
            cameraShakeTimer = Mathf.Max(cameraShakeTimer, duration);
        }

        public void RestorePlayerCamera()
        {
            cameraActive = false;
            if (cutsceneCamera != null) cutsceneCamera.enabled = false;
            if (cutsceneListener != null) cutsceneListener.enabled = false;

            if (suspendedPlayerCamera != null)
            {
                suspendedPlayerCamera.enabled = true;
                if (suspendedPlayerListener != null) suspendedPlayerListener.enabled = true;
                suspendedPlayerCamera = null;
                suspendedPlayerListener = null;
            }
        }

        /// <summary>
        /// 레터박스 + 자막 + F/Space 안내를 표시하며 대사 배열을 순차 재생한다.
        /// onBeat(beatTag, isSkipping) 콜백을 통해 중간 연출(신호, 선제 발포, 두목 사살 등)을 실행한다.
        /// </summary>
        public IEnumerator PlayDialogueSequence(
            Ch4DialogueLine[] lines,
            Action<string, bool> onBeat = null,
            bool keepLetterboxAfter = false,
            bool lockAsCutscene = true)
        {
            if (lines == null || lines.Length == 0) yield break;

            if (lockAsCutscene) IsPlaying = true;
            WasSkipped = false;
            SetLetterbox(true);
            subtitleRoot.SetActive(true);
            controlsHintRoot.SetActive(true);

            string activeHeader = "";

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];

                if (!string.IsNullOrEmpty(line.locationHeader))
                {
                    activeHeader = line.locationHeader;
                }
                UpdateLocationHeader(activeHeader);
                DisplayLine(line);

                if (!string.IsNullOrEmpty(line.beatTag))
                {
                    onBeat?.Invoke(line.beatTag, false);
                }

                float shownAt = Time.unscaledTime;
                float autoSeconds = line.autoAdvanceSeconds > 0.5f
                    ? line.autoAdvanceSeconds
                    : Mathf.Clamp(2.8f + (line.text != null ? line.text.Length * 0.065f : 0f), 3.4f, 8.5f);
                float elapsed = 0f;

                // 이전 프레임 키 입력 소비 방지
                yield return null;

                while (true)
                {
                    if (Time.timeScale <= 0f)
                    {
                        yield return null;
                        continue;
                    }

                    elapsed += Time.unscaledDeltaTime;
                    bool canInput = Time.unscaledTime - shownAt >= inputDebounceSeconds;

                    if (canInput && Ch4Input.KeyPressed(Key.Space, KeyCode.Space))
                    {
                        WasSkipped = true;
                        // 건너뛰어도 남은 스토리 비트(총격, 두목 사망, 박진웅 퇴장 등)는 즉시 완료 상태 반영
                        for (int rem = i + 1; rem < lines.Length; rem++)
                        {
                            if (!string.IsNullOrEmpty(lines[rem].beatTag))
                            {
                                onBeat?.Invoke(lines[rem].beatTag, true);
                            }
                        }
                        break;
                    }

                    if (canInput && Ch4Input.KeyPressed(Key.F, KeyCode.F))
                    {
                        break;
                    }

                    if (elapsed >= autoSeconds)
                    {
                        break;
                    }

                    yield return null;
                }

                if (WasSkipped) break;
            }

            // 자막 및 안내 숨김 (레터박스는 keepLetterboxAfter가 false면 함께 숨김)
            subtitleRoot.SetActive(false);
            controlsHintRoot.SetActive(false);
            locationBadgeRoot.SetActive(false);
            if (!keepLetterboxAfter)
            {
                SetLetterbox(false);
                if (lockAsCutscene) IsPlaying = false;
            }

            // Space/F를 누른 상태가 그대로 플레이 점프/상호작용으로 번지지 않게 잠깐 대기
            float releaseTimeout = 0.35f;
            while (releaseTimeout > 0f && (Ch4Input.KeyHeld(Key.Space, KeyCode.Space) || Ch4Input.KeyHeld(Key.F, KeyCode.F)))
            {
                releaseTimeout -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        public void EndCutsceneOverlay()
        {
            subtitleRoot.SetActive(false);
            controlsHintRoot.SetActive(false);
            locationBadgeRoot.SetActive(false);
            SetLetterbox(false);
            IsPlaying = false;
        }

        private void UpdateLocationHeader(string header)
        {
            bool show = !string.IsNullOrWhiteSpace(header);
            locationBadgeRoot.SetActive(show);
            if (show) locationHeaderText.text = header;
        }

        private void DisplayLine(Ch4DialogueLine line)
        {
            string speaker = line.speaker ?? "";
            speakerText.text = speaker;

            if (speaker.Contains("무전") || speaker.Contains("실장") || speaker.Contains("조종사"))
            {
                speakerText.color = new Color(0.45f, 0.88f, 1f);
            }
            else if (speaker.Contains("박진웅"))
            {
                speakerText.color = new Color(1f, 0.36f, 0.32f);
            }
            else if (speaker.Contains("야마자키") || speaker.Contains("두목") || speaker.Contains("경비"))
            {
                speakerText.color = new Color(1f, 0.72f, 0.28f);
            }
            else if (speaker.Contains("상황"))
            {
                speakerText.color = new Color(0.76f, 0.82f, 0.90f);
            }
            else
            {
                speakerText.color = new Color(0.95f, 0.95f, 0.95f);
            }

            bodyText.text = line.text ?? "";
            bodyText.color = speaker.Contains("상황") ? new Color(0.86f, 0.89f, 0.94f) : Color.white;
        }

        private void Update()
        {
            float target = LetterboxActive ? 1f : 0f;
            if (!Mathf.Approximately(letterboxBlend, target))
            {
                letterboxBlend = Mathf.MoveTowards(letterboxBlend, target, Time.unscaledDeltaTime * 4.5f);
                ApplyLetterboxHeights();
            }

            if (cameraActive && cutsceneCamera != null)
            {
                if (cameraShakeTimer > 0f)
                {
                    cameraShakeTimer -= Time.unscaledDeltaTime;
                    float amt = cameraShakeIntensity * Mathf.Clamp01(cameraShakeTimer * 2.5f);
                    Vector3 shakeOffset = new Vector3(
                        Mathf.Sin(Time.unscaledTime * 68f) * amt * 0.12f,
                        Mathf.Cos(Time.unscaledTime * 79f) * amt * 0.12f,
                        0f);
                    cutsceneCamera.transform.SetPositionAndRotation(cameraAnchorPos + shakeOffset, cameraAnchorRot);
                }
                else
                {
                    cameraShakeIntensity = 0f;
                    cutsceneCamera.transform.SetPositionAndRotation(cameraAnchorPos, cameraAnchorRot);
                }
            }
        }

        private void ApplyLetterboxHeights()
        {
            if (topBar == null || bottomBar == null) return;
            float smooth = Mathf.SmoothStep(0f, 1f, letterboxBlend);
            topBar.sizeDelta = new Vector2(0f, 1080f * topLetterboxRatio * smooth);
            bottomBar.sizeDelta = new Vector2(0f, 1080f * bottomLetterboxRatio * smooth);
        }
    }
}

