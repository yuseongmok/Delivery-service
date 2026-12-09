using System;
using System.Collections;
using DeliveryService.Mok;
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

        [Header("캐릭터 대사 전자음 (보이스 대체 두두두두)")]
        [Tooltip("켜면 모든 연출 대사 출력 시 캐릭터별 음높이의 전자음(두두두두)을 타자기 효과와 함께 재생한다.")]
        public bool enableElectronicVoiceBlip = true;
        [Range(0f, 1f)] public float voiceBlipVolume = 0.62f;
        [Tooltip("초당 자막 타이핑 글자 수")]
        [Min(8f)] public float typewriterCharsPerSecond = 26f;
        [Tooltip("전자음 재생 간격(초). 0.065~0.075가 리듬감 있는 '두두두두두두' 느낌에 적합하다.")]
        [Range(0.04f, 0.14f)] public float voiceBlipInterval = 0.068f;
        [Tooltip("끄면 '상황' 내레이션은 조용히 출력되고 실제 캐릭터 대사에서만 전자음이 나온다.")]
        public bool playBlipForNarration = false;
        [Tooltip("캐릭터 전자음 전체 음높이 배율 (낮을수록 더 묵직한 저음)")]
        [Range(0.55f, 1.35f)] public float voicePitchMultiplier = 1.0f;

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
        private AudioSource voiceBlipAudio;

        private void Awake()
        {
            BuildOverlayUI();
            EnsureCutsceneCamera();
            EnsureVoiceBlipAudio();
        }

        private void EnsureVoiceBlipAudio()
        {
            if (voiceBlipAudio != null) return;
            voiceBlipAudio = gameObject.AddComponent<AudioSource>();
            voiceBlipAudio.playOnAwake = false;
            voiceBlipAudio.loop = false;
            voiceBlipAudio.spatialBlend = 0f;
            voiceBlipAudio.priority = 64;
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
            // GameSettingsPanel(400)과 SaveDialog(32000) 아래에 위치해 ESC 설정창과 Alt+F4 저장 팝업을 가리지 않는다.
            overlayCanvas.sortingOrder = 220;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Font titleFont = Ch4SharedAssets.UIFont;
            Font subtitleFont = Ch4SharedAssets.SubtitleFont;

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

            // 장소 표제 (좌측 상단 레터박스 아래: JJinCity UI 스타일 둥근 카드)
            var locRect = CreateRect(canvasGo.transform, "LocationBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            locRect.anchoredPosition = new Vector2(36f, -134f);
            locRect.sizeDelta = new Vector2(520f, 54f);
            var locBg = locRect.gameObject.AddComponent<HudShape>();
            locBg.Kind = -1;
            locBg.color = new Color(0.055f, 0.10f, 0.15f, 0.86f);
            locBg.raycastTarget = false;

            var locAccent = CreateRect(locRect, "Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            locAccent.anchoredPosition = new Vector2(10f, 0f);
            locAccent.sizeDelta = new Vector2(4f, 30f);
            var accentImg = locAccent.gameObject.AddComponent<Image>();
            accentImg.color = new Color(0.95f, 0.57f, 0.25f, 1f);
            accentImg.raycastTarget = false;

            var locTextRect = CreateRect(locRect, "HeaderText", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            locTextRect.offsetMin = new Vector2(24f, 4f);
            locTextRect.offsetMax = new Vector2(-16f, -4f);
            locationHeaderText = locTextRect.gameObject.AddComponent<Text>();
            locationHeaderText.font = titleFont;
            locationHeaderText.fontStyle = FontStyle.Normal;
            locationHeaderText.fontSize = 25;
            locationHeaderText.alignment = TextAnchor.MiddleLeft;
            locationHeaderText.color = new Color(0.98f, 0.95f, 0.86f);
            locationHeaderText.raycastTarget = false;
            locationBadgeRoot = locRect.gameObject;
            locationBadgeRoot.SetActive(false);

            // 하단 자막 영역 (JJinCity 스토리 자막과 동일한 NanumGothic 타이포그래피)
            var subRect = CreateRect(canvasGo.transform, "SubtitleArea", new Vector2(0.10f, 0f), new Vector2(0.90f, 0f), new Vector2(0.5f, 0f));
            subRect.anchoredPosition = new Vector2(0f, 16f);
            subRect.sizeDelta = new Vector2(0f, 138f);
            subtitleRoot = subRect.gameObject;

            var spkRect = CreateRect(subRect, "Speaker", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            spkRect.anchoredPosition = new Vector2(0f, -2f);
            spkRect.sizeDelta = new Vector2(0f, 34f);
            speakerText = spkRect.gameObject.AddComponent<Text>();
            speakerText.font = subtitleFont;
            speakerText.fontStyle = FontStyle.Normal;
            speakerText.fontSize = 24;
            speakerText.lineSpacing = 1.15f;
            speakerText.alignment = TextAnchor.MiddleCenter;
            speakerText.color = new Color(0.95f, 0.57f, 0.25f);
            speakerText.raycastTarget = false;
            AddShadow(spkRect.gameObject);

            var bodyRect = CreateRect(subRect, "Body", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            bodyRect.offsetMin = new Vector2(20f, 6f);
            bodyRect.offsetMax = new Vector2(-20f, -36f);
            bodyText = bodyRect.gameObject.AddComponent<Text>();
            bodyText.font = subtitleFont;
            bodyText.fontStyle = FontStyle.Normal;
            bodyText.fontSize = 32;
            bodyText.lineSpacing = 1.15f;
            bodyText.alignment = TextAnchor.UpperCenter;
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyText.color = new Color(1f, 0.97f, 0.90f);
            bodyText.raycastTarget = false;
            AddShadow(bodyRect.gameObject);

            subtitleRoot.SetActive(false);

            // 우측 하단 조작 안내: F [다음 대사] / Space [건너뛰기]
            var hintRect = CreateRect(canvasGo.transform, "ControlsHint", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f));
            hintRect.anchoredPosition = new Vector2(-36f, 16f);
            hintRect.sizeDelta = new Vector2(460f, 36f);
            controlsHintText = hintRect.gameObject.AddComponent<Text>();
            controlsHintText.font = subtitleFont;
            controlsHintText.fontStyle = FontStyle.Normal;
            controlsHintText.fontSize = 20;
            controlsHintText.lineSpacing = 1.15f;
            controlsHintText.alignment = TextAnchor.MiddleRight;
            controlsHintText.color = new Color(0.92f, 0.92f, 0.88f, 0.92f);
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
            shadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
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
                DisplayLineHeaderAndStyle(line);

                if (!string.IsNullOrEmpty(line.beatTag))
                {
                    onBeat?.Invoke(line.beatTag, false);
                }

                string fullText = line.text ?? "";
                string speaker = line.speaker ?? "";
                bool isNarration = speaker.Contains("상황");
                bool useBlips = enableElectronicVoiceBlip && voiceBlipVolume > 0.01f && (!isNarration || playBlipForNarration);
                bool useRadioTone = speaker.Contains("무전") || speaker.Contains("실장") || speaker.Contains("조종사");
                float speakerBasePitch = ResolveSpeakerVoicePitch(speaker);

                int totalLen = fullText.Length;
                int revealed = 0;
                float charAccum = 0f;
                float punctPause = 0f;
                float nextBlipAt = 0f;
                bool typingFinished = totalLen == 0;
                bodyText.text = typingFinished ? fullText : "";

                float estimatedTypeDur = totalLen / Mathf.Max(8f, typewriterCharsPerSecond);
                float configuredAuto = line.autoAdvanceSeconds > 0.5f
                    ? line.autoAdvanceSeconds
                    : Mathf.Clamp(2.8f + totalLen * 0.065f, 3.4f, 8.5f);
                float autoSeconds = Mathf.Max(configuredAuto, estimatedTypeDur + 1.85f);

                float shownAt = Time.unscaledTime;
                float elapsed = 0f;

                // 이전 프레임 키 입력 소비 방지
                yield return null;

                while (true)
                {
                    if (Time.timeScale <= 0f || Ch4SharedAssets.IsBlockingOverlayOpen())
                    {
                        yield return null;
                        continue;
                    }

                    float udt = Time.unscaledDeltaTime;
                    elapsed += udt;

                    // 1) 타자기 글자 출력 + 캐릭터 전자음 ("두두두두두두")
                    if (!typingFinished)
                    {
                        if (punctPause > 0f)
                        {
                            punctPause -= udt;
                        }
                        else
                        {
                            charAccum += udt * Mathf.Max(8f, typewriterCharsPerSecond);
                            int step = Mathf.FloorToInt(charAccum);
                            if (step > 0)
                            {
                                charAccum -= step;
                                int prevRevealed = revealed;
                                revealed = Mathf.Min(totalLen, revealed + step);
                                bodyText.text = fullText.Substring(0, revealed);

                                char lastChar = fullText[revealed - 1];
                                bool speakable = !char.IsWhiteSpace(lastChar) && !IsSpeechPausePunctuation(lastChar);
                                if (useBlips && speakable && Time.unscaledTime >= nextBlipAt)
                                {
                                    PlayVoiceBlip(speakerBasePitch, useRadioTone, isNarration, lastChar);
                                    nextBlipAt = Time.unscaledTime + voiceBlipInterval;
                                }

                                // 문장부호에서 살짝 숨 고르기 (자연스러운 말하기 리듬)
                                for (int k = prevRevealed; k < revealed; k++)
                                {
                                    if (IsSpeechPausePunctuation(fullText[k]))
                                    {
                                        punctPause = 0.09f;
                                        break;
                                    }
                                }

                                if (revealed >= totalLen)
                                {
                                    typingFinished = true;
                                }
                            }
                        }
                    }

                    bool canInput = Time.unscaledTime - shownAt >= inputDebounceSeconds;

                    if (canInput && Ch4Input.KeyPressed(Key.Space, KeyCode.Space))
                    {
                        WasSkipped = true;
                        bodyText.text = fullText;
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
                        if (!typingFinished)
                        {
                            // 아직 출력 중이면 F 한 번으로 문장 전체 즉시 표시 (실수로 대사 놓침 방지)
                            typingFinished = true;
                            revealed = totalLen;
                            bodyText.text = fullText;
                            shownAt = Time.unscaledTime;
                        }
                        else
                        {
                            break;
                        }
                    }

                    if (elapsed >= autoSeconds)
                    {
                        bodyText.text = fullText;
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

        private void DisplayLineHeaderAndStyle(Ch4DialogueLine line)
        {
            string speaker = line.speaker ?? "";
            speakerText.text = speaker;

            if (speaker.Contains("무전") || speaker.Contains("실장") || speaker.Contains("조종사"))
            {
                speakerText.color = new Color(0.45f, 0.88f, 1f);
            }
            else if (speaker.Contains("박진웅") || speaker.Contains("김평오"))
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

            bodyText.color = speaker.Contains("상황") ? new Color(0.86f, 0.89f, 0.94f) : Color.white;
        }

        private void PlayVoiceBlip(float basePitch, bool radioTone, bool isNarration, char ch)
        {
            EnsureVoiceBlipAudio();
            if (voiceBlipAudio == null) return;

            AudioClip clip = radioTone ? Ch4SharedAssets.RadioVoiceBlipClip : Ch4SharedAssets.VoiceBlipClip;
            if (clip == null) return;

            // 글자 코드 기반 미세 억양 변화로 단조롭지 않은 묵직한 저음 '두두두두' 말투 구현
            float inflection = (((int)ch % 7) - 3) * 0.014f;
            float scaledPitch = (basePitch + inflection) * Mathf.Clamp(voicePitchMultiplier, 0.55f, 1.35f);
            voiceBlipAudio.pitch = Mathf.Clamp(scaledPitch, 0.45f, 1.15f);
            float vol = voiceBlipVolume * (isNarration ? 0.42f : 1f) * SuppliedAudio.Volume;
            voiceBlipAudio.PlayOneShot(clip, Mathf.Clamp01(vol));
        }

        private static float ResolveSpeakerVoicePitch(string speaker)
        {
            if (string.IsNullOrWhiteSpace(speaker)) return 0.84f;
            if (speaker.Contains("김평오") || speaker.Contains("오른팔")) return 0.66f;
            if (speaker.Contains("야마자키") || speaker.Contains("두목")) return 0.70f;
            if (speaker.Contains("박진웅")) return 0.76f;
            if (speaker.Contains("경비")) return 0.82f;
            if (speaker.Contains("플레이어")) return 0.88f;
            if (speaker.Contains("실장")) return 0.90f;
            if (speaker.Contains("조종사") || speaker.Contains("무전")) return 0.94f;

            // 사용자 지정 화자 이름도 일관된 저음 톤 배정
            int hash = Mathf.Abs(speaker.GetHashCode()) % 10;
            return 0.74f + hash * 0.020f;
        }

        private static bool IsSpeechPausePunctuation(char c)
        {
            return c == '.' || c == ',' || c == '…' || c == '?' || c == '!' || c == '~' || c == ':' || c == ';';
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

