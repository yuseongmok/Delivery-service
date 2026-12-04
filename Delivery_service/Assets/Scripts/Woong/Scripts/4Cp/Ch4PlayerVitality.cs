using System;
using DeliveryService.Mok;
using UnityEngine;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전용 플레이어 체력/피격 피드백 컴포넌트.
    /// 본편의 병원 이송·치료비 차감(PlayerCombat)과 완전히 분리되어 챕터 4 체크포인트 재도전만 처리한다.
    /// </summary>
    public sealed class Ch4PlayerVitality : MonoBehaviour
    {
        [Header("체력 설정")]
        [Min(10)] public int maxHealth = 120;
        [Tooltip("연속 피격 시 순간 삭제를 막는 짧은 보호 시간(초)")]
        [Min(0.05f)] public float hitGraceInterval = 0.22f;
        [Tooltip("피격이 멈춘 뒤 자동 회복 시작까지 대기 시간(초)")]
        [Min(0.5f)] public float regenDelay = 4.5f;
        [Tooltip("자동 회복 속도 (초당 HP)")]
        [Min(0f)] public float regenRate = 14f;
        [Tooltip("은엄폐 중(피킹하지 않을 때) 받는 피해 배율")]
        [Range(0.1f, 1f)] public float coverDamageMultiplier = 0.45f;

        public int CurrentHealth { get; private set; }
        public float HealthRatio => Mathf.Clamp01(CurrentHealth / (float)Mathf.Max(1, maxHealth));
        public bool IsDead { get; private set; }
        public bool Invulnerable { get; set; }
        public float DamageFlashAlpha { get; private set; }

        public event Action OnPlayerDied;

        private Ch4PlayerMotor motor;
        private Ch4PlayerCover cover;
        private float lastHitTime = -100f;
        private float regenAccum;

        private void Awake()
        {
            motor = GetComponent<Ch4PlayerMotor>();
            cover = GetComponent<Ch4PlayerCover>();
            ResetFullHealth();
        }

        public void ResetFullHealth()
        {
            CurrentHealth = maxHealth;
            IsDead = false;
            DamageFlashAlpha = 0f;
            lastHitTime = -100f;
            regenAccum = 0f;
        }

        private void Update()
        {
            if (DamageFlashAlpha > 0f)
            {
                DamageFlashAlpha = Mathf.MoveTowards(DamageFlashAlpha, 0f, Time.unscaledDeltaTime * 1.9f);
            }

            if (IsDead || Time.timeScale <= 0f) return;

            if (regenRate > 0f && CurrentHealth < maxHealth && Time.time - lastHitTime >= regenDelay)
            {
                // 엄폐 중에는 회복이 약간 더 빠르다.
                float mult = (cover != null && cover.IsInCover && !cover.IsPeeking) ? 1.45f : 1f;
                regenAccum += regenRate * mult * Time.deltaTime;
                if (regenAccum >= 1f)
                {
                    int add = Mathf.FloorToInt(regenAccum);
                    regenAccum -= add;
                    CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + add);
                }
            }
        }

        public bool ReceiveDamage(int amount, Vector3 hitDirection, bool isMelee = false)
        {
            if (IsDead || Invulnerable || DeveloperCheats.Invincible || amount <= 0) return false;
            if (Time.time - lastHitTime < hitGraceInterval) return false;

            float mult = 1f;
            if (!isMelee && cover != null && cover.IsInCover && !cover.IsPeeking)
            {
                mult = coverDamageMultiplier;
            }

            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(amount * mult));
            lastHitTime = Time.time;
            regenAccum = 0f;
            CurrentHealth = Mathf.Max(0, CurrentHealth - finalDamage);
            DamageFlashAlpha = Mathf.Clamp01(DamageFlashAlpha + (isMelee ? 0.65f : 0.45f));

            if (motor == null) motor = GetComponent<Ch4PlayerMotor>();
            if (motor != null)
            {
                motor.AddHitPunch(isMelee ? 3.2f : 1.7f);
            }

            if (SuppliedAudio.Current != null && SuppliedAudio.Current.bodyFall != null && isMelee)
            {
                Ch4SharedAssets.PlayOneShotAt(SuppliedAudio.Current.bodyFall, transform.position, 0.55f, 1.1f, false);
            }

            if (CurrentHealth <= 0)
            {
                IsDead = true;
                OnPlayerDied?.Invoke();
            }

            return true;
        }
    }
}

