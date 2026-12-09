using System;
using DeliveryService.Mok;
using DeliveryService.Mok.Saving;
using DeliveryService.Yun.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace DeliveryService.Woong.Ch4
{
    public enum Ch4MissionPhase
    {
        ApproachEntrance,
        Cutscene1_Hall,
        GuardStandoff,
        SlowMoAmbush,
        PostAmbushMonologue,
        CombatPart1,
        Cutscene2_Confrontation,
        CombatPart2,
        PostPart2Radio,
        Cutscene3_ParkHeliEscape,
        CombatPart3_LandingZone,
        AllyHeliArrival,
        Cutscene4_BoardingAndFlyaway,
        Complete
    }

    public enum Ch4CombatPart
    {
        EntranceGuard,
        Part1,
        Part2,
        Part3
    }

    public enum Ch4EnemyWeaponType
    {
        BaseballBat,
        Pistol,
        Rifle,
        Shotgun,
        Sniper
    }

    public enum Ch4EnemyBehaviorMode
    {
        Auto,
        MeleeRush,
        UseCover,
        StandAndShoot,
        HighGroundSniper
    }

    public enum Ch4WeaponChoiceOverride
    {
        AutoFromChapter3,
        ForceGatling,
        ForcePistol
    }

    public struct Ch4DamageInfo
    {
        public int Damage;
        public Vector3 HitPoint;
        public Vector3 HitNormal;
        public Vector3 Direction;
        public bool IsHeadshot;
        public bool IsMelee;
        public GameObject Attacker;
        public WeaponKind WeaponKind;
    }

    public interface ICh4Damageable
    {
        bool IsAlive { get; }
        Transform AimTarget { get; }
        bool ReceiveCh4Damage(Ch4DamageInfo info);
    }

    [Serializable]
    public struct Ch4DialogueLine
    {
        public string speaker;
        [TextArea(2, 4)] public string text;
        public string locationHeader;
        [Min(0.5f)] public float autoAdvanceSeconds;
        public string beatTag;

        public Ch4DialogueLine(string speaker, string text, string locationHeader = "", float autoAdvanceSeconds = 0f, string beatTag = "")
        {
            this.speaker = speaker;
            this.text = text;
            this.locationHeader = locationHeader;
            this.autoAdvanceSeconds = autoAdvanceSeconds;
            this.beatTag = beatTag;
        }
    }

    /// <summary>
    /// 챕터 4 전용 물리 키/마우스 입력 유틸리티 (Input System 우선, 레거시 Input 폴백).
    /// 타인 스크립트 수정 없이 독립적으로 동작한다.
    /// </summary>
    public static class Ch4Input
    {
        public static bool KeyHeld(Key key, KeyCode fallback)
        {
            if (Keyboard.current != null)
                return Keyboard.current[key].isPressed;
            return Input.GetKey(fallback);
        }

        public static bool KeyPressed(Key key, KeyCode fallback)
        {
            if (Keyboard.current != null)
                return Keyboard.current[key].wasPressedThisFrame;
            return Input.GetKeyDown(fallback);
        }

        public static bool MouseHeld(int button)
        {
            if (Mouse.current != null)
            {
                if (button == 0) return Mouse.current.leftButton.isPressed;
                if (button == 1) return Mouse.current.rightButton.isPressed;
                if (button == 2) return Mouse.current.middleButton.isPressed;
            }
            return Input.GetMouseButton(button);
        }

        public static bool MousePressed(int button)
        {
            if (Mouse.current != null)
            {
                if (button == 0) return Mouse.current.leftButton.wasPressedThisFrame;
                if (button == 1) return Mouse.current.rightButton.wasPressedThisFrame;
                if (button == 2) return Mouse.current.middleButton.wasPressedThisFrame;
            }
            return Input.GetMouseButtonDown(button);
        }

        public static Vector2 MoveAxis()
        {
            float x = (KeyHeld(Key.D, KeyCode.D) ? 1f : 0f) - (KeyHeld(Key.A, KeyCode.A) ? 1f : 0f);
            float y = (KeyHeld(Key.W, KeyCode.W) ? 1f : 0f) - (KeyHeld(Key.S, KeyCode.S) ? 1f : 0f);
            Vector2 v = new Vector2(x, y);
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        public static Vector2 LookDelta()
        {
            if (Mouse.current != null)
            {
                Vector2 raw = Mouse.current.delta.ReadValue();
                // InputSystem delta는 픽셀 단위이므로 기존 Mouse X/Y 감각에 맞게 보정한다.
                return raw * 0.08f;
            }
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        }

        public static float SettingsMouseSensitivity()
        {
            return Mathf.Clamp(DeliveryService.Yun.Settings.GameSettingsPanel.MouseSensitivity, 0.1f, 5f);
        }
    }

    /// <summary>
    /// 챕터 4 전용 간이 효과음/폰트 접근 헬퍼.
    /// 공용 폰트 에셋(MokUIFont.Font)은 절대 파괴하지 않는다.
    /// </summary>
    public static class Ch4SharedAssets
    {
        private static AudioClip cachedWhoosh;
        private static AudioClip cachedOverheat;
        private static AudioClip cachedBatSwing;
        private static AudioClip cachedShotgunBlast;
        private static AudioClip cachedSniperCrack;
        private static AudioClip cachedRotorLoop;
        private static AudioClip cachedSwordQiSlash;
        private static AudioClip cachedGroundSlam;
        private static AudioClip cachedMetallicClang;
        private static AudioClip cachedVoiceBlip;
        private static AudioClip cachedRadioVoiceBlip;

        private static Font cachedSubtitleFont;
        private static Ch4StoryFontConfig cachedFontConfig;
        private static bool loadedFontConfig;

        private static Ch4StoryFontConfig LoadFontConfig()
        {
            if (!loadedFontConfig)
            {
                loadedFontConfig = true;
                cachedFontConfig = Resources.Load<Ch4StoryFontConfig>("Ch4StoryFontConfig");
            }
            return cachedFontConfig;
        }

        /// <summary>
        /// 카드 제목·배너용 주아체(BMJUA). 공용 에셋은 절대 파괴하지 않는다.
        /// </summary>
        public static Font UIFont
        {
            get
            {
                var cfg = LoadFontConfig();
                if (cfg != null && cfg.juaFont != null) return cfg.juaFont;
                MokUIFont fontAsset = Resources.Load<MokUIFont>("MokUIFont");
                if (fontAsset != null && fontAsset.jua != null) return fontAsset.jua;
#if UNITY_EDITOR
                Font editorJua = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BMJUA_ttf.ttf");
                if (editorJua != null) return editorJua;
#endif
                return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }

        /// <summary>
        /// JJinCity 스토리 자막·3D 마커·본문과 동일한 깔끔한 NanumGothic-Regular 폰트.
        /// </summary>
        public static Font SubtitleFont
        {
            get
            {
                if (cachedSubtitleFont != null) return cachedSubtitleFont;

                var cfg = LoadFontConfig();
                if (cfg != null && cfg.nanumGothicFont != null)
                {
                    cachedSubtitleFont = cfg.nanumGothicFont;
                    return cachedSubtitleFont;
                }
#if UNITY_EDITOR
                Font editorNanum = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/NanumGothic-Regular.ttf");
                if (editorNanum != null)
                {
                    cachedSubtitleFont = editorNanum;
                    return cachedSubtitleFont;
                }
#endif
                // 스탠드얼론 빌드 폴백: OS 고딕 글꼴 → BMJUA 순으로 안전하게 확보
                try
                {
                    Font osFont = Font.CreateDynamicFontFromOSFont(new[] { "NanumGothic", "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 32);
                    if (osFont != null)
                    {
                        cachedSubtitleFont = osFont;
                        return cachedSubtitleFont;
                    }
                }
                catch { }

                return UIFont;
            }
        }

        /// <summary>
        /// Ch_4 및 Helicopter 씬 공용 ESC 설정 UI 프리팹 (Assets/Scripts/Woong/Scripts/UI/SettingsCanvas.prefab).
        /// Ch4StoryFontConfig.asset(Resources)을 통해 스탠드얼론 빌드에서도 자동으로 로드된다.
        /// </summary>
        public static GameObject SettingsCanvasPrefab
        {
            get
            {
                var cfg = LoadFontConfig();
                if (cfg != null && cfg.settingsCanvasPrefab != null) return cfg.settingsCanvasPrefab;
#if UNITY_EDITOR
                GameObject editorPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scripts/Woong/Scripts/UI/SettingsCanvas.prefab");
                if (editorPrefab != null) return editorPrefab;
#endif
                return null;
            }
        }

        /// <summary>
        /// 씬에 활성 EventSystem + InputSystemUIInputModule이 없으면 자동 생성한다.
        /// (Ch_4에서 Alt+F4 저장 팝업·ESC 설정창 버튼 클릭이 먹지 않는 문제를 원천 해결)
        /// </summary>
        public static void EnsureEventSystem()
        {
            EventSystem es = EventSystem.current;
            if (es == null)
            {
                es = UnityEngine.Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
            }

            if (es == null)
            {
                var go = new GameObject("EventSystem");
                es = go.AddComponent<EventSystem>();
                go.AddComponent<InputSystemUIInputModule>();
                return;
            }

            if (!es.gameObject.activeSelf) es.gameObject.SetActive(true);
            if (!es.enabled) es.enabled = true;

            var inputSysModule = es.GetComponent<InputSystemUIInputModule>();
            if (inputSysModule == null)
            {
                var legacyModule = es.GetComponent<StandaloneInputModule>();
                if (legacyModule != null) legacyModule.enabled = false;
                inputSysModule = es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
            if (!inputSysModule.enabled) inputSysModule.enabled = true;
        }

        /// <summary>
        /// Alt+F4 저장 확인창(SaveDialog)이나 ESC 설정창(GameSettingsPanel/폴백)이 열려 있는지 반환한다.
        /// </summary>
        public static bool IsBlockingOverlayOpen()
        {
            if (SaveDialog.Open) return true;
            if (Ch4SettingsBridge.IsAnySettingsOpen) return true;
            var native = UnityEngine.Object.FindFirstObjectByType<GameSettingsPanel>();
            if (native != null && native.gameObject.activeInHierarchy) return true;
            return false;
        }

        private static Shader FindSupportedShader(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Shader sh = Shader.Find(names[i]);
                if (sh != null && sh.isSupported) return sh;
            }
            for (int i = 0; i < names.Length; i++)
            {
                Shader sh = Shader.Find(names[i]);
                if (sh != null) return sh;
            }
            return null;
        }

        /// <summary>
        /// URP 스탠드얼론 빌드에서도 누락되지 않는 안전한 Unlit 셰이더를 반환한다.
        /// (Built-in 전용 Unlit/Color·Standard는 URP 빌드에서 스트리핑되어 null/마젠타 오류를 유발하므로 사용하지 않는다.)
        /// </summary>
        public static Shader FindSafeUnlitShader()
        {
            return FindSupportedShader(
                "Universal Render Pipeline/Unlit",
                "Sprites/Default",
                "Universal Render Pipeline/Lit",
                "UI/Default");
        }

        /// <summary>
        /// TrailRenderer·LineRenderer 등 버텍스 컬러 페이드가 필요한 효과용 빌드 안전 셰이더.
        /// </summary>
        public static Shader FindSafeTrailShader()
        {
            return FindSupportedShader(
                "Sprites/Default",
                "Universal Render Pipeline/Particles/Unlit",
                "Universal Render Pipeline/Unlit",
                "UI/Default");
        }

        /// <summary>
        /// 3D 파편·오브젝트용 URP 빌드 안전 Lit 셰이더.
        /// </summary>
        public static Shader FindSafeLitShader()
        {
            return FindSupportedShader(
                "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Unlit",
                "Sprites/Default",
                "UI/Default");
        }

        public static Material CreateSafeUnlitMaterial(Color color, string materialName = null)
        {
            Shader sh = FindSafeUnlitShader();
            if (sh == null) return null;

            var mat = new Material(sh);
            if (!string.IsNullOrEmpty(materialName)) mat.name = materialName;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        public static Material CreateSafeTrailMaterial(string materialName = null)
        {
            Shader sh = FindSafeTrailShader();
            if (sh == null) return null;

            var mat = new Material(sh);
            if (!string.IsNullOrEmpty(materialName)) mat.name = materialName;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            return mat;
        }

        public static AudioClip WhooshClip
        {
            get
            {
                if (cachedWhoosh != null) return cachedWhoosh;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.24f);
                float[] data = new float[count];
                var rng = new System.Random(4011);
                float lp = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)count;
                    float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float cutoff = Mathf.Lerp(0.08f, 0.45f, Mathf.Sin(t * Mathf.PI));
                    lp += (noise - lp) * cutoff;
                    float sweep = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(520f, 180f, t) * (i / (float)rate)) * 0.22f;
                    data[i] = (lp * 0.75f + sweep) * env * 0.7f;
                }
                cachedWhoosh = AudioClip.Create("Ch4_AfterimageWhoosh", count, 1, rate, false);
                cachedWhoosh.SetData(data, 0);
                return cachedWhoosh;
            }
        }

        public static AudioClip OverheatClip
        {
            get
            {
                if (cachedOverheat != null) return cachedOverheat;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.85f);
                float[] data = new float[count];
                var rng = new System.Random(4022);
                float prev = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)count;
                    float env = Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-t * 2.8f);
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float hp = white - prev * 0.85f;
                    prev = white;
                    float hiss = hp * 0.45f;
                    float beep = t < 0.22f ? Mathf.Sin(2f * Mathf.PI * 880f * (i / (float)rate)) * 0.2f * (1f - t / 0.22f) : 0f;
                    data[i] = (hiss + beep) * env * 0.7f;
                }
                cachedOverheat = AudioClip.Create("Ch4_GatlingOverheat", count, 1, rate, false);
                cachedOverheat.SetData(data, 0);
                return cachedOverheat;
            }
        }

        public static AudioClip BatSwingClip
        {
            get
            {
                if (cachedBatSwing != null) return cachedBatSwing;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.18f);
                float[] data = new float[count];
                var rng = new System.Random(4033);
                float lp = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)count;
                    float env = Mathf.Sin(t * Mathf.PI);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.18f;
                    float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 110f, t) * (i / (float)rate)) * 0.25f;
                    data[i] = (lp * 0.8f + tone) * env * 0.65f;
                }
                cachedBatSwing = AudioClip.Create("Ch4_BatSwing", count, 1, rate, false);
                cachedBatSwing.SetData(data, 0);
                return cachedBatSwing;
            }
        }

        public static AudioClip ShotgunBlastClip
        {
            get
            {
                if (cachedShotgunBlast != null) return cachedShotgunBlast;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.42f);
                float[] data = new float[count];
                var rng = new System.Random(4044);
                float lp = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)rate;
                    float attack = Mathf.Min(1f, t / 0.002f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.32f;
                    float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 45f, Mathf.Clamp01(t * 4f)) * t) * Mathf.Exp(-t * 14f) * 0.6f;
                    data[i] = attack * (lp * Mathf.Exp(-t * 16f) * 0.85f + boom) * 0.85f;
                }
                cachedShotgunBlast = AudioClip.Create("Ch4_ShotgunBlast", count, 1, rate, false);
                cachedShotgunBlast.SetData(data, 0);
                return cachedShotgunBlast;
            }
        }

        public static AudioClip SniperCrackClip
        {
            get
            {
                if (cachedSniperCrack != null) return cachedSniperCrack;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.55f);
                float[] data = new float[count];
                var rng = new System.Random(4055);
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)rate;
                    float attack = Mathf.Min(1f, t / 0.001f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float crack = noise * Mathf.Exp(-t * 28f) * 0.9f;
                    float echo = noise * Mathf.Exp(-t * 6.5f) * 0.25f;
                    float punch = Mathf.Sin(2f * Mathf.PI * 75f * t) * Mathf.Exp(-t * 18f) * 0.55f;
                    data[i] = attack * (crack + echo + punch) * 0.85f;
                }
                cachedSniperCrack = AudioClip.Create("Ch4_SniperCrack", count, 1, rate, false);
                cachedSniperCrack.SetData(data, 0);
                return cachedSniperCrack;
            }
        }

        public static AudioClip RotorLoopClip
        {
            get
            {
                if (cachedRotorLoop != null) return cachedRotorLoop;
                const int rate = 22050;
                int count = rate; // 1 second seamless loop
                float[] data = new float[count];
                var rng = new System.Random(4066);
                float lp = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)rate;
                    // ~14 Hz blade thump
                    float thump = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.12f;
                    float turbine = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.12f;
                    data[i] = (lp * (0.35f + 0.65f * thump * thump) + turbine) * 0.55f;
                }
                cachedRotorLoop = AudioClip.Create("Ch4_RotorLoop", count, 1, rate, false);
                cachedRotorLoop.SetData(data, 0);
                return cachedRotorLoop;
            }
        }

        /// <summary>검기 발사 / 환영검무 / 맹룡단공참용 날카로운 검기 파열음</summary>
        public static AudioClip SwordQiSlashClip
        {
            get
            {
                if (cachedSwordQiSlash != null) return cachedSwordQiSlash;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.28f);
                float[] data = new float[count];
                var rng = new System.Random(4077);
                float lp = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)rate;
                    float norm = i / (float)count;
                    float attack = Mathf.Min(1f, t / 0.008f);
                    float env = attack * Mathf.Exp(-norm * 4.2f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * Mathf.Lerp(0.55f, 0.12f, norm);
                    float sweep = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(1450f, 340f, norm) * t) * 0.34f;
                    float shimmer = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(2600f, 1180f, norm) * t) * 0.16f;
                    data[i] = (lp * 0.58f + sweep + shimmer) * env * 0.78f;
                }
                cachedSwordQiSlash = AudioClip.Create("Ch4_SwordQiSlash", count, 1, rate, false);
                cachedSwordQiSlash.SetData(data, 0);
                return cachedSwordQiSlash;
            }
        }

        /// <summary>도약 지면 강타용 묵직한 충격파·지진 파열음</summary>
        public static AudioClip GroundSlamClip
        {
            get
            {
                if (cachedGroundSlam != null) return cachedGroundSlam;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.62f);
                float[] data = new float[count];
                var rng = new System.Random(4088);
                float lp = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)rate;
                    float attack = Mathf.Min(1f, t / 0.003f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.16f;
                    float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(105f, 32f, Mathf.Clamp01(t * 2.4f)) * t) * Mathf.Exp(-t * 5.2f) * 0.85f;
                    float crack = noise * Mathf.Exp(-t * 26f) * 0.55f;
                    float rumble = lp * Mathf.Exp(-t * 5.5f) * 0.65f;
                    data[i] = Mathf.Clamp(attack * (sub + crack + rumble) * 0.92f, -1f, 1f);
                }
                cachedGroundSlam = AudioClip.Create("Ch4_GroundSlam", count, 1, rate, false);
                cachedGroundSlam.SetData(data, 0);
                return cachedGroundSlam;
            }
        }

        /// <summary>롤 잭스 E 반격 중 총알이 튕겨나가는 경쾌한 금속 도탄음</summary>
        public static AudioClip MetallicClangClip
        {
            get
            {
                if (cachedMetallicClang != null) return cachedMetallicClang;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.20f);
                float[] data = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)rate;
                    float env = Mathf.Min(1f, t / 0.0015f) * Mathf.Exp(-t * 20f);
                    float f1 = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(2150f, 1780f, t * 5f) * t);
                    float f2 = Mathf.Sin(2f * Mathf.PI * 3420f * t) * 0.55f;
                    float f3 = Mathf.Sin(2f * Mathf.PI * 4980f * t) * 0.28f;
                    data[i] = (f1 + f2 + f3) * env * 0.42f;
                }
                cachedMetallicClang = AudioClip.Create("Ch4_MetallicClang", count, 1, rate, false);
                cachedMetallicClang.SetData(data, 0);
                return cachedMetallicClang;
            }
        }

        /// <summary>연출 대사 캐릭터 보이스 대체 전자음 (묵직한 저음 "두두두두" 리듬용 단발 펄스)</summary>
        public static AudioClip VoiceBlipClip
        {
            get
            {
                if (cachedVoiceBlip != null) return cachedVoiceBlip;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.058f);
                float[] data = new float[count];
                float lp = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)rate;
                    float norm = i / (float)count;
                    float attack = Mathf.Min(1f, t / 0.005f);
                    float release = 1f - Mathf.Pow(norm, 1.7f);
                    float env = attack * release;

                    // 묵직한 저음 바리톤 계열 전자음 (고음 피로감 제거)
                    float freq = Mathf.Lerp(162f, 128f, norm);
                    float phase = 2f * Mathf.PI * freq * t;
                    float sub = Mathf.Sin(phase * 0.5f) * 0.24f;
                    float sin = Mathf.Sin(phase) * 0.76f + Mathf.Sin(phase * 2f) * 0.07f;
                    float sq = Mathf.Sign(Mathf.Sin(phase)) * 0.20f;
                    float raw = sub + sin + sq;
                    lp += (raw - lp) * 0.22f;
                    data[i] = Mathf.Clamp(lp * env * 0.62f, -1f, 1f);
                }
                cachedVoiceBlip = AudioClip.Create("Ch4_VoiceBlip", count, 1, rate, false);
                cachedVoiceBlip.SetData(data, 0);
                return cachedVoiceBlip;
            }
        }

        /// <summary>무전/조종사 대사 전용 차분한 저음 통신기 전자음 펄스</summary>
        public static AudioClip RadioVoiceBlipClip
        {
            get
            {
                if (cachedRadioVoiceBlip != null) return cachedRadioVoiceBlip;
                const int rate = 22050;
                int count = Mathf.RoundToInt(rate * 0.054f);
                float[] data = new float[count];
                var rng = new System.Random(4099);
                float lp = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)rate;
                    float norm = i / (float)count;
                    float env = Mathf.Min(1f, t / 0.004f) * (1f - norm * norm);
                    float phase = 2f * Mathf.PI * Mathf.Lerp(215f, 176f, norm) * t;
                    float tone = Mathf.Sin(phase) * 0.68f + Mathf.Sin(phase * 0.5f) * 0.18f + Mathf.Sign(Mathf.Sin(phase)) * 0.16f;
                    float staticNoise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.05f;
                    lp += ((tone + staticNoise) - lp) * 0.26f;
                    data[i] = Mathf.Clamp(lp * env * 0.52f, -1f, 1f);
                }
                cachedRadioVoiceBlip = AudioClip.Create("Ch4_RadioVoiceBlip", count, 1, rate, false);
                cachedRadioVoiceBlip.SetData(data, 0);
                return cachedRadioVoiceBlip;
            }
        }

        public static void PlayOneShotAt(AudioClip clip, Vector3 position, float volume = 0.7f, float pitch = 1f, bool spatial = true)
        {
            if (clip == null) return;
            var go = new GameObject("Ch4_TempAudio");
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = spatial ? 1f : 0f;
            src.minDistance = 4f;
            src.maxDistance = 75f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(volume) * SuppliedAudio.Volume;
            src.PlayOneShot(clip);
            UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.25f, pitch) + 0.1f);
        }
    }
}

