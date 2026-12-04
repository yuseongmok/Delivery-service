using System;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.InputSystem;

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

        public static Font UIFont
        {
            get
            {
                Font jua = MokUIFont.Font;
                return jua != null ? jua : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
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

