using System;
using DeliveryService.Mok;
using DeliveryService.Mok.Saving;
using DeliveryService.Yun.Audio;
using DeliveryService.Yun.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// Ch_4 및 Helicopter 씬 전용 ESC 설정창(Woong/Scripts/UI/SettingsCanvas.prefab)·EventSystem·Alt+F4 저장 팝업 호환 브리지.
    /// 1) 씬에 EventSystem(InputSystemUIInputModule)이 없으면 즉시 생성해 Alt+F4 SaveDialog와
    ///    ESC 설정창의 모든 버튼 클릭이 정상 작동하도록 보장한다.
    /// 2) Ch_4 및 Helicopter 씬에서 ESC를 누를 때 Woong/Scripts/UI/SettingsCanvas.prefab UI가 표시되도록
    ///    자동 설치·교체하고, 구형 복제본이나 지상 잔여 UI의 ESC 차단을 우회해 항상 안정적으로 여닫히게 한다.
    /// 3) 설정창/저장 팝업이 열릴 때 Ch4·Helicopter 커서 잠금과 충돌하지 않도록 상태를 안전하게 복원한다.
    /// </summary>
    [DefaultExecutionOrder(-15000)]
    public sealed class Ch4SettingsBridge : MonoBehaviour
    {
        private const string BgmKey = "Yun.Settings.BgmVolume";
        private const string SfxKey = "Yun.Settings.SfxVolume";
        private const string SensitivityKey = "DeliveryService.MouseSensitivity";

        public static Ch4SettingsBridge Instance { get; private set; }
        public static bool IsFallbackOpen => Instance != null && Instance.fallbackOpen;
        public static bool IsAnySettingsOpen
        {
            get
            {
                if (IsFallbackOpen) return true;
                if (Instance != null && Instance.sceneSettingsPanel != null && Instance.sceneSettingsPanel.gameObject.activeInHierarchy)
                    return true;
                return false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapOnWoongScenes()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryInstallForScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryInstallForScene(scene);
        }

        public static void EnsureInstalled()
        {
            TryInstallForScene(SceneManager.GetActiveScene());
        }

        private static void TryInstallForScene(Scene scene)
        {
            if (!scene.IsValid()) return;
            string n = scene.name ?? "";
            bool isTargetScene = string.Equals(n, "Ch_4", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(n, "Helicopter", StringComparison.OrdinalIgnoreCase)
                                 || n.IndexOf("helicopter", StringComparison.OrdinalIgnoreCase) >= 0
                                 || FindFirstObjectByType<Ch4MissionDirector>() != null;
            if (!isTargetScene) return;

            Ch4SharedAssets.EnsureEventSystem();

            if (Instance != null) return;
            var existing = FindFirstObjectByType<Ch4SettingsBridge>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            var go = new GameObject("Ch4_SettingsBridge");
            Instance = go.AddComponent<Ch4SettingsBridge>();
        }

        private GameSettingsPanel sceneSettingsPanel;
        private GameAudioSettings sceneAudioSettings;
        private GameObject sceneAchievementsPage;
        private bool wasAnyOverlayOpen;
        private CursorLockMode preOverlayLockMode = CursorLockMode.Locked;
        private bool preOverlayCursorVisible;
        private float preFallbackTimeScale = 1f;
        private bool escPressedThisFrame;
        private bool panelWasActiveBeforeEsc;
        private bool achievementsWasActiveBeforeEsc;
        private bool ensuredWoongPrefab;

        // 씬에 JJinCity Yun Settings가 아직 설치되지 않았을 때 사용하는 동등 기능 폴백 패널
        private Canvas fallbackCanvas;
        private GameObject fallbackRoot;
        private Slider bgmSlider;
        private Slider sfxSlider;
        private Slider sensSlider;
        private Text bgmValueText;
        private Text sfxValueText;
        private Text sensValueText;
        private Text statusText;
        private bool fallbackOpen;
        private float nextSceneSearchTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Ch4SharedAssets.EnsureEventSystem();
            EnsureWoongSettingsCanvasInstalled();
            RefreshSceneSettingsReference();
        }

        private void OnDestroy()
        {
            if (fallbackOpen)
            {
                CloseFallbackPanel(restoreCursor: false);
            }
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Ch_4 및 Helicopter 씬에서 ESC UI로 Woong/Scripts/UI/SettingsCanvas.prefab을 보장한다.
        /// 씬에 기존 구형 복제본(Yun Settings (Shared) 또는 JJinCity ShopPC 참조가 남아 있는 옛 SettingsCanvas)만 있거나
        /// 설정 UI가 아예 없으면 Woong SettingsCanvas.prefab을 즉시 인스턴스화해 교체한다.
        /// </summary>
        private void EnsureWoongSettingsCanvasInstalled()
        {
            if (ensuredWoongPrefab) return;
            ensuredWoongPrefab = true;

            GameObject woongPrefab = Ch4SharedAssets.SettingsCanvasPrefab;
            var allPanels = FindObjectsByType<GameSettingsPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            GameSettingsPanel preferredPanel = null;
            var legacyRootsToRemove = new System.Collections.Generic.List<GameObject>();

            foreach (var p in allPanels)
            {
                if (p == null) continue;
                GameObject root = p.transform.root.gameObject;
                if (IsLegacyNonWoongSettingsInstance(p, root, woongPrefab))
                {
                    if (!legacyRootsToRemove.Contains(root)) legacyRootsToRemove.Add(root);
                }
                else if (preferredPanel == null)
                {
                    preferredPanel = p;
                }
                else
                {
                    // 중복 SettingsCanvas 방지
                    if (!legacyRootsToRemove.Contains(root) && root != preferredPanel.transform.root.gameObject)
                    {
                        legacyRootsToRemove.Add(root);
                    }
                }
            }

            if (preferredPanel == null && woongPrefab != null)
            {
                foreach (var oldRoot in legacyRootsToRemove)
                {
                    if (oldRoot != null)
                    {
                        oldRoot.SetActive(false);
                        Destroy(oldRoot);
                    }
                }
                legacyRootsToRemove.Clear();

                GameObject inst = Instantiate(woongPrefab);
                inst.name = "SettingsCanvas";
                inst.SetActive(true);

                var audio = inst.GetComponentInChildren<GameAudioSettings>(true);
                if (audio != null)
                {
                    audio.gameObject.SetActive(true);
                    audio.enabled = true;
                }

                preferredPanel = inst.GetComponentInChildren<GameSettingsPanel>(true);
                if (preferredPanel != null)
                {
                    preferredPanel.gameObject.SetActive(false);
                }

                var canvas = inst.GetComponentInChildren<Canvas>(true);
                if (canvas != null && canvas.sortingOrder < 1000)
                {
                    canvas.sortingOrder = 1000;
                }

                Debug.Log("[Ch4SettingsBridge] Woong/UI/SettingsCanvas.prefab을 현재 씬 ESC UI로 자동 적용했습니다.");
            }
            else if (preferredPanel != null)
            {
                // 정상 Woong SettingsCanvas 프리팹이 이미 씬에 있으면 중복/구형만 비활성화·정리
                foreach (var oldRoot in legacyRootsToRemove)
                {
                    if (oldRoot != null && oldRoot != preferredPanel.transform.root.gameObject)
                    {
                        oldRoot.SetActive(false);
                        Destroy(oldRoot);
                    }
                }
            }

            if (preferredPanel != null)
            {
                sceneSettingsPanel = preferredPanel;
                sceneAudioSettings = preferredPanel.transform.root.GetComponentInChildren<GameAudioSettings>(true);
                CacheAchievementsPage(preferredPanel);
            }
        }

        private static bool IsLegacyNonWoongSettingsInstance(GameSettingsPanel panel, GameObject root, GameObject woongPrefab)
        {
            if (root == null) return true;
            if (string.Equals(root.name, "Yun Settings (Shared)", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // 옛 Helicopter 복제본처럼 JJinCity의 ShopPC 참조가 남아 있으면 구형 복제본으로 간주
            var shopField = typeof(GameSettingsPanel).GetField("shopPc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (shopField != null && shopField.GetValue(panel) != null)
            {
                return true;
            }

#if UNITY_EDITOR
            if (woongPrefab != null)
            {
                var source = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(root);
                if (source != woongPrefab)
                {
                    return true;
                }
            }
#endif
            return false;
        }

        private void CacheAchievementsPage(GameSettingsPanel panel)
        {
            sceneAchievementsPage = null;
            if (panel == null) return;
            var f = typeof(GameSettingsPanel).GetField("achievementsPage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (f != null)
            {
                sceneAchievementsPage = f.GetValue(panel) as GameObject;
            }
        }

        private void RefreshSceneSettingsReference()
        {
            if (sceneSettingsPanel == null)
            {
                sceneSettingsPanel = FindFirstObjectByType<GameSettingsPanel>(FindObjectsInactive.Include);
                CacheAchievementsPage(sceneSettingsPanel);
            }
            if (sceneAudioSettings == null)
            {
                if (sceneSettingsPanel != null)
                {
                    sceneAudioSettings = sceneSettingsPanel.transform.root.GetComponentInChildren<GameAudioSettings>(true);
                }
                if (sceneAudioSettings == null)
                {
                    sceneAudioSettings = FindFirstObjectByType<GameAudioSettings>(FindObjectsInactive.Include);
                }
            }
            if (sceneSettingsPanel != null)
            {
                var canvas = sceneSettingsPanel.GetComponentInParent<Canvas>(true);
                if (canvas != null && canvas.sortingOrder < 1000)
                {
                    canvas.sortingOrder = 1000;
                }
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextSceneSearchTime)
            {
                nextSceneSearchTime = Time.unscaledTime + 1.0f;
                Ch4SharedAssets.EnsureEventSystem();
                RefreshSceneSettingsReference();
            }

            // Woong SettingsCanvas.prefab(GameSettingsPanel + GameAudioSettings)가 있으면 이를 주 ESC UI로 사용
            bool hasNativePanel = sceneSettingsPanel != null && sceneAudioSettings != null;
            if (hasNativePanel)
            {
                if (fallbackOpen) CloseFallbackPanel(restoreCursor: false);

                if (Ch4Input.KeyPressed(Key.Escape, KeyCode.Escape) && !SaveDialog.Open)
                {
                    escPressedThisFrame = true;
                    panelWasActiveBeforeEsc = sceneSettingsPanel.gameObject.activeInHierarchy;
                    achievementsWasActiveBeforeEsc = sceneAchievementsPage != null && sceneAchievementsPage.activeInHierarchy;
                }
                return;
            }

            // 프리팹을 끝내 찾지 못한 비상 상황에만 폴백 ESC 설정창 제공
            if (Ch4Input.KeyPressed(Key.Escape, KeyCode.Escape))
            {
                if (SaveDialog.Open) return;

                if (fallbackOpen)
                {
                    CloseFallbackPanel(restoreCursor: true);
                }
                else
                {
                    OpenFallbackPanel();
                }
            }
        }

        private void LateUpdate()
        {
            // GameAudioSettings.LateUpdate(-20000) 직후(-15000) 실행된다.
            // Helicopter/Ch_4 씬의 잔여 지상 버튼·DayNightCycle 등 때문에 SettingsEscapeGate가 ESC를 가로막은 경우에도
            // Woong SettingsCanvas.prefab이 확실히 열리고 닫히도록 보정한다.
            if (escPressedThisFrame)
            {
                escPressedThisFrame = false;
                bool devCheatsOpen = DeveloperCheats.Current != null && DeveloperCheats.Current.IsOpen;
                if (sceneSettingsPanel != null && !SaveDialog.Open && !devCheatsOpen)
                {
                    bool panelNowActive = sceneSettingsPanel.gameObject.activeInHierarchy;
                    bool achievementsNowActive = sceneAchievementsPage != null && sceneAchievementsPage.activeInHierarchy;
                    bool handledSubPage = achievementsWasActiveBeforeEsc && !achievementsNowActive;

                    if (!handledSubPage && panelNowActive == panelWasActiveBeforeEsc)
                    {
                        if (panelWasActiveBeforeEsc)
                        {
                            sceneSettingsPanel.Close();
                        }
                        else
                        {
                            sceneSettingsPanel.gameObject.SetActive(true);
                        }
                    }
                }
            }

            bool nowOpen = SaveDialog.Open
                           || fallbackOpen
                           || (sceneSettingsPanel != null && sceneSettingsPanel.gameObject.activeInHierarchy);

            if (nowOpen)
            {
                if (!wasAnyOverlayOpen)
                {
                    preOverlayLockMode = Cursor.lockState;
                    preOverlayCursorVisible = Cursor.visible;
                }

                // 저장 다이얼로그 또는 설정창이 떠 있을 때는 항상 EventSystem 활성화 및 마우스 클릭 보장
                Ch4SharedAssets.EnsureEventSystem();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;

                if (fallbackOpen)
                {
                    Time.timeScale = 0f;
                }
            }
            else if (wasAnyOverlayOpen)
            {
                // 오버레이가 방금 닫혔을 때: 컷신 중이 아니면 원래 커서 잠금 상태 복원
                var cutscene = FindFirstObjectByType<Ch4CutscenePlayer>();
                bool inCutscene = cutscene != null && cutscene.IsPlaying;
                if (!inCutscene && preOverlayLockMode == CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }

            wasAnyOverlayOpen = nowOpen;
        }

        private void OpenFallbackPanel()
        {
            Ch4SharedAssets.EnsureEventSystem();
            EnsureFallbackUi();

            preFallbackTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
            fallbackOpen = true;
            fallbackRoot.SetActive(true);
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            float bgm = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmKey, 1f));
            float sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
            float sens = GameSettingsPanel.MouseSensitivity;

            bgmSlider.SetValueWithoutNotify(bgm);
            sfxSlider.SetValueWithoutNotify(sfx);
            sensSlider.SetValueWithoutNotify(sens);
            UpdateFallbackSliderLabels();
            if (statusText != null) statusText.text = "설정은 JJinCity와 동일하게 저장됩니다.";
        }

        public void CloseFallbackPanel(bool restoreCursor = true)
        {
            if (!fallbackOpen) return;
            fallbackOpen = false;
            if (fallbackRoot != null) fallbackRoot.SetActive(false);
            PlayerPrefs.Save();
            Time.timeScale = preFallbackTimeScale > 0.01f ? preFallbackTimeScale : 1f;
            if (restoreCursor && preOverlayLockMode == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void EnsureFallbackUi()
        {
            if (fallbackCanvas != null) return;

            var canvasGo = new GameObject("Ch4_FallbackSettingsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            fallbackCanvas = canvasGo.GetComponent<Canvas>();
            fallbackCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            fallbackCanvas.sortingOrder = 400;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Font titleFont = Ch4SharedAssets.UIFont;
            Font bodyFont = Ch4SharedAssets.SubtitleFont;

            var backdrop = MakeRect(canvasGo.transform, "Backdrop", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            backdrop.offsetMin = Vector2.zero;
            backdrop.offsetMax = Vector2.zero;
            var bdImg = backdrop.gameObject.AddComponent<Image>();
            bdImg.color = new Color(0.02f, 0.04f, 0.07f, 0.72f);
            fallbackRoot = backdrop.gameObject;

            var card = MakeRect(backdrop, "Window", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            card.sizeDelta = new Vector2(680f, 650f);
            var cardImg = card.gameObject.AddComponent<Image>();
            cardImg.color = new Color(0.96f, 0.97f, 0.98f, 0.98f);

            var header = MakeRect(card, "Header", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            header.sizeDelta = new Vector2(0f, 84f);
            var headerImg = header.gameObject.AddComponent<Image>();
            headerImg.color = new Color(0.09f, 0.17f, 0.25f, 1f);

            MakeLabel(header, "Title", Vector2.zero, new Vector2(620f, 52f), titleFont, 32, Color.white, TextAnchor.MiddleCenter, true).text = "설정";

            // 슬라이더 3종 (BGM / SFX / 마우스 감도)
            bgmSlider = CreateSliderRow(card, "배경음 (BGM)", 130f, 0f, 1f, titleFont, bodyFont, out bgmValueText, OnBgmChanged);
            sfxSlider = CreateSliderRow(card, "효과음 (SFX)", 206f, 0f, 1f, titleFont, bodyFont, out sfxValueText, OnSfxChanged);
            sensSlider = CreateSliderRow(card, "마우스 감도", 282f, 0.25f, 3f, titleFont, bodyFont, out sensValueText, OnSensChanged);

            statusText = MakeLabel(card, "Status", new Vector2(0f, -356f), new Vector2(600f, 30f), bodyFont, 18, new Color(0.24f, 0.34f, 0.44f), TextAnchor.MiddleCenter, false);
            statusText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            statusText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            statusText.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // 저장 / 불러오기 행
            CreateActionButton(card, "지금 저장", new Vector2(-150f, -418f), new Vector2(276f, 54f), new Color(0.09f, 0.53f, 0.59f), Color.white, titleFont, OnSaveClicked);
            CreateActionButton(card, "불러오기", new Vector2(150f, -418f), new Vector2(276f, 54f), new Color(0.20f, 0.28f, 0.36f), Color.white, titleFont, OnLoadClicked);

            // 로비 / 게임 종료 행
            CreateActionButton(card, "로비로 돌아가기", new Vector2(-150f, -490f), new Vector2(276f, 54f), new Color(0.86f, 0.89f, 0.92f), new Color(0.11f, 0.16f, 0.22f), titleFont, OnLobbyClicked);
            CreateActionButton(card, "게임 종료", new Vector2(150f, -490f), new Vector2(276f, 54f), new Color(0.76f, 0.22f, 0.20f), Color.white, titleFont, OnQuitClicked);

            // 돌아가기 버튼
            CreateActionButton(card, "돌아가기 (ESC)", new Vector2(0f, -576f), new Vector2(576f, 58f), new Color(0.09f, 0.17f, 0.25f), Color.white, titleFont, () => CloseFallbackPanel(true));

            fallbackRoot.SetActive(false);
        }

        private void OnBgmChanged(float v)
        {
            v = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(BgmKey, v);
            if (AudioManager.Instance != null) AudioManager.Instance.SetCategoryVolume(SoundCategory.Bgm, v);
            UpdateFallbackSliderLabels();
        }

        private void OnSfxChanged(float v)
        {
            v = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(SfxKey, v);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetCategoryVolume(SoundCategory.Sfx, v);
                AudioManager.Instance.SetCategoryVolume(SoundCategory.Ui, v);
                AudioManager.Instance.SetCategoryVolume(SoundCategory.Ambience, v);
            }
            UpdateFallbackSliderLabels();
        }

        private void OnSensChanged(float v)
        {
            v = Mathf.Clamp(v, 0.25f, 3f);
            PlayerPrefs.SetFloat(SensitivityKey, v);
            // GameSettingsPanel의 정적 캐시도 동일하게 맞추기 위해 패널 메서드 또는 PlayerPrefs 반영
            if (sceneSettingsPanel != null) sceneSettingsPanel.SetMouseSensitivity(v);
            else
            {
                var f = typeof(GameSettingsPanel).GetField("sensitivity", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (f != null) f.SetValue(null, v);
            }
            UpdateFallbackSliderLabels();
        }

        private void UpdateFallbackSliderLabels()
        {
            if (bgmValueText != null && bgmSlider != null) bgmValueText.text = Mathf.RoundToInt(bgmSlider.value * 100f) + "%";
            if (sfxValueText != null && sfxSlider != null) sfxValueText.text = Mathf.RoundToInt(sfxSlider.value * 100f) + "%";
            if (sensValueText != null && sensSlider != null) sensValueText.text = Mathf.RoundToInt(sensSlider.value * 100f) + "%";
        }

        private void OnSaveClicked()
        {
            if (SaveSession.Instance != null)
            {
                SaveSession.Instance.SaveNow();
                if (statusText != null) statusText.text = SaveSession.Instance.Status;
            }
            else if (statusText != null)
            {
                statusText.text = "현재 씬에서는 저장 세션을 사용할 수 없습니다.";
            }
        }

        private void OnLoadClicked()
        {
            if (SaveSession.Instance == null)
            {
                if (statusText != null) statusText.text = "불러올 저장 세션이 없습니다.";
                return;
            }
            SaveDialog.Show(
                "저장한 게임을 불러올까요?",
                "저장하지 않은 현재 진행은 사라집니다.",
                "불러오기",
                "돌아가기",
                () =>
                {
                    CloseFallbackPanel(false);
                    SaveSession.Instance.Load(GameModeSession.IsChallenge);
                },
                null);
        }

        private void OnLobbyClicked()
        {
            if (Application.CanStreamedLevelBeLoaded("Lobby"))
            {
                CloseFallbackPanel(false);
                Time.timeScale = 1f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SceneManager.LoadScene("Lobby");
            }
            else if (statusText != null)
            {
                statusText.text = "Build Settings에 Lobby 씬이 등록되어 있지 않습니다.";
            }
        }

        private void OnQuitClicked()
        {
            SaveDialog.Show(
                "저장 후 종료하시겠습니까?",
                "현재 진행을 저장할까요?\n저장하지 않으면 마지막 저장 기록이 유지됩니다.",
                "예   저장 후 종료",
                "아니오   저장 안 함",
                () =>
                {
                    if (SaveSession.Instance != null) SaveSession.Instance.SaveNow();
                    QuitApp();
                },
                QuitApp);
        }

        private static void QuitApp()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private Slider CreateSliderRow(
            Transform parent, string labelText, float topOffset, float min, float max,
            Font titleFont, Font bodyFont, out Text valueText, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var row = MakeRect(parent, "Row_" + labelText, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f));
            row.anchoredPosition = new Vector2(0f, -topOffset);
            row.sizeDelta = new Vector2(580f, 48f);

            var lbl = MakeLabel(row, "Label", new Vector2(-290f, 0f), new Vector2(170f, 36f), titleFont, 22, new Color(0.12f, 0.18f, 0.24f), TextAnchor.MiddleLeft, false);
            lbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            lbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            lbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            lbl.text = labelText;

            var val = MakeLabel(row, "Val", new Vector2(290f, 0f), new Vector2(78f, 36f), bodyFont, 20, new Color(0.18f, 0.25f, 0.34f), TextAnchor.MiddleRight, false);
            val.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            val.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            val.rectTransform.pivot = new Vector2(1f, 0.5f);
            valueText = val;

            var slRt = MakeRect(row, "Slider", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            slRt.anchoredPosition = new Vector2(18f, 0f);
            slRt.sizeDelta = new Vector2(300f, 26f);

            var bg = MakeRect(slRt, "Bg", new Vector2(0f, 0.32f), new Vector2(1f, 0.68f), new Vector2(0.5f, 0.5f));
            bg.offsetMin = Vector2.zero;
            bg.offsetMax = Vector2.zero;
            bg.gameObject.AddComponent<Image>().color = new Color(0.78f, 0.82f, 0.86f);

            var fillArea = MakeRect(slRt, "FillArea", new Vector2(0f, 0.32f), new Vector2(1f, 0.68f), new Vector2(0.5f, 0.5f));
            fillArea.offsetMin = Vector2.zero;
            fillArea.offsetMax = Vector2.zero;
            var fill = MakeRect(fillArea, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f));
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            fill.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.53f, 0.59f);

            var handleArea = MakeRect(slRt, "HandleArea", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            handleArea.offsetMin = Vector2.zero;
            handleArea.offsetMax = Vector2.zero;
            var handle = MakeRect(handleArea, "Handle", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f));
            handle.sizeDelta = new Vector2(22f, 22f);
            var hImg = handle.gameObject.AddComponent<Image>();
            hImg.color = new Color(0.09f, 0.17f, 0.25f);

            var slider = slRt.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = hImg;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        private void CreateActionButton(
            Transform parent, string text, Vector2 pos, Vector2 size,
            Color bgColor, Color textColor, Font font, UnityEngine.Events.UnityAction onClick)
        {
            var rt = MakeRect(parent, "Btn_" + text, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bgColor;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var lbl = MakeLabel(rt, "Text", Vector2.zero, size, font, 22, textColor, TextAnchor.MiddleCenter, true);
            lbl.text = text;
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

        private static Text MakeLabel(Transform parent, string name, Vector2 pos, Vector2 size, Font font, int fontSize, Color color, TextAnchor align, bool centered)
        {
            var rt = MakeRect(parent, name, centered ? new Vector2(0.5f, 0.5f) : Vector2.zero, centered ? new Vector2(0.5f, 0.5f) : Vector2.zero, new Vector2(0.5f, 0.5f));
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontStyle = FontStyle.Normal;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }
    }
}

